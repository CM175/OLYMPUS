using System.Collections.Generic;

namespace Olympus
{
    public struct Modifiers
    {
        public float DamageBonus, Reduction, PrecisionBonus, WaveDamage;
    }

    /// <summary>Rebuild on lineup changes. Identical pairs never stack or cross teams.</summary>
    public sealed class SynergyResolver
    {
        readonly IReadOnlyList<ISynergyRule> rules;
        readonly Dictionary<(Team, PairEffect), ISynergyRule> active =
            new Dictionary<(Team, PairEffect), ISynergyRule>();
        readonly HashSet<(Team, God)> living = new HashSet<(Team, God)>();
        readonly EventBus bus;

        public SynergyResolver(IReadOnlyList<ISynergyRule> rules, EventBus bus)
        { this.rules = rules; this.bus = bus; }
        public void Resolve(IReadOnlyList<ISynergyContributor> lineup)
        {
            living.Clear();
            for (int i = 0; i < lineup.Count; i++)
                if (lineup[i].Alive) living.Add((lineup[i].Team, lineup[i].God));
            for (int i = 0; i < rules.Count; i++)
            {
                Evaluate(Team.Azure, rules[i]);
                Evaluate(Team.Ember, rules[i]);
            }
        }
        void Evaluate(Team team, ISynergyRule rule)
        {
            var key = (team, rule.Effect);
            bool enabled = living.Contains((team, rule.A)) && living.Contains((team, rule.B));
            if (enabled == active.ContainsKey(key)) return;
            if (enabled) active.Add(key, rule);
            else active.Remove(key);
            bus.Publish(new PairChanged(team, rule.Effect, enabled));
        }
        public bool Active(Team team, PairEffect effect) => active.ContainsKey((team, effect));
        public Modifiers For(Team team, God god)
        {
            var m = new Modifiers();
            if (active.TryGetValue((team, PairEffect.WarStrategy), out var war))
            { m.DamageBonus = war.Strength; m.Reduction = war.Defense; }
            if (active.TryGetValue((team, PairEffect.TwinHunt), out var hunt) && Member(hunt, god))
                m.PrecisionBonus = hunt.Strength;
            if (active.TryGetValue((team, PairEffect.StormTsunami), out var wave) && Member(wave, god))
                m.WaveDamage = wave.Strength;
            return m;
        }
        static bool Member(ISynergyRule rule, God god) => god == rule.A || god == rule.B;
    }
}
