using AI.Pilots;
using AI.Strategy;
using Movement;
using Ships.Registry;

namespace AI.Jobs
{
    internal static class Flank
    {
        internal static BrainDecision Fly(ShipId target, in Kinematics self, in Kinematics them, float gunRange,
            int side, float speedFraction, float maxSpeed, bool laneClear) =>
            JobDecision.Planar(target, ArchetypeLaws.OrbitVelocity(self, them, gunRange, side, speedFraction,
                maxSpeed), engages: laneClear);
    }
}
