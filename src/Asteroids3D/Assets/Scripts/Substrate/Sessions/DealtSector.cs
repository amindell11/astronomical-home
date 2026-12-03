using System;
using Substrate.Sectors;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;

namespace Substrate.Sessions
{
    /// <summary>
    /// One visit to a sector prefab: the only sector identity a session loads and hands its modules.
    /// <see cref="Position"/> is where it lands in the deal being flown; its pacing is a read-only copy.
    /// Everything authored about the place, its faction included, stays on the prefab. Only
    /// <see cref="SectorRun"/> constructs one, and each has passed its layout's readers.
    /// </summary>
    public sealed class DealtSector
    {
        internal DealtSector(SectorRun.DealKey key, Sector layout, int position, LocaleSky locale, PacingBlock pacing)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (!layout) throw new ArgumentNullException(nameof(layout));
            if (!locale) throw new ArgumentNullException(nameof(locale));
            if (pacing == null) throw new ArgumentNullException(nameof(pacing));
            Layout = layout;
            Position = position;
            Locale = locale;
            Pacing = new DealtPacing(pacing);
            Layout.CheckDealt(this);
        }

        public Sector Layout { get; }
        public int Position { get; }
        public LocaleSky Locale { get; }
        public DealtPacing Pacing { get; }
        public Faction Faction => Layout.Faction;

        /// <summary>The sector prefab's name, for messages and records.</summary>
        public string Name => Layout.name;
    }
}
