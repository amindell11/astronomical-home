using System;
using AI.Context;
using Combat.Weapons.Arsenal;
using Movement;
using Ships;
using Ships.Status;
using UnityEngine;

namespace AI.Tactics
{
    /// <summary>
    /// What one ship reads about its fight before it picks a tactic, from its own sensors only: its
    /// target, whether it sits in the target's guns, its own primary gun range, the allies in its firing
    /// lane, the target's open side, its own shield, hull and hit clock, its leader while that ship
    /// is still there, whether its own lock is concealed and its keystone is ready, and, for a mine layer,
    /// whether its mine is ready or out and its target stalled. A pure read of <see cref="AIContext"/>: allies count
    /// by where they are, never by what another ship's brain is doing, and the hit clock on the context
    /// is the only state kept between reads.
    /// https://github.com/amindell11/astronomical-home/issues/1349
    /// </summary>
    public readonly struct Situation
    {
        public readonly bool hasTarget;
        public readonly float distance;
        /// <summary>Positive while the gap to the target shrinks.</summary>
        public readonly float closingSpeed;
        public readonly float myRange;
        public readonly bool inMyRange;
        public readonly float targetRange;
        /// <summary>Inside the exposure cone off the target's nose, at any distance.</summary>
        public readonly bool inTargetsCone;
        public readonly bool exposed;
        public readonly int alliesInLane;
        /// <summary>Unit direction off the target toward its open side; zero when neither side is open.</summary>
        public readonly Vector2 openSide;
        public readonly float shieldPct;
        public readonly float hullPct;
        public readonly float secondsSinceHit;
        public readonly bool hasLeader;
        public readonly Kinematics leader;
        public readonly bool selfConcealed;
        public readonly bool kitReady;
        public readonly bool mineReady;
        public readonly bool mineLive;
        public readonly bool targetStalled;

        internal Situation(float shieldPct, float hullPct, float secondsSinceHit, bool hasTarget = false,
            float distance = 0f, float closingSpeed = 0f, float myRange = 0f, float targetRange = 0f,
            bool inTargetsCone = false, int alliesInLane = 0, Vector2 openSide = default,
            bool hasLeader = false, Kinematics leader = default, bool selfConcealed = false, bool kitReady = false,
            bool mineReady = false, bool mineLive = false, bool targetStalled = false)
        {
            this.hasTarget = hasTarget;
            this.distance = distance;
            this.closingSpeed = closingSpeed;
            this.myRange = myRange;
            inMyRange = hasTarget && distance <= myRange;
            this.targetRange = targetRange;
            this.inTargetsCone = inTargetsCone;
            exposed = inTargetsCone && distance <= targetRange;
            this.alliesInLane = alliesInLane;
            this.openSide = openSide;
            this.shieldPct = shieldPct;
            this.hullPct = hullPct;
            this.secondsSinceHit = secondsSinceHit;
            this.hasLeader = hasLeader;
            this.leader = leader;
            this.selfConcealed = selfConcealed;
            this.kitReady = kitReady;
            this.mineReady = mineReady;
            this.mineLive = mineLive;
            this.targetStalled = targetStalled;
        }

        public static Situation Read(AIContext context, TacticsSettings settings)
        {
            var self = context.Self;
            var leaderShip = context.Leader;
            var hasLeader = leaderShip && leaderShip.gameObject.activeInHierarchy;
            var leader = hasLeader ? leaderShip.Kinematics : default;
            var selfConcealed = settings.ambushes && Myself(context).Lock.IsConcealed;
            var kitReady = self.BoostAvailable;
            var mines = settings.laysMines ? Myself(context).Weapons.Secondary as IonMines : null;
            var mineReady = mines && mines.CanFire();
            var mineLive = mines && mines.Live;
            if (!context.Combat.HasEnemy)
                return new Situation(self.ShieldPct, self.HealthPct, context.SecondsSinceHit,
                    hasLeader: hasLeader, leader: leader, selfConcealed: selfConcealed, kitReady: kitReady,
                    mineReady: mineReady, mineLive: mineLive);

            var me = self.Kinematics;
            var target = context.Combat.Enemy;
            var them = target.Kinematics;
            var toTarget = them.pos - me.pos;
            var distance = toTarget.magnitude;
            var line = toTarget.normalized;
            var halfCone = settings.exposureCone * 0.5f;
            var myRange = PrimaryRange(Myself(context));

            return new Situation(self.ShieldPct, self.HealthPct, context.SecondsSinceHit,
                hasTarget: true,
                distance: distance,
                closingSpeed: Vector2.Dot(me.vel - them.vel, line),
                myRange: myRange,
                targetRange: PrimaryRange(target),
                inTargetsCone: Vector2.Angle(them.Forward, -line) <= halfCone,
                alliesInLane: AlliesInLane(context, me.pos, them.pos, settings.laneWidth),
                openSide: OpenSide(context, them, distance, -line, halfCone, settings.laneWidth),
                hasLeader: hasLeader, leader: leader, selfConcealed: selfConcealed, kitReady: kitReady,
                mineReady: mineReady, mineLive: mineLive,
                targetStalled: settings.laysMines && target.Status.Has(StatusEffect.Stalled));
        }

        // A quarter turn each way at my distance; with both open, the tail-ward one wins.
        private static Vector2 OpenSide(AIContext context, in Kinematics target, float distance,
            Vector2 bearing, float halfCone, float laneWidth)
        {
            var left = Vector2.Perpendicular(bearing);
            var leftOpen = IsOpen(context, target, left, distance, halfCone, laneWidth);
            var rightOpen = IsOpen(context, target, -left, distance, halfCone, laneWidth);
            if (leftOpen && rightOpen) return Vector2.Dot(left, target.Forward) <= 0f ? left : -left;
            if (leftOpen) return left;
            return rightOpen ? -left : Vector2.zero;
        }

        private static bool IsOpen(AIContext context, in Kinematics target, Vector2 side, float distance,
            float halfCone, float laneWidth) =>
            Vector2.Angle(target.Forward, side) > halfCone
            && AlliesInLane(context, target.pos + side * distance, target.pos, laneWidth) == 0;

        private static int AlliesInLane(AIContext context, Vector2 from, Vector2 to, float laneWidth)
        {
            if (context.Scout.ShipScan is not { } scan) return 0;

            var registry = context.Scout.Registry;
            var self = context.Self.Id;
            var length = Vector2.Distance(from, to);
            var line = (to - from).normalized;
            var count = 0;
            for (var i = 0; i < scan.count; i++)
            {
                var id = scan.shipIds[i];
                if (!registry.IsFriendly(self, id) || !registry.TryGetShip(id, out var ally) || !ally) continue;
                var offset = ally.Kinematics.pos - from;
                var along = Vector2.Dot(offset, line);
                var across = Mathf.Abs(line.x * offset.y - line.y * offset.x);
                if (along > 0f && along < length && across <= laneWidth * 0.5f) count++;
            }
            return count;
        }

        internal static Ship Myself(AIContext context) =>
            context.Scout.Registry.TryGetShip(context.Self.Id, out var me) && me
                ? me
                : throw new InvalidOperationException(
                    $"A ship reading its situation must be in its own scout's registry; {context.Self.Id} is not.");

        private static float PrimaryRange(Ship ship) =>
            ship.Weapons && ship.Weapons.Primary ? ship.Weapons.Primary.FireRange : 0f;
    }
}
