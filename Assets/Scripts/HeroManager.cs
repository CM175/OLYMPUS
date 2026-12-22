using UnityEngine;

public class HeroManager : MonoBehaviour
{
    [Header("Settings")]
    public Hero heroPrefab;
    public Camera playerCamera; 

    [Header("State")]
    public Hero currentHero;
    public bool isAIControlled = false;

    public event System.Action<Hero> OnHeroLoaded;

    private AbilityManager _abilityManager;
    private Vector3 _cameraBaseLocalPosition;

    private void Awake()
    {
        _abilityManager = GetComponent<AbilityManager>();
        if (playerCamera != null) _cameraBaseLocalPosition = playerCamera.transform.localPosition;
        
        if (GetComponent<RLEnemyCombatAgent>() != null || GetComponent<PlayerController>() == null)
        {
            isAIControlled = true;
        }

        // Guarantee PlayerStats exists so Ultimates function properly on both AI and Players
        if (GetComponent<PlayerStats>() == null)
        {
            gameObject.AddComponent<PlayerStats>();
        }
    }

    void Start()
    {
        if (heroPrefab != null && currentHero == null)
            LoadHero(heroPrefab);
    }

    public void LoadHero(Hero prefab)
    {
        if (_abilityManager == null)
        {
            Debug.LogError($"[HeroManager] AbilityManager missing on {gameObject.name}");
            return;
        }

        if (TryGetComponent<TeamMember>(out var member)) member.Concealed = false;
        if (currentHero != null && currentHero.gameObject.scene.IsValid())
        {
            _abilityManager.InterruptAllAbilities();
            currentHero.gameObject.SetActive(false);
            Destroy(currentHero.gameObject);
        }

        // DamageProxy.Awake needs the final root on the first frame.
        currentHero = Instantiate(prefab, transform.position, transform.rotation, transform);

        PositionCameraToHead();

        _abilityManager.primaryAttack    = currentHero.primaryAttack;
        _abilityManager.primaryAbility   = currentHero.primaryAbility;
        _abilityManager.secondaryAbility = currentHero.secondaryAbility;
        _abilityManager.mobilityAbility  = currentHero.mobilityAbility;
        _abilityManager.ultimateAbility  = currentHero.ultimateAbility;

        GiveCameraToAbilities();
        InitializeUltimate();
        GetComponent<CombatHealth>()?.OnHeroLoaded(currentHero);
        if (TryGetComponent<AIMovementController>(out var movement)) movement.SpeedMultiplier = 1f;
        InitializePassive();
        if (movement) movement.SpawnSpeedMultiplier = movement.SpeedMultiplier;

        OnHeroLoaded?.Invoke(currentHero);

        if (TryGetComponent<TeamOutlineVisuals>(out var outlineVisuals))
        {
            outlineVisuals.RefreshRenderers();
            outlineVisuals.ApplyVisuals();
        }

        if (!isAIControlled)
        {
            if (TryGetComponent<PlayerController>(out var controller))
            {
                controller.enabled = true;
            }
            var mouseLook = GetComponentInChildren<MouseLook>();
            if (mouseLook != null)
            {
                mouseLook.enabled = true;
            }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            if (TryGetComponent<RLEnemyCombatAgent>(out var ai))
            {
                ai.enabled = true;
            }
        }

        //Debug.Log($"[HeroManager] Loaded hero: {currentHero.heroName} (AI: {isAIControlled})");
    }

    private void GiveCameraToAbilities()
    {
        InitializeAbility(_abilityManager.primaryAttack);
        InitializeAbility(_abilityManager.primaryAbility);
        InitializeAbility(_abilityManager.secondaryAbility);
        InitializeAbility(_abilityManager.mobilityAbility);
        InitializeAbility(_abilityManager.ultimateAbility);
    }

    private void InitializeAbility(Ability ability)
    {
        if (ability == null) return;
        ability.playerCamera = playerCamera;

        if (TryGetComponent<IMovementController>(out var controller))
        {
            ability.SetMovementController(controller);
        }

        if (TryGetComponent<AbilityManager>(out var manager))
        {
            ability.SetAbilityManager(manager);
        }

        if (ability is IInitializable init)
        {
            init.Initialize(gameObject);
        }
    }

    private void InitializeUltimate()
    {
        var stats = GetComponent<PlayerStats>();
        if (_abilityManager.ultimateAbility != null)
            _abilityManager.ultimateAbility.Initialize(stats);
        else
            stats.BindUltimate(null);
    }

    private void InitializePassive()
    {
        if (currentHero.passiveAbility == null) return;
        if (currentHero.passiveAbility is IInitializable init)
        {
            init.Initialize(gameObject);
        }
        currentHero.passiveAbility.Use();
    }

    private void PositionCameraToHead()
    {
        if (playerCamera == null) return;

        
        // Fallback: calculate top of the model's renderers if headPoint wasn't assigned
        Renderer[] renderers = currentHero.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }
            // Place at ~70% of total model height (approximate eye level)
            float eyeY = Mathf.Lerp(bounds.min.y, bounds.max.y, 0.7f);
            // Apply the offset once in the local frame, including after rerolls.
            playerCamera.transform.localPosition = _cameraBaseLocalPosition + Vector3.forward * 0.2f;
            Vector3 targetPos = playerCamera.transform.position;
            targetPos.y = eyeY;
            playerCamera.transform.position = targetPos;
        }
        
    }
}
