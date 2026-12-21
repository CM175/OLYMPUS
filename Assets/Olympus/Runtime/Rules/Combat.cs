using System;

namespace Olympus
{
    /// <summary>Only the strongest remaining barrier survives. Healing never restores barriers.</summary>
    public sealed class Vitality : IHealthDamageable
    {
        public float Max { get; }
        public float Health { get; private set; }
        public float Barrier { get; private set; }
        public bool Alive => Health > 0;
        readonly float frontalBlock, frontalCos;
        double barrierSeconds;

        public Vitality(float max, float block = 0, float minDot = 0.5f)
        {
            if (max <= 0) throw new ArgumentOutOfRangeException(nameof(max));
            Max = max; frontalBlock = Clamp(block, 0, 1); frontalCos = minDot;
            Reset();
        }
        public void Reset() { Health = Max; Barrier = 0; barrierSeconds = 0; }
        public void Tick(float dt)
        {
            barrierSeconds -= Math.Max(dt, 0);
            if (barrierSeconds <= 0.000001) Barrier = 0;
        }
        public void Protect(float hp, float seconds)
        {
            if (!Alive || hp < Barrier || hp <= 0 || seconds <= 0) return;
            Barrier = hp; barrierSeconds = seconds;
        }
        public float Damage(Hit hit)
        {
            if (!Alive || hit.Power <= 0 || hit.Multiplier <= 0) return 0;
            float amount = hit.Power * hit.Multiplier * (hit.Facing >= frontalCos ? 1 - frontalBlock : 1);
            float absorbed = Math.Min(amount, Barrier);
            Barrier -= absorbed;
            float lost = Math.Min(Health, amount - absorbed);
            Health -= lost;
            if (!Alive) Barrier = 0;
            return lost + absorbed;
        }
        public float Heal(float amount)
        {
            if (!Alive) return 0;
            float applied = Clamp(amount, 0, Max - Health);
            Health += applied;
            return applied;
        }
        static float Clamp(float x, float min, float max) => Math.Max(min, Math.Min(max, x));
    }

    /// <summary>Timed, non-stacking effects. Fury cleanses and prevents control, not damage.</summary>
    public sealed class Effects
    {
        readonly float[] time = new float[(int)Status.Count];
        readonly float[] amount = new float[(int)Status.Count];
        public bool Has(Status id) => time[(int)id] > 0;
        public float Value(Status id) => Has(id) ? amount[(int)id] : 0;
        public float Left(Status id) => time[(int)id];
        public void Clear() => Array.Clear(time, 0, time.Length);
        public void Remove(Status id) => time[(int)id] = 0;
        public void Grant(Status id, float duration, float strength = 0)
        {
            if (duration <= 0 || (id == Status.Stun && Has(Status.Fury))) return;
            if (id == Status.Fury) Remove(Status.Stun);
            int i = (int)id;
            time[i] = Math.Max(time[i], duration);
            amount[i] = strength;
        }
        public void Tick(float dt)
        {
            for (int i = 0; i < time.Length; i++) time[i] = Math.Max(0, time[i] - dt);
        }
    }

    /// <summary>Serial recharge carries unused time across charges, never across a full bank.</summary>
    public sealed class AbilityState : IAbility
    {
        public int Charges { get; private set; }
        public int Capacity { get; }
        public float Period { get; }
        public float Remaining => (float)left;
        public float Energy { get; private set; }
        public bool IsUltimate { get; }
        public AbilityPhase Phase => IsUltimate && Energy < 100 ? AbilityPhase.Charging :
            Charges == 0 ? AbilityPhase.Empty : Charges < Capacity ? AbilityPhase.Recovering : AbilityPhase.Ready;
        public bool Ready => Phase == AbilityPhase.Ready || Phase == AbilityPhase.Recovering;
        double left;
        public AbilityState(float cooldown, int capacity = 1, bool ultimate = false)
        {
            if (capacity < 1 || cooldown <= 0) throw new ArgumentOutOfRangeException();
            Period = cooldown; Charges = Capacity = capacity; IsUltimate = ultimate;
        }
        public void Charge(float amount)
        {
            if (IsUltimate && amount > 0) Energy = Math.Min(100, Energy + amount);
        }
        public void ResetCharges() { left = 0; Charges = Capacity; }
        public void Tick(float seconds, float rate = 1)
        {
            if (Charges == Capacity || seconds <= 0 || rate <= 0) return;
            left -= (double)seconds * rate;
            while (left <= 0.000001 && Charges < Capacity)
            {
                Charges++;
                left = Charges == Capacity ? 0 : left + Period;
            }
        }
        public bool TrySpend()
        {
            if (!Ready) return false;
            if (Charges-- == Capacity) left = Period;
            if (IsUltimate) Energy = 0;
            return true;
        }
    }
}
