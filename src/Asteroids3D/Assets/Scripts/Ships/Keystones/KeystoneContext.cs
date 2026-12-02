using Movement;
using UnityEngine;

namespace Ships.Keystones
{
    /// <summary>What a kit's sight sees on one tick: its own ship and where the navigator's plan ends.</summary>
    public readonly struct KeystoneContext
    {
        public readonly Kinematics Self;

        /// <summary>Where the navigator's current plan ends, or null with no plan.</summary>
        public readonly Vector2? Destination;

        public KeystoneContext(in Kinematics self, Vector2? destination)
        {
            Self = self;
            Destination = destination;
        }
    }
}
