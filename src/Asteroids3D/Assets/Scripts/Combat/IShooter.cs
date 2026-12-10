using Ships;
using UnityEngine;
using Ships.Registry;
using Ships.Presentation;

namespace Combat
{
    /// <summary>Entity that fired a shot: origin identity for self-hit checks plus velocity inheritance.</summary>
    public interface IShooter
    {
        GameObject gameObject { get; }

        Transform transform { get; }

        Vector3 Velocity { get; }

        /// <summary>Self-hit identity anchor: the entity's rigidbody, immune to hierarchy above it.</summary>
        Rigidbody Body { get; }

        /// <summary>Damage-attribution identity; <see cref="ShipId.Invalid"/> for non-ship shooters.</summary>
        ShipId Id { get; }

        /// <summary>Multiplier on every hit this shooter's shots deal, read as each shot leaves.</summary>
        float ShotDamageScale => 1f;

        /// <summary>Multiplier on how fast this shooter's weapons reload and cool, read each frame.</summary>
        float RecoveryScale => 1f;

        /// <summary>The word each of this shooter's shots pops where it hits, read as each shot leaves; null for none.</summary>
        Word? ShotWord => null;

        bool UsesAimTrim => false;

        float AimTrimShipRadius => 0f;
    }
}
