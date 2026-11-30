#if UNITY_EDITOR
using System;
using Game.Runs;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode.Plays
{
    [Category("Bootstrap")]
    public class PlayFeedbackEditModeTests
    {
        [Test]
        public void Of_JsonLine_CarriesTheSchemaTheRatingAndThePlay_AndRoundTrips()
        {
            var written = new DateTime(2026, 11, 27, 12, 30, 0, DateTimeKind.Utc);
            var line = PlayFeedback.Of(written, 3, "shoal", "Pincer", "Imposing", -1, 4, 5, "{}",
                new BuildIdentity { commit = "abc", playtest = true }).ToJsonLine();

            StringAssert.Contains(PlayFeedback.SchemaId, line);
            StringAssert.Contains("\"rating\":5", line);
            StringAssert.Contains("Pincer", line);

            var read = JsonUtility.FromJson<PlayFeedback>(line);
            Assert.AreEqual(PlayFeedback.SchemaId, read.schema);
            Assert.AreEqual("2026-11-27T12:30:00Z", read.writtenUtc);
            Assert.AreEqual(3, read.sector);
            Assert.AreEqual("shoal", read.faction);
            Assert.AreEqual("Pincer", read.play);
            Assert.AreEqual("Imposing", read.stage);
            Assert.AreEqual(-1, read.mirror);
            Assert.AreEqual(4, read.minions);
            Assert.AreEqual(5, read.rating);
            Assert.AreEqual("{}", read.knobs);
            Assert.AreEqual("abc", read.buildIdentity.commit);
            Assert.IsTrue(read.buildIdentity.playtest);
        }
    }
}
#endif
