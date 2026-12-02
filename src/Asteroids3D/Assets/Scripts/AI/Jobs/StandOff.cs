using AI.Pilots;
using AI.Strategy;
using Movement;
using Ships.Registry;

namespace AI.Jobs
{
    internal static class StandOff
    {
        internal static BrainDecision Fly(ShipId target, in Kinematics self, in Kinematics them, float targetRange,
            float margin, float speed, bool inTargetsCone, bool laneClear) =>
            JobDecision.Planar(target, ArchetypeLaws.HoldRangeVelocity(self, them, targetRange + margin, speed),
                engages: !inTargetsCone && laneClear);
    }
}
