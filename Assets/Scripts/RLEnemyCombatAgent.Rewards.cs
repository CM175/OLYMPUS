// Rewards: objective/range/retreat shaping, heal reward, damage/kill/death handlers, match outcome.

using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using System.Collections.Generic;
using UnityEngine.AI;

public partial class RLEnemyCombatAgent
{
    private int ActiveLesson => _arena != null && _arena.MatchManager != null
        ? _arena.MatchManager.Lesson : 0;

    private float _lastOnPointTime = -1000f;
    private bool _hasPrevObjPotential, _hasPrevRetreat;
    private float _prevObjPotential, _prevRetreat;

    private int _lastHealCheckHp = -1;
    private float _epHealed;

    // Ability payouts must stay below damageTakenPenalty, otherwise taking damage on purpose can pay.
    private void EnforceRewardSanity()
    {
        float cap = damageTakenPenalty * 0.9f;
        if (healReward > cap)
        {
            //Debug.LogWarning($"{name}: healReward {healReward} clamped to {cap} (must stay below damageTakenPenalty).", this);
            healReward = cap;
        }
        if (mitigationReward > cap)
        {
            Debug.LogWarning($"{name}: mitigationReward {mitigationReward} clamped to {cap} (must stay below damageTakenPenalty).", this);
            mitigationReward = cap;
        }
    }

    // Always runs (stats + milestone detection); AddReward calls are gated by useObjectiveRewards.
    private void EvaluateObjectiveRewards()
    {
        if (defaultObjective == null || _teamMember == null) return;
        if (!defaultObjective.TryGetComponent<CapturePoint>(out var capPoint))
        {
            _epTime += Time.deltaTime;
            if (FlatDistance(transform.position, defaultObjective.position) <= 5f) _epOnPointTime += Time.deltaTime;
            return;
        }

        // Between matches the point is reset after OnEpisodeBegin has already run: resync instead of rewarding the reset.
        if (!MatchLive)
        {
            _lastObservedControl = capPoint.controllingTeam;
            return;
        }

        float dt = Time.deltaTime;
        PointOwner myOwner = OwnerFor(_teamMember.team);
        bool onPoint = capPoint.IsOccupant(_teamMember);
        bool needsUs = ObjectiveNeedsUs(capPoint);

        _epTime += dt;
        if (onPoint)
        {
            _epOnPointTime += dt;
            _lastOnPointTime = Time.time;
            if (needsUs) _epContestTime += dt;
        }
        else if (needsUs) _epNeededAbsentTime += dt;

        // New lessons pay score differential centrally. Keep legacy rewards for old runs.
        bool legacy = useObjectiveRewards && ActiveLesson == 0;
        if (legacy && onPoint)
        {
            // No pay for idling on a point that is already ours and uncontested.
            if (needsUs) AddReward(objectivePresenceReward * dt);
            if (capPoint.AdvancingTeam == _teamMember.team)
                AddReward(objectiveCaptureProgressReward * dt);
        }

        if (capPoint.controllingTeam != _lastObservedControl)
        {
            // Whole team benefits from a capture, but players who were not there get only a fraction.
            bool contributed = Time.time - _lastOnPointTime <= objectiveContributionWindow;
            float scale = contributed ? 1f : objectiveAssistFraction;

            if (capPoint.controllingTeam == myOwner)
            {
                _epCaptures += 1f;
                if (contributed) _epContributedCaptures += 1f;
                if (legacy) AddReward(objectiveCapturedReward * scale);
            }
            else if (capPoint.controllingTeam == PointOwner.Neutral && _lastObservedControl != PointOwner.Neutral && _lastObservedControl != myOwner)
            {
                _epNeutralizes += 1f;
                if (legacy) AddReward(objectiveNeutralizedReward * scale);
            }
            _lastObservedControl = capPoint.controllingTeam;
        }
    }

    // Potential-based (applied once per decision, gamma 0.99 like the trainer): pull toward the point only while it needs us
    // and we are healthy, so it never fights the retreat term.
    private void ApplyObjectiveApproachShaping()
    {
        if (ActiveLesson == 1 || !useObjectiveRewards || defaultObjective == null || _teamMember == null || !MatchLive || IsLowHealth()
            || !defaultObjective.TryGetComponent<CapturePoint>(out var capPoint) || !ObjectiveNeedsUs(capPoint))
        {
            _hasPrevObjPotential = false;
            return;
        }

        float outside = Mathf.Max(0f, FlatDistance(transform.position, defaultObjective.position) - GetObjectiveRadius());
        float potential = -Mathf.Min(outside, ObjectiveShapingRange) / ObjectiveShapingRange;
        if (_hasPrevObjPotential)
            AddReward(objectiveApproachShaping * (0.99f * potential - _prevObjPotential));
        _prevObjPotential = potential;
        _hasPrevObjPotential = true;
    }

    // Potential-based: gaining distance from the nearest enemy while low on health. Cannot be farmed (telescopes), and
    // is complementary to the mobility escape reward, which pays for a specific ability.
    private void ApplyRetreatShaping()
    {
        if (retreatShaping <= 0f || !MatchLive || !IsLowHealth() || _candidateCount == 0)
        {
            _hasPrevRetreat = false;
            return;
        }

        float nearest = float.MaxValue;
        for (int i = 0; i < _candidateCount; i++)
            if (_candidates[i].root != null)
                nearest = Mathf.Min(nearest, Vector3.Distance(transform.position, _candidates[i].root.position));
        if (nearest == float.MaxValue)
        {
            _hasPrevRetreat = false;
            return;
        }

        float potential = Mathf.Min(nearest, detectionRange) / detectionRange;
        if (_hasPrevRetreat)
            AddReward(retreatShaping * (0.99f * potential - _prevRetreat));
        _prevRetreat = potential;
        _hasPrevRetreat = true;
    }

    // Potential-based shaping (gamma matches the trainer's 0.99): gives a dense "get to a useful range"
    // signal without changing which policy is optimal.
    private void ApplyRangeShaping()
    {
        if (_currentTarget == null || _intent != IntentEngage || IsLowHealth() || !MatchLive)
        {
            _hasPrevPotential = false;
            return;
        }

        float range = GetCombatRange();
        float ideal = _abilityManager.primaryAttack ? _abilityManager.primaryAttack.PreferredRange : range * 0.7f;
        float dist = Vector3.Distance(transform.position, _currentTarget.position);
        bool melee = range <= meleeRangeThreshold;
        // Melee: only closing the gap matters, and the signal is boosted (a 25 m approach to a 2 m ideal is otherwise worth ~0.1 total).
        float potential = melee
            ? -Mathf.Max(0f, dist - ideal) / detectionRange
            : -Mathf.Abs(dist - ideal) / detectionRange;
        float shaping = melee ? rangeShaping * meleeRangeShapingMultiplier : rangeShaping;

        if (_hasPrevPotential)
            AddReward(shaping * (0.99f * potential - _prevPotential));

        _prevPotential = potential;
        _hasPrevPotential = true;
    }

    // Reward HP actually restored (overheal pays nothing). healReward < damageTakenPenalty, so taking damage
    // just to heal it back can never be profitable.
    private void UpdateHealReward()
    {
        if (_selfDamageable == null) return;
        int hp = _selfDamageable.CurrentHealth;
        if (_lastHealCheckHp >= 0 && hp > _lastHealCheckHp && MatchLive)
        {
            float gained = (hp - _lastHealCheckHp) / (float)Mathf.Max(1, _selfDamageable.MaxHealth);
            _epHealed += gained;
            AddReward(healReward * gained);
        }
        _lastHealCheckHp = hp;
    }

    private void HandleSelfDamageTaken(int damage, GameObject attacker)
    {
        // Environment damage (KillZone etc.) has no attacker: the death penalty already covers it.
        if (!MatchLive) return;
        if (attacker == null || attacker.transform.root == transform.root || _selfDamageable == null) return;

        float lostFrac = damage / (float)Mathf.Max(1, _selfDamageable.MaxHealth);
        _epDamageTaken += lostFrac;
        AddReward(-damageTakenPenalty * lostFrac);
        for (int i = 0; i < _windows.Count; i++) _windows[i].damageTaken += lostFrac;
    }

    private void HandleSelfDeath(GameObject killer)
    {
        if (_isTrainingDead) return;

        bool live = MatchLive;
        _isTrainingDead = true;
        if (live)
        {
            _epDied += 1f;
            if (!killer || killer == gameObject) _environmentDeaths++;
            AddReward(deathPenalty);
        }
        _hasAimTarget = false;
        ClearAbilityWindows(onDeath: true);   // death is already penalised; do not also settle the windows
        _lastHealCheckHp = -1;
        UnsubscribeFromTarget();
        _currentTarget = null;
        _targetDamageable = null;
        _primaryHeld = false;

        if (_abilityManager != null)
            _abilityManager.InterruptAllAbilities();

        if (_agent != null && _agent.enabled)
        {
            if (_agent.isOnNavMesh)
            {
                _agent.ResetPath();
                _agent.isStopped = true;
            }
        }

        if (!live) return;   // died in the gap between matches: no elimination, no respawn timer (manager revives at next start)

        if (_arena != null && _arena.MatchManager != null)
        {
            TeamMember killerMember = killer != null
                ? killer.transform.root.GetComponent<TeamMember>()
                : null;

            if (killerMember != null && _teamMember != null && killerMember.team != _teamMember.team)
                _arena.MatchManager.RegisterElimination(killerMember.team);

            _arena.MatchManager.ScheduleRespawn(this);
        }

    }

    private void HandleTargetDeath(GameObject killer)
    {
        memoryUntil = 0f;
        // The victim handles the elimination and respawn. A kill does not end either episode.
        UnsubscribeFromTarget();
        _currentTarget = null;
        _targetDamageable = null;
        _targetVelocity = Vector3.zero;
        _hasAimTarget = false;
        _hasPrevPotential = false;
    }

    public void ApplyMatchOutcome(Team? winner, float winRewardValue, float lossRewardValue)
    {
        // Self-play reads the sign of the last step. A draw must be exactly zero.
        if (ActiveLesson > 0)
        {
            SetReward(!winner.HasValue ? 0f :
                _teamMember.team == winner.Value ? winRewardValue : lossRewardValue);
            return;
        }
        if (!winner.HasValue) return;
        bool won = _teamMember != null && _teamMember.team == winner.Value;
        // Logging both sides to one series would make every result average 0.5.
        if (_teamMember != null)
            Academy.Instance.StatsRecorder.Add($"Match/{_teamMember.team}/Win", won ? 1f : 0f);
        AddReward(won ? winRewardValue : lossRewardValue);
    }

    private bool CanCredit(CombatHealth target) =>
        MatchLive && target && (_arena == null || _arena.Contains(target.transform));

    // Called at the point of actual HP loss. Piercing, splash and delayed hits survive target changes.
    public void RecordHit(CombatHealth target, int damage, bool lethal, Ability source)
    {
        if (!CanCredit(target)) return;
        float fraction = damage / (float)Mathf.Max(1, target.MaxHealth);
        _epDamageDealt += fraction;
        MarkEffectiveAttack();
        _rawDamage += damage;
        AddReward(damageDealtReward * fraction);
        CreditAbilityDamage(fraction, source);
        if (!lethal) return;
        _epKilled++;
        AddReward(killReward);
    }

    public void RecordHeal(CombatHealth target, int restored)
    {
        if (!CanCredit(target) || _teamMember.IsEnemy(target.gameObject)) return;
        float fraction = restored / (float)Mathf.Max(1, target.MaxHealth);
        MarkEffectiveAttack();
        _allyHealing += fraction;
        AddReward(healReward * fraction);
    }

    public void RecordAssist(CombatHealth target)
    {
        if (!CanCredit(target)) return;
        _assists++;
        AddReward(killReward * .25f);
    }
}
