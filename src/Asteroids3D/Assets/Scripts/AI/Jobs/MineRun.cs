using AI.Pilots;
using AI.Strategy;
using AI.Tactics;
using Movement;
using Ships.Registry;
using UnityEngine;

namespace AI.Jobs
{
    /// <summary>
    /// The mine run: hide with the keystone, then fly one of two plays, alternating per hiding. The pass
    /// flies over the target and drops the mine once the target falls behind; the vanish drop drops where
    /// the ship vanished, then swings out beside the target and comes back to its tail. A ship that does not
    /// hide flies the pass in the open. With the mine out and the ship shown, it flies straight away from
    /// the target, so a chaser crosses the mine.
    /// The one job that keeps state between flights: which play the next hiding flies, and the current one's progress.
    /// </summary>
    internal sealed class MineRun
    {
        private const float LeadSeconds = 0.5f;
        private const float BehindDegrees = 120f;
        // Fraction of 'pass beyond' within which the vanish drop's side point counts as reached.
        private const float SideArrival = 0.5f;

        private bool wasConcealed;
        private bool vanishNext;
        private bool vanishRun;
        private bool swungOut;
        private Vector2 side;

        internal BrainDecision Fly(ShipId target, in Kinematics self, in Kinematics them, in Situation situation,
            Temper temper, float speed, int flankSide)
        {
            var concealed = situation.selfConcealed;
            if (concealed && !wasConcealed) BeginHiding(self, them, flankSide);
            wasConcealed = concealed;

            if (!concealed)
            {
                if (situation.mineLive)
                    return BreakAway(target, self, them, speed, situation.inMyRange);
                if (!temper.ambushes && situation.mineReady)
                    return Pass(target, self, them, temper, speed);
                return JobDecision.Planar(target, ArchetypeRoam.SeekVelocity(self.pos, them.pos, speed),
                    engages: false, keystone: situation.kitReady ? KeystoneUse.Press : KeystoneUse.OnSight);
            }
            if (vanishRun) return VanishDrop(target, self, them, temper.passBeyond, speed, situation.mineReady);
            return situation.mineReady
                ? Pass(target, self, them, temper, speed)
                : BreakAway(target, self, them, speed, situation.inMyRange);
        }

        private void BeginHiding(in Kinematics self, in Kinematics them, int flankSide)
        {
            vanishRun = vanishNext;
            vanishNext = !vanishNext;
            swungOut = false;
            side = Vector2.Perpendicular((them.pos - self.pos).normalized) * flankSide;
        }

        private static BrainDecision Pass(ShipId target, in Kinematics self, in Kinematics them, Temper temper,
            float speed)
        {
            var toThem = them.pos - self.pos;
            var point = them.pos + them.vel * LeadSeconds + toThem.normalized * temper.passBeyond;
            var behind = Vector2.Angle(self.Forward, toThem) > BehindDegrees && toThem.magnitude <= temper.dropBehind;
            return JobDecision.Planar(target, ArchetypeRoam.SeekVelocity(self.pos, point, speed), engages: false,
                engagesOrdnance: behind);
        }

        private BrainDecision VanishDrop(ShipId target, in Kinematics self, in Kinematics them, float beyond,
            float speed, bool mineReady)
        {
            var sidePoint = them.pos + side * beyond;
            if (Vector2.Distance(self.pos, sidePoint) <= beyond * SideArrival) swungOut = true;
            var point = swungOut ? them.pos - them.Forward * beyond : sidePoint;
            return JobDecision.Planar(target, ArchetypeRoam.SeekVelocity(self.pos, point, speed), engages: false,
                engagesOrdnance: mineReady);
        }

        private static BrainDecision BreakAway(ShipId target, in Kinematics self, in Kinematics them, float speed,
            bool inMyRange) =>
            JobDecision.Planar(target, ArchetypeLaws.FleeVelocity(self.pos, them.pos, 0, speed), engages: inMyRange,
                engagesOrdnance: false);
    }
}
