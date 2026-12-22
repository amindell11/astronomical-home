using Movement;
using UnityEngine;

namespace AI.Pilots
{
    internal static class ArchetypeLaws
    {
        private const float RangeGain = 0.6f;
        private const float RangeDamping = 0.5f;
        /// <summary>The pure hold-range velocity law (close, hold, damp along the LOS).</summary>
        internal static Vector2 HoldRangeVelocity(in Kinematics self, in Kinematics enemy, float desiredRange, float maxSpeed)
        {
            var los = enemy.pos - self.pos;
            var r = los.magnitude;
            var losHat = r > 1e-4f ? los / r : Vector2.up;
            var closing = RangeGain * (r - desiredRange) * losHat;
            var damping = RangeDamping * Vector2.Dot(self.vel, losHat) * losHat;
            return Vector2.ClampMagnitude(closing - damping, maxSpeed);
        }
    }
}
