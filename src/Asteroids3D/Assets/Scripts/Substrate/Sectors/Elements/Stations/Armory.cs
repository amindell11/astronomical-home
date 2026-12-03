using System;
using System.Collections;
using Ships;
using Substrate.Sectors.Elements.Hunt;
using Balance;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements.Stations
{
    /// <summary>
    /// A sector's armories, as many as it names: each fly-in counts one claim in <see cref="Claims"/>,
    /// which the host reads to open the weapon pick. Only a taken weapon spends the station, through
    /// <see cref="Take"/>; a skip leaves it live, so flying back in claims again.
    /// </summary>
    public class Armory : FindStation, IDealtSectorReader
    {
        [Tooltip("Armories this sector places; each fly-in opens the weapon pick. 0 places none, so the " +
                 "loadout cannot change in this sector.")]
        [Stat, SerializeField, Min(0)] private int armories;

        private Station claimed;

        public override StationKind Kind => StationKind.Armory;

        /// <summary>Fly-ins this sector; the host opens one weapon pick per claim.</summary>
        public int Claims { get; private set; }

        protected override int StationsPerSector => armories;

        protected override float Supply => 1f;

        public override IEnumerator Setup(SectorBuildContext ctx)
        {
            Claims = 0;
            claimed = null;
            return base.Setup(ctx);
        }

        public void CheckDealt(DealtSector dealt)
        {
            if (armories < 0)
                throw new InvalidOperationException($"Armory on '{name}' asks for {armories} armories.");
            CheckPlacement(dealt, armories);
        }

        /// <summary>The weapon pick for the latest claim was taken: that armory is spent.</summary>
        public void Take()
        {
            if (claimed == null)
                throw new InvalidOperationException($"Armory on '{name}' was taken with no claim open.");
            claimed.Draw(claimed.SupplyLeft);
            claimed = null;
        }

        protected override void Enter(Station station)
        {
            claimed = station;
            Claims++;
        }

        protected override void Visit(Station station, Ship hero, float deltaTime) { }

#if UNITY_EDITOR
        internal void Configure(float distance, SectorHunt hunt = null, float spacing = 0f, int armories = 0,
            params FindStation[] spacedFrom)
        {
            this.armories = armories;
            ConfigurePlacement(distance, hunt, spacing, spacedFrom);
        }
#endif
    }
}
