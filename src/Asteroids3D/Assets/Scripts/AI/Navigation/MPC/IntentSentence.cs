using System.Runtime.InteropServices;
namespace AI.Navigation.MPC
{
    /// <summary>Which anchor frame the POS slot's offset lives in: position (world axes), facing, or velocity direction.</summary>
    public enum ReferentFrame
    {
        Position = 0,
        Facing = 1,
        Velocity = 2,
    }

    /// <summary>AIM sentence slot: signed-weight facing offset around the anchor's intercept (sign pins: doc/Glossary.md → anchored intent).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct AimSlot
    {
        public bool armed;
        public float offsetRad;    // CCW offset from the intercept yaw
        public float weight;       // Signed authority × the config's wFacing ceiling
    }

    /// <summary>POS sentence slot: a point at polar offset (r, θ) in the anchor's chosen frame; the setpoint makes it a hold-ring (0 = at the point).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PosSlot
    {
        public bool armed;
        public float offsetR;         // Meters from the anchor along θ
        public float offsetThetaRad;  // CCW from the frame's forward
        public float setpoint;        // Ring radius around the resolved point
        public float weight;          // Signed authority × the config's wPos ceiling
        public ReferentFrame frame;
    }

    /// <summary>
    /// Per-decision scales on the squad cost. Inactive (the default) preserves the authored cost.
    /// Formation scales ring and neighbor terms together; exposure and cover have independent weights.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SquadMod
    {
        public byte active;
        public float ringScale;
        public float formationScale;
        public float exposeScale;
        public float coverScale;
        public float coverBonus;

        internal readonly float EffectiveRingScale => active != 0 && ringScale > 0f ? ringScale : 1f;

        public static SquadMod Press => new()
        {
            active = 1,
            ringScale = 0.72f,
            formationScale = 1f,
            exposeScale = 0.5f,
            coverScale = 0.35f,
            coverBonus = 0f,
        };

        public static SquadMod LastStand => new()
        {
            active = 1,
            ringScale = 0.42f,
            formationScale = 0.65f,
            exposeScale = 0f,
            coverScale = 0f,
            coverBonus = 0f,
        };

        public static SquadMod Withdraw => new()
        {
            active = 1,
            ringScale = 1f,
            formationScale = 0f,
            exposeScale = 1.5f,
            coverScale = 1.5f,
            coverBonus = 2.5f,
        };

        public static SquadMod JumpOut => new()
        {
            active = 1,
            ringScale = 1f,
            formationScale = 0f,
            exposeScale = 1.35f,
            coverScale = 0f,
            coverBonus = 0f,
        };
    }

    /// <summary>The decision-varying MPC cost. Aim and position resolve against the rolled anchor
    /// each step; squad modulation scales the authored squad cost independently of those slots.
    /// Default leaves the world-plane path and squad costs unchanged (#485).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct IntentSentence
    {
        public AimSlot aim;
        public PosSlot pos;
        public SquadMod squadMod;
        /// <summary>How much the anchor's homing missiles worry this ship: 0 for none carried, scaling the config's wMissileExposure.</summary>
        public float missileThreat;
        /// <summary>The pilot has noticed a lock on this ship or a missile tracking it, so a rock in between is worth as much as crossing.</summary>
        public bool missileAlarm;

        /// <summary>An armed slot at weight 0 still counts: "nothing matters" is a sentence, absence of one is not.</summary>
        public bool AnyArmed => aim.armed || pos.armed;
    }
}
