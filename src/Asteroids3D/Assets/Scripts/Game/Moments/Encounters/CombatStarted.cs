using System;
using System.Collections.Generic;
using System.Globalization;

namespace Game.Moments.Encounters
{
    public sealed class CombatStarted : IRunMoment
    {
        public const string StartedSlot = "combat-start";

        /// <summary>1-based.</summary>
        public int Sector { get; }
        public string Faction { get; }

        /// <summary>A wave after the sector's first, which speaks only on the companion's chance roll.</summary>
        public bool LaterWave { get; }
        public string Slot => StartedSlot;
        public IReadOnlyDictionary<string, string> Facts { get; }

        public CombatStarted(int sector, string faction, bool laterWave)
        {
            if (faction == null) throw new ArgumentNullException(nameof(faction));
            Sector = sector;
            Faction = faction;
            LaterWave = laterWave;
            Facts = new Dictionary<string, string>
            {
                ["sector"] = sector.ToString(CultureInfo.InvariantCulture),
                ["faction"] = faction
            };
        }
    }
}
