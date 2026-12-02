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

    /// <summary>An intent sentence: the decision-varying slice of the MPC cost as typed sentence slots, each bound to the anchor and re-resolved against its rolled prediction every rollout step (#485). Default (nothing armed) = the world-plane path, bit-unchanged.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct IntentSentence
    {
        public AimSlot aim;
        public PosSlot pos;

        /// <summary>An armed slot at weight 0 still counts: "nothing matters" is a sentence, absence of one is not.</summary>
        public bool AnyArmed => aim.armed || pos.armed;
    }
}
