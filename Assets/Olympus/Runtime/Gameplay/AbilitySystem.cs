using UnityEngine;

namespace Olympus
{
    /// <summary>Dispatches shared effect definitions. Invalid targets consume no resources.</summary>
    public sealed class AbilitySystem : IAbilityCaster
    {
        readonly HeroController hero;
        readonly AbilityState[] states = new AbilityState[5];
        public AbilityState this[ActionSlot slot] => states[(int)slot];
        public AbilityState Ultimate => this[ActionSlot.Ultimate];
        AttackDefinition bash;
        float staticClock;

        public AbilitySystem(HeroController owner)
        {
            hero = owner;
            for (int i = 0; i < states.Length; i++)
            {
                var skill = hero.Kit.At((ActionSlot)i);
                if (skill) states[i] = new AbilityState(skill.cooldown, skill.charges, i == (int)ActionSlot.Ultimate);
            }
        }
        public void Reset()
        {
            foreach (var clock in states) clock?.ResetCharges();
            bash = null;
            staticClock = hero.Kit.passive.interval;
        }
        public void Tick(Battle battle, float dt)
        {
            float haste = battle.Haste(hero);
            for (int i = 0; i < states.Length; i++)
                states[i]?.Tick(dt, i >= 1 && i <= 3 ? haste : 1);
            Ultimate.Charge(dt * battle.Config.passiveCharge);
            var p = hero.Kit.passive;
            if (p.trait == Trait.Static && (staticClock -= dt) <= 0)
            {
                staticClock += Mathf.Max(.05f, p.interval);
                battle.Area(hero, hero.Center, p.radius, p.strength, Sound.Thunder);
            }
        }

        public bool Cast(ActionSlot slot, Intent cmd, Battle battle)
        {
            var clock = this[slot];
            if (!hero.Alive || clock == null || !clock.Ready) return false;
            var a = hero.Kit.At(slot);
            if (hero.Effects.Has(Status.Stun) && a.effect != Effect.Fury) return false;
            HeroController target = null;
            if (a.effect == Effect.Heal || a.effect == Effect.Protect)
            {
                target = battle.FindAlly(hero, a);
                if (target == null) return false;
            }
            if (a.effect == Effect.Backstab)
            {
                target = battle.Trace(hero, hero.Eye, hero.Aim, a.range, a.radius, out _);
                if (target == null) return false;
            }
            if (!clock.TrySpend()) return false;
            hero.Effects.Remove(Status.Spawn);
            Vector3 at = target == null ? hero.Eye : target.Center;
            switch (a.effect)
            {
                case Effect.Bolt: case Effect.Spear: case Effect.Daggers:
                    battle.Fire(hero, a);
                    break;
                case Effect.Thrust: case Effect.Wisdom:
                    target = battle.Trace(hero, hero.Eye, hero.Aim, a.range, a.radius, out at);
                    if (target != null) battle.Hit(hero, target, a.power, at, a.sound, a.effect == Effect.Wisdom);
                    break;
                case Effect.Charge:
                    hero.Motor.Rush(hero.Forward, a.range, a.duration, a.secondary);
                    break;
                case Effect.Barrier:
                    hero.Life.Protect(a.power, a.duration);
                    break;
                case Effect.Storm:
                    at = battle.PlaceStorm(hero, a);
                    break;
                case Effect.Bash:
                    bash = a;
                    hero.Motor.Rush(hero.Forward, a.range, a.duration, 0);
                    break;
                case Effect.Rally:
                    hero.Effects.Grant(Status.Rally, a.duration, a.power);
                    break;
                case Effect.Fury:
                    hero.Effects.Grant(Status.Fury, a.duration, a.power);
                    break;
                case Effect.Protect:
                    target.Life.Protect(a.power, a.duration);
                    break;
                case Effect.Heal:
                    battle.Heal(hero, target, a.power);
                    break;
                case Effect.Strategy:
                    foreach (var ally in battle.Heroes)
                        if (ally.Team == hero.Team && ally.Alive)
                            ally.Effects.Grant(Status.Strategy, a.duration, a.power);
                    break;
                case Effect.Blink:
                    hero.Motor.Rush(cmd.Move.sqrMagnitude > .01f ? cmd.Move : hero.Forward, a.range, 0, 0);
                    break;
                case Effect.Backstab:
                    bool behind = Battle.Facing(target, hero.Position) < -.25f;
                    battle.Hit(hero, target, a.power * (behind ? a.secondary : 1), at, a.sound);
                    break;
                case Effect.Veil:
                    hero.Effects.Grant(Status.Veil, a.duration, a.power);
                    break;
            }
            if (slot == ActionSlot.Primary) battle.TryWave(hero);
            if (slot == ActionSlot.Primary || a.effect == Effect.Backstab) hero.Effects.Remove(Status.Veil);
            battle.Bus.Publish(new CombatCue(CueKind.Cast, hero, target, at, a.sound, 0, a));
            return true;
        }

        public void ResolveBash(Battle battle)
        {
            if (bash == null) return;
            if (hero.Effects.Has(Status.Stun)) { bash = null; return; }
            var victim = battle.Trace(hero, hero.Center, hero.Forward, .9f, bash.radius, out var at);
            if (victim != null)
            {
                if (battle.Hit(hero, victim, bash.power, at, bash.sound) > 0)
                    victim.Effects.Grant(Status.Stun, bash.secondary);
                hero.Motor.CancelDash();
            }
            if (!hero.Motor.Dashing) bash = null;
        }
    }
}
