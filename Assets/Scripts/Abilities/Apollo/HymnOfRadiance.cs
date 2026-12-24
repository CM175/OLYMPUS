using System.Collections.Generic;
using UnityEngine;

public class HymnOfRadiance : Ability
{
    internal override CastRule BotRule =>
        new CastRule(CastNeed.Wounded, burstRadius, CastEffect.Healing, window: healOrDamageDuration + .3f);

    public float burstRadius = 8f;
    public int healAmount = 50;
    public float healOrDamageDuration = 1.5f;
    private readonly HashSet<Transform> _seen = new();

    protected override void Activate()
    {
        GameObject owner = Owner;
        Vector3 origin = owner.transform.position;
        var myTeam = owner.GetComponent<TeamMember>();

        _seen.Clear();
        foreach (var target in AbilityPhysics.OverlapSphere(origin, burstRadius))
        {
            Transform targetRoot = target.transform.root;
            if (!_seen.Add(targetRoot) || myTeam == null ||
                !targetRoot.TryGetComponent<TeamMember>(out var team) || team.team != myTeam.team || team.Arena != myTeam.Arena) continue;

            var health = targetRoot.GetComponent<IDamageable>();
            if (health != null)
                WithSource(this, () => health.HealOverTime(healAmount, healOrDamageDuration, owner));
        }

        if (vfxPrefab != null)
        {
            Instantiate(vfxPrefab, origin, Quaternion.identity);
        }
        else
        {
            AbilityVfx.Ring(origin + Vector3.up * 0.1f, AbilityVfx.Gold, burstRadius, 0.55f);
            AbilityVfx.Burst(origin + Vector3.up, AbilityVfx.Gold, 1.8f, 36);
        }

        StartCooldown();
    }
}
