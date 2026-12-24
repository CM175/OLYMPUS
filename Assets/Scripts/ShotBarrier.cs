using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Standalone trigger so a blocked shot cannot resolve to the wearer's health.</summary>
public sealed class ShotBarrier : MonoBehaviour
{
    private static readonly List<ShotBarrier> active = new List<ShotBarrier>();
    internal GameObject Owner { get; private set; }
    private Ability source;
    private int castId;
    internal void CreditTo(Ability ability)
    {
        source = ability;
        castId = ability.CastId;
    }
    private SphereCollider sphere;
    private TeamMember team;
    private Material surface;
    private Mesh quad;

    public static ShotBarrier Create(GameObject wearer, float width, float height)
    {
        var go = new GameObject("Hoplon | shot barrier");
        go.SetActive(false); // Pose before registering the collider.
        SceneManager.MoveGameObjectToScene(go, wearer.scene);
        var barrier = go.AddComponent<ShotBarrier>();
        barrier.Bind(wearer);
        go.transform.localScale = new Vector3(width, height, 1f);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1f, 1f, 0.12f);
        if (!AbilityVfx.Suppressed && !Application.isBatchMode) barrier.BuildSurface();
        return barrier;
    }

    /// <summary>Use the existing spherical lightning prefab or the generated planar guard.</summary>
    internal void Bind(GameObject wearer)
    {
        Owner = wearer;
        team = wearer.GetComponent<TeamMember>();
        sphere = GetComponent<SphereCollider>();
    }

    private Vector3 Center => transform.TransformPoint(sphere.center);
    private float Radius
    {
        get
        {
            Vector3 scale = transform.lossyScale;
            return sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        }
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

    public bool Blocks(GameObject shooter, Vector3 origin, Vector3 direction)
    {
        if (!isActiveAndEnabled || !Owner || shooter == Owner) return false;
        if (shooter && team && shooter.TryGetComponent<TeamMember>(out var ally) && (ally.team == team.team || ally.Arena != team.Arena))
            return false;
        if (!sphere) return Vector3.Dot(direction, transform.forward) < 0f;

        // The bubble only intercepts incoming fire. Enemies can step inside it.
        Vector3 offset = origin - Center;
        float radius = Radius;
        return sphere.enabled && offset.sqrMagnitude >= radius * radius && Vector3.Dot(offset, direction) < 0f;
    }

    public event System.Action<GameObject, int> OnShotBlocked;

    /// <summary>Only a consumed shot creates credit. Cosmetic flashes are independent.</summary>
    public void Absorb(GameObject shooter, Vector3 point, Vector3 direction, int damage, bool ultimate = false)
    {
        Flash(point);
        if (!Owner || !team || !shooter || !team.IsEnemy(shooter) || damage <= 0) return;
        int stopped = DamageDealer.Scale(shooter, damage);
        OnShotBlocked?.Invoke(shooter, stopped);
        if (!Owner.TryGetComponent<RLEnemyCombatAgent>(out var agent)) return;
        bool saved = false;
        if (Physics.Raycast(point, direction.normalized, out var first, 6f,
                LayerMask.GetMask("Character","Ground"), QueryTriggerInteraction.Ignore))
        {
            var root = first.transform.root;
            saved = root.gameObject != Owner && root.TryGetComponent<TeamMember>(out var friend)
                && friend.team == team.team && root.TryGetComponent<IDamageable>(out var hp) && !hp.IsDead;
        }
        agent.RecordBlock(stopped, saved, ultimate, source, castId);
    }

    public void Flash(Vector3 point)
    {
        if (surface) surface.SetFloat("_HitTime", Time.time);
        AbilityVfx.Impact(point, sphere ? AbilityVfx.Storm : AbilityVfx.Gold, 0.55f);
    }

    /// <summary>Test the entire flight segment, including steps that cross the trigger between physics ticks.</summary>
    public static bool Intercept(GameObject shooter, Vector3 from, Vector3 to, out Vector3 point, int damage = 0, bool ultimate = false)
    {
        point = to;
        ShotBarrier nearest = null;
        float best = float.PositiveInfinity;
        foreach (var barrier in active)
        {
            if (!barrier.Blocks(shooter, from, to - from)) continue;
            if (!barrier.TryEntry(from, to, out float fraction) || fraction >= best) continue;
            best = fraction;
            nearest = barrier;
        }
        if (!nearest) return false;
        point = Vector3.Lerp(from, to, best);
        nearest.Absorb(shooter, point, to - from, damage, ultimate);
        return true;
    }

    private bool TryEntry(Vector3 from, Vector3 to, out float fraction)
    {
        if (sphere) return SphereEntry(from - Center, to - from, Radius, out fraction);
        Vector3 a = transform.InverseTransformPoint(from);
        Vector3 b = transform.InverseTransformPoint(to);
        return Crosses(a.x, a.y, a.z, b.x, b.y, b.z, out fraction);
    }

    /// <summary>First outside-to-inside intersection along a finite segment, even if both ends are outside.</summary>
    internal static bool SphereEntry(Vector3 offset, Vector3 step, float radius, out float fraction)
    {
        fraction = 0f;
        float lengthSq = Vector3.Dot(step, step);
        float toward = -Vector3.Dot(offset, step);
        float gap = Vector3.Dot(offset, offset) - radius * radius;
        if (lengthSq <= 0f || toward <= 0f || gap < 0f) return false;

        float discriminant = toward * toward - lengthSq * gap;
        if (discriminant < 0f) return false;
        // Rationalized near root avoids cancellation for shots starting close to the surface.
        fraction = gap / (toward + Mathf.Sqrt(discriminant));
        return fraction <= 1f;
    }

    internal static bool Crosses(float x, float y, float z, float endX, float endY, float endZ, out float t)
    {
        t = 0f;
        if (z < 0f || endZ > 0f || z <= endZ) return false;
        t = z / (z - endZ);
        return Mathf.Abs(x + (endX - x) * t) <= .5f && Mathf.Abs(y + (endY - y) * t) <= .5f;
    }
}
