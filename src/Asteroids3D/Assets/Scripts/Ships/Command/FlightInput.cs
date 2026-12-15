using Combat.Weapons;
using UnityEngine;

namespace Ships.Command
{
    /// <summary>
    /// Per-frame piloting command issued by a <see cref="Flight"/> and pushed to an
    /// <see cref="IThrusters"/>. All values are in the canonical ship reference frame (XY plane).
    /// Holds only movement — firing lives in <see cref="WeaponCommand"/>.
    /// </summary>
    public struct FlightInput
    {
        /// <summary>Normalized forward (+) / reverse (–) thrust input in the range [-1, 1].</summary>
        public float thrust;

        /// <summary>Normalized strafe input in the range [-1, 1]. Positive is ship-right.</summary>
        public float strafe;

        /// <summary>Presses the keystone when positive, in [0, 1]. Default 0.</summary>
        public float keystone;

        /// <summary>Desired yaw rate input in the range [-1, 1].</summary>
        public float yawTorque;

        /// <summary>Where the pilot points the keystone, as a plane point; null aims straight ahead.</summary>
        public Vector2? abilityTarget;

        // Scale on forwardForce for the omni-directional space brake; 0 disables it.
        internal float spaceBrakeForceScale;

        internal bool fullLateralThrust;
    }
}
