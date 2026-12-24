using UnityEngine;

public class SolarArrow : BaseProjectile
{
    protected override Color DefaultVfxColor => AbilityVfx.Gold;

    [Header("Dynamic Scaling Bounds")]
    public float minSpeed = 25f;
    public float maxSpeed = 80f;
    public int minDamageOrHealing = 15;
    public int maxDamageOrHealing = 60;
    public float damageOverTimeDuration = 0.5f;

    internal float SpeedAt(float fraction) => Mathf.Lerp(minSpeed, maxSpeed, fraction);

    public void SetCharge(float chargeRatio)
    {
        speed = SpeedAt(chargeRatio);
        damage = Mathf.RoundToInt(Mathf.Lerp(minDamageOrHealing, maxDamageOrHealing, chargeRatio));
        gravityScale = Mathf.Lerp(1.0f, 0.1f, chargeRatio);

        if (rb == null) rb = GetComponent<Rigidbody>();
        rb.useGravity = gravityScale > 0;
        rb.linearVelocity = transform.forward * speed;
    }

    protected override void InitializeMovement()
    {
        // Wait gracefully until InitializeChargedProjectile is triggered by the Bow weapon context
    }

    protected override void OnImpact(Collider other)
    {
        if (other.transform.root.gameObject == attackerRoot) return; 

        _hasImpacted = true;
        SpawnImpactVisuals(other);
        var myTeam = attackerRoot != null ? attackerRoot.GetComponent<TeamMember>() : null;
        // Custom Support Interface Logic

        if (myTeam != null)
        {
            
            IDamageable health = other.transform.root.GetComponent<IDamageable>();
            if (!myTeam.IsEnemy(other.transform.root.gameObject))
            {
                health?.ApplyHeal(damage, attackerRoot);
            }
            else
            {
                DamageDealer.DealOverTime(attackerRoot, health, damage, damageOverTimeDuration); 
            }
        }

        if (!piercesTargets)
        {
            Destroy(gameObject);
        }
        else
        {
            _hasImpacted = false;
        }
    }

    private void FixedUpdate()
    {
        if (rb != null && rb.linearVelocity.sqrMagnitude > 0.1f)
        {
            transform.rotation = Quaternion.LookRotation(rb.linearVelocity);
        }
    }
}
