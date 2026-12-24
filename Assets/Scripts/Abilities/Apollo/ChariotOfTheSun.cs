using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Apollo's ultimate: a giant beam of sunlight called down at the aimed point (Orbital Ray style).
/// While it lasts it heals and speeds up allies standing in it and burns enemies.
/// Class/file name is kept so existing prefab and .meta references still resolve.
/// </summary>
public class ChariotOfTheSun : Ultimate
{
    internal override CastRule BotRule =>
        new CastRule(CastNeed.FightOrWounded, placeRange + radius, CastEffect.Healing | CastEffect.Damage, window: duration + windupTime + .25f);

    [Header("Placement")]
    [Tooltip("Max distance from the caster's aim at which the beam can land.")]
    public float placeRange = 30f;
    [Tooltip("Telegraph time before the beam lands. Ult charge is only spent when it lands.")]
    public float windupTime = 0.75f;
    [Tooltip("Surfaces the beam can land on. Empty = layer 'Ground', then everything hittable.")]
    public LayerMask placementMask;

    [Header("Sunbeam Zone")]
    public float radius = 6f;
    public float zoneHeight = 8f;      // how tall the damage/heal column is (so jumpers still count)
    public float duration = 8f;
    public float tickRate = 0.25f;

    [Header("Effects")]
    public int healPerTick = 15;       // 15 per 0.25s = 60 HP/s for allies
    public int damagePerTick = 8;      // set to 0 for a pure support beam
    [Tooltip("Movement speed multiplier for allies inside the beam.")]
    public float allySpeedBoost = 1.3f;

    [Header("Procedural Visuals (used when vfxPrefab is empty)")]
    public float beamHeight = 60f;
    public Color beamColor = new Color(1f, 0.85f, 0.4f, 0.6f);

    private bool _rayActive;
    private GameObject _beamRoot;
    private Transform _beamOuter, _beamCore;
    private readonly List<Material> _beamMaterials = new List<Material>();
    private readonly HashSet<Transform> _seen = new HashSet<Transform>();

    protected override void Activate()
    {
        StartCoroutine(OrbitalRayRoutine());
    }

    private IEnumerator OrbitalRayRoutine()
    {
        Vector3 target = ResolveTarget();

        // Telegraph. Charge is NOT spent yet, so cancelling the windup costs nothing.
        AbilityVfx.Ring(target + Vector3.up * 0.1f, AbilityVfx.Gold, radius, windupTime);
        yield return new WaitForSeconds(windupTime);

        if (playerStats != null) playerStats.ConsumeCharge(cost);

        _rayActive = true;
        _beamRoot = BuildBeam(target);

        GameObject owner = Owner;
        TeamMember myTeam = owner.GetComponent<TeamMember>();

        AbilityVfx.Burst(target + Vector3.up, AbilityVfx.Gold, 2f, 40);

        float elapsed = 0f;
        float nextTick = 0f;
        float nextRing = 0f;

        while (elapsed < duration)
        {
            if (Time.time >= nextTick)
            {
                nextTick = Time.time + tickRate;
                PulseZone(target, myTeam, owner);
            }

            if (Time.time >= nextRing)
            {
                nextRing = Time.time + 1f;
                AbilityVfx.Ring(target + Vector3.up * 0.1f, AbilityVfx.Gold, radius, 0.8f);
            }

            AnimateBeam(elapsed);
            elapsed += Time.deltaTime;
            yield return null;
        }

        EndRay();
        StartCooldown();
    }

    // ── Targeting ───────────────────────────────────────────────────────────────

    private Vector3 ResolveTarget()
    {
        Transform root = transform.root;
        Vector3 origin = playerCamera != null ? playerCamera.transform.position : root.position + Vector3.up * 1.5f;
        Vector3 dir = playerCamera != null
            ? playerCamera.transform.forward
            : (movementController != null ? movementController.GetAimDirection() : root.forward);

        int mask = placementMask.value != 0 ? placementMask.value : LayerMask.GetMask("Ground");
        if (mask == 0) mask = AbilityPhysics.HittableMask;

        if (Physics.Raycast(origin, dir, out RaycastHit hit, placeRange, mask, QueryTriggerInteraction.Ignore))
            return hit.point;

        // Aiming at the sky / far away: drop the beam on the ground at max range.
        Vector3 far = origin + dir * placeRange;
        if (Physics.Raycast(far + Vector3.up * 30f, Vector3.down, out hit, 120f, mask, QueryTriggerInteraction.Ignore))
            return hit.point;

        return root.position;
    }

    // ── Zone tick ───────────────────────────────────────────────────────────────

    private void PulseZone(Vector3 point, TeamMember myTeam, GameObject owner)
    {
        Collider[] cols = Physics.OverlapCapsule(
            point, point + Vector3.up * zoneHeight, radius,
            AbilityPhysics.HittableMask, QueryTriggerInteraction.Ignore);

        _seen.Clear();
        foreach (Collider col in cols)
        {
            Transform root = col.transform.root;
            if (!_seen.Add(root)) continue;

            IDamageable dmg = root.GetComponent<IDamageable>();
            if (dmg == null || dmg.IsDead) continue;
            if (!root.TryGetComponent<TeamMember>(out _)) continue;

            bool enemy = myTeam != null && myTeam.IsEnemy(root.gameObject);
            if (enemy)
            {
                if (damagePerTick > 0) Deal(dmg, damagePerTick);
            }
            else
            {
                WithSource(this, () => dmg.ApplyHeal(healPerTick, owner));

                // ApplySlow with a multiplier above 1 acts as a haste; re-applied every tick,
                // so it simply expires shortly after the ally leaves the beam.
                if (root.TryGetComponent<IMovementController>(out var move))
                    move.ApplySlow(allySpeedBoost, tickRate * 2f);
            }
        }
    }

    // ── Visuals ─────────────────────────────────────────────────────────────────

    private GameObject BuildBeam(Vector3 point)
    {
        if (vfxPrefab != null)
        {
            GameObject fx = Instantiate(vfxPrefab, point, Quaternion.identity);
            fx.transform.localScale = Vector3.one * (radius * 2f);
            return fx;
        }

        if (AbilityVfx.Suppressed || Application.isBatchMode) return null;   // no cost during RL training

        var root = new GameObject("SunBeam");
        root.transform.position = point;

        _beamOuter = MakeBeamCylinder(root.transform, "Outer", beamColor);
        Color core = Color.Lerp(beamColor, Color.white, 0.6f);
        core.a = Mathf.Min(1f, beamColor.a + 0.3f);
        _beamCore = MakeBeamCylinder(root.transform, "Core", core);

        AnimateBeam(0f);
        return root;
    }

    private Transform MakeBeamCylinder(Transform parent, string objName, Color color)
    {
        GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cyl.name = objName;
        Destroy(cyl.GetComponent<Collider>());
        cyl.transform.SetParent(parent, false);
        cyl.transform.localPosition = Vector3.up * (beamHeight * 0.5f);

        var rend = cyl.GetComponent<Renderer>();
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;

        Shader sh = Shader.Find("Legacy Shaders/Particles/Additive");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        if (sh != null)
        {
            var mat = new Material(sh);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            rend.sharedMaterial = mat;
            _beamMaterials.Add(mat);
        }
        return cyl.transform;
    }

    private void AnimateBeam(float elapsed)
    {
        if (_beamOuter == null) return;

        float grow = Mathf.Clamp01(elapsed / 0.2f);
        float fade = Mathf.Clamp01((duration - elapsed) / 0.5f);
        float s = Mathf.SmoothStep(0f, 1f, Mathf.Min(grow, fade));
        float pulse = 1f + 0.05f * Mathf.Sin(Time.time * 14f);
        float h = beamHeight * 0.5f;   // Unity's cylinder primitive is 2 m tall

        float outerW = radius * 2f * s * pulse;
        _beamOuter.localScale = new Vector3(outerW, h, outerW);

        if (_beamCore != null)
        {
            float coreW = radius * 0.8f * s * pulse;
            _beamCore.localScale = new Vector3(coreW, h, coreW);
        }
    }

    // ── Cleanup ─────────────────────────────────────────────────────────────────

    private void EndRay()
    {
        _rayActive = false;

        if (_beamRoot != null)
        {
            // Prefab VFX gets a moment to fade out on its own; procedural beam is removed immediately.
            Destroy(_beamRoot, _beamOuter == null ? 1f : 0f);
            _beamRoot = null;
        }

        foreach (var m in _beamMaterials)
            if (m != null) Destroy(m);
        _beamMaterials.Clear();
        _beamOuter = _beamCore = null;
    }

    // Stuns / interrupts can cancel the windup, but never a beam that has already landed.
    public override void Cancel()
    {
        if (_rayActive || !isExecuting) return;
        StopAllCoroutines();
        isExecuting = false;   // no cooldown: charge was never spent
    }

    private void OnDisable()
    {
        if (_rayActive || _beamRoot != null)
        {
            EndRay();
            isExecuting = false;
        }
    }

    private void OnDestroy()
    {
        EndRay();
    }
}