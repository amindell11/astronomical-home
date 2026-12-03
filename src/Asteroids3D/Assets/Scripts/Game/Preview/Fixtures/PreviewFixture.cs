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
        Sky = 1 << 5,
        Armories = 1 << 6,
        SearchSeconds = 1 << 7,
        RepairStations = 1 << 8,
        ModStations = 1 << 9,
        WaveCap = 1 << 10,
    }

    /// <summary>
    /// A preview layout flown as one run sector of the game run at one position. <see cref="Resolve"/>
    /// deals <see cref="source"/> to <see cref="position"/>, then swaps in <see cref="layout"/>, each ticked
    /// pacing field from <see cref="values"/>, and <see cref="sky"/> when Sky is ticked.
    /// </summary>
    [Serializable]
    public sealed class PreviewFixture
    {
        [Tooltip("The preview layout this fixture flies in place of the run sector's own layout.")]
        public Sector layout;

        [Tooltip("The game run's run sector this fixture flies as: its faction, world look and pacing.")]
        public RunSector source;

        [Tooltip("The run position the run sector is dealt to, from 0 (first) to 2 (third); picks its pacing asset.")]
        [Min(0)] public int position;

        [Tooltip("Which fields keep this fixture's own value instead of the run sector's.")]
        public PreviewFixtureOwn own;

        [Tooltip("This fixture's own pacing values; only the fields ticked in Own apply.")]
        public PacingBlock values = new();

        [Tooltip("The sky shown when Sky is ticked in Own; any sky, even one outside the run sector's list.")]
        public LocaleSky sky;

        public DealtSector Resolve(SectorRun run)
        {
            if (!run) throw new ArgumentNullException(nameof(run));
            if (!source)
                throw new InvalidOperationException($"The {LayoutName} fixture names no run sector.");
            DealtSector dealt;
            try
            {
                dealt = run.DealtAt(source, position);
            }
            catch (ArgumentException foreign)
            {
                throw new InvalidOperationException($"The {LayoutName} fixture: {foreign.Message}", foreign);
            }
            var pacing = dealt.Pacing.Copy();
            if ((own & PreviewFixtureOwn.Elite) != 0) pacing.elite = values.elite;
            if ((own & PreviewFixtureOwn.Waves) != 0) pacing.phases = values.phases;
            if ((own & PreviewFixtureOwn.WaveCap) != 0)
            {
                pacing.rivalCap = values.rivalCap;
                pacing.minionCap = values.minionCap;
            }
            if ((own & PreviewFixtureOwn.Patrols) != 0) pacing.patrols = values.patrols;
            if ((own & PreviewFixtureOwn.Armories) != 0) pacing.armories = values.armories;
            if ((own & PreviewFixtureOwn.SearchSeconds) != 0) pacing.searchSeconds = values.searchSeconds;
            if ((own & PreviewFixtureOwn.RepairStations) != 0) pacing.repairStations = values.repairStations;
            if ((own & PreviewFixtureOwn.ModStations) != 0) pacing.modStations = values.modStations;
            if ((own & PreviewFixtureOwn.Field) != 0) pacing.field = values.field;
            return dealt.With(layout, pacing, (own & PreviewFixtureOwn.Sky) != 0 ? sky : null);
        }

        private string LayoutName => layout ? layout.name : "unnamed";
    }
}
