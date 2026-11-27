using System;
using UnityEngine;

namespace Game.Runs
{
    /// <summary>
    /// One rating of a wave play from a play-lab build, one JSON line beside the run records.
    /// </summary>
    [Serializable]
    public struct PlayFeedback
    {
        public string schema;
        public string writtenUtc;
        public int sector;
        public string faction;
        public string play;
        public string stage;
        public int mirror;
        public int minions;
        public int rating;
        public string knobs;
        public BuildIdentity buildIdentity;

        public const string SchemaId = "play-feedback-v1";

        public static PlayFeedback Of(DateTime writtenUtc, int sector, string faction, string play, string stage,
            int mirror, int minions, int rating, string knobs, BuildIdentity buildIdentity) => new()
        {
            schema = SchemaId,
            writtenUtc = writtenUtc.ToString(RunRecord.EndedUtcFormat, System.Globalization.CultureInfo.InvariantCulture),
            sector = sector,
            faction = faction,
            play = play,
            stage = stage,
            mirror = mirror,
            minions = minions,
            rating = rating,
            knobs = knobs,
            buildIdentity = buildIdentity,
        };

        public string ToJsonLine() => JsonUtility.ToJson(this);
    }
}
