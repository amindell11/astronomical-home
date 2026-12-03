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
    /// One run sector dealt to one run position with one sky: the only sector identity a session loads
    /// and its modules read. <see cref="Position"/> is where it lands in the deal being flown; its pacing is
    /// a copy of one pacing tier's asset, the same position in a real deal and a preview's pick otherwise,
    /// so nothing a sector reads leads back to the authored run sector. Every instance has passed its
    /// layout's readers.
    /// </summary>
    public sealed class DealtSector
    {
        public Sector Layout { get; }
        public int Position { get; }
        public Faction Faction { get; }
        public LocaleSky Sky { get; }
        public AsteroidSpawnSettings Rocks { get; }
        public SectorScenery Scenery { get; }
        public StationDress StationDress { get; }
        public FixedJumpGate JumpGate { get; }
        public PacingBlock Pacing { get; }

        /// <summary>The run sector's prefab name, for messages and records.</summary>
        public string Name { get; }

        internal DealtSector(RunSector source, int position, LocaleSky sky) : this(source, position, sky, position) { }

        internal DealtSector(RunSector source, int position, LocaleSky sky, int pacingTier)
        {
            if (!source) throw new ArgumentNullException(nameof(source));
            if (!sky) throw new ArgumentNullException(nameof(sky));
            if (!source.Skies.Contains(sky))
                throw new ArgumentException($"Run sector '{source.name}' does not list sky '{sky.name}'.", nameof(sky));
            Layout = source.Layout;
            Position = position;
            Faction = source.Faction;
            Sky = sky;
            Rocks = source.Rocks;
            Scenery = source.Scenery;
            StationDress = source.StationDress;
            JumpGate = source.JumpGate;
            Pacing = source.PacingAt(pacingTier).block.Copy();
            Name = source.name;
            Layout.CheckDealt(this);
        }

        private DealtSector(DealtSector from, Sector layout, PacingBlock pacing, LocaleSky sky)
        {
            Layout = layout;
            Position = from.Position;
            Faction = from.Faction;
            Sky = sky;
            Rocks = from.Rocks;
            Scenery = from.Scenery;
            StationDress = from.StationDress;
            JumpGate = from.JumpGate;
            Pacing = pacing;
            Name = from.Name;
            Layout.CheckDealt(this);
        }

        /// <summary>A checked copy with each non-null argument replacing its value; any sky is allowed.</summary>
        public DealtSector With(Sector layout = null, PacingBlock pacing = null, LocaleSky sky = null) =>
            new(this, layout ? layout : Layout, (pacing ?? Pacing).Copy(), sky ? sky : Sky);
    }
}
