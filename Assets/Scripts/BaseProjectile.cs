using UnityEngine;

public class BaseProjectile : MonoBehaviour
{
    [Header("Movement Settings")]
    public float speed = 50f;
    public float gravityScale = 0f; 
    public float maxRange = 100f;

    [Header("Impact Settings")]
    public int damage = 20;
    public bool piercesTargets = false;
    public GameObject impactEffect;

    [Header("Generated VFX")]
    [Tooltip("Adds a code-generated trail and impact burst when the prefab has no particle effects of its own.")]
    public bool useGeneratedVfx = true;
    [Tooltip("Leave alpha at 0 to use the projectile type's default colour.")]
    public Color vfxColor = new Color(0f, 0f, 0f, 0f);
    protected virtual Color DefaultVfxColor => new Color(1f, 0.9f, 0.6f);
    protected Color VfxColor => vfxColor.a > 0f ? vfxColor : DefaultVfxColor;

    protected Vector3 spawnPosition;
    protected Rigidbody rb;
    protected GameObject attackerRoot;
    public bool _hasImpacted = false;
    public int projectileLayer;
    private Vector3 previousPosition;

    public GameObject Shooter => attackerRoot;
    public Vector3 Velocity => rb && !rb.isKinematic ? rb.linearVelocity : Vector3.zero;
    protected Ability sourceAbility;
    protected int sourceCastId;
    private int sourceAttempt;
    public void SetAttacker(GameObject attacker, Ability source)
    {
        if (attacker && attacker.TryGetComponent<TeamMember>(out var team) && team.Arena)
            team.Arena.Track(this);
        sourceAbility = source;
        sourceCastId = source ? source.CastId : 0;
        sourceAttempt = source is Attack attack ? attack.AttemptId : 0;
        SetAttacker(attacker);
    }

    public virtual void SetAttacker(GameObject attacker)
    {
        attackerRoot = attacker.transform.root.gameObject;
        // The muzzle can be 1.5 m ahead of the shooter and already past a close shield.
        previousPosition = attackerRoot.transform.position + Vector3.up * 1.5f;
    }

    protected virtual void Awake()
    {
        previousPosition = transform.position;
        rb = GetComponent<Rigidbody>();
        projectileLayer = LayerMask.NameToLayer("Projectile");
    }

    protected virtual void Start()
    {
        spawnPosition = transform.position;
        SetLayerRecursively(gameObject);
        AttachGeneratedVfx();
        InitializeMovement();
    }

    private void AttachGeneratedVfx()
    {
        if (!useGeneratedVfx) return;
        if (GetComponentInChildren<ParticleSystem>() != null || GetComponentInChildren<TrailRenderer>() != null) return;
        AbilityVfx.Trail(gameObject, VfxColor);
    }

    protected virtual void InitializeMovement()
    {
        if (rb != null)
        {
            rb.useGravity = gravityScale > 0;
            rb.linearVelocity = transform.forward * speed;
        }
    }

    protected virtual void Update()
    {
        if (!_hasImpacted && Absorbed()) return;
        previousPosition = rb ? rb.position : transform.position;
        if (Vector3.Distance(spawnPosition, transform.position) >= maxRange)
        {
            Destroy(gameObject);
        }
    }

    // Run before subclass damage, pierce, healing, knockback and stun logic.
    private bool Absorbed()
    {
        Vector3 current = rb ? rb.position : transform.position;
        if (!ShotBarrier.Intercept(attackerRoot, previousPosition, current, out _, damage, sourceAbility is Ultimate)) return false;
        Consume();
        return true;
    }

    private void Consume()
    {
        _hasImpacted = true;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    protected virtual bool StopsAtGround(Collider other) => true;

    protected virtual void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Objective")) return;
        if (_hasImpacted) return;
        if (attackerRoot != null && other.transform.root.gameObject == attackerRoot) return;
        // Physics may report the body before the shield within the same simulation step.
        if (Absorbed()) return;
        if (other.TryGetComponent<ShotBarrier>(out var barrier))
        {
            Vector3 velocity = rb && !rb.isKinematic ? rb.linearVelocity : transform.position - previousPosition;
            if (barrier.Blocks(attackerRoot, previousPosition, velocity))
            {
                barrier.Absorb(attackerRoot, other.ClosestPoint(transform.position), velocity, damage, sourceAbility is Ultimate);
                Consume();
            }
            return;
        }
        // Only character hitboxes should forward a hit to their owner.
        // Resolve other team-owned colliders before any subclass applies effects.
        Transform root = other.transform.root;
        if (other.transform != root && other.gameObject.layer != LayerMask.NameToLayer("Character")
            && root.TryGetComponent<TeamMember>(out var owner))
        {
            if (attackerRoot != null && attackerRoot.TryGetComponent<TeamMember>(out var shooter)
                && shooter.team == owner.team) return;

            _hasImpacted = true;
            SpawnImpactVisuals(other);
            Destroy(gameObject);
            return;
        }

        if (other.gameObject.layer == LayerMask.NameToLayer("Ground") && !other.isTrigger && StopsAtGround(other))
        {
            _hasImpacted = true;
            SpawnImpactVisuals(other);
            Destroy(gameObject);
            return;
        }
        Ability.WithSource(sourceAbility, () => OnImpact(other), sourceAttempt, sourceCastId);
    }

    protected virtual void OnImpact(Collider other)
    {
        _hasImpacted = true;
        SpawnImpactVisuals(other);
        
        LayerMask layerMask = other.gameObject.layer;
        
        ApplyDamage(other);
        
        
        if (!piercesTargets || layerMask != LayerMask.NameToLayer("Character"))
        {
            Destroy(gameObject);
        }
        else
        {
            _hasImpacted = false; 
        }
    }

    protected void ApplyDamage(Collider other)
    {
        if (other.gameObject.layer != LayerMask.NameToLayer("Character")) return;
        
        if (attackerRoot != null)
        {
            var myTeam = attackerRoot.GetComponent<TeamMember>();
            if (myTeam != null && !myTeam.IsEnemy(other.transform.root.gameObject))
            {
                return; 
            }
        }

        IDamageable hit = other.transform.root.GetComponent<IDamageable>();
        if (hit == null)
        {
            hit = other.GetComponent<IDamageable>();
        }

        DamageDealer.Deal(attackerRoot, hit, damage);
    }

    protected void SpawnImpactVisuals(Collider other)
    {
        if (impactEffect != null)
        {
            Instantiate(impactEffect, transform.position, Quaternion.identity);
        }
        else if (useGeneratedVfx)
        {
            AbilityVfx.Impact(transform.position, VfxColor);
        }
    }

    private void SetLayerRecursively(GameObject obj)
    {
        obj.layer = projectileLayer;
        foreach (Transform child in obj.transform)
        {
            SetLayerRecursively(child.gameObject);
        }
    }

    public void DestroyProjectile()
    {
        speed = 0f;
        rb.linearVelocity = Vector3.zero;
        Destroy(gameObject);
    }
}