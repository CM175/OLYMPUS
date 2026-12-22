using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Exercise the equipped guard against real Unity queries during Play Mode.</summary>
public static class HoplonGuardChecks
{
    [MenuItem("Olympus/Checks/Test Hoplon Guard")]
    public static void Run()
    {
        if (!Application.isPlaying)
            throw new InvalidOperationException("Enter Play Mode before running the guard checks.");

        Hero prefab = AssetDatabase.LoadAssetAtPath<Hero>("Assets/Characters/Achillies.prefab");
        Require(prefab && prefab.mobilityAbility is HoplonGuard && prefab.secondaryAbility is ShieldBash,
            "Achilles prefab wiring");
        var shader = Resources.Load<Shader>("HoplonScreen");
        Require(shader && !ShaderUtil.ShaderHasError(shader), "screen shader");
        bool suppressed = AbilityVfx.Suppressed;
        var hero = new GameObject("Guard test");
        var enemy = new GameObject("Red shooter");
        var ally = new GameObject("Blue shooter");
        var projectile = new GameObject("Test spear");
        var body = new GameObject("Protected target");
        try
        {
            AbilityVfx.Suppressed = true;
            Vector3 origin = Vector3.up * 2000f;
            hero.transform.position = origin;
            hero.AddComponent<TeamMember>().team = Team.TeamA;
            ally.AddComponent<TeamMember>().team = Team.TeamA;
            enemy.AddComponent<TeamMember>().team = Team.TeamB;
            enemy.transform.position = origin + Vector3.forward * 6f;
            body.transform.position = origin + Vector3.up;
            var target = body.AddComponent<BoxCollider>();

            var guard = hero.AddComponent<HoplonGuard>();
            EditorUtility.CopySerialized(prefab.mobilityAbility, guard);
            guard.Use();
            Physics.SyncTransforms();
            Require(guard.isExecuting && guard.Remaining > 0f, "guard raised");
            Vector3 from = enemy.transform.position + Vector3.up;
            Vector3 to = body.transform.position;
            Ray ray = new Ray(from, Vector3.back);
            Require(AbilityPhysics.RaycastShot(enemy, ray, 10f, out var blocked) &&
                blocked.collider.GetComponent<ShotBarrier>(), "hostile ray blocked");
            Require(AbilityPhysics.RaycastShot(ally, ray, 10f, out var through) &&
                through.collider == target, "friendly ray passed");
            Require(ShotBarrier.Intercept(enemy, from, to, out _), "fast projectile blocked");
            Require(!ShotBarrier.Intercept(ally, from, to, out _), "friendly projectile passed");
            Require(!ShotBarrier.Intercept(enemy, to, from, out _), "rear shot passed");
            Require(!ShotBarrier.Intercept(enemy, from + Vector3.right * 3f, to + Vector3.right * 3f, out _),
                "shot beyond edge passed");

            enemy.transform.position = origin + Vector3.forward * (guard.forwardOffset + 0.5f);
            projectile.transform.position = enemy.transform.position + Vector3.up * 1.5f + Vector3.back * 1.5f;
            var spear = projectile.AddComponent<SpearProjectile>();
            spear.SetAttacker(enemy);
            spear.SendMessage("Update");
            Require(spear._hasImpacted && !projectile.activeSelf, "close muzzle did not skip the shield");

            guard.Use();
            Require(!guard.isExecuting && guard.IsOnCooldown(), "manual lower starts cooldown");
            Require(AbilityPhysics.RaycastShot(enemy, ray, 10f, out var open) &&
                open.collider == target, "no residual ray blocker");
            Require(!ShotBarrier.Intercept(enemy, from, to, out _), "no residual projectile blocker");
            guard.Use();
            Require(!guard.isExecuting, "cooldown enforced");
            Debug.Log("Hoplon Guard checks passed.");
        }
        finally
        {
            AbilityVfx.Suppressed = suppressed;
            foreach (var go in new[] { hero, enemy, ally, projectile, body })
            {
                if (!go) continue;
                go.SetActive(false);
                Object.Destroy(go);
            }
        }
    }

    private static void Require(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException("Hoplon Guard check failed: " + name);
    }
}
