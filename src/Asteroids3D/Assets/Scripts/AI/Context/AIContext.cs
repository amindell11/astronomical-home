using System;
using AI.Plays;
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
    /// (<see cref="SecondsSinceHit"/>), the <see cref="Leader"/> and <see cref="Place"/>
    /// a minion was given, and the <see cref="Run"/> its wave flies. Holds no actuators (navigator/gunner) — those are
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

        internal bool Limping => Self is LimpingShip { Limping: true };

        /// <summary>The ship the flight bound the last decision's anchor to; null when it bound none.</summary>
        internal ShipId? Anchor { get; private set; }
        internal Ship AnchorShip { get; private set; }

        public Ship Leader { get; private set; }
        public int Place { get; private set; }
        public PlayRun Run { get; private set; }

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
        }

        internal void FollowLeader(Ship leader, int place)
        {
            if (leader == null) throw new ArgumentNullException(nameof(leader));
            Leader = leader;
            Place = place;
        }

        internal void BindAnchor(ShipId? anchor, Ship ship)
        {
            Anchor = anchor;
            AnchorShip = ship;
        }

        internal void JoinRun(PlayRun run)
        {
            if (run == null) throw new ArgumentNullException(nameof(run));
            Run = run;
        }
    }
}
