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
        Locale = 1 << 5,
        Armories = 1 << 6,
        SearchSeconds = 1 << 7,
        RepairStations = 1 << 8,
        ModStations = 1 << 9,
        WaveCap = 1 << 10,
    }

    /// <summary>
    /// A preview layout flown as one run sector of the game run with one pacing tier's values. Each ticked
    /// field of <see cref="own"/> replaces the tier's value with the fixture's own.
    /// </summary>
    [Serializable]
    public sealed class PreviewFixture
    {
        [Tooltip("The preview layout this fixture flies in place of the run sector's own layout.")]
        public Sector layout;

        [Tooltip("The game run's run sector this fixture flies as: its faction, world look and pacing.")]
        public RunSector source;

        [Tooltip("Which of the run sector's pacing assets the fixture starts from: 0 its first-position pacing, " +
                 "1 its second, 2 its third. It picks values only; the fixture still flies where its playtest or replay deals it.")]
        [Range(0, 2)] public int pacingTier;

        [Tooltip("Which fields keep this fixture's own value instead of the run sector's.")]
        public PreviewFixtureOwn own;

        [Tooltip("This fixture's own pacing values; only the fields ticked in Own apply.")]
        public PacingBlock values = new();

        [Tooltip("The sky shown when Sky is ticked in Own; any sky, even one outside the run sector's list.")]
        public LocaleSky locale;

        public DealtSector Resolve(SectorRun run, int position)
        {
            if (!run) throw new ArgumentNullException(nameof(run));
            if (!layout)
                throw new InvalidOperationException($"A fixture of run sector '{SourceName}' names no layout.");
            if (!source)
                throw new InvalidOperationException($"The {layout.name} fixture names no run sector.");
            var ownsLocale = (own & PreviewFixtureOwn.Locale) != 0;
            if (ownsLocale && !locale)
                throw new InvalidOperationException($"The {layout.name} fixture ticks its locale and names none.");
            DealtSector dealt;
            try
            {
                dealt = run.DealtAt(source, pacingTier, position);
            }
            catch (ArgumentException foreign)
            {
                throw new InvalidOperationException($"The {layout.name} fixture: {foreign.Message}", foreign);
            }
            var pacing = dealt.Pacing.ToBlock();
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
            return dealt.With(layout, pacing, ownsLocale ? locale : dealt.Locale);
        }

        private string SourceName => source ? source.name : "none";
    }
}
