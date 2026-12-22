using UnityEngine;

/// <summary>
/// Shared physics queries for abilities. Overlap/cast queries ignore the Layer Collision Matrix and only
/// respect the mask passed in, so without one they still find characters on the ShadowRealm layer
/// (Hades' ShadowStep). Route ability sweeps through here so shadowed characters are untouchable.
/// </summary>
public static class AbilityPhysics
{
    private static int _hittableMask;
    private static bool _maskBuilt;

    /// <summary>Every layer except ShadowRealm and Objective.</summary>
    public static int HittableMask
    {
        get
        {
            if (!_maskBuilt)
            {
                _hittableMask = ~LayerMask.GetMask("ShadowRealm", "Objective");
                _maskBuilt = true;
            }
            return _hittableMask;
        }
    }

    /// <summary>Resolve the first solid hit or hostile shield. Allied and outgoing fire passes through.</summary>
    public static bool RaycastShot(GameObject shooter, Ray ray, float range, out RaycastHit hit, int damage = 0, bool ultimate = false)
    {
        if (!Physics.Raycast(ray, out hit, range, HittableMask, QueryTriggerInteraction.Collide))
            return false;

        if (!hit.collider.TryGetComponent<ShotBarrier>(out var shield)) return true;
        if (!shield.Blocks(shooter, ray.origin, ray.direction))
        {
            // Only pay for all hits when a transparent shield obscures the first result.
            float nearest = float.PositiveInfinity;
            hit = default;
            foreach (var candidate in Physics.RaycastAll(ray, range, HittableMask, QueryTriggerInteraction.Collide))
            {
                if (candidate.distance >= nearest) continue;
                if (candidate.collider.TryGetComponent<ShotBarrier>(out var other) &&
                    !other.Blocks(shooter, ray.origin, ray.direction)) continue;
                nearest = candidate.distance;
                hit = candidate;
            }
            if (!hit.collider) return false;
            if (!hit.collider.TryGetComponent(out shield)) return true;
        }
        shield.Absorb(shooter, hit.point, ray.direction, damage, ultimate);
        return true;
    }

    public static Collider[] OverlapSphere(Vector3 center, float radius)
        => Physics.OverlapSphere(center, radius, HittableMask);

    
}