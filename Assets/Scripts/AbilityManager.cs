using UnityEngine;
using UnityEngine.InputSystem;

public class AbilityManager : MonoBehaviour
{
    public bool isPlayer = false; 
    public Attack primaryAttack;
    
    public Ability primaryAbility;
    public Ability secondaryAbility;
    public Ability mobilityAbility;
    public Ultimate ultimateAbility;

    public event System.Action<Ability> Started;
    internal event System.Action<Ability, int, CastEffect> Effect;
    internal void NotifyEffect(Ability source, int id, CastEffect effect) => Effect?.Invoke(source, id, effect);
    internal void NotifyStarted(Ability ability) => Started?.Invoke(ability);
    private InputSystem_Actions _input;
    private PlayerHealth human;
    private bool LockedInput => human && human.matchManager && human.matchManager.InputLocked;

    // Store references so we can unsubscribe correctly
    private System.Action<InputAction.CallbackContext> _onAttack;
    
    private System.Action<InputAction.CallbackContext> _onPrimary;
    private System.Action<InputAction.CallbackContext> _onSecondary;
    private System.Action<InputAction.CallbackContext> _onMobility;
    private System.Action<InputAction.CallbackContext> _onUltimate;

    private void Awake()
    {
        if (!isPlayer) return; 
        human = GetComponent<PlayerHealth>();
        _input = new InputSystem_Actions();
        // Changed: Call StartCharging on press, but Use/Activate on release
        _onAttack = ctx =>
        {
            if (LockedInput) return;
            if (ctx.started)
                primaryAttack?.OnPress();

            if (ctx.canceled)
                primaryAttack?.OnRelease();
        };
        
        _onPrimary = _ => { if (!LockedInput) primaryAbility?.Use(); };
        _onSecondary = _ => { if (!LockedInput) secondaryAbility?.Use(); };
        _onMobility  = _ => { if (!LockedInput) mobilityAbility?.Use(); };
        _onUltimate  = _ => { if (!LockedInput) ultimateAbility?.Use(); };
    }

    private void OnEnable()
    {
        if (!isPlayer) return; 

        _input.Player.Enable();
        // Changed: Subscribe to started (press) and canceled (release) as well
        _input.Player.Attack.started   += _onAttack;
        _input.Player.Attack.performed += _onAttack;
        _input.Player.Attack.canceled  += _onAttack;

        
        _input.Player.Primary.performed += _onPrimary;
        _input.Player.Secondary.performed += _onSecondary;
        _input.Player.Mobility.performed  += _onMobility;
        _input.Player.Ultimate.performed  += _onUltimate;

    }

    private void OnDisable()
    {
        if (!isPlayer) return; 
        _input.Player.Attack.started   -= _onAttack;
        _input.Player.Attack.performed -= _onAttack;
        _input.Player.Attack.canceled  -= _onAttack;
        
        _input.Player.Primary.performed -= _onPrimary;
        _input.Player.Secondary.performed -= _onSecondary;
        _input.Player.Mobility.performed  -= _onMobility;
        _input.Player.Ultimate.performed  -= _onUltimate;
        _input.Player.Disable();

    }

    private static bool Locked(Ability a) => a && a.isExecuting && a.exclusiveState;
    public bool HasActiveExclusiveAbility() => Locked(primaryAttack) || Locked(primaryAbility)
        || Locked(secondaryAbility) || Locked(mobilityAbility) || Locked(ultimateAbility);

    public void InterruptAllAbilities()
    {
        if (primaryAttack) { primaryAttack.isHolding = false; primaryAttack.Cancel(); }
        CancelActive(primaryAbility);
        CancelActive(secondaryAbility);
        CancelActive(mobilityAbility);
        CancelActive(ultimateAbility);
    }

    private static void CancelActive(Ability a)
    {
        if (a && a.isExecuting) a.Cancel();
    }
}
