using UnityEngine;

public class SolarBlind : Ability
{
    internal override CastRule BotRule =>
        new CastRule(CastNeed.Enemy, range + flashRadius, CastEffect.Control | CastEffect.Damage, .88f);

    [Header("Blind Settings")]
    public float flashRadius = 5f;
    public int minorBurnDamage = 15;
    public float utilityDuration = 2f;
    public float range = 15f;

    protected override void Activate()
    {
        //Debug.Log($"Activating solar blind");
        if (playerCamera == null)
        {
            isExecuting = false;
            return;
        }

        Vector3 strikePoint = playerCamera.transform.position + playerCamera.transform.forward * range;
        var ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (AbilityPhysics.RaycastShot(Owner, ray, range, out RaycastHit hit, minorBurnDamage))
        {
            if (hit.collider.TryGetComponent<ShotBarrier>(out _))
            {
                StartCooldown();
                return;
            }
            strikePoint = hit.point;
        }

        if (vfxPrefab != null)
        {
            Instantiate(vfxPrefab, strikePoint, Quaternion.identity);
        }
        else
        {
            AbilityVfx.Flash(strikePoint, AbilityVfx.Gold, flashRadius * 0.8f);
            AbilityVfx.Ring(strikePoint, AbilityVfx.Gold, flashRadius, 0.35f);
        }

        Collider[] victims = AbilityPhysics.OverlapSphere(strikePoint, flashRadius);
        var seen = new System.Collections.Generic.HashSet<Transform>();
        foreach (var victim in victims)
        {
            Transform victimRoot = victim.transform.root;
            var myTeam = transform.root.GetComponent<TeamMember>();
            
            if (seen.Add(victimRoot) && myTeam != null && myTeam.IsEnemy(victim.gameObject))
            {
                var health = victimRoot.GetComponent<IDamageable>();
                if (health == null || health.IsDead) continue;
                Deal(health, minorBurnDamage);

                // OPTIMIZED: Replaced EnemyAI lookup with a unified generic Stun call via interface
                IMovementController movement = victimRoot.GetComponent<IMovementController>();
                if (movement != null && !health.IsDead)
                {
                    movement.Stun(utilityDuration);
                    if (movement.IsStunned) ReportEffect(CastEffect.Control, CastId);
                }
            }
        }

        StartCooldown();
    }
}