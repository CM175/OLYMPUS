using UnityEngine;

namespace Olympus
{
    /// <summary>One asset graph for both team drafts and match tuning.</summary>
    [CreateAssetMenu(menuName = "Olympus/Catalog")]
    public sealed class GameCatalog : ScriptableObject
    {
        public HeroDefinition[] heroes;
        public SynergyDefinition[] synergies;
        public float captureRadius = 6, captureTime = 6, scoreGoal = 600, timeLimit = 720, overtime = 60;
        public float respawn = 7, immunity = 2, passiveCharge = 0.8f, damageCharge = 0.04f, healCharge = 0.06f;
        public float waveCooldown = 5, waveRange = 18, waveWidth = 2.4f;
        public HeroDefinition Find(God god)
        {
            foreach (var h in heroes) if (h.god == god) return h;
            throw new System.ArgumentException("Missing god in catalog: " + god);
        }
    }
}
