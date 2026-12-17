using Game.Travel;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode.Travel
{
    [Category("Sectors")]
    public sealed class SectorJumpPassageEditModeTests
    {
        private SectorJumpProfile profile;

        [SetUp]
        public void SetUp()
        {
            profile = ScriptableObject.CreateInstance<SectorJumpProfile>();
            profile.turnDuration = 0.5f;
            profile.chargeDuration = 0.25f;
            profile.travelDuration = 2f;
            profile.settleDuration = 0.1f;
            profile.hudFadeIn = 0.4f;
            profile.localeBlendEnd = 0.85f;
            profile.speed = new AnimationCurve(new Keyframe(0f, 0f, 4f, 4f),
                new Keyframe(0.5f, 2f, 4f, -4f), new Keyframe(1f, 0f, -4f, -4f));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(profile);

        [TestCase(.1f)]
        [TestCase(.6f)]
        public void Arrival_ReachesTheStartAtHandoff_EvenWhenTheHudOutlastsDeceleration(float fade)
        {
            profile.hudFadeIn = fade;
            profile.arrivalSpeedFraction = .5f;
            const float speed = 30f;
            var motion = new SectorJumpMotion(profile, speed);
            var passage = new SectorJumpPassage(profile, 0f, 90f);
            var duration = passage.DurationWithHold(3f) - passage.ExitStartsAt(3f);
            var deceleration = profile.worldBlendDuration + profile.settleDuration;
            var expected = deceleration * .75f * speed + (duration - deceleration) * .5f * speed;
            Assert.That(motion.ArrivalDistance, Is.EqualTo(expected).Within(1e-4f));
            Assert.That(motion.ArrivalOffsetAt(0f), Is.EqualTo(-expected).Within(1e-4f));
            Assert.That(motion.ArrivalOffsetAt(duration - .01f), Is.EqualTo(-.005f * speed).Within(1e-4f));
            Assert.That(motion.ArrivalOffsetAt(duration + .01f), Is.Zero);
            Assert.That(motion.ArrivalSpeedAt(duration), Is.EqualTo(.5f * speed).Within(1e-4f));
        }

        [TestCase(0f)]
        [TestCase(3f)]
        public void HoldEdges_KeepSpeedAndDistanceContinuous(float hold)
        {
            var passage = new SectorJumpPassage(profile, 40f, 90f);
            const float step = 0.001f;
            foreach (var edge in new[] { passage.HoldStartsAt, passage.HoldStartsAt + hold })
            {
                var before = passage.StateAt(edge - step, hold);
                var at = passage.StateAt(edge, hold);
                var after = passage.StateAt(edge + step, hold);
                Assert.That(before.Speed, Is.EqualTo(at.Speed).Within(0.003f));
                Assert.That(after.Speed, Is.EqualTo(at.Speed).Within(0.011f));
                Assert.That(at.Distance - before.Distance, Is.EqualTo(at.Speed * step).Within(1e-5f));
                Assert.That(after.Distance - at.Distance, Is.EqualTo(at.Speed * step).Within(1e-5f));
                Assert.That(at.TravelFraction, Is.GreaterThan(before.TravelFraction));
                Assert.That(after.TravelFraction, Is.GreaterThan(at.TravelFraction));
            }

            var end = passage.StateAt(passage.DurationWithHold(hold), hold);
            Assert.That(end.Speed, Is.Zero);
            Assert.That(end.LocaleBlend, Is.EqualTo(1f));
            Assert.That(end.HudAlpha, Is.EqualTo(1f).Within(1e-6f));
        }

        [Test]
        public void GrowingHold_ContinuesMovingAndBlendsIntoTheDestination()
        {
            var passage = new SectorJumpPassage(profile, 0f, -135f);
            var entry = passage.StateAt(passage.HoldStartsAt, 0f);
            Assert.That(entry.LocaleBlend, Is.InRange(.2f, .8f));
            foreach (var held in new[] { 1f, 5f, 45f, 300f })
            {
                var state = passage.StateAt(passage.HoldStartsAt + held, held);
                Assert.That(state.TravelProgress, Is.EqualTo(0.5f));
                Assert.That(state.Speed, Is.EqualTo(entry.Speed));
                Assert.That(state.Distance, Is.EqualTo(entry.Distance + entry.Speed * held).Within(1e-4f));
                Assert.That(state.TravelFraction, Is.GreaterThan(entry.TravelFraction));
                Assert.That(state.LocaleBlend, Is.EqualTo(1f));
                Assert.That(state.HudAlpha, Is.Zero);
                Assert.That(state.ShipBlurStrength, Is.EqualTo(entry.ShipBlurStrength));
                Assert.That(state.ShipBlurLength, Is.EqualTo(entry.ShipBlurLength));
            }
        }

        [Test]
        public void WorldBlend_ShowsTheWorldUntilDeparture_HoldsHyperspace_AndReturnsOverTheExit()
        {
            var passage = new SectorJumpPassage(profile, 0f, 90f);
            const float hold = 4f;
            var departure = profile.turnDuration + profile.chargeDuration;
            var resume = passage.ExitStartsAt(hold);
            Assert.That(passage.WorldBlendAt(departure, hold), Is.Zero);
            Assert.That(passage.WorldBlendAt(departure + profile.worldBlendDuration * .5f, hold), Is.InRange(.1f, .9f));
            Assert.That(passage.WorldBlendAt(passage.HoldStartsAt + hold * .5f, hold), Is.EqualTo(1f));
            Assert.That(passage.WorldBlendAt(resume, hold), Is.EqualTo(1f));
            Assert.That(passage.WorldBlendAt(resume + profile.worldBlendDuration * .5f, hold), Is.InRange(.1f, .9f));
            Assert.That(passage.WorldBlendAt(resume + profile.worldBlendDuration, hold), Is.Zero);
        }

        [TestCase(350f, 10f, 360f)]
        [TestCase(10f, 350f, 0f)]
        public void Turn_TakesTheShortestPathFromTheActualHeading(float start, float target, float halfway)
        {
            var passage = new SectorJumpPassage(profile, start, target);
            Assert.That(passage.StateAt(0f, 0f).HeadingDegrees, Is.EqualTo(start));
            Assert.That(passage.StateAt(profile.turnDuration * 0.5f, 0f).HeadingDegrees,
                Is.EqualTo(halfway).Within(1e-5f));
            var turned = passage.StateAt(profile.turnDuration, 0f);
            Assert.That(Mathf.DeltaAngle(turned.HeadingDegrees, target), Is.Zero.Within(1e-5f));
            var direction = target * Mathf.Deg2Rad;
            Assert.That(turned.JumpDirection.x, Is.EqualTo(-Mathf.Sin(direction)).Within(1e-6f));
            Assert.That(turned.JumpDirection.y, Is.EqualTo(Mathf.Cos(direction)).Within(1e-6f));
        }

        [Test]
        public void LongHudFade_ExtendsBothFiniteAndHeldDurationsToFullOpacity()
        {
            profile.hudFadeIn = 1.5f;
            var sequence = new SectorJumpSequence(profile);
            var passage = new SectorJumpPassage(profile, 0f, 90f);
            var arrival = profile.turnDuration + profile.chargeDuration + profile.travelDuration;
            const float hold = 5f;
            Assert.That(profile.Duration, Is.EqualTo(arrival + profile.hudFadeIn));
            Assert.That(sequence.Duration, Is.EqualTo(profile.Duration));
            Assert.That(passage.DurationWithHold(hold),
                Is.EqualTo(passage.HoldStartsAt + hold + profile.worldBlendDuration + profile.hudFadeIn));
            Assert.That(sequence.StateAt(arrival + profile.settleDuration, 90f).HudAlpha, Is.LessThan(1f));
            Assert.That(sequence.StateAt(sequence.Duration, 90f).HudAlpha, Is.EqualTo(1f));
            Assert.That(passage.StateAt(passage.DurationWithHold(hold), hold).HudAlpha, Is.EqualTo(1f));
        }
    }
}
