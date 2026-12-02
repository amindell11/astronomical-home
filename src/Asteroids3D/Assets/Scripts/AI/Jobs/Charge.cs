using AI.Pilots;
using AI.Strategy;
using Movement;
using Ships.Registry;

namespace AI.Jobs
{
    internal static class Charge
    {
        internal static BrainDecision Fly(ShipId target, in Kinematics self, in Kinematics them, float range,
            float speed) =>
            JobDecision.Planar(target, ArchetypeLaws.HoldRangeVelocity(self, them, range, speed), engages: true);
    }
}
