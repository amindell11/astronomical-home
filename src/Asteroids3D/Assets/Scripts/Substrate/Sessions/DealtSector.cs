using System;
using System.Linq;
using Asteroids.Spawning;
using Objectives;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Scenery;
using Substrate.Sectors.Elements.Stations.Visual;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;

namespace Substrate.Sessions
{
    /// <summary>
    /// One run sector dealt to one run position with one locale: the only sector identity a session loads
    /// and hands its modules. <see cref="Position"/> is where it lands in the deal being flown; its pacing is
    /// a read-only copy of one pacing tier's asset, the same position in a real deal and a preview's pick
    /// otherwise. Only <see cref="SectorRun"/> constructs one, and each has passed its layout's readers.
    /// </summary>
    public sealed class DealtSector
    {
        private readonly StationDress stationDress;

        public Sector Layout { get; }
        public int Position { get; }
        public Faction Faction { get; }
        public LocaleSky Locale { get; }
        public AsteroidSpawnSettings Rocks { get; }
        public SectorScenery Scenery { get; }
        public FixedJumpGate JumpGate { get; }
        public DealtPacing Pacing { get; }

        /// <summary>The run sector's prefab name, for messages and records.</summary>
        public string Name { get; }

        /// <summary>A fresh copy on each read, so no reader can repaint another's stations or the run sector's.</summary>
        public StationDress StationDress => Copy(stationDress);

        internal DealtSector(SectorRun.DealKey key, RunSector source, int position, LocaleSky locale, int pacingTier)
            : this(key, source, position, locale, source ? source.PacingAt(pacingTier).block : null)
        {
            if (!source.Locales.Contains(locale))
                throw new ArgumentException($"Run sector '{source.name}' does not list locale '{locale.name}'.",
                    nameof(locale));
            Layout.CheckDealt(this);
        }

        internal DealtSector(SectorRun.DealKey key, DealtSector from, Sector layout, PacingBlock pacing,
            LocaleSky locale)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (from == null) throw new ArgumentNullException(nameof(from));
            if (!layout) throw new ArgumentNullException(nameof(layout));
            if (pacing == null) throw new ArgumentNullException(nameof(pacing));
            if (!locale) throw new ArgumentNullException(nameof(locale));
            Layout = layout;
            Position = from.Position;
            Faction = from.Faction;
            Locale = locale;
            Rocks = from.Rocks;
            Scenery = from.Scenery;
            stationDress = Copy(from.stationDress);
            JumpGate = from.JumpGate;
            Pacing = new DealtPacing(pacing);
            Name = from.Name;
            Layout.CheckDealt(this);
        }

        private DealtSector(SectorRun.DealKey key, RunSector source, int position, LocaleSky locale, PacingBlock pacing)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (!source) throw new ArgumentNullException(nameof(source));
            if (!locale) throw new ArgumentNullException(nameof(locale));
            Layout = source.Layout;
            Position = position;
            Faction = source.Faction;
            Locale = locale;
            Rocks = source.Rocks;
            Scenery = source.Scenery;
            stationDress = Copy(source.StationDress);
            JumpGate = source.JumpGate;
            Pacing = new DealtPacing(pacing);
            Name = source.name;
        }

        /// <summary>
        /// The preview copy: this sector at its position, faction and world look, on <paramref name="layout"/> with
        /// <paramref name="pacing"/> under <paramref name="locale"/>, any locale allowed. Each value is final; none may be null.
        /// </summary>
        internal DealtSector With(Sector layout, PacingBlock pacing, LocaleSky locale) =>
            SectorRun.Restage(this, layout, pacing, locale);

        private static StationDress Copy(StationDress dress)
        {
            dress.palettes = dress.palettes?.ToArray();
            return dress;
        }
    }
}
