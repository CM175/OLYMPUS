using System;
using UnityEngine;

/// <summary>
/// Implemented by anything that can receive damage.
/// Decouples attackers and RL agents from concrete health implementations.
/// </summary>
public interface IDamageable
{
    bool IsInvincible { get; set; }
    bool IsDead { get; set; }

    int CurrentHealth { get; }
    int MaxHealth { get; }

    // Actual HP removed, after mitigation and excluding overkill.
    event Action<int, GameObject> OnDamageReceived;
    // Raw damage prevented by immunity or reduction, before clamping to remaining HP.
    event Action<int, GameObject> OnDamageMitigated;
    // Event fired whenever entity dies: (GameObject killer)
    event Action<GameObject> OnDied;

    void TakeDamage(int damage);
    void TakeDamage(int damage, GameObject attacker);
    void ApplyHeal(int heal, GameObject healer = null);
    void HealOverTime(int totalHeal, float duration, GameObject healer = null);
    void DamageOverTime(int totalDamage, float duration);
    void DamageOverTime(int totalDamage, float duration, GameObject attacker);
}
