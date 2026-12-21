using UnityEngine;

namespace Olympus
{
    [CreateAssetMenu(menuName = "Olympus/Synergy")]
    public sealed class SynergyDefinition : ScriptableObject, ISynergyRule
    {
        public string title;
        public God first, second;
        public PairEffect effect;
        public float strength, defense;
        public God A => first;
        public God B => second;
        public PairEffect Effect => effect;
        public float Strength => strength;
        public float Defense => defense;
    }
}
