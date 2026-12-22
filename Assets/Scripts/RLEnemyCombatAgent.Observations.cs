// Observations: vector sensor layout, hero one-hot, candidate features, nav-mesh edge sensing.

using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using System.Collections.Generic;
using UnityEngine.AI;

public partial class RLEnemyCombatAgent
{
    // Hero one-hot slots (roster size must be <= HeroSlots; changing this changes the observation size)
    private const int HeroSlots = 8;
    private HeroManager _selfHeroManager;
    private Transform _cachedTarget;
    private AbilityManager _targetAbilities;
    private IMovementController _targetMovement;
    private HeroManager _targetHeroManager;

    private bool _warnedHeroOverflow;

    public override void CollectObservations(VectorSensor sensor)
    {
        // Revalidate before serialising. An occluded target must not survive in a stale slot.
        if (MatchLive && !_isTrainingDead)
        {
            ValidateCurrentTarget();
            ScanSurroundings();
            _nextPerceptionTime = Time.time + perceptionInterval;
        }
        // 1. Self state (9 + 2 velocity + HeroSlots hero one-hot)
        sensor.AddObservation(_selfDamageable != null ? (float)_selfDamageable.CurrentHealth / _selfDamageable.MaxHealth : 1f);
        sensor.AddObservation(_movement.IsStunned ? 1f : 0f);
        sensor.AddObservation(_movement.IsDashing ? 1f : 0f);
        sensor.AddObservation(GetCooldownNormalized(_abilityManager.primaryAttack));
        sensor.AddObservation(GetCooldownNormalized(_abilityManager.primaryAbility));
        sensor.AddObservation(GetCooldownNormalized(_abilityManager.secondaryAbility));
        sensor.AddObservation(GetCooldownNormalized(_abilityManager.mobilityAbility));
        sensor.AddObservation(GetCooldownNormalized(_abilityManager.ultimateAbility));
        sensor.AddObservation(_agent != null ? Mathf.Clamp01(_agent.velocity.magnitude / Mathf.Max(_agent.speed, 0.01f)) : 0f);
        Vector3 localVel = (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            ? transform.InverseTransformDirection(Vector3.ClampMagnitude(_agent.velocity / Mathf.Max(_agent.speed, 0.01f), 1f))
            : Vector3.zero;
        sensor.AddObservation(localVel.x);
        sensor.AddObservation(localVel.z);
        AddHeroOneHot(sensor, _selfHeroManager);

        // 2. Target context (10 + 9 opponent state + HeroSlots hero one-hot), directions in the agent's local frame
        if (_currentTarget != null)
        {
            Vector3 toTarget = _currentTarget.position - transform.position;
            float combatRange = Mathf.Max(GetCombatRange(), 0.01f);

            sensor.AddObservation(transform.InverseTransformDirection(toTarget.normalized));
            sensor.AddObservation(Mathf.Clamp01(toTarget.magnitude / detectionRange));
            sensor.AddObservation(Mathf.Clamp01(toTarget.magnitude / (combatRange * 2f)));
            sensor.AddObservation(transform.InverseTransformDirection(Vector3.ClampMagnitude(_targetVelocity / 10f, 1f)));
            sensor.AddObservation(_targetDamageable != null ? (float)_targetDamageable.CurrentHealth / _targetDamageable.MaxHealth : 1f);
            sensor.AddObservation(_hasLineOfSight ? 1f : 0f);

            RefreshTargetCache();
            sensor.AddObservation(_targetMovement != null && _targetMovement.IsStunned ? 1f : 0f);
            sensor.AddObservation(_targetMovement != null && _targetMovement.IsDashing ? 1f : 0f);
            sensor.AddObservation(GetCooldownNormalized(_targetAbilities != null ? _targetAbilities.primaryAttack : null));
            sensor.AddObservation(GetCooldownNormalized(_targetAbilities != null ? _targetAbilities.primaryAbility : null));
            sensor.AddObservation(GetCooldownNormalized(_targetAbilities != null ? _targetAbilities.secondaryAbility : null));
            sensor.AddObservation(GetCooldownNormalized(_targetAbilities != null ? _targetAbilities.mobilityAbility : null));
            sensor.AddObservation(GetCooldownNormalized(_targetAbilities != null ? _targetAbilities.ultimateAbility : null));
            Vector3 targetFacing = transform.InverseTransformDirection(_currentTarget.forward);
            sensor.AddObservation(targetFacing.x);
            sensor.AddObservation(targetFacing.z);
            AddHeroOneHot(sensor, _targetHeroManager);
        }
        else
        {
            sensor.AddObservation(Vector3.zero);
            sensor.AddObservation(1f);
            sensor.AddObservation(1f);
            sensor.AddObservation(Vector3.zero);
            sensor.AddObservation(0f);
            sensor.AddObservation(0f);
            for (int i = 0; i < 9 + HeroSlots; i++) sensor.AddObservation(0f);   // opponent state + hero one-hot
        }

        // 3. Add Objective Observations (6 values): direction and distance to the default objective, plus capture progress and ownership if applicable
        if (defaultObjective != null)
        {
            Vector3 toObjective = defaultObjective.position - transform.position;
            sensor.AddObservation(transform.InverseTransformDirection(toObjective.normalized));
            sensor.AddObservation(Mathf.Clamp01(toObjective.magnitude / 100f)); // Normalized distance to objective
            
            // If the objective is a CapturePoint, observe its progress and ownership
            if (defaultObjective.TryGetComponent<CapturePoint>(out var capPoint))
            {
                sensor.AddObservation(capPoint.captureProgress / 100f);
                // 1. Determine what PointOwner matches this agent's team
                PointOwner agentTeamOwner = (_teamMember != null && _teamMember.team == Team.TeamB) 
                    ? PointOwner.TeamB 
                    : PointOwner.TeamA;

                // 2. Evaluate relative to us (+1 for us, -1 for enemy, 0 for neutral)
                float controlValue = 0f;
                if (capPoint.controllingTeam != PointOwner.Neutral)
                {
                    controlValue = (capPoint.controllingTeam == agentTeamOwner) ? 1f : -1f;
                }

                sensor.AddObservation(controlValue);
            }
            else
            {
                sensor.AddObservation(0f);
                sensor.AddObservation(0f);
            }
        }
        else
        {
            sensor.AddObservation(Vector3.zero);
            sensor.AddObservation(1f);
            sensor.AddObservation(0f);
            sensor.AddObservation(0f);
        }

        // 4. Nearest NavMesh edge (3 values): lets the policy learn not to get knocked or dashed off the map
        AddEdgeObservations(sensor);

        // 5. Objective context (2): are we on the point, and is our team's capture progress rising
        bool pushing = false;
        bool onPoint;
        if (defaultObjective != null && defaultObjective.TryGetComponent<CapturePoint>(out var cp))
        {
            onPoint = cp.IsOccupant(_teamMember);
            pushing = _teamMember != null && cp.AdvancingTeam == _teamMember.team;
        }
        else
        {
            onPoint = defaultObjective != null && IsOnPoint();
        }
        sensor.AddObservation(onPoint ? 1f : 0f);
        sensor.AddObservation(pushing ? 1f : 0f);

        // 6. Team context (4), limited to detectionRange: allies / enemies nearby and on the point
        sensor.AddObservation(Mathf.Clamp01(_alliesNearby / CountNorm));
        sensor.AddObservation(Mathf.Clamp01(_enemiesNearby / CountNorm));
        sensor.AddObservation(Mathf.Clamp01(_alliesOnPoint / CountNorm));
        sensor.AddObservation(Mathf.Clamp01(_enemiesOnPoint / CountNorm));

        // 7. Previous intent (1)
        sensor.AddObservation(_intent == IntentObjective ? 1f : 0f);

        // 8. Target candidates (TargetSlots x CandidateFeatures): nearest enemies, so branch 4 can pick by health, distance, LOS and objective position
        AddCandidateObservations(sensor);
        if (squad) AddSquadObservations(sensor);
    }

    private void AddCandidateObservations(VectorSensor sensor)
    {
        var point = defaultObjective != null ? defaultObjective.GetComponent<CapturePoint>() : null;
        float radius = GetObjectiveRadius();
        for (int i = 0; i < TargetSlots; i++)
        {
            if (i < _candidateCount && _candidates[i].root != null)
            {
                Candidate c = _candidates[i];
                Vector3 to = c.root.position - transform.position;
                Vector3 local = transform.InverseTransformDirection(to.normalized);
                float hp = c.dmg != null ? (float)c.dmg.CurrentHealth / Mathf.Max(1, c.dmg.MaxHealth) : 1f;
                float objDist = defaultObjective != null ? FlatDistance(c.root.position, defaultObjective.position) : ObjectiveShapingRange;

                sensor.AddObservation(1f);                                              // present
                sensor.AddObservation(local.x);
                sensor.AddObservation(local.z);
                sensor.AddObservation(Mathf.Clamp01(to.magnitude / detectionRange));
                sensor.AddObservation(hp);
                sensor.AddObservation(c.los ? 1f : 0f);
                sensor.AddObservation(Mathf.Clamp01(objDist / ObjectiveShapingRange));  // how far the enemy is from the point
                bool onPoint = point != null ? point.IsOccupant(c.root.GetComponent<TeamMember>())
                    : defaultObjective != null && objDist <= radius;
                sensor.AddObservation(onPoint ? 1f : 0f);
                sensor.AddObservation(c.root == _currentTarget ? 1f : 0f);              // currently focused
            }
            else
            {
                sensor.AddObservation(0f); sensor.AddObservation(0f); sensor.AddObservation(0f);
                sensor.AddObservation(1f); sensor.AddObservation(0f); sensor.AddObservation(0f);
                sensor.AddObservation(1f); sensor.AddObservation(0f); sensor.AddObservation(0f);
            }
        }
    }

    private void RefreshTargetCache()
    {
        if (_currentTarget == _cachedTarget) return;
        _cachedTarget = _currentTarget;
        _targetAbilities = _currentTarget != null ? _currentTarget.GetComponent<AbilityManager>() : null;
        _targetMovement = _currentTarget != null ? _currentTarget.GetComponent<IMovementController>() : null;
        _targetHeroManager = _currentTarget != null ? _currentTarget.GetComponent<HeroManager>() : null;
    }

    private void AddHeroOneHot(VectorSensor sensor, HeroManager hm)
    {
        int idx = GetHeroIndex(hm);
        for (int i = 0; i < HeroSlots; i++) sensor.AddObservation(i == idx ? 1f : 0f);
    }

    private int GetHeroIndex(HeroManager hm)
    {
        var roster = _arena != null ? _arena.characterDatabase : _matchRoster;
        if (hm == null || hm.currentHero == null || roster == null) return -1;
        var heroes = roster.GetAllHeroes();
        if (heroes.Count > HeroSlots && !_warnedHeroOverflow)
        {
            _warnedHeroOverflow = true;
            Debug.LogWarning($"Roster has {heroes.Count} heroes but HeroSlots is {HeroSlots}; extra heroes are invisible to the policy.", this);
        }
        for (int i = 0; i < heroes.Count && i < HeroSlots; i++)
            if (heroes[i] != null && heroes[i].heroName == hm.currentHero.heroName) return i;
        return -1;
    }

    private void AddEdgeObservations(VectorSensor sensor)
    {
        if (NavMesh.FindClosestEdge(transform.position, out NavMeshHit edge, NavMesh.AllAreas))
        {
            Vector3 local = transform.InverseTransformDirection((edge.position - transform.position).normalized);
            sensor.AddObservation(Mathf.Clamp01(edge.distance / edgeObservationRange));
            sensor.AddObservation(local.x);
            sensor.AddObservation(local.z);
        }
        else
        {
            sensor.AddObservation(1f);
            sensor.AddObservation(0f);
            sensor.AddObservation(0f);
        }
    }

    private float GetCooldownNormalized(Ability ability)
    {
        if (ability == null || ability.cooldown <= 0f) return 0f;
        float remaining = ability.lastUsedTime + ability.cooldown - Time.time;
        return Mathf.Clamp01(remaining / ability.cooldown);
    }
}
