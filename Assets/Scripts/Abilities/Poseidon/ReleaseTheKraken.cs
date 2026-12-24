using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ReleaseTheKraken : Ultimate, IInitializable
{
    internal override CastRule BotRule =>
        new CastRule(CastNeed.Enemy, radius, CastEffect.Damage, window: suctionDuration + pauseDuration + 1f);

    [Header("Kraken Zone")]
    public float radius = 9f;
    public int eruptionDamage = 70;
    public float suctionDuration = 1.2f;
    public float suctionForce = 9f;
    public float upwardEruptionForce = 12f;
    public float dazeDuration = 0.5f;
    public float pauseDuration = 0.5f;

    private Transform _rootTransform;

    public void Initialize(GameObject playerRoot)
    {
        _rootTransform = playerRoot.transform;
    }

    protected override void Activate()
    {
        base.Activate();
        StartCoroutine(KrakenRoutine());
    }

    private IEnumerator KrakenRoutine()
    {
        Vector3 center = _rootTransform.position;
        GameObject vfxInstance = null;

        if (vfxPrefab != null)
        {
            vfxInstance = Instantiate(vfxPrefab, center, Quaternion.identity);
            vfxInstance.transform.localScale = Vector3.one * (radius * 2);
            Destroy(vfxInstance, suctionDuration + 1.5f);
        }
        else
        {
            AbilityVfx.Ring(center + Vector3.up * 0.1f, AbilityVfx.Teal, radius, suctionDuration);
            AbilityVfx.Burst(center + Vector3.up * 0.5f, AbilityVfx.Azure, 2.2f, 45);
        }

        TeamMember myTeam = _rootTransform.GetComponent<TeamMember>();
        float elapsed = 0f;

        // Stage 1: Vortex pull
        while (elapsed < suctionDuration)
        {
            Collider[] targets = AbilityPhysics.OverlapSphere(center, radius);
            foreach (var col in targets)
            {
                Transform victimRoot = col.transform.root;
                if (victimRoot == _rootTransform) continue;
                if (myTeam != null && !myTeam.IsEnemy(victimRoot.gameObject)) continue;

                IMovementController move = victimRoot.GetComponent<IMovementController>();
                if (move != null)
                {
                    Vector3 pullDir = center - victimRoot.position;
                    pullDir.y = 0f;
                    move.Move(pullDir.normalized * (suctionForce * Time.deltaTime));
                }
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        yield return new WaitForSeconds(pauseDuration); // Small pause before eruption
        // Stage 2: Eruption & Brief Daze
        Collider[] eruptionTargets = AbilityPhysics.OverlapSphere(center, radius);
        HashSet<Transform> processedTargets = new();

        foreach (var col in eruptionTargets)
        {
            Transform victimRoot = col.transform.root;
            if (victimRoot == _rootTransform || processedTargets.Contains(victimRoot)) continue;
            if (myTeam != null && !myTeam.IsEnemy(victimRoot.gameObject)) continue;

            processedTargets.Add(victimRoot);

            IDamageable dmg = victimRoot.GetComponent<IDamageable>() ?? victimRoot.GetComponentInChildren<IDamageable>();
            Deal(dmg, eruptionDamage);

            IMovementController move = victimRoot.GetComponent<IMovementController>();
            if (move != null)
            {
                move.HaltVelocity();
                move.Stun(dazeDuration);
                move.ApplyImpulseForce(Vector3.up * upwardEruptionForce);
            }
        }

        if (vfxInstance != null)
        {
            Destroy(vfxInstance, 1f);
        }

        StartCooldown();
    }
}