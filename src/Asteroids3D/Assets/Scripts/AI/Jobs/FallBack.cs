using AI.Pilots;
using AI.Strategy;
using Movement;
using Ships.Registry;
using UnityEngine;

namespace AI.Jobs
{
    internal static class FallBack
    {
        internal static BrainDecision Fly(ShipId target, in Kinematics self, in Kinematics them, float myRange,
            float margin, float nearestRange, float speed, bool laneClear)
        {
            var fallBackRange = Mathf.Max(myRange - margin, nearestRange);
            return JobDecision.Planar(target, ArchetypeLaws.HoldRangeVelocity(self, them, fallBackRange, speed),
                engages: laneClear);
        }
    }
}
