using System.Collections.Generic;
using UnityEngine;

public class ShieldBash : Ability
{
    [Header("Stats")]
    public float bashRange = 4f;
    public float bashRadius = 1.2f;
    public int damage = 20;
    public float stunDuration = 1.5f;

    [Header("Shield dash")]
    [Min(0f)] public float lungeDistance = 1.5f;
    [Min(0.01f)] public float lungeDuration = 0.15f;

    private IMovementController mover;
    private Vector3 lungeDirection;
    private float remaining;

    [Header("Cone")]
    [Tooltip("Dot-product threshold. 0.5 ≈ 60° half-angle cone in front of the player.")]
    public float minDotProduct = 0.5f;

    protected override void Activate()
    {
        Transform root = transform.root;
        IMovementController movement = root.GetComponent<IMovementController>();

        Vector3 origin = (playerCamera != null) ? playerCamera.transform.position : root.position + Vector3.up * 1.5f;
        Vector3 dir = (playerCamera != null) ? playerCamera.transform.forward : (movement != null ? movement.GetAimDirection() : root.forward);

        AbilityVfx.Cone(root.position + Vector3.up, dir, AbilityVfx.Gold, bashRange,
                        Mathf.Acos(Mathf.Clamp(minDotProduct, -1f, 1f)) * Mathf.Rad2Deg);

        Vector3 point1 = origin + dir * bashRadius;
        Vector3 point2 = origin + dir * Mathf.Max(bashRadius, bashRange - bashRadius);

        Collider[] hits = Physics.OverlapCapsule(point1, point2, bashRadius, AbilityPhysics.HittableMask);
        var myTeam = root.GetComponent<TeamMember>();
        HashSet<Transform> hitTargets = new HashSet<Transform>();

        foreach (Collider col in hits)
        {
            Transform targetRoot = col.transform.root;
            if (targetRoot == root || hitTargets.Contains(targetRoot)) continue;
            if (myTeam != null && !myTeam.IsEnemy(targetRoot.gameObject)) continue;

            Vector3 toTarget = (col.ClosestPoint(origin) - origin);
            if (toTarget.sqrMagnitude > 0.001f && Vector3.Dot(dir, toTarget.normalized) < minDotProduct) continue;

            IDamageable target = targetRoot.GetComponent<IDamageable>() ?? col.GetComponent<IDamageable>();
            if (target == null) continue;

            hitTargets.Add(targetRoot);
            Deal(target, damage);

            IMovementController targetController = targetRoot.GetComponent<IMovementController>();
            if (targetController != null) targetController.Stun(stunDuration);
        }

        StartCooldown();

        if (movement == null || movement.IsDashing || movement.IsRooted ||
            movement.IsStunned || movement.IsUnderExternalForce || lungeDistance <= 0f) return;

        lungeDirection = Vector3.ProjectOnPlane(dir, Vector3.up).normalized;
        if (lungeDirection == Vector3.zero) lungeDirection = root.forward;
        mover = movement;
        remaining = lungeDistance;
        mover.IsDashing = true;
    }

    /// <summary>Move through the same collision-aware controller used by players and bots.</summary>
    private void LateUpdate()
    {
        if (mover == null) return;
        if (!mover.IsDashing || mover.IsRooted || mover.IsStunned || mover.IsUnderExternalForce)
        {
            EndLunge();
            return;
        }

        float speed = lungeDistance / Mathf.Max(0.01f, lungeDuration);
        float step = Mathf.Min(remaining, speed * Time.deltaTime);
        if (step <= 0f) return;

        // Sweep the shield once per dash step. Ignore self and non-character triggers.
        Vector3 start = transform.root.position;
        Vector3 bottom = start + Vector3.up * 0.6f;
        float travel = step;
        foreach (var hit in Physics.CapsuleCastAll(bottom, bottom + Vector3.up * 0.85f,
                     0.48f, lungeDirection, step, AbilityPhysics.HittableMask, QueryTriggerInteraction.Collide))
        {
            Transform other = hit.collider.transform.root;
            if (other == transform.root) continue;
            if (other.TryGetComponent<IDamageable>(out var health))
            {
                if (health.IsDead) continue;
            }
            else if (hit.collider.isTrigger) continue;

            // Allow moving away from a character or surface already touching our back.
            if (hit.distance == 0f && Vector3.Dot(hit.collider.bounds.center - start, lungeDirection) <= 0f)
                continue;

            travel = Mathf.Min(travel, Mathf.Max(0f, hit.distance - 0.025f));
        }

        if (travel > 0f) mover.Move(lungeDirection * travel);
        remaining -= step;
        if (travel < step || remaining <= 0f ||
            Vector3.Dot(transform.root.position - start, lungeDirection) < step * 0.5f)
            EndLunge();
    }

    private void EndLunge()
    {
        if (mover != null) mover.IsDashing = false;
        mover = null;
    }

    private void OnDisable() => EndLunge();

    public override void Cancel()
    {
        EndLunge();
        base.Cancel();
    }

    private void OnDrawGizmosSelected()
    {
        Transform root = transform.root;
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.8f);

        Vector3 origin = root.position + Vector3.up * 1.5f;
        Vector3 dir = root.forward;
        Vector3 point1 = origin + dir * bashRadius;
        Vector3 point2 = origin + dir * Mathf.Max(bashRadius, bashRange - bashRadius);

        Gizmos.DrawWireSphere(point1, bashRadius);
        Gizmos.DrawWireSphere(point2, bashRadius);
        Gizmos.DrawLine(point1 + root.up * bashRadius, point2 + root.up * bashRadius);
        Gizmos.DrawLine(point1 - root.up * bashRadius, point2 - root.up * bashRadius);
        Gizmos.DrawLine(point1 + root.right * bashRadius, point2 + root.right * bashRadius);
        Gizmos.DrawLine(point1 - root.right * bashRadius, point2 - root.right * bashRadius);
    }
}
