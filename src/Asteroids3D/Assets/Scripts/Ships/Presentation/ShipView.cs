using System;
using Combat.Targeting;
using Ships.Command;
using Ships.Damage;
using Ships.Movement;
using Ships.Status;
using UnityEngine;

namespace Ships.Presentation
{
    /// <summary>
    /// All a ship's visual rig sees of the ship. A binder with no ship, such as the hangar preview,
    /// leaves what it lacks null.
    /// </summary>
    public readonly struct ShipView
    {
        public readonly Transform Root;
        public readonly IDamageEvents Damage;
        public readonly Func<FlightInput> Command;
        public readonly LockChannel Lock;
        public readonly bool IsPlayer;
        public readonly Rigidbody Body;

        /// <summary>Null reads as never live.</summary>
        public readonly Func<bool> KeystoneLive;

        /// <summary>The thrust applied on the last physics step.</summary>
        public readonly Func<AppliedThrust> Thrust;

        public readonly Func<Posture> Posture;
        public readonly StatusEffects Status;
        public readonly CollisionChannel Collisions;

        public ShipView(Transform root, IDamageEvents damage, Func<FlightInput> command, LockChannel @lock, bool isPlayer,
            Rigidbody body = null, Func<bool> keystoneLive = null, Func<AppliedThrust> thrust = null,
            StatusEffects status = null, CollisionChannel collisions = null, Func<Posture> posture = null)
        {
            Root = root;
            Damage = damage;
            Command = command;
            Lock = @lock;
            IsPlayer = isPlayer;
            Body = body;
            KeystoneLive = keystoneLive;
            Thrust = thrust;
            Status = status;
            Collisions = collisions;
            Posture = posture;
        }
    }
}
