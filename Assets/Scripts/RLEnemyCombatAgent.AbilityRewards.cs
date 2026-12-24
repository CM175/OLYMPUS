// Ability rewards: per-ability reward windows, role-based settlement, damage and mitigation credit.

using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Sensors;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using System.Collections.Generic;
using UnityEngine.AI;

public partial class RLEnemyCombatAgent
{
    // Ability reward windows: one per ability instance that was pressed, so pressing a second ability no longer
    // settles (and cuts short) the first. Everything a window does is decided by the ability's role.
    private sealed class AbilityWindow
    {
        public Ability ability;
        public CastReceipt receipt;
        public CastEffect expected;
        public SkillCounts counts;
        public AbilityRole role;
        public RoleRewardSettings settings;
        public float openedAt, end;
        public float damage, mitigated, damageTaken, mitigationPaid;
        public float startHpFrac, startDist, startPotential;
        public bool startLos, startThreat, startThreatened;
    }
    private sealed class SkillCounts { public int uses, succeeded, missed; }
    private readonly Dictionary<string, SkillCounts> skillCounts = new();
    private int ultimateUses, ultimateSuccesses;

    // Each cast can earn its outcome once even when several victims or ticks report it.
    private void RecordEffect(Ability source, int id, CastEffect effect)
    {
        if (!squad || !MatchLive || !source) return;
        var w = FindWindow(source);
        if (w == null || Time.time > w.end || !w.receipt.Accept(id, w.expected, effect)) return;
        w.counts.succeeded++;
        if (source == _abilityManager.ultimateAbility) ultimateSuccesses++;
        if (w.role == AbilityRole.Utility) PayAbilityReward(w.role, .10f);
        else if (effect == CastEffect.Control) PayAbilityReward(w.role, .04f);
        // Health changes and intercepted shots are paid at their actual amounts.
    }

    private readonly List<AbilityWindow> _windows = new List<AbilityWindow>();
    private readonly Stack<AbilityWindow> _windowPool = new Stack<AbilityWindow>();

    // Per-episode ability stats, keyed by role (reported as Ability/<Role>/*)
    private sealed class RoleStats { public float uses, damage, mitigated, reward, wasted; }
    private readonly Dictionary<AbilityRole, RoleStats> _epRoleStats = new Dictionary<AbilityRole, RoleStats>();

    private float CurrentRangePotential()
    {
        if (_currentTarget == null) return 0f;
        float ideal = _abilityManager.primaryAttack ? _abilityManager.primaryAttack.PreferredRange : GetCombatRange() * .7f;
        return -Mathf.Abs(Vector3.Distance(transform.position, _currentTarget.position) - ideal) / detectionRange;
    }

    private RoleStats StatsFor(AbilityRole role)
    {
        if (!_epRoleStats.TryGetValue(role, out var st))
        {
            st = new RoleStats();
            _epRoleStats[role] = st;
        }
        return st;
    }

    private RoleRewardSettings GetRoleSettings(AbilityRole role)
    {
        if (roleSettings != null)
            for (int i = 0; i < roleSettings.Length; i++)
                if (roleSettings[i] != null && roleSettings[i].role == role) return roleSettings[i];
        return otherRoles;
    }

    private AbilityWindow FindWindow(Ability ability)
    {
        for (int i = 0; i < _windows.Count; i++)
            if (_windows[i].ability == ability) return _windows[i];
        return null;
    }

    private void OpenAbilityWindow(Ability ability)
    {
        if (ability == null) return;
        AbilityRole role = ability.role;
        StatsFor(role).uses += 1f;
        CloseAbilityWindow(FindWindow(ability));   // re-pressing the same ability settles its previous window; other abilities are untouched
        if (!useAbilityRewards) return;

        RoleRewardSettings cfg = GetRoleSettings(role);
        float range = Mathf.Max(GetCombatRange(), 0.01f);
        float dist = _currentTarget != null ? Vector3.Distance(transform.position, _currentTarget.position) : 0f;

        AbilityWindow w = _windowPool.Count > 0 ? _windowPool.Pop() : new AbilityWindow();
        w.ability = ability;
        w.role = role;
        var rule = ability.BotRule;
        w.expected = squad ? rule.Success : CastEffect.None;
        w.receipt = new CastReceipt(ability.CastId);
        w.counts = null;
        if (w.expected != CastEffect.None)
        {
            string key = ability.GetType().Name;
            if (!skillCounts.TryGetValue(key, out w.counts)) skillCounts[key] = w.counts = new SkillCounts();
            w.counts.uses++;
            if (ability == _abilityManager.ultimateAbility) ultimateUses++;
        }
        w.settings = cfg;
        w.openedAt = Time.time;
        float duration = rule.Window > 0f ? rule.Window : cfg.window;
        w.end = Time.time + Mathf.Max(0.1f, duration);
        w.damage = w.mitigated = w.damageTaken = w.mitigationPaid = 0f;
        w.startHpFrac = _selfDamageable != null
            ? _selfDamageable.CurrentHealth / (float)Mathf.Max(1, _selfDamageable.MaxHealth)
            : 1f;
        w.startDist = dist;
        w.startPotential = CurrentRangePotential();
        w.startLos = _hasLineOfSight;
        w.startThreat = _candidateCount > 0;
        // Someone is actually on us: in sight, or close enough that the next hit is imminent.
        w.startThreatened = _currentTarget != null && (_hasLineOfSight || dist <= range * 1.5f);
        _windows.Add(w);
    }

    private void UpdateAbilityWindows()
    {
        for (int i = _windows.Count - 1; i >= 0; i--)
            if (Time.time >= _windows[i].end) CloseAbilityWindow(_windows[i]);
    }

    private void ClearAbilityWindows(bool onDeath = false)
    {
        for (int i = _windows.Count - 1; i >= 0; --i)
        {
            var w = _windows[i];
            // Deployed traps persist across lives. Resetting the episode always removes them.
            if (onDeath && squad && float.IsPositiveInfinity(w.end)) continue;
            _windows.RemoveAt(i);
            _windowPool.Push(w);
        }
    }

    private void PayAbilityReward(AbilityRole role, float amount)
    {
        if (amount == 0f) return;
        AddReward(amount);
        StatsFor(role).reward += amount;
    }

    private void CloseAbilityWindow(AbilityWindow w)
    {
        if (w == null) return;
        _windows.Remove(w);
        if (MatchLive) SettleAbilityWindow(w);
        _windowPool.Push(w);
    }

    // Damage and mitigation bonuses are paid the moment they happen (dense credit, and not lost if the agent dies
    // inside the window). Closing a window only settles the "did it do anything" penalty and the mobility judgement.
    private void SettleAbilityWindow(AbilityWindow w)
    {
        RoleStats st = StatsFor(w.role);
        st.damage += w.damage;
        st.mitigated += w.mitigated;

        if (w.expected != CastEffect.None)
        {
            if (!w.receipt.Succeeded)
            {
                w.counts.missed++;
                st.wasted++;
                PayAbilityReward(w.role, -w.settings.wastePenalty);
            }
            return;
        }
        if (w.role == AbilityRole.Damage)
        {
            if (w.damage <= 0f)
            {
                st.wasted += 1f;
                PayAbilityReward(w.role, -w.settings.wastePenalty);
            }
        }
        else if (w.role != AbilityRole.Mobility)
        {
            // Defensive / Buff / Utility: never punished for dealing no damage; only when used with nobody around and nothing happened.
            bool threat = w.startThreat || w.mitigated > 0f || w.damageTaken > 0f || w.damage > 0f;
            if (!threat)
            {
                st.wasted += 1f;
                PayAbilityReward(w.role, -w.settings.wastePenalty);
            }
        }
        else
        {
            // Mobility: judged by intent (escape when hurt, engage when healthy).
            bool hadTarget = w.startDist > 0f;
            if (hadTarget && w.startHpFrac <= escapeHpThreshold)
            {
                // Low health: reward breaking away, but only from a real threat. Dashing away from nobody is not an escape.
                if (w.startThreatened)
                {
                    float distFrac = _currentTarget == null
                        ? 1f   // target lost entirely (left detection range)
                        : Mathf.Clamp01((Vector3.Distance(transform.position, _currentTarget.position) - w.startDist) / Mathf.Max(1f, escapeDistance));
                    float losBroken = w.startLos && !_hasLineOfSight ? 1f : 0f;
                    float survived = 1f - Mathf.Clamp01(w.damageTaken / 0.25f);   // got hit hard on the way out = not an escape
                    PayAbilityReward(w.role, escapeReward * Mathf.Max(distFrac, losBroken) * survived);
                }
            }
            else if (_currentTarget != null)
            {
                float gain = CurrentRangePotential() - w.startPotential;
                if (gain > 0f) PayAbilityReward(w.role, mobilityRangeBonus * gain);
            }
        }
    }

    // Every hit landed on the current target. Pays the role's damage bonus to the window(s) that own the hit.
    private void CreditAbilityDamage(float fraction, Ability dealer)
    {
        if (!useAbilityRewards || _windows.Count == 0) return;
        if (dealer) RecordEffect(dealer, Ability.CurrentCastId, CastEffect.Damage);

        for (int i = 0; i < _windows.Count; i++)
        {
            AbilityWindow w = _windows[i];
            if (Time.time > w.end) continue;

            if (w.expected == CastEffect.EmpoweredHit && dealer && dealer == _abilityManager.primaryAttack &&
                w.ability && w.ability.isExecuting)
            {
                RecordEffect(w.ability, w.receipt.Id, CastEffect.EmpoweredHit);
                ApplyDamageCredit(w, fraction);
                continue;
            }
            if ((dealer != null && w.ability == dealer && w.receipt.Id == Ability.CurrentCastId) ||
                (w.role == AbilityRole.Buff && w.expected == CastEffect.None))
            {
                ApplyDamageCredit(w, fraction);

            }
        }
    }

    private void ApplyDamageCredit(AbilityWindow w, float fraction)
    {
        w.damage += fraction;
        PayAbilityReward(w.role, w.settings.damageBonus * fraction);
    }

    // Shield credit belongs to the exact barrier responsible for the interception.
    public void RecordBlock(int stopped, bool protectedAlly, bool ultimate, Ability source, int castId)
    {
        if (!MatchLive || _isTrainingDead || stopped <= 0) return;
        _blockedDamage += stopped;
        if (!useAbilityRewards) return;
        for (int i = _windows.Count - 1; i >= 0; --i)
        {
            var w = _windows[i];
            if (w.ability != source || w.receipt.Id != castId || w.end < Time.time) continue;
            RecordEffect(source, castId, CastEffect.Block);
            w.mitigated += stopped / (float)Mathf.Max(1, _selfDamageable.MaxHealth);
            float bonus = stopped * .001f + (protectedAlly ? .15f : 0f) + (ultimate ? .30f : 0f);
            float pay = Mathf.Min(bonus, Mathf.Max(0, mitigationRewardCapPerUse - w.mitigationPaid));
            w.mitigationPaid += pay;
            PayAbilityReward(w.role, pay);
            return;
        }
    }

    private void HandleSelfDamageMitigated(int mitigated, GameObject attacker)
    {
        if (!MatchLive || _selfDamageable == null) return;
        if (attacker == null || attacker.transform.root == transform.root) return;

        AbilityWindow target = null;
        for (int i = 0; i < _windows.Count; i++)
        {
            AbilityWindow w = _windows[i];
            // Passive armor must not make an unused shield, trap or heal look successful.
            if ((w.expected != CastEffect.None && w.expected != CastEffect.EmpoweredHit) || Time.time > w.end || w.role == AbilityRole.Damage || w.role == AbilityRole.Mobility) continue;
            if (target == null || w.openedAt >= target.openedAt) target = w;
        }
        if (target == null) return;
        if (target.expected == CastEffect.EmpoweredHit && target.role == AbilityRole.Defensive &&
            _selfDamageable.IsInvincible)
            RecordEffect(target.ability, target.receipt.Id, CastEffect.EmpoweredHit);

        float frac = mitigated / (float)Mathf.Max(1, _selfDamageable.MaxHealth);
        target.mitigated += frac;
        float pay = Mathf.Min(mitigationReward * frac, Mathf.Max(0f, mitigationRewardCapPerUse - target.mitigationPaid));
        target.mitigationPaid += pay;
        PayAbilityReward(target.role, pay);
    }
}
