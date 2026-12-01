using AI.Pilots;
using AI.Strategy;
using Movement;
using Ships.Registry;
using UnityEngine;

namespace AI.Jobs
{
    internal static class BreakOff
    {
        internal static BrainDecision Fly(ShipId target, in Kinematics self, in Kinematics them, int jukeSign,
            float speed, bool leaves, float jumpsBeyond) =>
            JobDecision.Planar(target, ArchetypeLaws.FleeVelocity(self.pos, them.pos, jukeSign, speed),
                engages: false, jump: leaves && Vector2.Distance(self.pos, them.pos) > jumpsBeyond);
    }
}
