using UnityEngine;

namespace Olympus
{
    /// <summary>Scene references authored by the blockout tool. Local +Z runs from Azure to Ember.</summary>
    public sealed class ArenaLayout : MonoBehaviour
    {
        public GameCatalog catalog;
        public Transform[] spawns;
        public Transform point;
        public Camera eyes;
        public Material gold, marble, night, azure, ember, glow, cyan, coral, green;
    }
}
