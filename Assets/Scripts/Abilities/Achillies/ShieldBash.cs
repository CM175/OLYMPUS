using System.Collections;
using UnityEngine;

public class ShieldBash : Ability, IInitializable
{
    internal override CastRule BotRule =>
        new CastRule(CastNeed.Enemy, dashSpeed * dashDuration + hitSweepRadius + .65f, CastEffect.Damage | CastEffect.Control, .80f, moves: true);

    [Header("Dash")]
    public float dashSpeed = 10f;
    public float dashDuration = 0.15f;
    public float hitSweepRadius = 0.45f;

    [Header("Impact")]
    public int damage = 20;
    public float slowMultiplier = 0.5f;
    public float slowDuration = 1.5f;

    private IMovementController _movementController;
    private Transform _rootTransform;

    public void Initialize(GameObject playerRoot)
    {
        _rootTransform = playerRoot.transform;
        _movementController = playerRoot.GetComponent<IMovementController>();
    }

    protected override void Activate()
    {
        if (_movementController == null || _movementController.IsDashing ||
            _movementController.IsRooted || _movementController.IsUnderExternalForce)
        {
            isExecuting = false;
            return;
        }

        StartCoroutine(Dash());
    }

    private IEnumerator Dash()
    {
        _movementController.IsDashing = true;
        Vector3 dashDirection = _movementController.GetAimDirection();
        dashDirection.y = 0f;
        dashDirection.Normalize();
        if (dashDirection == Vector3.zero) dashDirection = _rootTransform.forward;

        var myTeam = _rootTransform.GetComponent<TeamMember>();
        AbilityVfx.Aura(_rootTransform, AbilityVfx.Gold, dashDuration, 0.5f);

        float elapsedTime = 0f;
        while (elapsedTime < dashDuration)
        {
            if (!_movementController.IsDashing || _movementController.IsStunned ||
                _movementController.IsRooted || _movementController.IsUnderExternalForce) break;

            float dt = Mathf.Min(Time.deltaTime, dashDuration - elapsedTime);
            Vector3 movementThisFrame = dashDirection * dashSpeed * dt;
            _movementController.Move(movementThisFrame);

            // Check at shield height so the ground doesn't end the dash.
            Vector3 shield = _rootTransform.position + Vector3.up + dashDirection * 0.25f;
            Collider closest = null;
            float nearest = float.PositiveInfinity;
            foreach (var hit in AbilityPhysics.OverlapSphere(shield, hitSweepRadius))
            {
                Transform other = hit.transform.root;
                if (other == _rootTransform) continue;
                var health = other.GetComponent<IDamageable>() ?? hit.GetComponent<IDamageable>();
                if (health == null ? hit.isTrigger : health.IsDead) continue;

                float distance = hit.bounds.SqrDistance(shield);
                if (distance >= nearest) continue;
                closest = hit;
                nearest = distance;
            }

            if (closest != null)
            {
                Transform other = closest.transform.root;
                var target = other.GetComponent<IDamageable>() ?? closest.GetComponent<IDamageable>();
                if (target != null && (myTeam == null || myTeam.IsEnemy(other.gameObject)))
                {
                    Deal(target, damage);
                    var victim = other.GetComponent<IMovementController>();
                    if (victim != null && !target.IsDead)
                    {
                        victim.ApplySlow(slowMultiplier, slowDuration);
                        if (slowMultiplier < 1f && slowDuration > 0f) ReportEffect(CastEffect.Control, CastId);
                    }
                }
                AbilityVfx.Impact(shield, AbilityVfx.Gold);
                break;
            }

            elapsedTime += dt;
            yield return null;
        }

        _movementController.HaltVelocity();
        _movementController.IsDashing = false;
        StartCooldown();
    }

    private void OnDisable()
    {
        if (isExecuting) Cancel();
    }

    private void OnDrawGizmos()
    {
        Transform root = transform.root; 

        Gizmos.color = Color.yellow;
        Vector3 shield = root.position + Vector3.up + root.forward * 0.5f;
        Gizmos.DrawWireSphere(shield, hitSweepRadius);
    }
}