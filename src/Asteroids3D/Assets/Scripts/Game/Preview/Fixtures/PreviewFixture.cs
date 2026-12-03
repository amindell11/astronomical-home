using System;
using Substrate.Sectors;
using Substrate.Services.Locales;
using Substrate.Sessions;
using UnityEngine;

namespace Game.Preview.Fixtures
{
    /// <summary>
    /// Which fields of a preview fixture keep the fixture's own value. Waves is the whole
    /// phases array.
    /// </summary>
    [Flags]
    public enum PreviewFixtureOwn
    {
        None = 0,
        Elite = 1 << 1,
        Waves = 1 << 2,
        Patrols = 1 << 3,
        Field = 1 << 4,
        Armories = 1 << 6,
        SearchSeconds = 1 << 7,
        RepairStations = 1 << 8,
        ModStations = 1 << 9,
        WaveCap = 1 << 10,
    }

    /// <summary>
    /// A sector prefab flown with one pacing asset's values under the fixture's own locale. Each ticked
    /// field of <see cref="own"/> replaces the pacing asset's value with the fixture's own.
    /// </summary>
    [Serializable]
    public sealed class PreviewFixture
    {
        [Tooltip("The sector prefab this fixture flies, with the faction and world look it holds.")]
        public Sector layout;

        [Tooltip("The pacing asset this fixture starts from. It picks values only; the fixture still flies where its playtest or replay deals it.")]
        public SectorPacing pacing;

        [Tooltip("Which fields keep this fixture's own value instead of the pacing asset's.")]
        public PreviewFixtureOwn own;

        [Tooltip("This fixture's own pacing values; only the fields ticked in Own apply.")]
        public PacingBlock values = new();

        [Tooltip("The sky this fixture shows; any sky, even one no run sector lists.")]
        public LocaleSky locale;

        public DealtSector Resolve(int position)
        {
            if (!layout)
                throw new InvalidOperationException($"A fixture paced by '{(pacing ? pacing.name : "none")}' names no layout.");
            if (!pacing)
                throw new InvalidOperationException($"The {layout.name} fixture names no pacing asset.");
            if (!locale)
                throw new InvalidOperationException($"The {layout.name} fixture names no locale.");
            var block = new DealtPacing(pacing.block).ToBlock();
            if ((own & PreviewFixtureOwn.Elite) != 0) block.elite = values.elite;
            if ((own & PreviewFixtureOwn.Waves) != 0) block.phases = values.phases;
            if ((own & PreviewFixtureOwn.WaveCap) != 0)
            {
                block.rivalCap = values.rivalCap;
                block.minionCap = values.minionCap;
            }
            if ((own & PreviewFixtureOwn.Patrols) != 0) block.patrols = values.patrols;
            if ((own & PreviewFixtureOwn.Armories) != 0) block.armories = values.armories;
            if ((own & PreviewFixtureOwn.SearchSeconds) != 0) block.searchSeconds = values.searchSeconds;
            if ((own & PreviewFixtureOwn.RepairStations) != 0) block.repairStations = values.repairStations;
            if ((own & PreviewFixtureOwn.ModStations) != 0) block.modStations = values.modStations;
            if ((own & PreviewFixtureOwn.Field) != 0) block.field = values.field;
            return SectorRun.Stage(layout, position, locale, block);
        }
    }
}
