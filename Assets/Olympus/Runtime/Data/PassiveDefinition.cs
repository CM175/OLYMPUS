using UnityEngine;

namespace Olympus
{
    public enum Trait { Static, Frontal, Recovery, Swiftness }

    [CreateAssetMenu(menuName = "Olympus/Passive")]
    public sealed class PassiveDefinition : ScriptableObject
    {
        public string title, hint;
        public Trait trait;
        public float strength, radius, interval, minDot;
    }
}
