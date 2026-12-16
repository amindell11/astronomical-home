using Asteroids.Spawning;
using NUnit.Framework;
using UnityEngine;
using Utils;

namespace Tests.EditMode
{
    [Category("Asteroids")]
    public class AsteroidAttributeRollerEditModeTests
    {
        private AsteroidSpawnSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<AsteroidSpawnSettings>();
            settings.density = 2f;
            settings.massScaleRange = new Vector2(0.5f, 2f);
            settings.velocityRange = new Vector2(0.5f, 2f);
            settings.spinRange = new Vector2(-30f, 30f);
            settings.meshInfos = new[]
            {
                new AsteroidSpawnSettings.MeshInfo { cachedVolume = 1f },
                new AsteroidSpawnSettings.MeshInfo { cachedVolume = 3f },
                new AsteroidSpawnSettings.MeshInfo { cachedVolume = 8f }
            };
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void RollForMass_PreservesMassAndKinematics()
        {
            var roller = new RandomAsteroidAttributeRoller(settings);
            var velocity = new Vector3(1f, 2f, 3f);
            var spin = new Vector3(-4f, 5f, -6f);
            var rng = new DeterministicRandom(1);

            var attrs = roller.RollForMass(7.5f, velocity, spin, ref rng);

            Assert.AreEqual(7.5f, attrs.Mass);
            Assert.AreEqual(velocity, attrs.Velocity);
            Assert.AreEqual(spin, attrs.AngularVelocity);
            var drawnVolume = Mathf.Pow(attrs.Scale, 3f) * attrs.MeshInfo.cachedVolume;
            Assert.AreEqual(7.5f, drawnVolume * settings.density, 1e-3f, "the rock is drawn at the size its mass weighs");
        }
    }
}
