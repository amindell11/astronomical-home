using System;
using AI.Context;
using Combat.Weapons.Arsenal;
using Movement;
using Ships;
using Ships.Command;
using Ships.Status;
using UnityEngine;

namespace AI.Tactics
{
    /// <summary>
    /// A snapshot of the local fight, read from <see cref="AIContext"/> for tactic and outlook decisions.
    /// Weapon range follows the ordnance when the primary slot is empty. Allies come from the local
    /// ship scan, never from another ship's brain. Only those within sight range count as nearby.
    /// The hit and leader-loss clocks live on the context.
    /// https://github.com/amindell11/astronomical-home/issues/1349
    /// </summary>
    public readonly struct Situation
    {
        public readonly bool hasTarget;
        public readonly float distance;
        public readonly float myRange;
        public readonly bool inMyRange;
        public readonly float targetRange;
        public readonly bool targetGunLocked;
        /// <summary>Inside the exposure cone off the target's nose, at any distance.</summary>
        public readonly bool inTargetsCone;
        public readonly bool exposed;
        public readonly int alliesInLane;
        /// <summary>Unit direction off the target toward its open side; zero when neither side is open.</summary>
        public readonly Vector2 openSide;
        public readonly float shieldPct;
        public readonly float hullPct;
        public readonly float secondsSinceHit;
        public readonly bool selfConcealed;
        public readonly bool kitReady;
        public readonly bool laysMines;
        public readonly bool mineReady;
        public readonly bool mineLive;
        public readonly bool targetStalled;
        public readonly bool selfHasShield;
        public readonly float targetHullPct;
        public readonly float targetShieldPct;
        public readonly bool targetHasShield;
        public readonly int nearbyAllies;
        public readonly LeaderState leaderState;
        public readonly float secondsSinceLeaderLost;

        internal Situation(float shieldPct, float hullPct, float secondsSinceHit, bool hasTarget = false,
            float distance = 0f, float myRange = 0f, float targetRange = 0f,
            bool inTargetsCone = false, int alliesInLane = 0, Vector2 openSide = default,
            bool selfConcealed = false, bool kitReady = false, bool laysMines = false,
            bool mineReady = false, bool mineLive = false, bool targetStalled = false,
            float targetHullPct = 1f, float targetShieldPct = 0f, bool selfHasShield = false,
            bool targetHasShield = false, int nearbyAllies = 0, LeaderState leaderState = LeaderState.None,
            float secondsSinceLeaderLost = float.PositiveInfinity, bool targetGunLocked = false)
        {
            this.hasTarget = hasTarget;
            this.distance = distance;
            this.myRange = myRange;
            inMyRange = hasTarget && distance <= myRange;
            this.targetRange = targetRange;
            this.targetGunLocked = targetGunLocked;
            this.inTargetsCone = inTargetsCone;
            exposed = inTargetsCone && distance <= targetRange;
            this.alliesInLane = alliesInLane;
            this.openSide = openSide;
            this.shieldPct = shieldPct;
            this.hullPct = hullPct;
            this.secondsSinceHit = secondsSinceHit;
            this.selfConcealed = selfConcealed;
            this.kitReady = kitReady;
            this.laysMines = laysMines;
            this.mineReady = mineReady;
            this.mineLive = mineLive;
            this.targetStalled = targetStalled;
            this.selfHasShield = selfHasShield;
            this.targetHullPct = targetHullPct;
            this.targetShieldPct = targetShieldPct;
            this.targetHasShield = targetHasShield;
            this.nearbyAllies = nearbyAllies;
            this.leaderState = leaderState;
            this.secondsSinceLeaderLost = secondsSinceLeaderLost;
        }

        public static Situation Read(AIContext context, Temper settings)
        {
            var self = context.Self;
            var selfConcealed = settings.ambushes && Myself(context).Lock.IsConcealed;
            var selfHasShield = context.Scout.Registry != null
                && context.Scout.Registry.TryGetShip(self.Id, out var selfShip) && selfShip
                ? (bool)selfShip.Shield
                : self.ShieldPct > 0f;
            var nearbyAllies = NearbyAllies(context);
            var leaderState = context.LeaderState;
            var sinceLeaderLost = leaderState == LeaderState.Lost && float.IsPositiveInfinity(context.SecondsSinceLeaderLost)
                ? 0f
                : context.SecondsSinceLeaderLost;
            var kitReady = self.BoostAvailable;
            var mines = Mines(context);
            var laysMines = (bool)mines;
            var mineReady = mines && mines.CanFire();
            var mineLive = mines && mines.Live;
            if (!context.Senses.HasTarget)
                return new Situation(self.ShieldPct, self.HealthPct, context.SecondsSinceHit,
                    selfConcealed: selfConcealed, kitReady: kitReady,
                    laysMines: laysMines, mineReady: mineReady, mineLive: mineLive,
                    selfHasShield: selfHasShield, nearbyAllies: nearbyAllies, leaderState: leaderState,
                    secondsSinceLeaderLost: sinceLeaderLost);

            var me = self.Kinematics;
            var target = context.Senses.Target;
            var them = target.Kinematics;
            var toTarget = them.pos - me.pos;
            var distance = toTarget.magnitude;
            var line = toTarget.normalized;
            var halfCone = settings.exposureCone * 0.5f;
            var myRange = GunRange(Myself(context));
            var targetHasShield = (bool)target.Shield;

            return new Situation(self.ShieldPct, self.HealthPct, context.SecondsSinceHit,
                hasTarget: true,
                distance: distance,
                myRange: myRange,
                targetRange: GunRange(target),
                targetGunLocked: target.Weapons && target.Weapons.Primary && target.Weapons.Primary.LockedOut,
                inTargetsCone: Vector2.Angle(them.Forward, -line) <= halfCone,
                alliesInLane: AlliesInLane(context, me.pos, them.pos, settings.laneWidth),
                openSide: OpenSide(context, them, distance, -line, halfCone, settings.laneWidth),
                selfConcealed: selfConcealed, kitReady: kitReady,
                laysMines: laysMines, mineReady: mineReady, mineLive: mineLive,
                targetStalled: laysMines && target.Status.Has(StatusEffect.Stalled),
                targetHullPct: target.HealthPct,
                targetShieldPct: targetHasShield ? target.ShieldPct : 0f,
                selfHasShield: selfHasShield,
                targetHasShield: targetHasShield,
                nearbyAllies: nearbyAllies,
                leaderState: leaderState,
                secondsSinceLeaderLost: sinceLeaderLost);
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

        private static int NearbyAllies(AIContext context)
        {
            if (context.Scout.ShipScan is not { } scan) return 0;

            var registry = context.Scout.Registry;
            var self = context.Self.Id;
            var origin = context.Self.Kinematics.pos;
            var sight = context.Scout.sightRange;
            var count = 0;
            for (var i = 0; i < scan.count; i++)
            {
                var id = scan.shipIds[i];
                if (id == self || !registry.IsFriendly(self, id) || !registry.TryGetShip(id, out var ally) || !ally
                    || !ally.gameObject.activeInHierarchy)
                    continue;
                if ((ally.Kinematics.pos - origin).sqrMagnitude > sight * sight) continue;
                count++;
            }
            return count;
        }

        internal static Ship Myself(AIContext context) =>
            context.Scout.Registry.TryGetShip(context.Self.Id, out var me) && me
                ? me
                : throw new InvalidOperationException(
                    $"A ship reading its situation must be in its own scout's registry; {context.Self.Id} is not.");

        private static float GunRange(Ship ship)
        {
            if (!ship.Weapons) return 0f;
            var gun = ship.Weapons.Primary ? ship.Weapons.Primary : ship.Weapons.Secondary;
            return gun ? gun.FireRange : 0f;
        }

        private static IonMines Mines(AIContext context) => context.Scout.Weapons?.Mount(WeaponSlot.Secondary) as IonMines;
    }
}
