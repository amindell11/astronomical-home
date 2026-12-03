using System;
using System.Collections.Generic;
using System.Linq;
using Asteroids.Fields;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Phases;

namespace Substrate.Sessions
{
    /// <summary>
    /// A dealt sector's pacing: a read-only copy of a <see cref="PacingBlock"/>, so a sector part can write
    /// neither the shipped pacing asset nor the copy the sector's other parts read.
    /// </summary>
    public sealed class DealtPacing
    {
        private readonly SectorPhase[] phases;

        internal DealtPacing(PacingBlock block)
        {
            if (block == null) throw new ArgumentNullException(nameof(block));
            Elite = block.elite;
            phases = block.phases.ToArray();
            Phases = Array.AsReadOnly(phases);
            RivalCap = block.rivalCap;
            MinionCap = block.minionCap;
            Patrols = block.patrols;
            SearchSeconds = block.searchSeconds;
            RepairStations = block.repairStations;
            ModStations = block.modStations;
            Armories = block.armories;
            Field = block.field;
            OpeningLayout = block.openingLayout;
        }

        public EliteProfile Elite { get; }
        public IReadOnlyList<SectorPhase> Phases { get; }
        public int RivalCap { get; }
        public int MinionCap { get; }
        public int Patrols { get; }
        public float SearchSeconds { get; }
        public int RepairStations { get; }
        public int ModStations { get; }
        public int Armories { get; }
        public AsteroidFieldSettings Field { get; }
        public bool OpeningLayout { get; }

        /// <summary>A new authored block holding these values; editing it leaves this copy as it is.</summary>
        public PacingBlock ToBlock() => new()
        {
            elite = Elite,
            phases = phases.ToArray(),
            rivalCap = RivalCap,
            minionCap = MinionCap,
            patrols = Patrols,
            searchSeconds = SearchSeconds,
            repairStations = RepairStations,
            modStations = ModStations,
            armories = Armories,
            field = Field,
            openingLayout = OpeningLayout,
        };
    }
}
