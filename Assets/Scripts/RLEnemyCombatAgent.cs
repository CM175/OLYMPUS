// Core: inspector settings, runtime state, lifecycle (init, episode begin/respawn, update loop, teardown).

using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using System.Collections.Generic;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(AIMovementController))]
[RequireComponent(typeof(AbilityManager))]
[RequireComponent(typeof(TeamMember))]
public partial class RLEnemyCombatAgent : Agent
{
    // Branch 2 = free movement: 0 = stand still, 1..8 = move in one of 8 directions, 45 degrees apart, clockwise,
    // starting from "straight at the opponent" (1 = toward, 3 = right, 5 = directly away, 7 = left). With no opponent in
    // range the reference direction is the objective instead, so the policy can still move purposefully.
    private const int MoveActions = 9;

    // Branch 3 = intent (what the agent is trying to do this decision). Learned, not scripted:
    // 0 = engage the opponent (branch 2 movement applies), 1 = go to / hold the objective (branch 2 is ignored;
    // aiming and attacking at any opponent in range still work, so it can capture while shooting).
    private const int IntentEngage = 0;
    private const int IntentObjective = 1;
    private int IntentActions => squad ? 5 : 2;
    private int _intent = IntentEngage;
    private int _epObjectiveIntent;

    // Branch 4 = target choice: which of the TargetSlots nearest visible enemies to focus (slot 0 = nearest).
    // Branch sizes must be { 5, 6, 9, IntentActions, TargetSlots }; vector observation size must be ExpectedObservationSize.
    private int TargetSlots => squad ? 5 : 3;
    private const int CandidateFeatures = 9;
    private int ExpectedObservationSize => squad ? SquadSize : 89;   // 55 original + 2 objective context + 4 team context + 1 last intent + TargetSlots * CandidateFeatures
    private static readonly int[] LegacyBranches = { 5, 6, 9, 2, 3 };
    private int[] ExpectedBranchSizes => squad ? SquadBranches : LegacyBranches;
    private const float ObjectiveShapingRange = 50f;
    private const float CountNorm = 5f;

    [Header("Macro / Navigation")]
    [SerializeField] private float detectionRange = 25f;
    [SerializeField] private LayerMask searchMask;
    [SerializeField] private LayerMask lineOfSightBlockMask; 
    [SerializeField] private Transform defaultObjective;
    [SerializeField] private Transform trainingSpawnPoint;
    [Tooltip("How far ahead (metres) a movement action aims. Keep above speed * navRepathInterval so the agent never stalls between decisions.")]
    [SerializeField] private float moveLookahead = 5f;
    
    private Vector3 _initialSpawnPosition;
    
    private Quaternion _initialSpawnRotation;

    [Header("Aim Settings")]
    [SerializeField] private float maxAimLeadAngle = 15f;
    [SerializeField] private float aimTurnSpeed = 15f;

    [Header("Reward Shaping (damage terms are fractions of max health, so a full kill is about +1)")]
    [SerializeField] private float damageDealtReward = 0.5f;
    [SerializeField] private float damageTakenPenalty = 0.5f;   // equal to damageDealtReward so even trades aren't net-positive in self-play
    [SerializeField] private float killReward = 0.5f;
    [SerializeField] private float deathPenalty = -0.5f;
    [SerializeField] private float rangeShaping = 0.1f;
    [Header("Primary attack range gating")]
    [Tooltip("Mask 'hold primary' unless the target is within Attack.range * slack, and auto-release once it is beyond range * slack * 1.25. Stops swinging at nothing.")]
    [SerializeField] private bool gatePrimaryByRange = true;
    [SerializeField] private float primaryRangeSlack = 1.2f;
    [Header("Melee approach shaping")]
    [Tooltip("Heroes whose primary range is at or below this count as melee.")]
    [SerializeField] private float meleeRangeThreshold = 5f;
    [Tooltip("Multiplies rangeShaping for melee heroes and makes it one-sided (only closing the gap is rewarded, never penalising being tight).")]
    [SerializeField] private float meleeRangeShapingMultiplier = 3f;
    [Header("Ability Rewards (outcome-based: pays for what an ability achieves, not for pressing it)")]
    [SerializeField] private bool useAbilityRewards = true;
    [System.Serializable]
    private class RoleRewardSettings
    {
        public AbilityRole role;
        [Tooltip("Seconds after a press in which damage and mitigation are credited to that ability.")]
        public float window = 2.5f;
        [Tooltip("Extra reward per full target health dealt inside the window (on top of damageDealtReward).")]
        public float damageBonus = 0f;
        [Tooltip("Penalty when the window closes with nothing to show. Damage roles: zero damage dealt. Defensive/Buff/Utility roles: no enemy around and nothing happened. Mobility roles are never penalised.")]
        public float wastePenalty = 0f;
    }
    [Tooltip("Reward settings per ability ROLE. How an ability is judged comes only from its role, never from the slot it sits in. Roles not listed here use Other Roles.")]
    [SerializeField] private RoleRewardSettings[] roleSettings =
    {
        new RoleRewardSettings { role = AbilityRole.Damage,   window = 2.5f, damageBonus = 0.25f, wastePenalty = 0.05f },
        new RoleRewardSettings { role = AbilityRole.Mobility, window = 1.5f, damageBonus = 0f,    wastePenalty = 0f },
        new RoleRewardSettings { role = AbilityRole.Buff,     window = 5f,   damageBonus = 0.25f, wastePenalty = 0.05f },
    };
    [Tooltip("Used for any role not listed above (Defensive, Utility, ...). Add an entry to the list to give a role its own values.")]
    [SerializeField] private RoleRewardSettings otherRoles = new RoleRewardSettings { window = 3f, damageBonus = 0f, wastePenalty = 0.05f };
    [Tooltip("Reward per full max-health actually healed. Keep below damageTakenPenalty.")]
    [SerializeField] private float healReward = 0.5f;
    [Tooltip("Defensive-role abilities: reward per full max-health mitigated inside the window. Keep below damageTakenPenalty so getting hit on purpose never pays.")]
    [SerializeField] private float mitigationReward = 0.25f;
    [Tooltip("Cap on mitigation reward per ability use. Without it, standing in enemy fire behind a shield pays more than avoiding the fire.")]
    [SerializeField] private float mitigationRewardCapPerUse = 0.15f;
    [Tooltip("Lets the policy press abilities (heals, shields, mobility) with no enemy selected. Before, every ability press was dropped when there was no target.")]
    [SerializeField] private bool allowAbilitiesWithoutTarget = true;
    [Tooltip("Off: mobility abilities are unavailable while there is no target. With nobody to engage or escape from, a dash only throws the agent off its route.")]
    [SerializeField] private bool allowMobilityWithoutTarget = false;
    [Tooltip("Healthy: mobility is rewarded for ending closer to ideal range (scaled gain in the range potential).")]
    [SerializeField] private float mobilityRangeBonus = 0f;
    [Tooltip("At or below this health fraction when mobility is pressed, it is judged as an escape instead of an engage.")]
    [SerializeField, Range(0f, 1f)] private float escapeHpThreshold = 0.4f;
    [Tooltip("Max reward for a successful escape. Keep below the damage already lost to get that low, so it can never pay to get hurt on purpose.")]
    [SerializeField] private float escapeReward = 0.4f;
    [Tooltip("Metres of extra distance that count as a full escape.")]
    [SerializeField] private float escapeDistance = 10f;
    [Header("Objective Reward Shaping")]
    [Tooltip("On: the intent and movement branches let the policy reach the point, so these rewards are influenceable.")]
    [SerializeField] private bool useObjectiveRewards = true;
    [Tooltip("Per second on the point, ONLY while the point needs us (not ours yet, or an enemy is on it). Standing on an owned, uncontested point pays nothing.")]
    [SerializeField] private float objectivePresenceReward = 0.02f;
    [Tooltip("Per second while our team's capture progress is rising on a point we do not own yet.")]
    [SerializeField] private float objectiveCaptureProgressReward = 0.2f;
    [Tooltip("Potential-based pull toward the point (applied once per decision), only while the point needs us and we are healthy. Keep small.")]
    [SerializeField] private float objectiveApproachShaping = 0.05f;
    private PointOwner _lastObservedControl = PointOwner.Neutral;
    [Header("Objective Milestone Rewards")]
    [Tooltip("Should stay above a full kill (damage + kill reward) so winning the point is worth more than farming kills.")]
    [SerializeField] private float objectiveCapturedReward = 3.0f;
    [SerializeField] private float objectiveNeutralizedReward = 1.5f;
    [Tooltip("An agent counts as having contributed if it was on the point within this many seconds of the milestone.")]
    [SerializeField] private float objectiveContributionWindow = 5f;
    [Tooltip("Share of a milestone reward paid to teammates who did not contribute: the team still benefits, free-riding pays less.")]
    [SerializeField, Range(0f, 1f)] private float objectiveAssistFraction = 0.25f;
    [Header("Retreat Shaping")]
    [Tooltip("Potential-based reward for gaining distance from the nearest enemy while at or below escapeHpThreshold (applied once per decision).")]
    [SerializeField] private float retreatShaping = 0.05f;

    [Header("Episode / Performance")]
    [SerializeField] private float navRepathInterval = 0.2f;  // seconds between SetDestination calls
    [SerializeField] private float edgeObservationRange = 10f;
    [Tooltip("Seconds between enemy/ally scans (candidate list, team counts). Cheaper than scanning every frame.")]
    [SerializeField] private float perceptionInterval = 0.1f;
    [Tooltip("On: the policy chooses its target via branch 4. Off: always the nearest enemy (old behaviour; useful for A/B tests).")]
    [SerializeField] private bool policyPicksTarget = true;

    private NavMeshAgent _agent;
    private AIMovementController _movement;
    private AbilityManager _abilityManager;
    private TeamMember _teamMember;
    private IDamageable _selfDamageable;

    public Transform _currentTarget;
    private IDamageable _targetDamageable;
    private Vector3 _lastTargetPosition;
    private Vector3 _targetVelocity;
    private bool _hasLineOfSight;

    private Quaternion _desiredAimRotation;
    private bool _hasAimTarget;
    private int _moveAction = 0;
    private bool _isInitialized = false;
    private bool _hasSpawnCached = false;

    private float _strafeSide = 1f;
    private float _nextNavTime;
    private int _lastEndFrame = -1;
    private bool _hasPrevPotential;
    private float _prevPotential;
    private TrainingArena _arena;
    private CharacterDatabase _matchRoster;
    private bool _primaryHeld;
    private float _primaryHeldSince;
    private bool _isTrainingDead;

    public bool IsTrainingDead => _isTrainingDead;

    // False between a match ending and the next one starting; rewards booked in that window leak into the next episode.
    private bool MatchLive => _arena == null || _arena.MatchManager == null || _arena.MatchManager.IsMatchActive;

    public LayerMask SearchMask => searchMask;
    public float CombatRange => GetCombatRange();

    protected override void Awake()
    {
        base.Awake();
        CacheSpawnPosition();
    }

    public void SetSpawnPoint(Transform spawn)
    {
        trainingSpawnPoint = spawn;
        _initialSpawnPosition = spawn.position;
        _initialSpawnRotation = spawn.rotation;
        _hasSpawnCached = true;
    }

    private void CacheSpawnPosition()
    {
        if (_hasSpawnCached) return;

        if (trainingSpawnPoint != null)
        {
            _initialSpawnPosition = trainingSpawnPoint.position;
            _initialSpawnRotation = trainingSpawnPoint.rotation;
        }
        else
        {
            _initialSpawnPosition = transform.position;
            _initialSpawnRotation = transform.rotation;
        }
        _hasSpawnCached = true;
    }

    public override void Initialize()
    {
        _agent = GetComponent<NavMeshAgent>();
        _movement = GetComponent<AIMovementController>();
        firepoint = GetComponentInChildren<Camera>(true)?.transform;
        if (firepoint == transform) firepoint = null;
        _movement.AimPoint = firepoint;
        _abilityManager = GetComponent<AbilityManager>();
        _teamMember = GetComponent<TeamMember>();
        _selfDamageable = GetComponent<IDamageable>();
        _selfHeroManager = GetComponent<HeroManager>();
        _abilityManager.Started += OnCastStarted;
        _abilityManager.Effect += RecordEffect;
        ValidateBrainSetup();
        EnforceRewardSanity();

        if (defaultObjective == null)
            defaultObjective = GameObject.FindWithTag("Objective")?.transform;

        if (_agent != null)
            _agent.updateRotation = false;

        if (_selfDamageable != null)
        {
            _selfDamageable.OnDamageReceived += HandleSelfDamageTaken;
            _selfDamageable.OnDamageMitigated += HandleSelfDamageMitigated;
            _selfDamageable.OnDied += HandleSelfDeath;
        }

        CacheSpawnPosition();   // Awake already cached it; don't overwrite a pose set via SetSpawnPoint
        // The TrainingMatchManager ends both agents together at match end.
        // Disable per-agent MaxStep timeouts so one agent cannot reset mid-match.
        MaxStep = 0;
        if (_arena == null) SetArena(GetComponentInParent<TrainingArena>());

        // Only flag training-dummy health inside a training arena, so the same prefab behaves normally in the real game
        if (_arena != null && TryGetComponent<EnemyHealth>(out var eh))
            eh.isTrainingDummy = true;

        _isInitialized = true;
    }

    public override void OnEpisodeBegin()
    {
        CacheSpawnPosition();
        UnsubscribeFromTarget();
        ReportEpisodeStats();

        _isTrainingDead = false;
        ClearAbilityWindows();
        _lastHealCheckHp = -1;
        _strafeSide = Random.value < 0.5f ? 1f : -1f;
        _hasPrevPotential = false;
        _currentTarget = null;
        _targetDamageable = null;
        _targetVelocity = Vector3.zero;
        _hasLineOfSight = false;
        _hasAimTarget = false;
        _moveAction = 0;
        ResetDecisionState();
        _nextNavTime = 0f;
        _lastObservedControl = PointOwner.Neutral;

        _primaryHeld = false;
        if (_abilityManager != null)
            _abilityManager.InterruptAllAbilities();

        if (TryGetComponent<EnemyHealth>(out var health))
            health.ResetHealth();

        Vector3 spawnPosition = trainingSpawnPoint != null ? trainingSpawnPoint.position : _initialSpawnPosition;
        Quaternion spawnRotation = trainingSpawnPoint != null ? trainingSpawnPoint.rotation : _initialSpawnRotation;

        if (_arena != null)
            _arena.GetSpawnPose(this, out spawnPosition, out spawnRotation);

        if (_movement != null)
            _movement.ResetForTraining(spawnPosition, spawnRotation);
        else
        {
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            if (_agent != null)
            {
                if (!_agent.enabled) _agent.enabled = true;
                if (NavMesh.SamplePosition(spawnPosition, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                    _agent.Warp(hit.position);
                _agent.ResetPath();
                _agent.isStopped = false;
            }
        }

        if (defaultObjective != null && defaultObjective.TryGetComponent<CapturePoint>(out var point))
            _lastObservedControl = point.controllingTeam;
    }

    private void Update()
    {
        if (_isTrainingDead || !MatchLive) return;

        RefreshPerception();
        if (_agent && _agent.enabled && _agent.isOnNavMesh && _agent.hasPath && !_agent.pathPending &&
            !_agent.isStopped && !_movement.IsStunned && !_movement.IsRooted && !_movement.IsDashing &&
            _agent.remainingDistance > _agent.stoppingDistance + 1f && _agent.velocity.sqrMagnitude < .04f)
            _stuckTime += Time.deltaTime;
        UpdateTargetVelocity();
        UpdatePrimaryHold();
        UpdateLineOfSight();
        if (Time.time >= _nextNavTime)
        {
            _nextNavTime = Time.time + navRepathInterval;
            ExecuteMacroNavigation();
        }
        ApplyAimRotation();
        EvaluateObjectiveRewards();
        UpdateAbilityWindows();
        UpdateHealReward();
    }

    private void ResetDecisionState()
    {
        if (_teamMember) _teamMember.ResetSound();
        _intent = IntentEngage;
        memoryUntil = 0;
        lostTarget = drawTarget = null;
        releaseRequested = drawingHeal = false;
        acquiredAt = float.NegativeInfinity;
        woundedDistance = float.PositiveInfinity;
        ally = null;
        if (firepoint) firepoint.localRotation = Quaternion.identity;
        firePitch = 0;
        _lastOnPointTime = -1000f;
        _hasPrevObjPotential = false;
        _hasPrevRetreat = false;
        _nextPerceptionTime = 0f;
        _candidateCount = 0;
    }

    private void ValidateBrainSetup()
    {
        var bp = GetComponent<BehaviorParameters>();
        if (bp == null) return;
        var brain = bp.BrainParameters;
        if (brain.VectorObservationSize != ExpectedObservationSize)
            Debug.LogError($"{name}: Behavior Parameters vector observation size is {brain.VectorObservationSize}, this script writes {ExpectedObservationSize}.", this);

        int[] branches = brain.ActionSpec.BranchSizes;
        bool ok = branches != null && branches.Length == ExpectedBranchSizes.Length;
        for (int i = 0; ok && i < branches.Length; i++) ok = branches[i] == ExpectedBranchSizes[i];
        if (!ok)
            Debug.LogError($"{name}: discrete branch sizes must be {{ {string.Join(", ", ExpectedBranchSizes)} }} (aim, combat, move, intent, target).", this);
    }

    public void SetMatchRoster(CharacterDatabase roster) => _matchRoster = roster;

    public void SetArena(TrainingArena arena)
    {
        _arena = arena;
        if (_arena != null) defaultObjective = _arena.Objective;
    }

    public void EndEpisodeOnce()
    {
        // Self-death and target-death can both fire in the same frame; only end the episode once.
        if (Time.frameCount == _lastEndFrame) return;
        _lastEndFrame = Time.frameCount;
        EndEpisode();
    }

    public void RespawnForTraining()
    {
        if (!_isTrainingDead) return;
        if (_arena == null || (_arena.MatchManager != null && !_arena.MatchManager.IsMatchActive)) return;

        Vector3 spawnPosition = _initialSpawnPosition;
        Quaternion spawnRotation = _initialSpawnRotation;
        if (_arena != null)
            _arena.GetSpawnPose(this, out spawnPosition, out spawnRotation);

        _primaryHeld = false;
        if (_abilityManager != null)
            _abilityManager.InterruptAllAbilities();

        if (TryGetComponent<EnemyHealth>(out var health))
            health.ResetHealth();

        _currentTarget = null;
        _targetDamageable = null;
        _targetVelocity = Vector3.zero;
        _hasLineOfSight = false;
        _hasAimTarget = false;
        _hasPrevPotential = false;
        ResetDecisionState();
        _nextNavTime = 0f;
        _lastObservedControl = PointOwner.Neutral;

        if (_movement != null)
            _movement.ResetForTraining(spawnPosition, spawnRotation);
        else
        {
            transform.SetPositionAndRotation(spawnPosition, spawnRotation);
            if (_agent != null)
            {
                if (!_agent.enabled) _agent.enabled = true;
                if (NavMesh.SamplePosition(spawnPosition, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                    _agent.Warp(hit.position);
                _agent.ResetPath();
                _agent.isStopped = false;
            }
        }

        if (defaultObjective != null && defaultObjective.TryGetComponent<CapturePoint>(out var point))
            _lastObservedControl = point.controllingTeam;

        _isTrainingDead = false;
    }

    // EndEpisode() runs OnEpisodeBegin immediately, i.e. BEFORE the arena rerolls heroes. Call this after a hero swap
    // so health, cooldown state and heal tracking match the new hero.
    public void ResyncAfterHeroChange()
    {
        _lastHealCheckHp = -1;
        _lastObservedControl = PointOwner.Neutral;
        _primaryHeld = false;
        if (_abilityManager != null)
            _abilityManager.InterruptAllAbilities();
        if (_arena != null && TryGetComponent<PlayerStats>(out var stats))
        {
            stats.currentUltimateCharge = 0f;
            stats.DamageMultiplier = 1f;
        }
        if (TryGetComponent<EnemyHealth>(out var health))
            health.ResetHealth();
        _hasPrevPotential = false;
    }

    private void OnDestroy()
    {
        if (_abilityManager)
        {
            _abilityManager.Started -= OnCastStarted;
            _abilityManager.Effect -= RecordEffect;
        }
        if (_selfDamageable != null)
        {
            _selfDamageable.OnDamageReceived -= HandleSelfDamageTaken;
            _selfDamageable.OnDamageMitigated -= HandleSelfDamageMitigated;
            _selfDamageable.OnDied -= HandleSelfDeath;
        }
        UnsubscribeFromTarget();
    }
}
