using UnityEngine;

namespace Olympus
{
    [CreateAssetMenu(menuName = "Olympus/Hero")]
    public sealed class HeroDefinition : ScriptableObject
    {
        public God god;
        public Role role;
        public bool playable;
        [Min(1)] public float health = 250;
        [Min(1)] public float speed = 6;
        public WeaponDefinition weapon;
        public AbilityDefinition[] abilities;
        public PassiveDefinition passive;
        public UltimateDefinition ultimate;
        public Loadout cosmetics;
        [Tooltip("Only used by the optional synergy drill for unfinished heroes.")]
        public HeroDefinition practiceKit;
        public HeroDefinition Kit => playable ? this : practiceKit;

        public AttackDefinition At(ActionSlot slot)
        {
            if (slot == ActionSlot.Primary) return weapon;
            if (slot == ActionSlot.Ultimate) return ultimate;
            int index = (int)slot - 1;
            return index >= 0 && index < abilities.Length ? abilities[index] : null;
        }
    }

    /// <summary>Optional presentation identifiers, excluded from all simulation modifiers.</summary>
    [System.Serializable]
    public sealed class Loadout
    {
        public string skin, emote, voiceLine, banner;
    }
}
