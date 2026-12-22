using System;
using System.Collections.Generic;
using AI.Scanning;
using Combat.Targeting;
using Combat.Tethers;
using Combat.Weapons;
using Movement;
using UnityEngine;
using Ships.Keystones;
using Ships.Registry;
using Utils;

namespace Ships.Command
{
    public enum WeaponSlot
    {
        Primary,
        Secondary,
    }

    public interface IThrusters
    {
        /// <summary>Sets the piloting command to apply on the next physics step.</summary>
        void Drive(in FlightInput cmd);
    }

    public interface IWeapons
    {
        /// <summary>Called for every slot on every step, trigger up included: charge weapons fire on release.</summary>
        void Fire(WeaponSlot slot, in WeaponCommand cmd);
    }

    public interface IJumpDrive
    {
        /// <summary>One request per press, never held; the sector decides whether it commits.</summary>
        void RequestJump();
    }

    /// <summary>All a <see cref="Flight"/> sees of the ship it drives.</summary>
    public interface IShipStatus
    {
        ShipId Id { get; }
        Transform Transform { get; }
        Kinematics Kinematics { get; }
        Dynamics Dynamics { get; }
        float HealthPct { get; }
        float ShieldPct { get; }
        bool BoostAvailable { get; }

        /// <summary>Whether status effects currently allow activating the keystone (not stunned, suppressed, or stalled).</summary>
        bool CanKeystone => true;

        /// <summary>Whether a keystone press now does something; a kit may take one on cooldown.</summary>
        bool KeystoneTakesPress => BoostAvailable;

        /// <summary>Whether the keystone holds open a window for a follow-up press.</summary>
        bool KeystoneFollowUpOpen => false;

        /// <summary>Presses one full keystone cooldown buys.</summary>
        int KeystoneCharges => 1;
        float BoostCooldownRemaining { get; }
        /// <summary>Fraction of the boost cooldown still to run (0 = ready).</summary>
        float BoostCooldownPct { get; }
        float MaxSpeed { get; }
        float MaxYawRate { get; }
        IReadOnlyList<ITrackingMissile> TrackingMissiles { get; }
        IReadOnlyList<Tether> LiveTethers => Array.Empty<Tether>();
    }

    /// <summary>All an armed <see cref="Flight"/> sees of its ship's weapons.</summary>
    public interface IWeaponContext
    {
        IReadOnlyList<WeaponSlot> Slots { get; }

        /// <summary>The slot an AI aims, ranges and holds by: the weapon slot, or the ordnance slot on an ordnance-only ship.</summary>
        WeaponSlot AimSlot => Slots.Count == 1 && Slots[0] == WeaponSlot.Secondary ? WeaponSlot.Secondary : WeaponSlot.Primary;

        /// <summary>Muzzle speed of the slot's projectile (for AI intercept lead). 0 = hitscan/no lead.</summary>
        float ProjectileSpeed(WeaponSlot slot);

        /// <summary>Where an AI gunner aims the slot's weapon at a target, by the weapon's own flight (<see cref="WeaponComponent.AimPoint"/>).</summary>
        Vector2 AimPoint(WeaponSlot slot, in Kinematics shooter, Vector2 targetPos, Vector2 targetVel);

        /// <summary>The distance the slot's weapon asks an AI pilot to hold from its target; null when it declares none.</summary>
        float? HoldRange(WeaponSlot slot);

        /// <summary>Writes the circles the slot's weapon asks an AI pilot to keep out of right now; returns how many it wrote.</summary>
        int KeepOutCircles(WeaponSlot slot, Span<DetectedObstacle.PlaneCircle> circles);

        /// <summary>Whether the weapons controller and ship status currently permit firing.</summary>
        bool CanFire => true;

        /// <summary>Null on an empty slot.</summary>
        WeaponComponent Mount(WeaponSlot slot) => null;

        /// <summary>Null on an empty slot.</summary>
        Gunsight Sight(WeaponSlot slot);
    }

    /// <summary>All the HUD sees of a ship's weapons.</summary>
    public interface IWeaponReadouts
    {
        IReadOnlyList<WeaponSlot> Slots { get; }

        string DisplayName(WeaponSlot slot);

        Sprite Icon(WeaponSlot slot);

        /// <summary>In display order.</summary>
        IReadOnlyList<IWeaponReadout> Readouts(WeaponSlot slot);
    }

    /// <summary>What a <see cref="Flight"/> reads and drives. Both weapon members are null on an unarmed ship.</summary>
    public readonly struct ShipControl
    {
        public readonly IShipStatus Ship;
        public readonly IThrusters Thrusters;
        public readonly IWeaponContext Weapons;
        public readonly IWeapons WeaponActuator;

        /// <summary>Root of the flight's decision randomness; a rebuilt episode hands each spawn the same one.</summary>
        public readonly SeedScope DecisionSeed;

        /// <summary>Null when the ship has none.</summary>
        public readonly Keystone Keystone;

        public readonly IJumpDrive Jump;

        public ShipControl(IShipStatus ship, IThrusters thrusters, SeedScope decisionSeed,
            IWeaponContext weapons = null, IWeapons weaponActuator = null, Keystone keystone = null,
            IJumpDrive jump = null)
        {
            Ship = ship;
            Thrusters = thrusters;
            DecisionSeed = decisionSeed;
            Weapons = weapons;
            WeaponActuator = weaponActuator;
            Keystone = keystone;
            Jump = jump;
        }

        public bool IsArmed => Weapons != null && WeaponActuator != null;
    }
}
