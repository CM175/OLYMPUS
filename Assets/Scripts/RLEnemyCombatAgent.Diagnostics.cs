// Diagnostics: per-episode counters reported to TensorBoard.

using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using System.Collections.Generic;
using UnityEngine.AI;

public partial class RLEnemyCombatAgent
{
    // objective / target-choice diagnostics
    private float _epTime, _epOnPointTime, _epContestTime, _epNeededAbsentTime;
    private float _epCaptures, _epContributedCaptures, _epNeutralizes, _epTargetSwitches;
    private int _epTargetDecisions, _epNonNearest;

    // per-episode diagnostics (reported to TensorBoard)
    private float _assists, _blockedDamage, _allyHealing;
    private float _epDamageDealt, _epDamageTaken, _epKilled, _epDied;
    private int _epDecisions, _epWithTarget, _epWithLos, _epInRange, _epAttackUses, _epAbilityUses;
    private float _rawDamage, _environmentDeaths, _stuckTime;

    // A burst, piercing hit or DoT counts at most once per trigger pull.
    private readonly HashSet<int> effectiveAttacks = new();
    public int RecordAttack() => MatchLive && !_isTrainingDead ? ++_epAttackUses : 0;

    private void MarkEffectiveAttack()
    {
        int attempt = Ability.CurrentAttempt;
        if (attempt > 0 && attempt <= _epAttackUses && Ability.CurrentDealer == _abilityManager.primaryAttack)
            effectiveAttacks.Add(attempt);
    }

    private int _epHeldOutOfRange;

    private string GetHeroName()
    {
        if (TryGetComponent<HeroManager>(out var heroManager) && heroManager.currentHero != null)
            return heroManager.currentHero.name.Replace("(Clone)", "").Trim();
        return "NoHero";
    }

    private void TrackDecision()
    {
        _epDecisions++;
        bool inRange = false;
        if (_currentTarget != null)
        {
            _epWithTarget++;
            if (_hasLineOfSight) _epWithLos++;
            inRange = Vector3.Distance(transform.position, _currentTarget.position) <= Mathf.Max(GetCombatRange(), 0.01f);
            if (inRange) _epInRange++;
        }
        if (_primaryHeld && !inRange && !(_intent == 3 && CanSupport())) _epHeldOutOfRange++;
    }

    // Shows up in TensorBoard under Combat/*. Tells you WHY reward is what it is.
    private void ReportEpisodeStats()
    {
        if (_epDecisions > 0)
        {
            var stats = Academy.Instance.StatsRecorder;
            float d = _epDecisions;
            stats.Add("Combat/DamageDealt", _epDamageDealt);   // fraction of target max health
            stats.Add("Combat/DamageTaken", _epDamageTaken);   // fraction of own max health
            stats.Add("Combat/Assists", _assists);
            stats.Add("Combat/BlockedHP", _blockedDamage);
            stats.Add("Combat/AllyHealing", _allyHealing);
            stats.Add("Combat/EnvironmentalDeaths", _environmentDeaths);
            stats.Add("Navigation/StuckSeconds", _stuckTime);
            stats.Add("Combat/DamagePerMinute", _rawDamage * 60f / Mathf.Max(_epTime, 1f));
            stats.Add("Combat/DeathsPerMinute", _epDied * 60f / Mathf.Max(_epTime, 1f));
            stats.Add("Combat/Killed", _epKilled);
            stats.Add("Combat/Died", _epDied);
            stats.Add("Combat/HasTarget", _epWithTarget / d);
            stats.Add("Combat/LineOfSight", _epWithLos / d);
            stats.Add("Combat/InAttackRange", _epInRange / d);   // fraction of ALL decisions (includes no-target time)
            stats.Add("Combat/InRangeGivenTarget", _epWithTarget > 0 ? _epInRange / (float)_epWithTarget : 0f);
            stats.Add("Combat/PrimaryHeldOutOfRange", _epHeldOutOfRange / d);   // should fall to ~0 with gating on
            stats.Add("Combat/AttackUses", _epAttackUses);
            if (_epAttackUses > 0)
                stats.Add("Combat/EffectivePrimaryFraction", effectiveAttacks.Count / (float)_epAttackUses);
            stats.Add("Combat/AbilityUses", _epAbilityUses);
            stats.Add("Combat/Healed", _epHealed);
            foreach (var kv in _epRoleStats)
            {
                string role = kv.Key.ToString();
                RoleStats rs = kv.Value;
                stats.Add($"Ability/{role}/Uses", rs.uses);
                stats.Add($"Ability/{role}/Damage", rs.damage);
                stats.Add($"Ability/{role}/Mitigated", rs.mitigated);
                stats.Add($"Ability/{role}/Reward", rs.reward);   // net reward from this role's ability terms
                stats.Add($"Ability/{role}/Wasted", rs.wasted);   // windows closed with nothing to show
            }
            stats.Add("Combat/ObjectiveIntent", _epObjectiveIntent / d);   // fraction of decisions spent heading for the point
            if (_epTime > 0f)
            {
                stats.Add("Objective/OnPointFraction", _epOnPointTime / _epTime);
                stats.Add("Objective/AwayFraction", 1f - _epOnPointTime / _epTime);
                stats.Add("Objective/ContestingFraction", _epContestTime / _epTime);               // on the point while it needed us
                stats.Add("Objective/NeededButAbsentFraction", _epNeededAbsentTime / _epTime);     // point needed us, we were elsewhere
            }
            stats.Add("Objective/TeamCaptures", _epCaptures);
            stats.Add("Objective/ContributedCaptures", _epContributedCaptures);
            stats.Add("Objective/Neutralizations", _epNeutralizes);
            stats.Add("Combat/TargetSwitches", _epTargetSwitches);
            if (_epTargetDecisions > 0)
                stats.Add("Combat/NonNearestTargetFraction", _epNonNearest / (float)_epTargetDecisions);
            stats.Add("Combat/EpisodeDecisions", d);
            string hero = GetHeroName();
            stats.Add($"Hero/{hero}/DamageDealt", _epDamageDealt);
            stats.Add($"Hero/{hero}/Killed", _epKilled);
            stats.Add($"Hero/{hero}/AttackUses", _epAttackUses);
        }

        _rawDamage = _environmentDeaths = _stuckTime = 0;
        _assists = _blockedDamage = _allyHealing = 0;
        _epDamageDealt = _epDamageTaken = _epKilled = _epDied = 0f;
        _epHealed = 0f;
        effectiveAttacks.Clear();
        _epRoleStats.Clear();
        _epHeldOutOfRange = 0;
        _epDecisions = _epWithTarget = _epWithLos = _epInRange = _epAttackUses = _epAbilityUses = _epObjectiveIntent = 0;
        _epTime = _epOnPointTime = _epContestTime = _epNeededAbsentTime = 0f;
        _epCaptures = _epContributedCaptures = _epNeutralizes = _epTargetSwitches = 0f;
        _epTargetDecisions = _epNonNearest = 0;
    }
}
