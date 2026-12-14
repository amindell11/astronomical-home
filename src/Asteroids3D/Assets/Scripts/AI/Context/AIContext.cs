using System;
using AI.Tactics;
using Movement;
using Ships;
using Ships.Command;
using Ships.Registry;

namespace AI.Context
{
    /// <summary>
    /// The world model the AI reasons over for a single tick: the live views
    /// (<see cref="Self"/>, <see cref="Senses"/>) over the sensing tier
    /// (<see cref="Scout"/>), plus the distance its primary weapon asks it to hold
    /// (<see cref="HoldRange"/>), how long since the ship was last hit
    /// (<see cref="SecondsSinceHit"/>), how long a lost leader has been gone
    /// (<see cref="SecondsSinceLeaderLost"/>), and the <see cref="Leader"/> and <see cref="Place"/>
    /// a minion was given. Holds no actuators (navigator/gunner). Those are
    /// owned by the host that acts on the context.
    /// </summary>
    [Serializable]
    public class AIContext
    {
        public IShipStatus Self { get; private set; }
        public Senses Senses { get; private set; }
        public Scout Scout { get; private set; }

        public float? HoldRange { get; private set; }

        public float SecondsSinceHit { get; private set; } = float.PositiveInfinity;

        public float SecondsSinceLeaderLost { get; private set; } = float.PositiveInfinity;

        public LeaderState LeaderState => ReferenceEquals(Leader, null)
            ? AI.Tactics.LeaderState.None
            : Leader && Leader.gameObject.activeInHierarchy
                ? AI.Tactics.LeaderState.Alive
                : AI.Tactics.LeaderState.Lost;

        /// <summary>The ship the flight bound the last decision's anchor to; null when it bound none.</summary>
        internal ShipId? Anchor { get; private set; }
        internal Ship AnchorShip { get; private set; }

        /// <summary>The bound anchor's kinematics as the flight last resolved them.</summary>
        internal Kinematics AnchorSeen { get; private set; }

        public Ship Leader { get; private set; }
        public int Place { get; private set; }

        private float lastHealthPct;
        private float lastShieldPct;

        public AIContext(IShipStatus self, Scout scout, float? holdRange)
        {
            if (self == null || scout == null) return;

            Self = self;
            Scout = scout;
            HoldRange = holdRange;
            Senses = new Senses(scout);
            lastHealthPct = self.HealthPct;
            lastShieldPct = self.ShieldPct;
        }

        public void Update(float deltaTime)
        {
            Senses.Update(deltaTime);
            var health = Self.HealthPct;
            var shield = Self.ShieldPct;
            SecondsSinceHit = health < lastHealthPct || shield < lastShieldPct ? 0f : SecondsSinceHit + deltaTime;
            lastHealthPct = health;
            lastShieldPct = shield;
            if (LeaderState == AI.Tactics.LeaderState.Lost)
                SecondsSinceLeaderLost = float.IsPositiveInfinity(SecondsSinceLeaderLost)
                    ? 0f
                    : SecondsSinceLeaderLost + deltaTime;
            else
                SecondsSinceLeaderLost = float.PositiveInfinity;
        }

        internal void FollowLeader(Ship leader, int place)
        {
            if (leader == null) throw new ArgumentNullException(nameof(leader));
            if (!ReferenceEquals(Leader, leader)) SecondsSinceLeaderLost = float.PositiveInfinity;
            Leader = leader;
            Place = place;
        }

        internal void BindAnchor(ShipId? anchor, Ship ship, in Kinematics seen)
        {
            Anchor = anchor;
            AnchorShip = ship;
            AnchorSeen = seen;
        }
    }
}
