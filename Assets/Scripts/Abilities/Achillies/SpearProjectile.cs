using UnityEngine;

public class SpearProjectile : BaseProjectile
{
    protected override Color DefaultVfxColor => AbilityVfx.Crimson;

    public float knockbackForce = 10f;
    // Override start to ensure we don't fire movement until instructed or ready
    protected override void Start()
    {
        base.Start();
        InitializeMovement();
    }

    protected override void InitializeMovement()
    {
        if (rb != null)
        {
            rb.useGravity = gravityScale > 0;
            // Set velocity toward the forward direction of the projectile
            rb.linearVelocity = transform.forward * speed;
        }
    }

    protected override void OnImpact(Collider other)
    {
        if (attackerRoot != null)
        {
            var myTeam = attackerRoot.GetComponent<TeamMember>();
            if (myTeam != null && other.transform.root.TryGetComponent<TeamMember>(out _) && !myTeam.IsEnemy(other.gameObject))
            {
                return; 
            }
        }
        base.OnImpact(other);
        // Check if we hit a damageable target
        IMovementController targetController = other.transform.root.GetComponent<IMovementController>();
        
        if (targetController == null) return;
        targetController.Stun(0.5f);
        Vector3 impactDirection = transform.forward;
        impactDirection.y = 0f; // Keep the knockback horizontal
        targetController.ApplyImpulseForce(impactDirection * knockbackForce);      
    }

    private void FixedUpdate()
    {
        if (rb != null && rb.linearVelocity.sqrMagnitude > 0.1f)
        {
            transform.rotation = Quaternion.LookRotation(rb.linearVelocity);
        }
    }
}