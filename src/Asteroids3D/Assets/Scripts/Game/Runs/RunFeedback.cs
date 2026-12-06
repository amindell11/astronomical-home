using System;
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

        public static RunFeedback Of(in RunRecord run, DateTime writtenUtc, string note) => new()
        {
            schema = SchemaId,
            runEndedUtc = run.endedUtc,
            writtenUtc = writtenUtc.ToString(RunRecord.EndedUtcFormat, System.Globalization.CultureInfo.InvariantCulture),
            outcome = run.outcome,
            sector = run.sector,
            buildIdentity = run.buildIdentity,
            note = note,
        };

        public static RunFeedback DuringRun(int sectorIndex, in BuildIdentity identity, DateTime writtenUtc, string note) => new()
        {
            schema = SchemaId,
            runEndedUtc = string.Empty,
            writtenUtc = writtenUtc.ToString(RunRecord.EndedUtcFormat, System.Globalization.CultureInfo.InvariantCulture),
            outcome = "in-progress",
            sector = $"Sector {sectorIndex + 1}",
            buildIdentity = identity,
            note = note,
        };

        public static RunFeedback InHangar(in BuildIdentity identity, DateTime writtenUtc, string note) => new()
        {
            schema = SchemaId,
            runEndedUtc = string.Empty,
            writtenUtc = writtenUtc.ToString(RunRecord.EndedUtcFormat, System.Globalization.CultureInfo.InvariantCulture),
            outcome = "between-runs",
            sector = "Hangar",
            buildIdentity = identity,
            note = note,
        };

        public string ToJsonLine() => JsonUtility.ToJson(this);
    }
}
