using System;
using System.Globalization;
using UnityEngine;

namespace Game.Runs
{
    /// <summary>
    /// A playtester's note, as one JSON line beside the run records. For completed runs,
    /// <see cref="runEndedUtc"/> pairs the note with the record. Notes outside the results screen have no end time.
    /// </summary>
    [Serializable]
    public struct RunFeedback
    {
        public string schema;
        public string runEndedUtc;
        public string writtenUtc;
        public string outcome;
        public string sector;
        public BuildIdentity buildIdentity;
        public string note;

        public const string SchemaId = "run-feedback-v1";

        public static RunFeedback Of(in RunRecord run, DateTime writtenUtc, string note) =>
            New(run.endedUtc, run.outcome, run.sector, run.buildIdentity, writtenUtc, note);

        public static RunFeedback DuringRun(int sectorIndex, in BuildIdentity identity, DateTime writtenUtc, string note) =>
            New(string.Empty, "in-progress", $"Sector {sectorIndex + 1}", identity, writtenUtc, note);

        public static RunFeedback InHangar(in BuildIdentity identity, DateTime writtenUtc, string note) =>
            New(string.Empty, "between-runs", "Hangar", identity, writtenUtc, note);

        private static RunFeedback New(string runEndedUtc, string outcome, string sector, in BuildIdentity identity,
            DateTime writtenUtc, string note) => new()
        {
            schema = SchemaId,
            runEndedUtc = runEndedUtc,
            writtenUtc = writtenUtc.ToString(RunRecord.EndedUtcFormat, CultureInfo.InvariantCulture),
            outcome = outcome,
            sector = sector,
            buildIdentity = identity,
            note = note,
        };

        public string ToJsonLine() => JsonUtility.ToJson(this);
    }
}
