using AI.Context;
using AI.Jobs;
using AI.Tactics;
using UnityEngine;
using AI.Strategy;
using Ships.Registry;

namespace AI
{
    /// <summary>The swappable decision unit: maps the per-tick world model to a <see cref="BrainDecision"/>. It decides, never actuates — the hosting <see cref="AIFlight"/> routes each lane to its own consumer. Installed through <see cref="AIFlight.InstallBrain{T}"/> or authored on the pilot prefab.</summary>
    public abstract class Brain : MonoBehaviour
    {
        /// <summary>Null for a brain that picks no tactic.</summary>
        public Tactic? CurrentTactic { get; protected set; }

        /// <summary>While true the flight leaves the senses still: an owner's route never sights a target.</summary>
        internal virtual bool SensesHeld => false;

        /// <summary>Decide this tick's action; null when no decision is available (mid-transition, or no live target).</summary>
        public abstract BrainDecision? Decide(AIContext ctx);

        /// <summary>The decision the flight routes: this brain's own, unless the anchor the flight last bound concealed itself and the decision cannot bind, when its last-seen point is hunted instead.</summary>
        internal BrainDecision? Tick(AIContext ctx)
        {
            var decided = Decide(ctx);
            var bound = ctx.AnchorShip;
            if (ctx.Anchor is not { } last || !bound || !bound.gameObject.activeInHierarchy || !bound.Lock.IsConcealed)
                return decided;
            return decided.HasValue && Binds(ctx.Scout.Registry, decided.Value.nav, last) ? decided : SearchLastSeen.Fly(last);
        }

        // The concealed last anchor cannot bind, so only another ship needs the registry.
        private static bool Binds(IShipRegistry registry, in NavObjective nav, ShipId concealed) =>
            !nav.TryGetAnchorId(out var id)
            || id != concealed && registry.TryGetShip(id, out var ship) && ship && !ship.Lock.IsConcealed;

        /// <summary>Discard accumulated decision state so the next Decide behaves as freshly initialized.</summary>
        public virtual void ResetState() { }
    }
}
