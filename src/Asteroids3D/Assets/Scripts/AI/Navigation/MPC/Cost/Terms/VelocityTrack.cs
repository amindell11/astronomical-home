using Unity.Mathematics;

namespace AI.Navigation.MPC
{
    // Objective term: where the ship is going, tracked against the decision's world-plane velocity.
    public static partial class Cost
    {
        /// <summary>Squared velocity-tracking error normalized by maxSpeed²; 0 at the reference. World-plane throughout — State.vel and the reference share the frame, so no conversion.</summary>
        internal static float VelocityTrackCost(float2 vel, float2 velocityReference, float maxSpeedSq) =>
            maxSpeedSq > 0f ? math.lengthsq(vel - velocityReference) / maxSpeedSq : 0f;
    }
}
