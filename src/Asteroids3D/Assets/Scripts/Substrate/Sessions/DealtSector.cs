using System;
using Substrate.Sectors;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;

namespace Substrate.Sessions
{
    /// <summary>
    /// One visit to a sector prefab: the only sector identity a session loads and hands its modules.
    /// <see cref="Position"/> is where it lands in the deal being flown. Everything authored about the
    /// place stays on the prefab. A staged visit may choose a different asteroid layout seed. Only
    /// <see cref="SectorRun"/> constructs one, by convention inside this one assembly, and each has passed its
    /// layout's readers.
    /// </summary>
    public sealed class DealtSector
    {
        internal DealtSector(Sector layout, int position, LocaleSky locale, int? asteroidLayoutSeed)
        {
            if (!layout) throw new ArgumentNullException(nameof(layout));
            if (!locale) throw new ArgumentNullException(nameof(locale));
            Layout = layout;
            Position = position;
            Locale = locale;
            AsteroidLayoutSeed = asteroidLayoutSeed;
            Layout.CheckDealt(this);
        }

        public Sector Layout { get; }
        public int Position { get; }
        public LocaleSky Locale { get; }
        public int? AsteroidLayoutSeed { get; }
        public Faction Faction => Layout.Faction;

        /// <summary>The sector prefab's name, for messages and records.</summary>
        public string Name => Layout.name;
    }
}
