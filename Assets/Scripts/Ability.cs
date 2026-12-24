using UnityEngine;

// How the RL agent judges an ability. Existing prefabs default to Damage, so behaviour is unchanged until you set a role.
public enum AbilityRole { Damage, Mobility, Defensive, Buff, Utility }

public abstract class Ability : MonoBehaviour
{
    [Header("RL")]
    [Tooltip("Damage = paid for damage dealt, punished if it hits nothing. Defensive = paid for damage it mitigates. Buff/Utility = never punished for dealing no damage.")]
    public AbilityRole role = AbilityRole.Damage;

    internal virtual CastRule BotRule => default;
    internal int CastId { get; private set; }
    internal void ReportEffect(CastEffect effect, int id)
    {
        if (abilityManager) abilityManager.NotifyEffect(this, id, effect);
    }

    public float cooldown;
    public Camera playerCamera;
    public bool CanBeCancelled = false;
    
    [System.NonSerialized] public float lastUsedTime = -999f;
    [System.NonSerialized] public bool isExecuting = false;
    public bool isChargeable = false; // Added here

    public GameObject vfxPrefab;
    public Sprite sprite;

    // --- OPTIMIZATION: EXCLUSIVE STATE LOCKING ---
    [Header("State Control")]
    [Tooltip("If true, no other abilities can be activated while this ability is running.")]
    public bool exclusiveState = false;

    [System.NonSerialized] protected IMovementController movementController;
    // Keep track of the manager to query other active abilities on the character
    [System.NonSerialized] protected AbilityManager abilityManager;

    protected GameObject Owner => transform.root.gameObject;

    // Outgoing damage always goes through these so the attacker is explicit
    // and PlayerStats.DamageMultiplier is applied exactly once.
    // The ability currently dealing damage. Damage events fire synchronously inside Deal(), so listeners
    // (e.g. the RL agent) can read this to know which ability caused a hit. Null = unknown / not via an ability.
    public static Ability CurrentDealer { get; private set; }

    private static int? activeCast;
    internal static int CurrentCastId => activeCast ?? (CurrentDealer ? CurrentDealer.CastId : 0);
    private static int? activeAttempt;
    internal static int CurrentAttempt => activeAttempt ?? (CurrentDealer is Attack attack ? attack.AttemptId : 0);

    internal static void WithSource(Ability ability, System.Action action, int? attempt = null, int? cast = null)
    {
        var previous = CurrentDealer;
        var previousCast = activeCast;
        activeCast = cast;
        var previousAttempt = activeAttempt;
        activeAttempt = attempt;
        CurrentDealer = ability;
        try { action(); }
        finally { CurrentDealer = previous; activeAttempt = previousAttempt; activeCast = previousCast; }
    }

    protected void Deal(IDamageable target, int baseDamage)
    {
        WithSource(this, () => DamageDealer.Deal(Owner, target, baseDamage));
    }

    protected void DealOverTime(IDamageable target, int baseTotalDamage, float duration)
    {
        WithSource(this, () => DamageDealer.DealOverTime(Owner, target, baseTotalDamage, duration));
    }

    public virtual void OnPress() {}
    public virtual void OnRelease() {}
    
    public void Use()
    {
        if (!CanUse()) return;
        isExecuting = true;
        ++CastId;
        // Open the receipt before a synchronous hit can arrive.
        if (abilityManager) abilityManager.NotifyStarted(this);

        // Automatically set the ambient context to this character root
        using (new DamageContext(transform.root.gameObject))
        {
            Activate();
        }
    }

    protected virtual bool CanUse()
    {
        
        if (isExecuting && CanBeCancelled)
        {
            Cancel();
            return false;
        }
        // 1. Gate execution if the character is stunned
        if (movementController != null && movementController.IsStunned) 
            return false;

        // 2. Gate execution if ANOTHER ability has claimed an exclusive action lock
        if (abilityManager != null && abilityManager.HasActiveExclusiveAbility())
        {
            return false;
        }


        return !IsOnCooldown() && !isExecuting;
    }

    protected abstract void Activate();
    
    public bool IsOnCooldown()
    {
        return Time.time < lastUsedTime + cooldown;
    }

    public void StartCooldown()
    {
        lastUsedTime = Time.time;
        isExecuting = false;
    }

    public void SetMovementController(IMovementController controller)
    {
        movementController = controller;
    }

    // Assign the manager context during initialization setup
    public void SetAbilityManager(AbilityManager manager)
    {
        abilityManager = manager;
    }

    public virtual void Cancel()
    {
        if (isExecuting)
        {
            isExecuting = false;
            StopAllCoroutines();
            StartCooldown();
        }

        if (movementController != null)
        {
            movementController.IsDashing = false;
            movementController.HaltVelocity();
        }
    }
}