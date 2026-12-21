using UnityEngine;

namespace Olympus
{
    public enum Effect { Bolt, Thrust, Wisdom, Daggers, Charge, Barrier, Storm, Spear, Bash,
                         Rally, Fury, Protect, Heal, Strategy, Blink, Backstab, Veil }
    public enum Sound { Thunder, Magic, Metal, Roar, Wind, Heal, Capture }

    /// <summary>Shared payload. Power is HP or a fractional bonus, radius is in metres.</summary>
    public abstract class AttackDefinition : ScriptableObject
    {
        public string title, hint;
        public Effect effect;
        public Sound sound;
        [Min(0.01f)] public float cooldown = 1;
        [Min(1)] public int charges = 1;
        [Min(0)] public float power, range, radius, duration, projectileSpeed;
        [Tooltip("Secondary strength, e.g. rear multiplier or pulse interval.")]
        public float secondary;
    }
}
