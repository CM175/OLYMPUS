using UnityEngine;

public class MoonlightTrap : BaseProjectile
{
    protected override Color DefaultVfxColor => AbilityVfx.Silver;

    [Header("Trap Settings")]
    public float triggerRadius = 2f;
    public float trappedDuration = 1.5f;

    public LayerMask searchMask; 
    public LayerMask groundLayer; 
    public float checkDistance = 0.4f;
    private bool _isArmed = false;

    protected override void Start()
    {
        groundLayer = LayerMask.GetMask("Ground");
        base.Start();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (_isArmed) return;

        if (collision.gameObject.layer != LayerMask.NameToLayer("Ground"))
            return;

        foreach (ContactPoint contact in collision.contacts)
        {
            if (Vector3.Dot(contact.normal, Vector3.up) > 0.7f)
            {
                ArmTrap();
                return;
            }
        }
    }

    protected override void OnImpact(Collider other)
    {
        
    }

    private void ArmTrap()
    {
        if (_isArmed) return;
        _isArmed = true;
        GetComponent<Collider>().isTrigger = true;
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
        else
        {
            Debug.LogWarning($"{name} is missing a Rigidbody component!", this);
        }

        if (useGeneratedVfx)
        {
            AbilityVfx.Ring(transform.position + Vector3.up * 0.1f, VfxColor, triggerRadius);
            AbilityVfx.Glow(transform, Vector3.zero, VfxColor, triggerRadius * 0.5f);
        }
    }

    protected override void Update()
    {
        if (!_isArmed)
        {
            base.Update(); // Fallback to standard range checks while flying airborne
            return;
        }

        // Search for target elements walking across the trigger volum
        Collider[] victims = AbilityPhysics.OverlapSphere(transform.position, triggerRadius);
        for (int i = 0; i < victims.Length; i++)
        {
            if (TriggerTrap(victims[i]))
            {
                break;
            }
        }
    }

    private bool TriggerTrap(Collider victim)
    {
        Transform victimRoot = victim.transform.root;
        var myTeam = attackerRoot.GetComponent<TeamMember>();


        if (myTeam != null && !myTeam.IsEnemy(victimRoot.gameObject) )
        {
            return false;
        }
        if (victimRoot.gameObject.layer == LayerMask.NameToLayer("Character"))
        {
            Debug.Log($"MoonlightTrap: Triggered by {victimRoot.name}");
        }
        ApplyDamage(victim);
        
        // OPTIMIZED: Replaced concrete EnemyAI and PlayerController lookups with our unified interface contract hook
        IMovementController movement = victimRoot.GetComponent<IMovementController>();
        if (movement != null)
        {
            movement.Root(trappedDuration);
        }

        

        SpawnImpactVisuals(victim);
        Destroy(gameObject);

        return true;
    }


    private void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position , triggerRadius);
        Gizmos.DrawRay(transform.position, Vector3.down * checkDistance);
    }
}