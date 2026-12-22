using System.Collections;
using UnityEngine;

public class AmbushInvisibility : Ability, IInitializable
{
    [Header("Vanish Settings")]
    [SerializeField] private float duration = 4.0f;
    [SerializeField] private float speedMultiplier = 1.25f;
    [SerializeField] private float damageRevealDuration = 1.0f;

    private IMovementController _movementController;
    private float _originalSpeedMultiplier = 1f;
    private bool _isInvisible = false;

    private CombatHealth health;
    private Coroutine reveal;

    private void OnDisable()
    {
        if (health) health.OnDamageReceived -= OnDamage;
        if (_isInvisible) EndVanish();
    }

    private void OnDamage(int amount, GameObject attacker) => NotifyDamageTaken();

    public void Initialize(GameObject playerRoot)
    {
        _movementController = playerRoot.GetComponent<IMovementController>();
        health = playerRoot.GetComponent<CombatHealth>();
        if (health) health.OnDamageReceived += OnDamage;
    }

    protected override void Activate()
    {
        StartCoroutine(VanishRoutine());
    }

    private IEnumerator VanishRoutine()
    {
        _isInvisible = true;
        SetRenderersVisible(false);

        if (_movementController != null)
        {
            _originalSpeedMultiplier = _movementController.SpeedMultiplier;
            _movementController.SpeedMultiplier = _originalSpeedMultiplier * speedMultiplier;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            // If taking damage flags a temporary reveal, handle it
            yield return null;
            elapsed += Time.deltaTime;
        }

        EndVanish();
        StartCooldown();
    }

    public void NotifyDamageTaken()
    {
        if (!_isInvisible) return;
        
        // Briefly flicker visible when taking damage without breaking stealth entirely
        if (reveal != null) StopCoroutine(reveal);
        reveal = StartCoroutine(TemporaryRevealRoutine(damageRevealDuration));
    }

    private IEnumerator TemporaryRevealRoutine(float revealTime)
    {
        SetRenderersVisible(true);
        yield return new WaitForSeconds(revealTime);
        if (_isInvisible)
        {
            SetRenderersVisible(false);
        }
    }

    public void BreakStealth()
    {
        if (!_isInvisible) return;
        Cancel();
    }

    public override void Cancel()
    {
        if (_isInvisible) EndVanish();
        base.Cancel();
    }

    private void EndVanish()
    {
        _isInvisible = false;
        if (reveal != null) StopCoroutine(reveal);
        reveal = null;
        SetRenderersVisible(true);

        if (_movementController != null)
        {
            _movementController.SpeedMultiplier = _originalSpeedMultiplier;
        }
    }

    private void SetRenderersVisible(bool isVisible)
    {
        if (transform.root.TryGetComponent<TeamMember>(out var team)) team.Concealed = !isVisible;
        Renderer[] renderers = transform.root.GetComponentsInChildren<Renderer>();
        foreach (var r in renderers)
        {
            // Avoid hiding UI/VFX elements if nested; target character renderers specifically
            if (r is MeshRenderer || r is SkinnedMeshRenderer) 
            {
                r.enabled = isVisible;
            }
        }
    }
}