using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Standalone trigger so a blocked shot cannot resolve to the wearer's health.</summary>
public sealed class ShotBarrier : MonoBehaviour
{
    private static readonly List<ShotBarrier> active = new List<ShotBarrier>();
    private GameObject owner;
    private TeamMember team;
    private Material surface;
    private Mesh quad;

    public static ShotBarrier Create(GameObject wearer, float width, float height)
    {
        var go = new GameObject("Hoplon | shot barrier");
        go.SetActive(false); // Pose before registering the collider.
        SceneManager.MoveGameObjectToScene(go, wearer.scene);
        var barrier = go.AddComponent<ShotBarrier>();
        barrier.owner = wearer;
        barrier.team = wearer.GetComponent<TeamMember>();
        go.transform.localScale = new Vector3(width, height, 1f);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1f, 1f, 0.12f);
        if (!AbilityVfx.Suppressed && !Application.isBatchMode) barrier.BuildSurface();
        return barrier;
    }

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    private void BuildSurface()
    {
        Shader shader = Resources.Load<Shader>("HoplonScreen");
        if (!shader) { Debug.LogError("Missing HoplonScreen shader", this); return; }
        surface = new Material(shader);
        surface.SetColor("_Team", team && team.team == Team.TeamB ? AbilityVfx.Crimson : AbilityVfx.Cyan);
        quad = new Mesh
        {
            name = "Hoplon",
            vertices = new[] { new Vector3(-.5f,-.5f,0), new Vector3(-.5f,.5f,0),
                new Vector3(.5f,.5f,0), new Vector3(.5f,-.5f,0) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        gameObject.AddComponent<MeshFilter>().sharedMesh = quad;
        var renderer = gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = surface;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private void OnDestroy()
    {
        if (surface) Destroy(surface);
        if (quad) Destroy(quad);
    }

    public bool Blocks(GameObject shooter, Vector3 direction)
    {
        if (!isActiveAndEnabled || !owner || shooter == owner) return false;
        if (shooter && team && shooter.TryGetComponent<TeamMember>(out var ally) && ally.team == team.team)
            return false;
        return Vector3.Dot(direction, transform.forward) < 0f;
    }

    public void Flash(Vector3 point)
    {
        if (surface) surface.SetFloat("_HitTime", Time.time);
        AbilityVfx.Impact(point, AbilityVfx.Gold, 0.55f);
    }

    /// <summary>Test the entire flight segment, including steps that cross the trigger between physics ticks.</summary>
    public static bool Intercept(GameObject shooter, Vector3 from, Vector3 to, out Vector3 point)
    {
        point = to;
        ShotBarrier nearest = null;
        float best = float.PositiveInfinity;
        foreach (var barrier in active)
        {
            if (!barrier.Blocks(shooter, to - from)) continue;
            Transform t = barrier.transform;
            Vector3 a = t.InverseTransformPoint(from);
            Vector3 b = t.InverseTransformPoint(to);
            if (!Crosses(a.x, a.y, a.z, b.x, b.y, b.z, out float fraction) || fraction >= best)
                continue;
            best = fraction;
            nearest = barrier;
        }
        if (!nearest) return false;
        point = Vector3.Lerp(from, to, best);
        nearest.Flash(point);
        return true;
    }

    internal static bool Crosses(float x, float y, float z, float endX, float endY, float endZ, out float t)
    {
        t = 0f;
        if (z < 0f || endZ > 0f || z <= endZ) return false;
        t = z / (z - endZ);
        return Mathf.Abs(x + (endX - x) * t) <= .5f && Mathf.Abs(y + (endY - y) * t) <= .5f;
    }
}
