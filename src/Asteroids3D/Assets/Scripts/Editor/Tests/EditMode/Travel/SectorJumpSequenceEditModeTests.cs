using Game.Travel;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Travel
{
    [Category("Sectors")]
    public sealed class SectorJumpSequenceEditModeTests
    {
        private SectorJumpProfile profile;

        [SetUp]
        public void SetUp()
        {
            profile = Object.Instantiate(AssetDatabase.LoadAssetAtPath<SectorJumpProfile>(
                "Assets/Settings/Game/SectorJumpTuning.asset"));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(profile);

        [Test]
        public void Endpoints_RestoreHudAndStopAtDestination()
        {
            var sequence = new SectorJumpSequence(profile);
            var start = sequence.StateAt(-1f, -135f);
            Assert.That(start.Seconds, Is.Zero);
            Assert.That(start.TravelFraction, Is.Zero);
            Assert.That(start.Speed, Is.Zero);
            Assert.That(start.ShipBlurStrength, Is.Zero);
            Assert.That(start.ShipBlurLength, Is.Zero);
            Assert.That(start.HeadingDegrees, Is.Zero);
            Assert.That(start.LocaleBlend, Is.Zero);
            Assert.That(start.HudAlpha, Is.EqualTo(1f));

            var arrivalTime = profile.turnDuration + profile.chargeDuration + profile.travelDuration;
            var arrival = sequence.StateAt(arrivalTime, -135f);
            var end = sequence.StateAt(sequence.Duration + 1f, -135f);
            Assert.That(arrival.Speed, Is.Zero);
            Assert.That(arrival.HudAlpha, Is.Zero);
            Assert.That(end.TravelFraction, Is.EqualTo(1f).Within(1e-6f));
            Assert.That(end.Distance, Is.EqualTo(arrival.Distance));
            Assert.That(end.Speed, Is.Zero);
            Assert.That(end.ShipBlurStrength, Is.Zero);
            Assert.That(end.ShipBlurLength, Is.Zero);
            Assert.That(end.HeadingDegrees, Is.EqualTo(-135f));
            Assert.That(end.JumpDirection.x, Is.EqualTo(Mathf.Sqrt(0.5f)).Within(1e-6f));
            Assert.That(end.JumpDirection.y, Is.EqualTo(-Mathf.Sqrt(0.5f)).Within(1e-6f));
            Assert.That(end.LocaleBlend, Is.EqualTo(1f));
            Assert.That(end.HudAlpha, Is.EqualTo(1f));
        }

        [Test]
        public void EveryAuthorableWindow_FinishesTheBlendByFullTravel()
        {
            for (var start = 0; start <= 20; start++)
            for (var end = 0; end <= 20; end++)
            {
                profile.localeBlendStart = start / 20f;
                profile.localeBlendEnd = end / 20f;
                Assert.That(new SectorJumpSequence(profile).LocaleBlendAt(1f), Is.EqualTo(1f),
                    $"window ({profile.localeBlendStart}, {profile.localeBlendEnd})");
            }
        }

        [Test]
        public void Scrubbing_RevisitsTheSameStateRegardlessOfQueryOrder()
        {
            var sequence = new SectorJumpSequence(profile);
            var expected = sequence.StateAt(3.123f, 67f);
            sequence.StateAt(sequence.Duration, -45f);
            sequence.StateAt(0f, 160f);
            sequence.StateAt(1.9f, 67f);
            Assert.That(sequence.StateAt(3.123f, 67f), Is.EqualTo(expected));
            Assert.That(new SectorJumpSequence(profile).StateAt(3.123f, 67f), Is.EqualTo(expected));
        }

        [Test]
        public void SavedCurve_DistanceDerivativeMatchesTheReportedSpeed()
        {
            var sequence = new SectorJumpSequence(profile);
            var departure = profile.turnDuration + profile.chargeDuration;
            const float step = 0.002f;
            foreach (var progress in new[] { 0.04f, 0.25f, 0.6f, 0.92f })
            {
                var time = departure + progress * profile.travelDuration;
                var rate = (sequence.StateAt(time + step, 0f).Distance -
                    sequence.StateAt(time - step, 0f).Distance) / (2f * step);
                Assert.That(rate, Is.EqualTo(sequence.StateAt(time, 0f).Speed).Within(0.001f));
            }
        }
    }
}
