using System.Collections.Generic;
using UnityEngine;

/// <summary>Zap each enemy once per half-second, even when several body colliders overlap.</summary>
[RequireComponent(typeof(ShotBarrier))]
public class BarrierDamage : MonoBehaviour
{
    public int damage = 10;
    private readonly Dictionary<Transform, float> nextHitTime = new();
    private ShotBarrier barrier;

    private void Awake() => barrier = GetComponent<ShotBarrier>();

    private void OnTriggerStay(Collider col)
    {
        GameObject attacker = barrier.Owner;
        Transform victim = col.transform.root;
        if (!attacker || victim == attacker.transform) return;
        if (attacker.TryGetComponent<TeamMember>(out var team) && !team.IsEnemy(victim.gameObject)) return;
        if (nextHitTime.TryGetValue(victim, out float next) && Time.time < next) return;

        var target = victim.GetComponent<IDamageable>() ?? col.GetComponent<IDamageable>();
        if (target == null || target.IsDead) return;

        nextHitTime[victim] = Time.time + 0.5f;
        DamageDealer.Deal(attacker, target, damage);
        AbilityVfx.Impact(victim.position + Vector3.up, AbilityVfx.Storm, 0.7f);
    }
}
