using UnityEngine;

public abstract class Attack : Ability
{
    [Header("Primary Attack")]
    public int damage = 10;
    public float range = 30f;

    public virtual float EffectiveRange => range;
    public virtual float MaximumRange => EffectiveRange;
    public virtual float PreferredRange => EffectiveRange * 0.7f;
    public virtual float ChargeDuration => 0f;
    public virtual bool HealsAllies => false;
    public virtual float ShotSpeed => 0f;

    /// <summary>Simulation-time draw floor for squad AI only. Player input remains unrestricted.</summary>
    public virtual float MinimumDraw(float distance) =>
        ChargeDuration * SquadCombatRules.DrawFraction(distance, MaximumRange);

    public virtual float LaunchSpeed(float heldSeconds) => ShotSpeed;
    public virtual bool UsesGravity => false;
    protected static float ProjectileSpeed(GameObject prefab) =>
        prefab && prefab.TryGetComponent<BaseProjectile>(out var projectile) ? projectile.speed : 0f;

    public bool isHolding;
    internal int AttemptId { get; private set; }
    public virtual void AbortHold() => isHolding = false;

    private void Update()
    {
        // Automatic fire while holding
        if (isHolding)
        {
            TryFire();
        }
    }

    public override void OnPress()
    {
        isHolding = true;
    }

    public override void OnRelease()
    {
        isHolding = false;
    }

    private void TryFire()
    {
        if (!CanUse()) return;

        RecordAttack();
        Activate();
        StartCooldown();
    }

    protected void RecordAttack(float charge = -1f)
    {
        if (Owner.TryGetComponent<TeamMember>(out var team)) team.SignalAttack();
        if (Owner.TryGetComponent<RLEnemyCombatAgent>(out var bot)) AttemptId = bot.RecordAttack(charge);
    }

    protected override void Activate(){}


}