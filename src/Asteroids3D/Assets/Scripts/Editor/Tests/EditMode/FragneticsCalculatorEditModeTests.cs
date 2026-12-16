using System.Collections;
using System.Linq;
using Asteroids.Fragnetics;
using NUnit.Framework;
using UnityEngine;
using Utils;

namespace Tests.EditMode
{
    [Category("Physics")]
    public class FragneticsCalculatorEditModeTests
    {
        private AsteroidFragSettings asteroidFragSettings;
        private DeterministicRandom rng;

        [SetUp]
        public void SetUp()
        {
            asteroidFragSettings = ScriptableObject.CreateInstance<AsteroidFragSettings>();
            // Deterministic settings for tests
            asteroidFragSettings.minMass = 5f;
            asteroidFragSettings.minFragments = 2;
            asteroidFragSettings.maxFragments = 6;
            asteroidFragSettings.highCountBias = 0.9f;
            asteroidFragSettings.baseSeparationSpeed = 5f;
            asteroidFragSettings.spinVariation = 0f; // disable jitter for strict assertions
            asteroidFragSettings.momentumCoupling = 1f; // full coupling; conservation is always enforced in code
            asteroidFragSettings.outwardBias = 0.7f;
            asteroidFragSettings.bulletBias = 1.0f;
            asteroidFragSettings.randomBias = 0.0f; // remove randomness from directions for predictability
            asteroidFragSettings.massLossFactor = 0.8f;

            rng = new DeterministicRandom(123456);
        }

        [TearDown]
        public void TearDown()
        {
            if (asteroidFragSettings)
            {
                Object.DestroyImmediate(asteroidFragSettings);
            }
        }

        [Test]
        public void GenerateFragments_RespectsMassConservationAndBounds()
        {
            var calc = new Calculator(asteroidFragSettings);
            var astData = new AsteroidData(
                mass: 100f,
                rotation: Quaternion.identity,
                angularVelocity: Vector3.zero,
                velocity: Vector3.zero,
                position: Vector3.zero,
                inertiaTensor: new Vector3(2f, 2f, 2f));

            var frags = calc.GenerateFragments(astData, ref rng);

            Assert.That(frags.Length, Is.GreaterThanOrEqualTo(asteroidFragSettings.minFragments));
            Assert.That(frags.Length, Is.LessThanOrEqualTo(asteroidFragSettings.maxFragments));

            float sumMass = frags.Sum(f => f.Mass);
            float expectedTotal = astData.Mass * asteroidFragSettings.massLossFactor;

            Assert.That(sumMass, Is.EqualTo(expectedTotal).Within(1e-3f));
            Assert.That(frags.Min(f => f.Mass), Is.GreaterThanOrEqualTo(asteroidFragSettings.minMass));

            // Positions should be near parent position (offset <= ~0.5)
            foreach (var f in frags)
            {
                float d = Vector3.Distance(f.Position, astData.Position);
                Assert.That(d, Is.InRange(0f, 0.51f));
            }
        }

        [Test]
        public void Fragments_CarryTheRockAndProjectileMomentum_LessTheShareOfTheLostMass()
        {
            var calc = new Calculator(asteroidFragSettings);
            var astData = new AsteroidData(
                mass: 60f,
                rotation: Quaternion.Euler(0f, 0f, 90f),
                angularVelocity: new Vector3(0.2f, -0.1f, 0.3f),
                velocity: new Vector3(2, -1, 0.5f),
                position: new Vector3(0, 0, 0),
                inertiaTensor: new Vector3(3f, 2f, 5f));
            var hit = new HitData(8f, new Vector3(-5f, 2f, 1f), astData.Position + new Vector3(0.3f, 0.2f, -0.4f));

            var retained = asteroidFragSettings.massLossFactor;
            var linear = retained * astData.Mass * astData.Velocity + hit.Mass * hit.Velocity;
            // A quarter turn about z swaps the rock's x and y inertia in world space.
            var spin = Vector3.Scale(new Vector3(2f, 3f, 5f), astData.AngularVelocity);
            var angular = retained * spin + Vector3.Cross(hit.HitPoint - astData.Position, hit.Mass * hit.Velocity);

            var frags = calc.GenerateFragments(astData, ref rng);
            RunToEnd(calc.CoCalculateFragmentPhysics(
                astData, hit, frags, calc.CalculateInitialMomentum(astData, hit), null, ref rng));

            AssertVec3Approximately(SumLinearMomentum(frags), linear, 1e-3f);

            var center = astData.Position;
            var lOrbit = Vector3.zero;
            float iTotal = 0f;
            foreach (var f in frags)
            {
                var r = f.Position - center;
                lOrbit += Vector3.Cross(r, f.Mass * f.Velocity);
                // spherical approximation consistent with production code
                float radius = Mathf.Pow(f.Mass, 1f / 3f);
                iTotal += 0.4f * f.Mass * radius * radius;
            }

            // With no spin variation every fragment spins alike.
            AssertVec3Approximately(lOrbit + iTotal * frags[0].Spin, angular, 1e-2f);
        }

        [Test]
        public void SameBreakSeed_SameFragments_RegardlessOfGlobalRandomDraws()
        {
            asteroidFragSettings.randomBias = 0.5f;
            asteroidFragSettings.spinVariation = 1f;
            var calc = new Calculator(asteroidFragSettings);
            var astData = new AsteroidData(
                mass: 100f,
                rotation: Quaternion.identity,
                angularVelocity: new Vector3(0.1f, 0f, 0.2f),
                velocity: new Vector3(1f, 0f, 0f),
                position: Vector3.zero,
                inertiaTensor: Vector3.one * 2f);
            var hit = new HitData(5f, new Vector3(10f, 0f, 0f), astData.Position + new Vector3(-0.5f, 0f, 0f));

            Random.InitState(1);
            var (quiet, quietChildSeed) = Break(calc, astData, hit, 4242u, interleaveGlobalDraws: false);
            Random.InitState(2);
            var (noisy, noisyChildSeed) = Break(calc, astData, hit, 4242u, interleaveGlobalDraws: true);

            Assert.That(noisy.Length, Is.EqualTo(quiet.Length));
            for (var i = 0; i < quiet.Length; i++)
            {
                Assert.AreEqual(quiet[i].Mass, noisy[i].Mass);
                Assert.AreEqual(quiet[i].Position, noisy[i].Position);
                Assert.AreEqual(quiet[i].Rotation, noisy[i].Rotation);
                Assert.AreEqual(quiet[i].Velocity, noisy[i].Velocity);
                Assert.AreEqual(quiet[i].Spin, noisy[i].Spin);
            }
            Assert.AreEqual(quietChildSeed, noisyChildSeed, "The stream must end in the same state, so fragment seeds match too.");
        }

        // Helpers

        private static (Frag[] frags, uint childSeed) Break(
            Calculator calc, AsteroidData ast, HitData hit, uint breakSeed, bool interleaveGlobalDraws)
        {
            var stream = new DeterministicRandom(breakSeed);
            var frags = calc.GenerateFragments(ast, ref stream);
            if (interleaveGlobalDraws) _ = Random.value;
            calc.CalculatePlaceholderPhysics(ast, hit, frags, ref stream);
            if (interleaveGlobalDraws) _ = Random.insideUnitSphere;
            var co = calc.CoCalculateFragmentPhysics(ast, hit, frags, calc.CalculateInitialMomentum(ast, hit), null, ref stream);
            while (co.MoveNext())
            {
                if (interleaveGlobalDraws) _ = Random.value;
            }
            return (frags, stream.NextUInt());
        }

        private static void RunToEnd(IEnumerator co)
        {
            while (co.MoveNext()) { }
        }

        private static Vector3 SumLinearMomentum(Frag[] frags)
        {
            Vector3 p = Vector3.zero;
            foreach (var f in frags)
            {
                p += f.Mass * f.Velocity;
            }
            return p;
        }

        private static void AssertVec3Approximately(Vector3 a, Vector3 b, float eps)
        {
            Assert.That(a.x, Is.EqualTo(b.x).Within(eps));
            Assert.That(a.y, Is.EqualTo(b.y).Within(eps));
            Assert.That(a.z, Is.EqualTo(b.z).Within(eps));
        }
    }
}


