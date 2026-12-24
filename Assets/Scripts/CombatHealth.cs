using System;
using System.Collections;
using UnityEngine;

public interface IIncomingArmor { float IncomingMultiplier(GameObject attacker); }
public interface IEnemyHitListener
{
    void OnEnemyHit(GameObject enemy);
    float RememberUntil(Transform enemy);
}

/// <summary>Shared HP, mitigation and timed effects. Subclasses own respawn and despawn policy.</summary>
public abstract class CombatHealth : MonoBehaviour, IDamageable
{
    // Keep the original field names for serialized player and enemy prefabs.
    public int maxHealth = 100;
    public int currentHealth;
    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public bool IsInvincible { get; set; }
    public bool IsDead { get; set; }
    public float DamageReduction { get; set; }

    public event Action<int, GameObject> OnDamageReceived;
    public event Action<int, GameObject> OnDamageMitigated;
    public event Action<GameObject> OnDied;

    private readonly System.Collections.Generic.Dictionary<GameObject, float> contributors = new();
    private IIncomingArmor armor;
    public IEnemyHitListener HitListener { get; private set; }

    /// <summary>Allow a visible target to be prioritised after a nearby teammate hits it.</summary>
    internal bool UnderFocus(TeamMember teammate)
    {
        foreach (var pair in contributors)
        {
            if (!pair.Key || pair.Key == teammate.gameObject || Time.time - pair.Value > 1.2f) continue;
            if (pair.Key.TryGetComponent<TeamMember>(out var other) && other.team == teammate.team &&
                other.Arena == teammate.Arena && (teammate.transform.position - other.transform.position).sqrMagnitude <= 400f)
                return true;
        }
        return false;
    }

    public void OnHeroLoaded(Hero hero)
    {
        maxHealth = hero.health;
        armor = hero.passiveAbility as IIncomingArmor;
        HitListener = hero.passiveAbility as IEnemyHitListener;
        DamageReduction = 0f;
        ResetHealth();
    }

    public void ResetHealth()
    {
        // Training reuses the same actor across lives and hero changes.
        StopAllCoroutines();
        contributors.Clear();
        currentHealth = maxHealth;
        IsInvincible = false;
        IsDead = false;
    }

    public void TakeDamage(int damage) => TakeDamage(damage, DamageContext.CurrentAttacker);

    public void TakeDamage(int damage, GameObject attacker)
    {
        if (IsDead || currentHealth <= 0 || damage <= 0) return;
        int reduced = IsInvincible ? 0 : Mathf.RoundToInt(damage * (1f - Mathf.Clamp01(DamageReduction)) * (armor?.IncomingMultiplier(attacker) ?? 1f));
        if (reduced < damage) OnDamageMitigated?.Invoke(damage - reduced, attacker);
        ApplyLoss(reduced, attacker);
    }

    private void ApplyLoss(int amount, GameObject attacker)
    {
        if (IsDead || amount <= 0) return;
        int lost = Math.Min(currentHealth, amount);
        currentHealth -= lost;
        bool lethal = currentHealth == 0;
        if (lethal)
        {
            IsDead = true;
            StopAllCoroutines();
        }

        // Damage must be credited before death listeners end the episode or detach.
        CreditSource(attacker, lost);
        if (attacker && attacker.TryGetComponent<TeamMember>(out var team) && team.IsEnemy(gameObject))
        {
            contributors[attacker] = Time.time;
            if (attacker.TryGetComponent<CombatHealth>(out var dealer))
                dealer.HitListener?.OnEnemyHit(gameObject);
            if (attacker.TryGetComponent<RLEnemyCombatAgent>(out var policy))
                policy.RecordHit(this, lost, lethal, Ability.CurrentDealer);
        }
        if (lethal)
            foreach (var pair in contributors)
                if (pair.Key && pair.Key != attacker && attacker && Time.time - pair.Value <= 5f &&
                    pair.Key.TryGetComponent<TeamMember>(out var helper) && !helper.IsEnemy(attacker) &&
                    pair.Key.TryGetComponent<RLEnemyCombatAgent>(out var assist))
                    assist.RecordAssist(this);
        OnDamageReceived?.Invoke(lost, attacker);
        if (!lethal) return;
        MatchManager.NotifyElimination(gameObject, attacker);
        OnDied?.Invoke(attacker);
        HandleDeath(attacker);
    }

    protected abstract void HandleDeath(GameObject attacker);

    public void ApplyHeal(int heal) => ApplyHeal(heal, DamageContext.CurrentAttacker);

    public void ApplyHeal(int heal, GameObject healer)
    {
        if (IsDead || heal <= 0 || currentHealth >= maxHealth) return;
        if (healer && healer.TryGetComponent<TeamMember>(out var member) &&
            TryGetComponent<TeamMember>(out var patient) && member.Arena != patient.Arena) return;
        int restored = Math.Min(maxHealth - currentHealth, heal);
        currentHealth += restored;
        CreditSource(healer, restored);
        if (healer && Ability.CurrentDealer && Ability.CurrentDealer.transform.root.gameObject == healer)
            Ability.CurrentDealer.ReportEffect(CastEffect.Healing, Ability.CurrentCastId);
        if (healer && healer != gameObject && healer.TryGetComponent<RLEnemyCombatAgent>(out var ally))
            ally.RecordHeal(this, restored);
    }

    private static void CreditSource(GameObject source, int amount)
    {
        if (source != null && source.TryGetComponent<PlayerStats>(out var stats))
            stats.CreditHealthChange(amount);
    }

    public void HealOverTime(int totalHeal, float duration, GameObject healer)
        => StartEffect(totalHeal, duration, healer, ApplyHeal);

    public void DamageOverTime(int totalDamage, float duration)
        => DamageOverTime(totalDamage, duration, DamageContext.CurrentAttacker);

    public void DamageOverTime(int totalDamage, float duration, GameObject attacker)
        => StartEffect(totalDamage, duration, attacker, TakeDamage);

    private void StartEffect(int total, float duration, GameObject source, Action<int, GameObject> apply)
    {
        if (IsDead || total <= 0) return;
        if (duration <= 0f) apply(total, source);
        else StartCoroutine(ApplyOverTime(total, duration, source, apply, Ability.CurrentDealer, Ability.CurrentAttempt, Ability.CurrentCastId));
    }

    private IEnumerator ApplyOverTime(int total, float duration, GameObject source, Action<int, GameObject> apply, Ability dealer, int attempt, int cast)
    {
        var schedule = new HealthEffectSchedule(total, duration);
        while (!IsDead && !schedule.Complete)
        {
            int amount = schedule.Advance(Time.deltaTime);
            if (amount > 0) Ability.WithSource(dealer, () => apply(amount, source), attempt, cast);
            yield return null;
        }
    }
}
