using System;
using System.Collections;
using System.Linq;
using Balance;
using Ships;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements.Stations
{
    /// <summary>
    /// A sector's mod stations, each with one claim; <see cref="Claims"/> feeds the host's lull pick. With a live
    /// hunt the wave director windows them: the first through the hunt and every later lull, the rest from the
    /// lull after phase two, all in the closing lull. Shoal opens its second station between relay completions.
    /// A closed window keeps the claim. The guided
    /// opening's first station requires a dock confirmation in presented runs.
    /// Veil offers both authored stations from arrival.
    /// The rulings: https://github.com/amindell11/astronomical-home/issues/1872
    /// </summary>
    public class ModStation : FindStation, IDealtSectorReader
    {
        [Tooltip("Mod stations this sector places, each claimed once for one lull pick. 0 places none; " +
                 "each one more is one more mod the run can take in this sector.")]
        [Stat, SerializeField, Min(0)] private int modStations;
        [Tooltip("Places this sector's first mod station 130 world units straight ahead of the arrival point instead of an " +
                 "authored site; every other station spaces from that point. Disable to use the regular placement sites.")]
        [SerializeField] private bool leadsAhead;

        private WaveDirector director;
        private PhaseSpineModule relaySpine;
        private PhaseSpineModule guardedSpine;
        private PhaseSpineModule ambushSpine;
        private Ship boundHero;
        private bool dockRequested;

        public override StationKind Kind => StationKind.Mod;

        public bool AwaitingDockConfirm => !guardedSpine && GuidedOpening && PresentationEnabled && Stations.Count > 0
            && Offered(0) && Stations[0].Zone.IsPlayerInZone;

        /// <summary>Stations claimed this sector; the host opens one lull pick per claim.</summary>
        public int Claims { get; private set; }

        internal int AuthoredCount => modStations;

        protected override int StationsPerSector => modStations;

        protected override float Supply => 1f;

        public override bool LeadsOpening => leadsAhead;

        protected override bool PinAuthoredSites => guardedSpine || ambushSpine;

        protected override bool Offers(int index) => ambushSpine
            ? true
            : guardedSpine
            ? guardedSpine.OffersGuardedSiteMod(index)
            : relaySpine
            ? relaySpine.OffersRelayMod(index)
            : director && HuntLive ? InWindow(index) : Open;

        protected override float OpenSecondsLeft(int index) => relaySpine || guardedSpine || ambushSpine ? float.PositiveInfinity : director && HuntLive
            ? Mathf.Max(base.OpenSecondsLeft(index), director.LullWindowSecondsLeft(0f))
            : base.OpenSecondsLeft(index);

        protected override void CloseStation(Station station) => station.Close();

        protected override bool Wanted(Station station, Ship hero) => true;

        public override IEnumerator Setup(SectorBuildContext ctx)
        {
            var spine = ctx.Sector.Module<PhaseSpineModule>();
            relaySpine = spine && spine.RepairRelays ? spine : null;
            guardedSpine = spine && spine.GuardedSites ? spine : null;
            ambushSpine = spine && spine.AmbushRun ? spine : null;
            if (guardedSpine || ambushSpine) CheckDealt(ctx.Dealt);
            Claims = 0;
            dockRequested = false;
            boundHero = ctx.Hero;
            if (boundHero) boundHero.JumpRequested += OnDockRequested;
            director = ctx.Sector.Spawners.OfType<WaveDirector>().FirstOrDefault();
            return base.Setup(ctx);
        }

        public override IEnumerator Teardown(SectorBuildContext ctx)
        {
            UnbindHero();
            relaySpine = null;
            guardedSpine = null;
            ambushSpine = null;
            dockRequested = false;
            return base.Teardown(ctx);
        }

        private void OnDestroy() => UnbindHero();

        private void UnbindHero()
        {
            if (boundHero) boundHero.JumpRequested -= OnDockRequested;
            boundHero = null;
        }

        private void OnDockRequested()
        {
            if (AwaitingDockConfirm) dockRequested = true;
        }

        protected override bool NeedsConfirm(Station station, int index) =>
            !guardedSpine && index == 0 && GuidedOpening && PresentationEnabled;

        protected override bool ConsumeConfirm(Station station, int index)
        {
            if (!dockRequested) return false;
            dockRequested = false;
            return true;
        }

        protected override void Watch(Station station, float deltaTime)
        {
            if (station == Stations[0] && !station.Zone.IsPlayerInZone) dockRequested = false;
        }

        private bool InWindow(int index)
        {
            var phase = director.Phase;
            if (phase.Done) return false;
            if (phase.Closing || (index == 0 && Open)) return true;
            if (!phase.InLull || phase.InOpeningLull) return false;
            // A lull's index names the upcoming phase.
            return index == 0 || phase.Index >= 2;
        }

        public void CheckDealt(DealtSector dealt)
        {
            if (modStations < 0)
                throw new InvalidOperationException($"ModStation on '{name}' asks for {modStations} mod stations.");
            var spine = dealt.Layout.Module<PhaseSpineModule>();
            var guardedSites = spine && spine.GuardedSites;
            var ambushRun = spine && spine.AmbushRun;
            if (guardedSites && modStations != PhaseSpineModule.GuardedSiteCount)
                throw new InvalidOperationException($"ModStation on '{name}' needs one station at each outer strongpoint.");
            CheckPlacement(dealt, modStations, guardedSites || ambushRun);
        }

        protected override void Visit(Station station, Ship hero, float deltaTime)
        {
            station.Draw(station.SupplyLeft);
            Claims++;
        }

#if UNITY_EDITOR
        internal void NoteClaim() => Claims++;

        internal void Configure(float distance, SectorHunt hunt = null, float spacing = 0f,
            RepairStation repairs = null, int modStations = 0, bool leadsAhead = false)
        {
            this.modStations = modStations;
            this.leadsAhead = leadsAhead;
            ConfigurePlacement(distance, hunt, spacing, repairs ? new FindStation[] { repairs } : Array.Empty<FindStation>());
        }
#endif
    }
}
