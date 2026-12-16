using UnityEngine;

namespace Combat.Weapons
{
    /// <summary>
    /// Per-frame trigger and reload state for a <em>single</em> weapon slot, plus the target point a
    /// shot fired this step flies to, pushed to an <see cref="Ships.Command.IWeapons"/>. Carries raw
    /// input facts only — what the trigger is doing, whether a reload was asked for, and where it
    /// aims, not what it means. Flights always fill the target point; a left-default zero would
    /// send a self-steering charge to the world origin.
    /// The weapon interprets its own firing semantics (full-auto fires while held, semi-auto on each
    /// press, charge weapons accumulate while held and fire on release; see <see cref="WeaponComponent.HandleTrigger"/>). Weapons are commanded individually
    /// (one command per slot) rather than bundled, so the piloting and firing channels — and
    /// the weapons among themselves — stay independent.
    /// </summary>
    public struct WeaponCommand
    {
        /// <summary>True while the trigger is down this step.</summary>
        public bool held;

        /// <summary>True only on the step <see cref="held"/> rises, from a human or an AI flight alike.</summary>
        public bool pressed;

        /// <summary>True on a trigger-up the pilot never made: their controls went silent.</summary>
        public bool cutOff;

        /// <summary>True only on the step the pilot asks this slot's weapon to reload.</summary>
        public bool reload;

        /// <summary>Game-plane world point a shot fired this step flies to; straight-bolt weapons ignore it.</summary>
        public Vector3 targetPoint;
    }
}
