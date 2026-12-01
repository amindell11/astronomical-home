using Ships.Registry;
using UnityEngine;

namespace Ships.Keystones
{
    /// <summary>One collision as the ship hands it to its kit.</summary>
    public readonly struct KeystoneContact
    {
        public readonly ShipId Self;
        public readonly float SelfMass;
        public readonly Vector3 SelfVelocity;
        // Hull contacts queue their mutual impulse before physics updates either body's velocity.
        public readonly Vector3 SelfCollisionDelta;
        public readonly Collider Other;
        public readonly Rigidbody OtherBody;
        public readonly Vector3 Point;

        /// <summary>How square the hit is: 1 head-on along the contact normal, 0 grazing.</summary>
        public readonly float ClosingFraction;

        /// <summary>Speed of the collision: the bodies' relative speed at contact.</summary>
        public readonly float RelativeSpeed;

        public KeystoneContact(ShipId self, float selfMass, Vector3 selfVelocity, Collider other, Rigidbody otherBody,
            Vector3 point, float closingFraction, float relativeSpeed, Vector3 selfCollisionDelta = default)
        {
            Self = self;
            SelfMass = selfMass;
            SelfVelocity = selfVelocity;
            SelfCollisionDelta = selfCollisionDelta;
            Other = other;
            OtherBody = otherBody;
            Point = point;
            ClosingFraction = closingFraction;
            RelativeSpeed = relativeSpeed;
        }
    }
}
