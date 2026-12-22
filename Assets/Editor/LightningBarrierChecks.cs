using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Checks the equipped Zeus ability and the live physics queries in Play Mode.</summary>
public static class LightningBarrierChecks
{
    [MenuItem("Olympus/Checks/Test Lightning Barrier")]
    public static void Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode first.");
        var prefab = AssetDatabase.LoadAssetAtPath<Hero>("Assets/Characters/Zeus.prefab");
        Require(prefab && prefab.primaryAbility is LightningBarrier, "Zeus ability slot");

        bool suppressed = AbilityVfx.Suppressed;
        var zeus = new GameObject("Lightning test wearer");
        var enemy = new GameObject("Lightning test shooter");
        var ally = new GameObject("Lightning test ally");
        var spear = new GameObject("Lightning test projectile");
        try
        {
            AbilityVfx.Suppressed = true;
            zeus.transform.position = Vector3.up * 2000f;
            zeus.AddComponent<TeamMember>().team = Team.TeamA;
            ally.AddComponent<TeamMember>().team = Team.TeamA;
            enemy.AddComponent<TeamMember>().team = Team.TeamB;
            Vector3 center = zeus.transform.position + Vector3.up;
            Vector3 from = center + Vector3.forward * 6f;
            enemy.transform.position = from - Vector3.up;
            var body = zeus.AddComponent<BoxCollider>();
            body.center = Vector3.up;
            var ability = zeus.AddComponent<LightningBarrier>();
            EditorUtility.CopySerialized(prefab.primaryAbility, ability);
            ability.Use();
            Physics.SyncTransforms();
            Require(ability.isExecuting, "activation");

            var ray = new Ray(from, Vector3.back);
            Require(AbilityPhysics.RaycastShot(enemy, ray, 10, out var blocked) &&
                blocked.collider.TryGetComponent<ShotBarrier>(out _), "front ray");
            var bubble = blocked.collider.gameObject;
            Require(bubble.transform.root != zeus.transform, "shield separated from body");
            Require(AbilityPhysics.RaycastShot(ally, ray, 10, out var passed) &&
                passed.collider == body, "friendly ray passes");
            foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down })
            {
                Vector3 start = center + dir * 6f;
                Require(AbilityPhysics.RaycastShot(enemy, new Ray(start, -dir), 10, out var hit) &&
                    hit.collider == blocked.collider, "ray from " + dir);
                Require(ShotBarrier.Intercept(enemy, start, center - dir * 6f, out var entry) &&
                    Vector3.Distance(entry, hit.point) < 0.01f, "sweep agrees with collider from " + dir);
            }
            Require(!ShotBarrier.Intercept(ally, from, center, out _), "friendly projectile");
            Require(!ShotBarrier.Intercept(enemy, center + Vector3.forward, center, out _), "inside projectile");
            Require(!ShotBarrier.Intercept(zeus, center, from, out _), "outgoing fire");

            spear.transform.position = center - Vector3.forward * 3f;
            var projectile = spear.AddComponent<SpearProjectile>();
            projectile.SetAttacker(enemy);
            projectile.SendMessage("Update");
            Require(projectile._hasImpacted && !spear.activeSelf, "fast spear absorbed");

            var hp = enemy.AddComponent<EnemyHealth>();
            hp.isTrainingDummy = true;
            hp.ResetHealth();
            GameObject credited = null;
            hp.OnDamageReceived += (_, source) => credited = source;
            bubble.SendMessage("OnTriggerStay", enemy.AddComponent<BoxCollider>());
            bubble.SendMessage("OnTriggerStay", enemy.AddComponent<SphereCollider>());
            Require(hp.CurrentHealth == hp.MaxHealth - ability.contactDamage && credited == zeus,
                "one contact hit per enemy, credited to Zeus");

            ability.Cancel();
            Require(!bubble.activeSelf && ability.IsOnCooldown(), "cleanup and recovery");
            Require(!ShotBarrier.Intercept(enemy, from, center, out _), "no lingering shield");
            Debug.Log("Zeus Lightning Barrier checks passed.");
        }
        finally
        {
            AbilityVfx.Suppressed = suppressed;
            foreach (var go in new[] { zeus, enemy, ally, spear })
            {
                if (!go) continue;
                go.SetActive(false);
                Object.Destroy(go);
            }
        }
    }

    private static void Require(bool ok, string test)
    {
        if (!ok) throw new InvalidOperationException("Lightning Barrier check failed: " + test);
    }
}
