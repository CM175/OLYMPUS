using UnityEngine;

public class TridentStrike : Attack, IInitializable
{
    [SerializeField] private float throwRange = 25f;
    public override float MaximumRange => Mathf.Max(EffectiveRange, throwRange);
    public override float PreferredRange => Mathf.Min(6f, MaximumRange);
    public override float ChargeDuration => maxChargeTime;
    public override float ShotSpeed => ProjectileSpeed(tridentProjectilePrefab);
    public override bool UsesGravity => true;
    public override float MinimumDraw(float distance) =>
        SquadCombatRules.TridentDraw(distance, EffectiveRange, MaximumRange, cooldown, maxChargeTime);

    private float ThrowCharge(float held) =>
        Mathf.Clamp01((held - cooldown) / Mathf.Max(.01f, maxChargeTime - cooldown));

    public override float LaunchSpeed(float heldSeconds) =>
        heldSeconds < cooldown ? 0f :
        tridentProjectilePrefab && tridentProjectilePrefab.TryGetComponent<TridentProjectile>(out var spear)
            ? spear.SpeedAt(ThrowCharge(heldSeconds)) : ShotSpeed;
    [Header("Melee Settings")]
    [SerializeField] private float thrustRadius = 0.6f;

    [Header("Ranged Throw Settings")]
    [SerializeField] private GameObject tridentProjectilePrefab;
    [SerializeField] private float maxChargeTime = 1.45f;

    private float _pressStartTime;
    private bool _isCharging;
    private Transform _rootTransform;

    public void Initialize(GameObject playerRoot)
    {
        _rootTransform = playerRoot.transform;
    }

    public override void AbortHold() => _isCharging = false;

    public override void Cancel()
    {
        _isCharging = false;
        base.Cancel();
    }

    public override void OnPress()
    {
        _isCharging = true;
        _pressStartTime = Time.time;
    }

    public override void OnRelease()
    {
        if (!_isCharging) return;
        _isCharging = false;
        if (!CanUse()) return;
        float heldDuration = Time.time - _pressStartTime;
        RecordAttack(heldDuration < cooldown ? -1f : ThrowCharge(heldDuration));
        if (heldDuration >= cooldown)
        {
            float chargeRatio = ThrowCharge(heldDuration);
            ThrowTrident(chargeRatio);
        }
        else
        {
            PerformMeleeThrust();
        }

        _isCharging = false;
        StartCooldown();
    }

    private void PerformMeleeThrust()
    {
        bool hitsomething = false;
        IMovementController movement = _rootTransform.GetComponent<IMovementController>();
        Vector3 origin = (playerCamera != null) ? playerCamera.transform.position : _rootTransform.position + Vector3.up * 1.5f;
        Vector3 dir = (playerCamera != null) ? playerCamera.transform.forward : (movement != null ? movement.GetAimDirection() : _rootTransform.forward);

        // Define the two sphere centers of the capsule along the thrust vector
        Vector3 point1 = origin + dir * thrustRadius;
        Vector3 point2 = origin + dir * Mathf.Max(thrustRadius, range - thrustRadius);

        Collider[] hits = Physics.OverlapCapsule(point1, point2, thrustRadius, AbilityPhysics.HittableMask);
        var myTeam = _rootTransform.GetComponent<TeamMember>();

        Collider closestHit = null;
        float closestDistSqr = float.MaxValue;

        foreach (Collider col in hits)
        {
            Transform targetRoot = col.transform.root;
            if (targetRoot == _rootTransform) continue;
            if (myTeam != null && !myTeam.IsEnemy(targetRoot.gameObject)) continue;

            float distSqr = (col.ClosestPoint(origin) - origin).sqrMagnitude;
            if (distSqr < closestDistSqr)
            {
                closestDistSqr = distSqr;
                closestHit = col;
            }
        }

        if (closestHit != null)
        {
            Transform targetRoot = closestHit.transform.root;
            IDamageable target = targetRoot.GetComponent<IDamageable>() ?? closestHit.GetComponent<IDamageable>();
            if (target != null)
            {
                hitsomething = true;
                Deal(target, damage);
            }
        }

        if (!hitsomething)
        {
            //Debug.Log($"[TridentStrike] Melee thrust missed. Origin: {origin}, Direction: {dir}");
        }

        if (vfxPrefab != null)
        {
            Instantiate(vfxPrefab, origin + dir * 1.5f, Quaternion.LookRotation(dir), _rootTransform);
        }
        else
        {
            AbilityVfx.Cone(_rootTransform.position + Vector3.up, dir, AbilityVfx.Teal, range, 25f);
        }
    }

    private void ThrowTrident(float chargeRatio)
    {
        if (tridentProjectilePrefab == null) return;
        Debug.Log($"[TridentStrike] Throwing trident with charge ratio {chargeRatio}");
        Vector3 spawnPos;
        Quaternion spawnRot;

        if (playerCamera != null)
        {
            spawnPos = playerCamera.transform.position + playerCamera.transform.forward;
            spawnRot = playerCamera.transform.rotation;
        }
        else
        {
            IMovementController movement = _rootTransform.GetComponent<IMovementController>();
            Vector3 aim = movement != null ? movement.GetAimDirection() : _rootTransform.forward;
            spawnPos = _rootTransform.position + Vector3.up * 1.5f + aim;
            spawnRot = Quaternion.LookRotation(aim);
        }

        GameObject proj = Instantiate(tridentProjectilePrefab, spawnPos, spawnRot);
        TridentProjectile script = proj.GetComponent<TridentProjectile>();
        if (script != null)
        {
            script.SetAttacker(_rootTransform.gameObject, this);
            script.SetCharge(chargeRatio);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Transform root = _rootTransform != null ? _rootTransform : transform.root;
        Gizmos.color = Color.cyan;

        Vector3 origin = root.position + Vector3.up * 1.5f;
        Vector3 dir = root.forward;
        Vector3 point1 = origin + dir * thrustRadius;
        Vector3 point2 = origin + dir * Mathf.Max(thrustRadius, range - thrustRadius);

        Gizmos.DrawWireSphere(point1, thrustRadius);
        Gizmos.DrawWireSphere(point2, thrustRadius);
        Gizmos.DrawLine(point1 + root.up * thrustRadius, point2 + root.up * thrustRadius);
        Gizmos.DrawLine(point1 - root.up * thrustRadius, point2 - root.up * thrustRadius);
        Gizmos.DrawLine(point1 + root.right * thrustRadius, point2 + root.right * thrustRadius);
        Gizmos.DrawLine(point1 - root.right * thrustRadius, point2 - root.right * thrustRadius);
    }
}