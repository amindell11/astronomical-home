using System;
using System.Collections.Generic;
using AI.Scanning;
using Combat;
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
    // ── Commands ──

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

        // Null keeps bank coupled to strafe. Positive banks left.
        internal float? bankInput;
    }

    /// <summary>Identifies a single weapon mount on a ship.</summary>
    public enum WeaponSlot
    {
        Primary,
        Secondary,
    }

    // ── Actuators (push targets) ──

    /// <summary>
    /// The piloting actuator: accepts a <see cref="FlightInput"/> and turns it into ship motion.
    /// Implemented by the movement system; injected into a <see cref="Flight"/> so it can drive
    /// the ship without holding a reference to the whole ship.
    /// </summary>
    public interface IThrusters
    {
        /// <summary>Sets the piloting command to apply on the next physics step.</summary>
        void Drive(in FlightInput cmd);
    }

    /// <summary>
    /// The weapons actuator: feeds trigger state to individual weapon slots. Implemented by the
    /// weapons system; injected into armed <see cref="Flight"/>s. The flight pushes a
    /// separate <see cref="WeaponCommand"/> per slot every step (including trigger-up steps —
    /// charge weapons fire on release).
    /// </summary>
    public interface IWeapons
    {
        /// <summary>Applies one step of trigger state to a single weapon slot.</summary>
        void Fire(WeaponSlot slot, in WeaponCommand cmd);
    }

    /// <summary>
    /// The jump actuator: asks to leave the sector, one request per press, never a held state.
    /// The sector decides whether a request commits (<see cref="Ship.JumpRequested"/>).
    /// </summary>
    public interface IJumpDrive
    {
        void RequestJump();
    }

    // ── Read contexts ──

    /// <summary>
    /// The read-only status of a ship that a <see cref="Flight"/> is given to learn its own
    /// situation. This is the entire surface a flight sees of the ship it drives — it replaces
    /// handing over the whole ship so flights cannot reach into unrelated systems.
    /// </summary>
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

    /// <summary>
    /// The read-only view of a ship's weapons that an armed <see cref="Flight"/> is given.
    /// Slot-keyed so the flight can reason about each weapon independently. Only supplied for
    /// ships that actually carry weapons (see <see cref="ShipControl.IsArmed"/>).
    /// </summary>
    public interface IWeaponContext
    {
        /// <summary>The weapon slots this ship has equipped.</summary>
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

        /// <summary>True while a mounted weapon pauses flight-assist auto-braking on released movement axes.</summary>
        bool AssistPaused => false;

        /// <summary>The mounted weapon component in the given slot, or null if empty.</summary>
        WeaponComponent Mount(WeaponSlot slot) => null;

        /// <summary>The firing solution helper for the given slot, or null if the slot is empty.</summary>
        Gunsight Sight(WeaponSlot slot);
    }

    /// <summary>
    /// The read-only view of a ship's weapons that the HUD is given — the UI-facing sibling of
    /// <see cref="IWeaponContext"/> (same backing object, separate surface, so flights never
    /// see display concerns and the UI never sees firing solutions). Slot-keyed; each slot's
    /// displayable state is its list of <see cref="IWeaponReadout"/> contracts.
    /// </summary>
    public interface IWeaponReadouts
    {
        /// <summary>The weapon slots this ship has equipped.</summary>
        IReadOnlyList<WeaponSlot> Slots { get; }

        /// <summary>Name shown on the slot's readout panel.</summary>
        string DisplayName(WeaponSlot slot);

        Sprite Icon(WeaponSlot slot);

        /// <summary>The slot's displayable state (heat, ammo, lock…), in display order.</summary>
        IReadOnlyList<IWeaponReadout> Readouts(WeaponSlot slot);
    }

    // ── Control bundle ──

    /// <summary>
    /// The bundle of narrow interfaces handed to a <see cref="Flight"/> at initialization:
    /// the read context plus the actuators it may drive. The weapon members are null for unarmed
    /// ships, so a peaceful flight never sees a weapons surface.
    /// </summary>
    public readonly struct ShipControl
    {
        /// <summary>Read-only status of the ship the flight drives.</summary>
        public readonly IShipStatus Ship;

        /// <summary>Thrust and yaw actuator.</summary>
        public readonly IThrusters Thrusters;

        /// <summary>Read-only view of the ship's weapons, or null if unarmed.</summary>
        public readonly IWeaponContext Weapons;

        /// <summary>Weapons actuator, or null if unarmed.</summary>
        public readonly IWeapons WeaponActuator;

        /// <summary>
        /// Root seed scope for this agent's decision RNGs — construction metadata assigned at spawn,
        /// reproducible across reconstructed episodes (unlike the ship's runtime <see cref="ShipId"/>).
        /// A flight splits it into per-consumer streams; a non-AI flight ignores it.
        /// </summary>
        public readonly SeedScope DecisionSeed;

        /// <summary>The ship's keystone kit, whose sight and contact state an AI flight reads; null when the ship has none.</summary>
        public readonly Keystone Keystone;

        /// <summary>Jump actuator; every ship supplies one.</summary>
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

        /// <summary>True when both the weapon context and actuator are present.</summary>
        public bool IsArmed => Weapons != null && WeaponActuator != null;
    }
}
