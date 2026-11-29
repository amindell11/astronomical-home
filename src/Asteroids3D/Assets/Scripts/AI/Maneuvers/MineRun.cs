using AI.Pilots;
using UnityEngine;

namespace AI.Maneuvers
{
    /// <summary>
    /// The mine run: hide with the keystone, then fly one of two plays, alternating per hiding. The pass
    /// flies over the target and drops the mine once the target falls behind; the vanish drop drops where
    /// the ship vanished, then swings out beside the target and comes back to its tail. With the mine out
    /// and the ship shown, it flies straight away from the target, so a chaser crosses the mine.
    /// </summary>
    internal sealed class MineRun : Maneuver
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

        internal override ManeuverStep Fly(in ManeuverFrame frame)
        {
            var situation = frame.situation;
            var concealed = situation.selfConcealed;
            if (concealed && !wasConcealed) BeginHiding(in frame);
            wasConcealed = concealed;

            if (!concealed)
                return situation.mineLive
                    ? BreakAway(in frame)
                    : new ManeuverStep(ArchetypeRoam.SeekVelocity(frame.self.pos, frame.them.pos, frame.speed),
                        engages: false, boost: situation.kitReady);
            if (vanishRun) return VanishDrop(in frame);
            return situation.mineReady ? Pass(in frame) : BreakAway(in frame);
        }

        private void BeginHiding(in ManeuverFrame frame)
        {
            vanishRun = vanishNext;
            vanishNext = !vanishNext;
            swungOut = false;
            side = Vector2.Perpendicular((frame.them.pos - frame.self.pos).normalized) * frame.flankSide;
        }

        private static ManeuverStep Pass(in ManeuverFrame frame)
        {
            var self = frame.self;
            var them = frame.them;
            var toThem = them.pos - self.pos;
            var point = them.pos + them.vel * LeadSeconds + toThem.normalized * frame.temper.passBeyond;
            var behind = Vector2.Angle(self.Forward, toThem) > BehindDegrees
                && toThem.magnitude <= frame.temper.dropBehind;
            return new ManeuverStep(ArchetypeRoam.SeekVelocity(self.pos, point, frame.speed), engages: false,
                engagesOrdnance: behind);
        }

        private ManeuverStep VanishDrop(in ManeuverFrame frame)
        {
            var self = frame.self;
            var them = frame.them;
            var beyond = frame.temper.passBeyond;
            var sidePoint = them.pos + side * beyond;
            if (Vector2.Distance(self.pos, sidePoint) <= beyond * SideArrival) swungOut = true;
            var point = swungOut ? them.pos - them.Forward * beyond : sidePoint;
            return new ManeuverStep(ArchetypeRoam.SeekVelocity(self.pos, point, frame.speed), engages: false,
                engagesOrdnance: frame.situation.mineReady);
        }

        private static ManeuverStep BreakAway(in ManeuverFrame frame) =>
            new(ArchetypeLaws.FleeVelocity(frame.self.pos, frame.them.pos, 0, frame.speed),
                engages: frame.situation.inMyRange, engagesOrdnance: false);
    }
}
