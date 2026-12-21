using System;
using System.Collections.Generic;

namespace Olympus
{
    public enum Team { None, Azure, Ember }
    public enum Role { Vanguard, Striker, Mystic, Trickster }
    public enum God { Zeus, Achilles, Athena, Hermes, Poseidon, Artemis, Apollo, Ares,
                      Hercules, Perseus, Odysseus, Medusa, Minotaur, Hecate }
    public enum PairEffect { StormTsunami, WarStrategy, TwinHunt }
    public enum MatchPhase { Running, Overtime, Complete }
    public enum ActionSlot { Primary, First, Second, Third, Ultimate }
    public enum AbilityPhase { Ready, Recovering, Empty, Charging }
    public enum Status { Rally, Fury, Veil, Stun, Spawn, Strategy, Count }

    /// <summary>Positive damage after attacker bonuses. Facing is the defender-to-source dot.</summary>
    public readonly struct Hit
    {
        public readonly float Power, Facing, Multiplier;
        public Hit(float power, float facing, float multiplier = 1)
        { Power = power; Facing = facing; Multiplier = multiplier; }
    }

    public interface IDamageable { float Damage(Hit hit); }
    public interface IHealable { float Heal(float amount); }
    public interface IHealthDamageable : IDamageable, IHealable
    {
        bool Alive { get; }
        float Health { get; }
        float Barrier { get; }
        void Protect(float hp, float seconds);
    }
    public interface IAbility
    {
        int Charges { get; }
        AbilityPhase Phase { get; }
        void Tick(float seconds, float rate);
        bool TrySpend();
    }
    public interface ISynergyContributor
    {
        Team Team { get; }
        God God { get; }
        bool Alive { get; }
    }
    public interface ISynergyRule
    {
        God A { get; }
        God B { get; }
        PairEffect Effect { get; }
        float Strength { get; }
        float Defense { get; }
    }
    public interface IGameModeObjective
    {
        Team Owner { get; }
        bool Contested { get; }
        float Progress { get; }
        void Tick(float seconds, int azure, int ember);
    }
    public readonly struct MatchChanged
    {
        public readonly MatchPhase Phase;
        public readonly Team Owner, Winner;
        public readonly bool Contested;
        public MatchChanged(TempleMatch match)
        { Phase = match.Phase; Owner = match.Owner; Winner = match.Winner; Contested = match.Contested; }
    }
    public readonly struct PairChanged
    {
        public readonly Team Team;
        public readonly PairEffect Effect;
        public readonly bool Active;
        public PairChanged(Team team, PairEffect effect, bool active)
        { Team = team; Effect = effect; Active = active; }
    }

    /// <summary>One typed bus per match. Disposing a subscription is safe during dispatch.</summary>
    public sealed class EventBus
    {
        readonly Dictionary<Type, Delegate> listeners = new Dictionary<Type, Delegate>();
        public IDisposable Listen<T>(Action<T> callback)
        {
            Type key = typeof(T);
            listeners.TryGetValue(key, out var existing);
            listeners[key] = Delegate.Combine(existing, callback);
            return new Subscription(() => listeners[key] = Delegate.Remove(listeners[key], callback));
        }
        public void Publish<T>(T value)
        {
            if (listeners.TryGetValue(typeof(T), out var existing))
                ((Action<T>)existing)?.Invoke(value);
        }
        sealed class Subscription : IDisposable
        {
            Action close;
            public Subscription(Action close) { this.close = close; }
            public void Dispose() { close?.Invoke(); close = null; }
        }
    }
}
