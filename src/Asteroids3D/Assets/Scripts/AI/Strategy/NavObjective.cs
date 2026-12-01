using System;
using AI.Formations;
using AI.Navigation.Flight;
using AI.Navigation.MPC;
using Ships;
using UnityEngine;
using Ships.Registry;

namespace AI.Strategy
{
    /// <summary>The decision-varying slice of the MPC cost: an intent sentence plus the legacy world-plane move channel. Referent-frame slots exist only through <see cref="Anchored"/>; each binds the one ship anchor (referent 0) or a rock seat (referent 1–3). A formation station takes referent 1: the flight resolves it each tick and the solver holds it through POS and VEL. Bindings are identity, not kinematics: the host resolves them each tick, so a held decision never steers at a stale referent.</summary>
    public readonly struct NavObjective
    {
        internal readonly bool hasAnchor;
        internal readonly ShipId anchor;
        internal readonly bool hasPlanarVelocity;
        internal readonly Vector2 planarVelocity;
        internal readonly IntentSentence sentence;
        internal readonly AsteroidRef rockSeat1;
        internal readonly AsteroidRef rockSeat2;
        internal readonly AsteroidRef rockSeat3;
        internal readonly FormationStation station;
        internal readonly bool lastSeen;
        internal readonly FlightControllerMode controller;
        internal readonly Vector2 evadeVelocity;
        internal readonly float evadeUrgency;

        internal NavObjective(bool hasAnchor, ShipId anchor, bool hasPlanarVelocity,
            Vector2 planarVelocity, in IntentSentence sentence,
            in AsteroidRef rockSeat1 = default, in AsteroidRef rockSeat2 = default,
            in AsteroidRef rockSeat3 = default, FormationStation station = null, bool lastSeen = false,
            FlightControllerMode controller = FlightControllerMode.Mpc,
            Vector2 evadeVelocity = default, float evadeUrgency = 0f)
        {
            this.hasAnchor = hasAnchor;
            this.anchor = anchor;
            this.hasPlanarVelocity = hasPlanarVelocity;
            this.planarVelocity = planarVelocity;
            this.sentence = sentence;
            this.rockSeat1 = rockSeat1;
            this.rockSeat2 = rockSeat2;
            this.rockSeat3 = rockSeat3;
            this.station = station;
            this.lastSeen = lastSeen;
            this.controller = controller;
            this.evadeVelocity = evadeVelocity;
            this.evadeUrgency = evadeUrgency;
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

        /// <summary>The identity behind a slot's synthetic referent index; default (unbound) outside 1–3.</summary>
        internal AsteroidRef RockSeat(int referent) => referent switch
        {
            1 => rockSeat1,
            2 => rockSeat2,
            3 => rockSeat3,
            _ => default,
        };

        /// <summary>A zero reference is a commanded stop and an armed weight-0 slot is a live "nothing matters", so the armed channels — not their values — decide idleness.</summary>
        internal bool IsIdle => !hasPlanarVelocity && !sentence.AnyArmed;
    }

    /// <summary>Fluent assembly of an anchored objective's sentence. Allocation-free, and the two move channels (world-plane vs VEL slot) overwrite each other so only one can survive. Rock overloads bind a slot to an asteroid instead of the anchor: distinct rocks claim seats 1–3 (dedup by identity), which is total by construction — only three slots can bind one rock each. A station holds seat 1, leaving rocks seats 2–3.</summary>
    public readonly struct AnchoredBuilder
    {
        private const int StationSeat = 1;

        private readonly ShipId anchor;
        private readonly bool hasPlanarVelocity;
        private readonly Vector2 planarVelocity;
        private readonly IntentSentence sentence;
        private readonly AsteroidRef rockSeat1;
        private readonly AsteroidRef rockSeat2;
        private readonly AsteroidRef rockSeat3;
        private readonly FormationStation station;
        private readonly FlightControllerMode controller;
        private readonly Vector2 evadeVelocity;
        private readonly float evadeUrgency;

        internal AnchoredBuilder(ShipId anchor)
            : this(anchor, false, default, default, default, default, default, null, FlightControllerMode.Mpc, default, 0f) { }

        private AnchoredBuilder(ShipId anchor, bool hasPlanarVelocity, Vector2 planarVelocity,
            in IntentSentence sentence, in AsteroidRef rockSeat1, in AsteroidRef rockSeat2,
            in AsteroidRef rockSeat3, FormationStation station, FlightControllerMode controller,
            Vector2 evadeVelocity, float evadeUrgency)
        {
            this.anchor = anchor;
            this.hasPlanarVelocity = hasPlanarVelocity;
            this.planarVelocity = planarVelocity;
            this.sentence = sentence;
            this.rockSeat1 = rockSeat1;
            this.rockSeat2 = rockSeat2;
            this.rockSeat3 = rockSeat3;
            this.station = station;
            this.controller = controller;
            this.evadeVelocity = evadeVelocity;
            this.evadeUrgency = evadeUrgency;
        }

        private AnchoredBuilder With(in IntentSentence next) =>
            new(anchor, hasPlanarVelocity, planarVelocity, next, rockSeat1, rockSeat2, rockSeat3, station,
                controller, evadeVelocity, evadeUrgency);

        public AnchoredBuilder Controller(FlightControllerMode mode) =>
            new(anchor, hasPlanarVelocity, planarVelocity, sentence, rockSeat1, rockSeat2, rockSeat3, station,
                mode, evadeVelocity, evadeUrgency);

        public AnchoredBuilder Evade(Vector2 velocity, float urgency) =>
            new(anchor, hasPlanarVelocity, planarVelocity, sentence, rockSeat1, rockSeat2, rockSeat3, station,
                controller, velocity, Mathf.Clamp01(urgency));

        /// <summary>Polar velocity in the anchor frame: radial > 0 closes along the LOS, tangential > 0 orbits CCW; non-Position frames swap the basis forward for the anchor's facing or motion direction.</summary>
        public AnchoredBuilder Velocity(float radial, float tangential, float authority,
            ReferentFrame frame = ReferentFrame.Position)
        {
            var next = sentence;
            next.vel = new VelSlot
            {
                armed = true,
                radialSpeed = radial,
                tangentialSpeed = tangential,
                weight = authority,
                frame = frame,
            };
            return new AnchoredBuilder(anchor, false, default, next, rockSeat1, rockSeat2, rockSeat3, station,
                controller, evadeVelocity, evadeUrgency);
        }

        /// <summary>The VEL slot bound to a rock: polar velocity relative to the rock's motion. Rocks have no facing: the Facing frame degrades to world axes (rock referents resolve with yaw 0).</summary>
        public AnchoredBuilder Velocity(in AsteroidRef rock, float radial, float tangential, float authority,
            ReferentFrame frame = ReferentFrame.Position)
        {
            var bound = Bind(rock, out var referent);
            var next = bound.sentence;
            next.vel = new VelSlot
            {
                armed = true,
                radialSpeed = radial,
                tangentialSpeed = tangential,
                weight = authority,
                referent = referent,
                frame = frame,
            };
            return new AnchoredBuilder(bound.anchor, false, default, next,
                bound.rockSeat1, bound.rockSeat2, bound.rockSeat3, bound.station,
                bound.controller, bound.evadeVelocity, bound.evadeUrgency);
        }

        /// <summary>A world-plane velocity reference while the other slots stay anchored.</summary>
        public AnchoredBuilder Planar(Vector2 velocity)
        {
            var next = sentence;
            next.vel = default;
            return new AnchoredBuilder(anchor, true, velocity, next, rockSeat1, rockSeat2, rockSeat3, station,
                controller, evadeVelocity, evadeUrgency);
        }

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

        /// <summary>Binds a formation slot as referent 1: POS at the slot and VEL matching its motion, flown deterministically so the formation holds crisp geometry.</summary>
        public AnchoredBuilder Station(FormationStation station, float positionAuthority, float velocityAuthority)
        {
            if (station == null)
                throw new ArgumentNullException(nameof(station));
            if (rockSeat1.IsBound)
                throw new InvalidOperationException("A station takes referent 1, but a rock already holds that seat.");
            var next = sentence;
            next.pos = new PosSlot { armed = true, weight = positionAuthority, referent = StationSeat };
            next.vel = new VelSlot { armed = true, weight = velocityAuthority, referent = StationSeat };
            return new AnchoredBuilder(anchor, false, default, next, rockSeat1, rockSeat2, rockSeat3, station,
                FlightControllerMode.Deterministic, evadeVelocity, evadeUrgency);
        }

        /// <summary>The AIM slot bound to a rock: nose offset around the rock's intercept point.</summary>
        public AnchoredBuilder Facing(in AsteroidRef rock, float offsetRad, float authority)
        {
            var bound = Bind(rock, out var referent);
            var next = bound.sentence;
            next.aim = new AimSlot
            {
                armed = true,
                offsetRad = offsetRad,
                weight = authority,
                referent = referent,
            };
            return bound.With(next);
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

        /// <summary>The POS slot bound to a rock. Rocks have no facing: the Facing frame degrades to world axes (rock referents resolve with yaw 0).</summary>
        public AnchoredBuilder Position(in AsteroidRef rock, float offsetR, float offsetThetaRad,
            float setpoint, float authority, ReferentFrame frame = ReferentFrame.Position)
        {
            var bound = Bind(rock, out var referent);
            var next = bound.sentence;
            next.pos = new PosSlot
            {
                armed = true,
                offsetR = offsetR,
                offsetThetaRad = offsetThetaRad,
                setpoint = setpoint,
                weight = authority,
                referent = referent,
                frame = frame,
            };
            return bound.With(next);
        }

        /// <summary>Hazard-repulsion authority over the turn-away branch (0 = no hazard shaping; the collision penalty stays).</summary>
        public AnchoredBuilder Field(float authority)
        {
            var next = sentence;
            next.field = new FieldSlot { armed = true, weight = authority };
            return With(next);
        }

        /// <summary>Signed authority over the anchor's fire-lane ray: &gt; 0 holds the lane, &lt; 0 dodges it. Referent pinned to the anchor — rocks have no facing.</summary>
        public AnchoredBuilder Lane(float authority)
        {
            var next = sentence;
            next.lane = new LaneSlot { armed = true, weight = authority };
            return With(next);
        }

        /// <summary>Finds the rock's existing seat or claims the next free one. Re-binding a slot to a new rock does not free the old seat, so an authoring sequence can exhaust all three — that misuse fails here, not silently downstream.</summary>
        private AnchoredBuilder Bind(in AsteroidRef rock, out int referent)
        {
            if (!rock.IsBound)
                throw new ArgumentException("A rock overload needs an actual rock — an unbound AsteroidRef would alias an empty seat.", nameof(rock));
            if (rockSeat1.Equals(rock)) { referent = 1; return this; }
            if (rockSeat2.Equals(rock)) { referent = 2; return this; }
            if (rockSeat3.Equals(rock)) { referent = 3; return this; }

            if (!rockSeat1.IsBound && station == null)
            {
                referent = 1;
                return new AnchoredBuilder(anchor, hasPlanarVelocity, planarVelocity, sentence, rock, rockSeat2, rockSeat3, station,
                    controller, evadeVelocity, evadeUrgency);
            }
            if (!rockSeat2.IsBound)
            {
                referent = 2;
                return new AnchoredBuilder(anchor, hasPlanarVelocity, planarVelocity, sentence, rockSeat1, rock, rockSeat3, station,
                    controller, evadeVelocity, evadeUrgency);
            }
            if (!rockSeat3.IsBound)
            {
                referent = 3;
                return new AnchoredBuilder(anchor, hasPlanarVelocity, planarVelocity, sentence, rockSeat1, rockSeat2, rock, station,
                    controller, evadeVelocity, evadeUrgency);
            }
            throw new InvalidOperationException(station == null
                ? "Sentence already binds three distinct rocks — re-binding a slot never frees its seat."
                : "A station holds seat 1, so the sentence binds at most two distinct rocks.");
        }

        public static implicit operator NavObjective(AnchoredBuilder builder) =>
            new(true, builder.anchor, builder.hasPlanarVelocity, builder.planarVelocity, builder.sentence,
                builder.rockSeat1, builder.rockSeat2, builder.rockSeat3, builder.station,
                controller: builder.controller, evadeVelocity: builder.evadeVelocity, evadeUrgency: builder.evadeUrgency);
    }
}
