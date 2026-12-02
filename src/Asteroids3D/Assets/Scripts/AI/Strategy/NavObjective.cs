using AI.Navigation.MPC;
using Ships;
using UnityEngine;
using Ships.Registry;

namespace AI.Strategy
{
    /// <summary>The decision-varying slice of the MPC cost: an intent sentence plus the world-plane move channel. Anchor-bound slots exist only through <see cref="Anchored"/>. Bindings are identity, not kinematics: the host resolves the anchor each tick, so a held decision never steers at a stale anchor.</summary>
    public readonly struct NavObjective
    {
        internal readonly bool hasAnchor;
        internal readonly ShipId anchor;
        internal readonly bool hasPlanarVelocity;
        internal readonly Vector2 planarVelocity;
        internal readonly IntentSentence sentence;
        internal readonly bool lastSeen;

        internal NavObjective(bool hasAnchor, ShipId anchor, bool hasPlanarVelocity,
            Vector2 planarVelocity, in IntentSentence sentence, bool lastSeen = false)
        {
            this.hasAnchor = hasAnchor;
            this.anchor = anchor;
            this.hasPlanarVelocity = hasPlanarVelocity;
            this.planarVelocity = planarVelocity;
            this.sentence = sentence;
            this.lastSeen = lastSeen;
        }

        /// <summary>No armed channel at all, so the navigator idles and never solves. Distinct from an armed all-weights-0 sentence, which solves on the priors.</summary>
        public static NavObjective Drift => default;

        /// <summary>A world-plane velocity reference; facing is left to the delegation priors.</summary>
        public static NavObjective Planar(Vector2 velocity) => new(false, default, true, velocity, default);

        public static AnchoredBuilder Anchored(ShipId anchor) => new(anchor);

        /// <summary>The anchor's last-seen point, held at rest: the one deliberately stale binding, since a concealed ship never resolves. The flight binds it to the anchor's last resolved pose.</summary>
        public static NavObjective LastSeen(ShipId anchor)
        {
            NavObjective at = Anchored(anchor).Position(0f, 0f, 0f, 1f);
            return new NavObjective(true, anchor, false, default, at.sentence, lastSeen: true);
        }

        public bool TryGetAnchorId(out ShipId anchor)
        {
            anchor = this.anchor;
            return hasAnchor;
        }

        /// <summary>A zero reference is a commanded stop and an armed weight-0 slot is a live "nothing matters", so the armed channels — not their values — decide idleness.</summary>
        internal bool IsIdle => !hasPlanarVelocity && !sentence.AnyArmed;
    }

    /// <summary>Fluent, allocation-free assembly of an anchored objective's sentence.</summary>
    public readonly struct AnchoredBuilder
    {
        private readonly ShipId anchor;
        private readonly bool hasPlanarVelocity;
        private readonly Vector2 planarVelocity;
        private readonly IntentSentence sentence;

        internal AnchoredBuilder(ShipId anchor)
            : this(anchor, false, default, default) { }

        private AnchoredBuilder(ShipId anchor, bool hasPlanarVelocity, Vector2 planarVelocity,
            in IntentSentence sentence)
        {
            this.anchor = anchor;
            this.hasPlanarVelocity = hasPlanarVelocity;
            this.planarVelocity = planarVelocity;
            this.sentence = sentence;
        }

        private AnchoredBuilder With(in IntentSentence next) =>
            new(anchor, hasPlanarVelocity, planarVelocity, next);

        /// <summary>A world-plane velocity reference while the slots stay anchored.</summary>
        public AnchoredBuilder Planar(Vector2 velocity) => new(anchor, true, velocity, sentence);

        /// <summary>Nose offset from the intercept anchor, CCW positive; authority scales the settings asset's wFacing ceiling.</summary>
        public AnchoredBuilder Facing(float offsetRad, float authority)
        {
            var next = sentence;
            next.aim = new AimSlot
            {
                armed = true,
                offsetRad = offsetRad,
                weight = authority,
            };
            return With(next);
        }

        /// <summary>A point at polar offset (r, θ) in the anchor's chosen frame; the setpoint makes it a hold-ring (0 = at the point).</summary>
        public AnchoredBuilder Position(float offsetR, float offsetThetaRad, float setpoint, float authority,
            ReferentFrame frame = ReferentFrame.Position)
        {
            var next = sentence;
            next.pos = new PosSlot
            {
                armed = true,
                offsetR = offsetR,
                offsetThetaRad = offsetThetaRad,
                setpoint = setpoint,
                weight = authority,
                frame = frame,
            };
            return With(next);
        }

        public static implicit operator NavObjective(AnchoredBuilder builder) =>
            new(true, builder.anchor, builder.hasPlanarVelocity, builder.planarVelocity, builder.sentence);
    }
}
