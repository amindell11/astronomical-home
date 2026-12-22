using System;
using UnityEngine;

namespace Substrate.Sectors.Elements
{
    /// <summary>
    /// Respawn rule authored beside the spawn or adopt that creates a ship: it revives at a random point within
    /// <see cref="radius"/> of its spawn position plus <see cref="point"/>. <see cref="Respawn.Wire"/> applies it.
    /// </summary>
    [Serializable]
    public struct RespawnPolicy
    {
        public enum Origin
        {
            /// <summary>No respawn (ship is not revived on death).</summary>
            None,
            /// <summary>Revive at the producer's spawn position offset by <see cref="point"/>.</summary>
            FixedPoint,
        }

        [Tooltip("None disables respawn. FixedPoint revives at the producer's spawn spot + 'point'.")]
        public Origin origin;

        [Tooltip("Plane-space offset from the producer's spawn position (zero = revive where it started).")]
        public Vector2 point;

        [Tooltip("Random radius (plane units) around the resolved anchor.")]
        public float radius;

        [Tooltip("Delay in seconds before the ship revives after death.")]
        public float delay;

        public bool Enabled => origin != Origin.None;
    }
}
