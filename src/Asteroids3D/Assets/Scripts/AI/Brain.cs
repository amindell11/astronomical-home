using System;
using AI.Context;
using AI.Jobs.Search;
using AI.Tactics;
using UnityEngine;
using AI.Strategy;
using Ships.Registry;
using Ships.Command;

namespace AI
{
    /// <summary>The swappable decision unit: maps the per-tick world model to a <see cref="BrainDecision"/>.
    /// The hosting <see cref="AIFlight"/> routes each lane to its own consumer.
    /// A tactics pilot publishes stance changes; other brains stay on Engage.</summary>
    public abstract class Brain : MonoBehaviour
    {
        /// <summary>Null for a brain that picks no tactic.</summary>
        public Tactic? CurrentTactic { get; protected set; }

        public TacticalStance CurrentStance { get; private set; } = TacticalStance.Engage;
        public virtual Posture? CommittedPosture => null;

        public event Action<TacticalStance, TacticalStance> StanceChanged;

        protected void SetStance(TacticalStance next)
        {
            if (next == CurrentStance) return;
            var prev = CurrentStance;
            CurrentStance = next;
            StanceChanged?.Invoke(prev, next);
        }

        /// <summary>While true the flight leaves the senses still: an owner's route never sights a target.</summary>
        internal virtual bool SensesHeld => false;

        [Tooltip("How this brain hunts a target that concealed itself: the press, sweep and give-up knobs every faction shares. Required on live-targeting pilots.")]
        [SerializeField] internal SearchSettings searchSettings;

        private SearchLastSeen search;

        internal bool SearchSpent => search is { Active: true, GaveUp: true };

        internal SearchLastSeen Search => search;

        /// <summary>Decide this tick's action; null when no decision is available (mid-transition, or no live target).</summary>
        public abstract BrainDecision? Decide(AIContext ctx);

        /// <summary>The decision the flight routes: the brain's own, unless a target it was bound to concealed itself and the decision binds no other live ship, when the last-seen search flies instead until it gives up.</summary>
        internal BrainDecision? Tick(AIContext ctx)
        {
            TrackSearch(ctx);
            var decided = Decide(ctx);
            if (search is not { Active: true }) return decided;
            // A spent search outlives its roam, but not a fight with another live ship.
            if (decided.HasValue && Binds(ctx.Scout.Registry, decided.Value.nav, search.Hunted)
                && (!search.GaveUp || decided.Value.nav.TryGetAnchorId(out _)))
            {
                search.End();
                return decided;
            }
            return search.GaveUp || decided is { nav: { HoldsCourse: true } }
                ? decided : search.Fly(ctx.Self.Kinematics, ctx.Self.Dynamics.maxSpeed);
        }

        private void TrackSearch(AIContext ctx)
        {
            if (search is { Active: true })
            {
                if (search.StillHidden(ctx.Scout.Registry))
                {
                    search.Advance(ctx.Self.Kinematics, Time.fixedDeltaTime);
                    return;
                }
                search.End();
            }

            var bound = ctx.AnchorShip;
            if (ctx.Anchor is not { } last || !bound || !bound.gameObject.activeInHierarchy || !bound.Lock.IsConcealed)
                return;
            search ??= new SearchLastSeen(searchSettings
                ? searchSettings
                : throw new InvalidOperationException(
                    $"{name} hunts a concealed target but has no search settings."));
            search.Begin(last, ctx.AnchorSeen);
            search.Advance(ctx.Self.Kinematics, 0f);
        }

        // The concealed last anchor cannot bind, so only another ship needs the registry.
        private static bool Binds(IShipRegistry registry, in NavObjective nav, ShipId concealed) =>
            !nav.TryGetAnchorId(out var id)
            || id != concealed && registry.TryGetShip(id, out var ship) && ship && !ship.Lock.IsConcealed;

        public virtual void ResetState()
        {
            search?.End();
            SetStance(TacticalStance.Engage);
        }
    }
}
