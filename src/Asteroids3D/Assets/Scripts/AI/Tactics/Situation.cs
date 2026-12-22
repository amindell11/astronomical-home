using AI.Context;
using Ships;
using UnityEngine;

namespace AI.Tactics
{
    /// <summary>
    /// A snapshot of the local fight, read from <see cref="AIContext"/> for the fight outlook.
    /// Allies come from the local ship scan, never from another ship's brain. Only those within
    /// sight range count as nearby. The leader-loss clock lives on the context.
    /// </summary>
    public readonly struct Situation
    {
        public readonly bool hasTarget;
        public readonly float shieldPct;
        public readonly float hullPct;
        public readonly bool selfHasShield;
        public readonly float targetHullPct;
        public readonly float targetShieldPct;
        public readonly bool targetHasShield;
        public readonly int nearbyAllies;
        public readonly LeaderState leaderState;
        public readonly float secondsSinceLeaderLost;

        internal Situation(float shieldPct, float hullPct, bool hasTarget = false,
            float targetHullPct = 1f, float targetShieldPct = 0f, bool selfHasShield = false,
            bool targetHasShield = false, int nearbyAllies = 0, LeaderState leaderState = LeaderState.None,
            float secondsSinceLeaderLost = float.PositiveInfinity)
        {
            this.hasTarget = hasTarget;
            this.shieldPct = shieldPct;
            this.hullPct = hullPct;
            this.selfHasShield = selfHasShield;
            this.targetHullPct = targetHullPct;
            this.targetShieldPct = targetShieldPct;
            this.targetHasShield = targetHasShield;
            this.nearbyAllies = nearbyAllies;
            this.leaderState = leaderState;
            this.secondsSinceLeaderLost = secondsSinceLeaderLost;
        }

        public static Situation Read(AIContext context)
        {
            var self = context.Self;
            var selfHasShield = context.Scout.Registry != null
                && context.Scout.Registry.TryGetShip(self.Id, out var selfShip) && selfShip
                ? (bool)selfShip.Shield
                : self.ShieldPct > 0f;
            var nearbyAllies = NearbyAllies(context);
            var leaderState = context.LeaderState;
            var sinceLeaderLost = leaderState == LeaderState.Lost && float.IsPositiveInfinity(context.SecondsSinceLeaderLost)
                ? 0f
                : context.SecondsSinceLeaderLost;
            if (!context.Senses.HasTarget)
                return new Situation(self.ShieldPct, self.HealthPct, selfHasShield: selfHasShield,
                    nearbyAllies: nearbyAllies, leaderState: leaderState, secondsSinceLeaderLost: sinceLeaderLost);

            var target = context.Senses.Target;
            var targetHasShield = (bool)target.Shield;
            return new Situation(self.ShieldPct, self.HealthPct, hasTarget: true,
                targetHullPct: target.HealthPct,
                targetShieldPct: targetHasShield ? target.ShieldPct : 0f,
                selfHasShield: selfHasShield,
                targetHasShield: targetHasShield,
                nearbyAllies: nearbyAllies,
                leaderState: leaderState,
                secondsSinceLeaderLost: sinceLeaderLost);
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
    }
}
