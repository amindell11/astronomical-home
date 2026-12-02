using AI.Pilots;
using AI.Strategy;
using Movement;
using Ships.Registry;

namespace AI.Jobs
{
    internal static class AttackRun
    {
        internal static BrainDecision Fly(ShipId target, in Kinematics self, in Kinematics them, float gunRange,
            float margin, float speed) =>
            JobDecision.Planar(target, ArchetypeLaws.HoldRangeVelocity(self, them, gunRange + margin, speed),
                engages: true);
    }
}
