using System;
using System.Collections;
using System.Linq;
using Ships;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sessions;

namespace Substrate.Sectors.Elements.Stations
{
    /// <summary>
    /// A sector's mod stations, as many as the run row names, spaced from its repair stations. A fly-in spends
    /// that station's one claim, and <see cref="Claims"/> counts them for the host's lull pick. With a live hunt,
    /// the sector's wave director windows them: the first is offered through the hunt and in every later lull,
    /// the rest from the lull after phase two, and all in a closing lull. A closed window keeps the claim.
    /// With no hunt running, every station stays live.
    /// The rulings: https://github.com/amindell11/astronomical-home/issues/1872
    /// </summary>
    public class ModStation : FindStation, ISectorRowReader
    {
        private int stationCount;
        private WaveDirector director;

        public override StationKind Kind => StationKind.Mod;

        /// <summary>Stations claimed this sector; the host opens one lull pick per claim.</summary>
        public int Claims { get; private set; }

        protected override int StationsPerSector => stationCount;

        protected override float Supply => 1f;

        protected override bool Offers(int index) => director && HuntLive ? InWindow(index) : Open;

        protected override void CloseStation(Station station) => station.Close();

        public override IEnumerator Setup(SectorBuildContext ctx)
        {
            stationCount = ctx.Row.modStations;
            Claims = 0;
            director = ctx.Sector.Spawners.OfType<WaveDirector>().FirstOrDefault();
            return base.Setup(ctx);
        }

        private bool InWindow(int index)
        {
            var phase = director.Phase;
            if (phase.Done) return false;
            if (phase.Closing || (index == 0 && Open)) return true;
            if (!director.EarnedLull && (!phase.InLull || phase.InOpeningLull)) return false;
            // A scheduled lull's index names the upcoming phase; an earned lull's, the current one.
            return index == 0 || phase.Index >= (director.EarnedLull ? 1 : 2);
        }

        public void CheckRow(SectorEntry row)
        {
            if (row.modStations < 0)
                throw new InvalidOperationException(
                    $"ModStation on '{name}' places the row's mod stations, and the row asks for {row.modStations}.");
            CheckDress(row, row.modStations);
        }

        protected override void Visit(Station station, Ship hero, float deltaTime)
        {
            station.Draw(station.SupplyLeft);
            Claims++;
        }

#if UNITY_EDITOR
        internal void Configure(float distance, SectorHunt hunt = null, float spacing = 0f,
            RepairStation repairs = null)
        {
            ConfigurePlacement(distance, hunt, spacing, repairs ? new FindStation[] { repairs } : Array.Empty<FindStation>());
        }
#endif
    }
}
