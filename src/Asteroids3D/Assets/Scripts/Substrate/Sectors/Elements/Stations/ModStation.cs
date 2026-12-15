using System;
using System.Collections;
using System.Linq;
using Balance;
using Ships;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements.Stations
{
    /// <summary>
    /// A sector's mod stations, each with one claim; <see cref="Claims"/> feeds the host's lull pick. With a live
    /// hunt the wave director windows them: the first through the hunt and every later lull, the rest from the
    /// lull after phase two, all in the closing lull. A closed window keeps the claim.
    /// The rulings: https://github.com/amindell11/astronomical-home/issues/1872
    /// </summary>
    public class ModStation : FindStation, IDealtSectorReader
    {
        [Tooltip("Mod stations this sector places, each claimed once for one lull pick. 0 places none; " +
                 "each one more is one more mod the run can take in this sector.")]
        [Stat, SerializeField, Min(0)] private int modStations;
        [Tooltip("Places this sector's first mod station 80 units straight ahead of the arrival point, before any " +
                 "authored site, and every other station spaces from that point.")]
        [SerializeField] private bool leadsAhead;

        private WaveDirector director;

        public override StationKind Kind => StationKind.Mod;

        /// <summary>Stations claimed this sector; the host opens one lull pick per claim.</summary>
        public int Claims { get; private set; }

        internal int AuthoredCount => modStations;

        protected override int StationsPerSector => modStations;

        protected override float Supply => 1f;

        public override bool LeadsOpening => leadsAhead;

        protected override bool Offers(int index) => director && HuntLive ? InWindow(index) : Open;

        protected override float OpenSecondsLeft(int index) => director && HuntLive
            ? Mathf.Max(base.OpenSecondsLeft(index), director.LullWindowSecondsLeft(0f))
            : base.OpenSecondsLeft(index);

        protected override void CloseStation(Station station) => station.Close();

        protected override bool Wanted(Station station, Ship hero) => true;

        public override IEnumerator Setup(SectorBuildContext ctx)
        {
            Claims = 0;
            director = ctx.Sector.Spawners.OfType<WaveDirector>().FirstOrDefault();
            return base.Setup(ctx);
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
            CheckPlacement(dealt, modStations);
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
