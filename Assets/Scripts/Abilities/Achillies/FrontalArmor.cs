using UnityEngine;

/// <summary>Reduce attacks from the forward arc. Environmental damage bypasses armor.</summary>
public class FrontalArmor : PassiveAbility, IIncomingArmor
{
    [Range(0f, .9f)] public float damageReduction = .25f;
    [Range(0f, 180f)] public float halfAngle = 60f;
    protected override void Activate() => isExecuting = false;

    public float IncomingMultiplier(GameObject attacker)
    {
        Transform actor = transform.root;
        if (!attacker || attacker.transform.root == actor) return 1f;
        Vector3 offset = Vector3.ProjectOnPlane(attacker.transform.root.position - actor.position, Vector3.up);
        if (offset.sqrMagnitude < .0001f) return 1f;
        float facing = Vector3.Dot(actor.forward, offset.normalized);
        return facing >= Mathf.Cos(halfAngle * Mathf.Deg2Rad) ? 1f - Mathf.Clamp01(damageReduction) : 1f;
    }
}
