using UnityEngine;

/// <summary>Shift raises a frontal screen. Recast to lower it and begin recovery.</summary>
public sealed class HoplonGuard : Ability
{
    internal override CastRule BotRule =>
        new CastRule(CastNeed.Free, 0, CastEffect.Block, window: duration);

    [Min(0.1f)] public float duration = 3f;
    [Min(0.1f)] public float width = 2.4f;
    [Min(0.1f)] public float height = 2.5f;
    [Min(0.1f)] public float forwardOffset = 1.15f;

    private ShotBarrier screen;
    private float expires;
    private IDamageable health;
    public float Remaining => isExecuting ? Mathf.Max(0f, expires - Time.time) : 0f;

    protected override void Activate()
    {
        health = Owner.GetComponent<IDamageable>();
        expires = Time.time + duration;
        screen = ShotBarrier.Create(Owner, width, height);
        screen.CreditTo(this);
        Follow();
        screen.gameObject.SetActive(true);
        AbilityVfx.Ring(Owner.transform.position + Vector3.up * 0.08f, AbilityVfx.Gold, 1.2f);
    }

    private void LateUpdate()
    {
        if (!isExecuting) return;
        if (!screen || Remaining <= 0f || (health != null && health.IsDead) ||
            (movementController != null && movementController.IsStunned))
        {
            Cancel();
            return;
        }
        Follow();
    }

    private void Follow()
    {
        Transform root = transform.root;
        Vector3 aim = movementController != null ? movementController.GetAimDirection() : root.forward;
        aim.y = 0f;
        if (aim.sqrMagnitude < 0.001f) aim = root.forward;
        aim.Normalize();
        Vector3 center = root.position + aim * forwardOffset + Vector3.up * (height * 0.5f + 0.02f);
        screen.transform.SetPositionAndRotation(center, Quaternion.LookRotation(aim));
    }

    // Dropping the guard must not cancel a concurrent Shield Bash.
    public override void Cancel()
    {
        if (screen)
        {
            screen.gameObject.SetActive(false);
            Destroy(screen.gameObject);
            screen = null;
        }
        if (isExecuting) StartCooldown();
    }

    private void OnDisable() => Cancel();
}
