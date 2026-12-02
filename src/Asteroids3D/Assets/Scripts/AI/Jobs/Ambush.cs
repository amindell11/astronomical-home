using AI.Pilots;
using AI.Strategy;
using Movement;
using Ships.Registry;

namespace AI.Jobs
{
    internal static class Ambush
    {
        internal static BrainDecision Fly(ShipId target, in Kinematics self, in Kinematics them, float ahead,
            float gunRange, float speed, bool selfConcealed, bool kitReady)
        {
            if (selfConcealed || kitReady)
            {
                var point = them.pos + them.Forward * ahead;
                return JobDecision.Planar(target, ArchetypeRoam.SeekVelocity(self.pos, point, speed), engages: false,
                    keystone: kitReady && !selfConcealed ? KeystoneUse.Press : KeystoneUse.OnSight);
            }

            return JobDecision.Planar(target, ArchetypeLaws.HoldRangeVelocity(self, them, gunRange, speed),
                engages: true);
        }
    }
}
