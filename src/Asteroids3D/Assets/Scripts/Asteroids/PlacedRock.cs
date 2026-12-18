using UnityEngine;

namespace Asteroids
{
    [SelectionBase]
    [DisallowMultipleComponent]
    public sealed class PlacedRock : MonoBehaviour
    {
        [HideInInspector]
        [Tooltip("Zero-based mesh index in the sector's asteroid spawn settings. The same entry supplies the streamed mesh, collider and mass.")]
        public int meshIndex;

        [HideInInspector]
        [Tooltip("Stationary starts at rest and can be moved or broken. Loose starts drifting and spinning. Fixed remains solid and indestructible.")]
        public RockMotion motion;
    }
}
