using AI.Strategy;
using Movement;
using Ships.Registry;
using UnityEngine;

namespace AI.Jobs
{
    /// <summary>A searching wave strings out astern of its rival, guns cold; a ship that cannot see the target flies it unanchored.</summary>
    internal static class SearchAstern
    {
        internal static BrainDecision Fly(ShipId target, in Kinematics rival, in Kinematics self, int rank,
            float spacing, float speed) =>
            JobDecision.Planar(target, Velocity(rival, self, rank, spacing, speed), engages: false);

        internal static BrainDecision Blind(in Kinematics rival, in Kinematics self, int rank, float spacing,
            float speed) =>
            new(NavObjective.Planar(Velocity(rival, self, rank, spacing, speed)));

        private static Vector2 Velocity(in Kinematics rival, in Kinematics self, int rank, float spacing, float speed)
        {
            var point = rival.pos - rival.Forward * rank * spacing;
            return Vector2.ClampMagnitude(rival.vel + (point - self.pos), speed);
        }
    }
}
