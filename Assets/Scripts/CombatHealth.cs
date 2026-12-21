using System;
using System.Collections;
using UnityEngine;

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

    public void OnHeroLoaded(Hero hero)
    {
        maxHealth = hero.health;
        DamageReduction = 0f;
        ResetHealth();
    }

    public void ResetHealth()
    {
        // Training reuses the same actor across lives and hero changes.
        StopAllCoroutines();
        currentHealth = maxHealth;
        IsInvincible = false;
        IsDead = false;
    }

    public void TakeDamage(int damage) => TakeDamage(damage, DamageContext.CurrentAttacker);

    public void TakeDamage(int damage, GameObject attacker)
    {
        if (IsDead || currentHealth <= 0 || damage <= 0) return;
        int reduced = IsInvincible ? 0 : Mathf.RoundToInt(damage * (1f - Mathf.Clamp01(DamageReduction)));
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
        OnDamageReceived?.Invoke(lost, attacker);
        if (!lethal) return;
        OnDied?.Invoke(attacker);
        HandleDeath(attacker);
    }

    protected abstract void HandleDeath(GameObject attacker);

    public void ApplyHeal(int heal) => ApplyHeal(heal, DamageContext.CurrentAttacker);

    public void ApplyHeal(int heal, GameObject healer)
    {
        if (IsDead || heal <= 0 || currentHealth >= maxHealth) return;
        int restored = Math.Min(maxHealth - currentHealth, heal);
        currentHealth += restored;
        CreditSource(healer, restored);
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
        else StartCoroutine(ApplyOverTime(total, duration, source, apply));
    }

    private IEnumerator ApplyOverTime(int total, float duration, GameObject source, Action<int, GameObject> apply)
    {
        var schedule = new HealthEffectSchedule(total, duration);
        while (!IsDead && !schedule.Complete)
        {
            int amount = schedule.Advance(Time.deltaTime);
            if (amount > 0) apply(amount, source);
            yield return null;
        }
    }
}
