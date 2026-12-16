#if UNITY_EDITOR
using AI.Context;
using AI.Gunnery;
using Movement;
using NUnit.Framework;
using Ships.Registry;
using Substrate;
using UnityEngine;
using Utils;

namespace Tests.EditMode
{
    /// <summary>Pins the Gunner's aim perception (reaction delay, wander, earned accuracy), all replayable from the seed.</summary>
    [Category("AI")]
    public class AimPerceptionEditModeTests
    {
        // Binary-exact steps, so a delay of whole steps lands on a stored sample.
        private const double Dt = 1.0 / 64.0;
        private static readonly Kinematics NoseUp = new(Vector2.zero, Vector2.zero, 0f, 0f, 0f);
        private static readonly ShipId TargetId = new(7);

        private AimSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<AimSettings>();
            settings.reactionDelay = 0f;
            settings.wanderSize = 0f;
            settings.startingError = 0f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(settings);

        private AimPerception Perception(int seed = 1) => new(settings, new SeedScope(seed));

        private static EnemyTarget Sighted(Vector2 pos, Vector2 vel = default, ShipId? id = null,
            float boostCooldown = 0f) => new()
        {
            kinematics = new Kinematics(pos, vel, 0f, 0f, 0f),
            id = id ?? TargetId,
            boostCooldownRemaining = boostCooldown,
        };

        private static Vector2 Seen(AimPerception perception, in EnemyTarget sighted, int step, float weaponRange = 0f)
        {
            perception.Perceive(NoseUp, in sighted, step * Dt, weaponRange, out var pos, out _);
            return pos;
        }

        private static float BearingErrorDeg(Vector2 seen, Vector2 truth) => Vector2.SignedAngle(truth, seen);

        [Test]
        public void ReactionDelay_SeesTheTargetWhereItWasTheDelayAgo()
        {
            settings.reactionDelay = 0.125f;
            const int delaySteps = 8;
            Vector2 At(int step) => new(10f * (float)(step * Dt), 10f);

            var perception = Perception();
            for (var step = 0; step < 40; step++)
            {
                var seen = Seen(perception, Sighted(At(step), new Vector2(10f, 0f)), step);
                var expected = At(Mathf.Max(0, step - delaySteps));
                Assert.That(Vector2.Distance(seen, expected), Is.LessThan(1e-5f),
                    $"step {step}: the target as it was {settings.reactionDelay} s ago, or its first sighting before that");
            }

            var newcomer = new Vector2(-10f, 10f);
            Assert.That(Vector2.Distance(Seen(perception, Sighted(newcomer, id: new ShipId(8)), 40), newcomer),
                Is.LessThan(1e-5f), "a new target is seen where it is, not where the last one was");
        }

        [Test]
        public void SeenAge_LeadsASteadyCrossingOntoTheTarget_AndALateJinkBeatsIt()
        {
            settings.reactionDelay = 0.28f;
            const int jinkStep = 60;
            var crossing = new Vector2(15f, 0f);
            Vector2 At(int step) => step <= jinkStep
                ? new Vector2(-10f, 29f) + crossing * (float)(step * Dt)
                : At(jinkStep) - crossing * (float)((step - jinkStep) * Dt);

            var perception = Perception();
            for (var step = 0; step <= jinkStep + 6; step++)
            {
                var vel = step <= jinkStep ? crossing : -crossing;
                perception.Perceive(NoseUp, Sighted(At(step), vel), step * Dt, 0f, out var pos, out var seenVel);
                var led = pos + seenVel * perception.SeenAge;
                if (step >= 20 && step <= jinkStep)
                    Assert.That(Vector2.Distance(led, At(step)), Is.LessThan(1e-3f),
                        $"step {step}: a steady crossing led by the sighting's age is where the target is");
                if (step == jinkStep + 6)
                    Assert.That(Vector2.Distance(led, At(step)), Is.GreaterThan(2f),
                        "a reversal inside the reaction delay leaves the lead a hull or more off");
            }
        }

        [Test]
        public void Wander_ReplaysFromTheSeed_AndTurnsAboutTheShooter()
        {
            settings.wanderSize = 11.25f;
            settings.wanderCorrelationTime = 0.5f;
            var truth = new Vector2(0f, 20f);

            float[] Run(AimPerception perception)
            {
                var errors = new float[120];
                for (var step = 0; step < errors.Length; step++)
                {
                    var seen = Seen(perception, Sighted(truth), step);
                    Assert.AreEqual(truth.magnitude, seen.magnitude, 1e-3f, "the wander turns the bearing, not the range");
                    errors[step] = BearingErrorDeg(seen, truth);
                }
                return errors;
            }

            var first = Perception(seed: 1);
            var run = Run(first);
            Assert.That(Mathf.Max(Mathf.Abs(Mathf.Min(run)), Mathf.Max(run)), Is.GreaterThan(1f),
                "a live wander moves the bearing");
            CollectionAssert.AreEqual(run, Run(Perception(seed: 1)), "the same seed replays the same wander");
            CollectionAssert.AreNotEqual(run, Run(Perception(seed: 2)), "another seed wanders elsewhere");

            first.Reset();
            CollectionAssert.AreEqual(run, Run(first), "a reset replays from the spawn seed");
        }

        private void TrackFor(AimPerception perception, ref int step, int steps, Vector2 truth, float weaponRange = 0f)
        {
            for (var end = step + steps; step < end; step++) Seen(perception, Sighted(truth), step, weaponRange);
        }

        private void ArmEarnedAccuracy()
        {
            settings.startingError = 20f;
            settings.timeToTighten = 1f;
        }

        [Test]
        public void EarnedAccuracy_ErrorTightensToZero_WhileTheTargetIsTracked()
        {
            ArmEarnedAccuracy();
            var truth = new Vector2(2f, 10f);
            var perception = Perception();

            var step = 0;
            var earlyError = 0f;
            for (; step < 8; step++)
                earlyError = Mathf.Max(earlyError, Mathf.Abs(BearingErrorDeg(Seen(perception, Sighted(truth), step), truth)));
            Assert.That(earlyError, Is.GreaterThan(0.5f), "a fresh target is seen loosely");

            TrackFor(perception, ref step, 24, truth);
            Assert.AreEqual(0.5f, perception.Earned.Progress, 1.5f * (float)Dt, "half the time to tighten, half the progress");

            TrackFor(perception, ref step, 40, truth);
            Assert.AreEqual(1f, perception.Earned.Progress);
            Assert.That(Vector2.Distance(Seen(perception, Sighted(truth), step), truth), Is.LessThan(1e-4f),
                "a target tracked for the full time is seen exactly");
        }

        [Test]
        public void EarnedAccuracy_DoesNotGrow_OutsideTheConeOrBeyondTheRange()
        {
            ArmEarnedAccuracy();
            var step = 0;

            var abeam = Perception();
            TrackFor(abeam, ref step, 40, new Vector2(10f, 0f));
            Assert.AreEqual(0f, abeam.Earned.Progress, "90° off the nose is outside the 30° cone");

            var distant = Perception();
            TrackFor(distant, ref step, 40, new Vector2(0f, 40f));
            Assert.AreEqual(0f, distant.Earned.Progress, "40 u is beyond the 25 u range");
        }

        [Test]
        public void EarnedAccuracy_TightensPastItsRange_ForAWeaponThatReachesFarther()
        {
            ArmEarnedAccuracy();
            var step = 0;
            var sniper = Perception();
            TrackFor(sniper, ref step, 40, new Vector2(0f, 40f), weaponRange: 45f);
            Assert.That(sniper.Earned.Progress, Is.GreaterThan(0.5f), "40 u is inside a 45 u weapon's reach");

            var outranged = Perception();
            TrackFor(outranged, ref step, 40, new Vector2(0f, 50f), weaponRange: 45f);
            Assert.AreEqual(0f, outranged.Earned.Progress, "50 u is beyond both the 25 u range and the 45 u weapon");
        }

        public enum Disturbance { NewTarget, Jink, Boost, LostLineOfSight }

        [TestCase(Disturbance.NewTarget)]
        [TestCase(Disturbance.Jink)]
        [TestCase(Disturbance.Boost)]
        [TestCase(Disturbance.LostLineOfSight)]
        public void EarnedAccuracy_LoosensOnADisturbance_AndStartsOverForANewTarget(Disturbance trigger)
        {
            ArmEarnedAccuracy();
            var truth = new Vector2(0f, 10f);
            var perception = Perception();
            var step = 0;
            TrackFor(perception, ref step, 32, truth);
            var earned = perception.Earned.Progress;

            var sighted = trigger switch
            {
                Disturbance.NewTarget => Sighted(truth, id: new ShipId(8)),
                Disturbance.Jink => Sighted(truth, new Vector2(3f, 0f)),
                Disturbance.Boost => Sighted(truth, boostCooldown: 3f),
                _ => Sighted(truth),
            };
            var wall = trigger == Disturbance.LostLineOfSight ? AsteroidWallAt(new Vector2(0f, 5f)) : null;
            try
            {
                Seen(perception, in sighted, step);
                var freshStep = (float)Dt / settings.timeToTighten;
                if (trigger == Disturbance.NewTarget)
                    Assert.That(perception.Earned.Progress, Is.LessThanOrEqualTo(freshStep),
                        "a new target starts the tracking over");
                else
                    Assert.That(perception.Earned.Progress, Is.LessThan(earned).And.GreaterThan(freshStep),
                        "a dodge costs some of the tracking, never all of it");
            }
            finally
            {
                if (wall) Object.DestroyImmediate(wall);
                Physics.SyncTransforms();
            }
        }

        private static GameObject AsteroidWallAt(Vector2 planePos)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.layer = LayerIds.Asteroid;
            wall.transform.position = GamePlane.PlanePointToWorld(planePos);
            wall.transform.localScale = new Vector3(4f, 4f, 4f);
            Physics.SyncTransforms();
            return wall;
        }
    }
}
#endif
