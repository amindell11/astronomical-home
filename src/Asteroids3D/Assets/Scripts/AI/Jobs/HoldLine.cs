using AI.Strategy;
using Movement;
using Ships.Registry;
using UnityEngine;

namespace AI.Jobs
{
    internal static class HoldLine
    {
        internal static BrainDecision Fly(ShipId target, in Kinematics self, in Kinematics leader,
            in Kinematics them, int place, float spacing, float speed, bool laneClear)
        {
            var point = leader.pos - Vector2.Perpendicular((them.pos - leader.pos).normalized) * place * spacing;
            return JobDecision.Planar(target, Vector2.ClampMagnitude(leader.vel + (point - self.pos), speed),
                engages: laneClear);
        }
    }
}
