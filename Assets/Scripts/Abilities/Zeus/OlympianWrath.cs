using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class OlympianWrath : Ultimate
{
    internal override CastRule BotRule =>
        new CastRule(CastNeed.Enemy, radius, CastEffect.Damage, window: duration + .2f);

    public float radius = 15f;
    public float duration = 6f;
    public float strikeInterval = 0.5f;
    public int damagePerStrike = 15;

    [Header("Visuals")]
    public LineRenderer strikeBoltPrefab;
    public float skyHeight = 20f;

    protected override void Activate()
    {
        base.Activate();
        StartCoroutine(StormZone(transform.root.position));
    }

    private IEnumerator StormZone(Vector3 center)
    {
        GameObject visual = null;
        if (vfxPrefab != null)
        {
            visual = Instantiate(vfxPrefab, center, Quaternion.identity);
            visual.transform.localScale = Vector3.one * (radius * 2);
            Destroy(visual, duration + 0.5f);
        }
        else
        {
            AbilityVfx.Ring(center + Vector3.up * 0.1f, AbilityVfx.Storm, radius, 0.6f);
        }

        float elapsed = 0f;
        GameObject attackerRoot = transform.root.gameObject;
        TeamMember myTeam = attackerRoot.GetComponent<TeamMember>();

        while (elapsed < duration)
        {
            Collider[] targets = AbilityPhysics.OverlapSphere(center, radius);
            var hitThisTick = new HashSet<GameObject>();   // one strike per character, not one per collider
            foreach (var col in targets)
            {
                Transform victimRoot = col.transform.root;
                if (victimRoot.gameObject == attackerRoot) continue;
                if (!hitThisTick.Add(victimRoot.gameObject)) continue;

                if (myTeam != null && !myTeam.IsEnemy(victimRoot.gameObject))
                {
                    continue;
                }

                IDamageable target = victimRoot.GetComponent<IDamageable>() ?? col.GetComponent<IDamageable>();
                if (target != null && !target.IsDead)
                {
                    Vector3 enemyPos = col.transform.position;
                    Deal(target, damagePerStrike);
                    StartCoroutine(AnimateSkyBolt(enemyPos));
                }
            }
            yield return new WaitForSeconds(strikeInterval);
            elapsed += strikeInterval;
        }

        if (visual != null)
            Destroy(visual);

        StartCooldown();
    }

    private IEnumerator AnimateSkyBolt(Vector3 targetPos)
    {
        if (strikeBoltPrefab == null)
        {
            AbilityVfx.Bolt(targetPos + Vector3.up * skyHeight, targetPos, AbilityVfx.Storm, 0.35f, 0.15f, 0.4f);
            AbilityVfx.Impact(targetPos, AbilityVfx.Storm, 0.9f);
            yield break;
        }

        Vector3 skyPos = targetPos + Vector3.up * skyHeight;
        LineRenderer bolt = Instantiate(strikeBoltPrefab);
        bolt.enabled = true;
        int segments = 15;
        bolt.positionCount = segments;
        float boltDuration = 0.15f;
        float elapsed = 0f;

        Destroy(bolt.gameObject, boltDuration + 0.5f);
        while (elapsed < boltDuration)
        {
            if (bolt == null) yield break;
            bolt.SetPosition(0, skyPos);
            for (int i = 1; i < segments - 1; i++)
            {
                float fraction = (float)i / (segments - 1);
                Vector3 mid = Vector3.Lerp(skyPos, targetPos, fraction);
                mid += Random.insideUnitSphere * 0.4f;
                bolt.SetPosition(i, mid);
            }
            bolt.SetPosition(segments - 1, targetPos);
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (bolt != null)
            Destroy(bolt.gameObject);
    }
        
}