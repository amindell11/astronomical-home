#if UNITY_EDITOR
using Asteroids;
using Damage;
using NUnit.Framework;
using Substrate;
using UnityEngine;

namespace Tests.EditMode
{
    [Category("Damage")]
    public class AsteroidDamageLethalityEditModeTests
    {
        private const float SolidKnockDeltaV = 10f;

        private GameObject host;
        private AsteroidDamage damage;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("[LethalityHost]");
            damage = host.AddComponent<AsteroidDamage>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(host);
        }

        private float Damage() => damage.CalcDamage(SolidKnockDeltaV);

        [Test]
        public void CalcDamage_ScalesLinearlyWithLethality()
        {
            damage.Initialize(volume: 8f, Law(1f));
            var baseline = Damage();
            Assert.AreEqual(3f * (SolidKnockDeltaV - 2f), baseline, "slope times the speed past the grace");

            damage.Initialize(volume: 8f, Law(0.25f));
            Assert.AreEqual(0.25f * baseline, Damage(), 1e-4f);

            damage.Initialize(volume: 8f, Law(2f));
            Assert.AreEqual(2f * baseline, Damage(), 1e-4f);
        }

        [Test]
        public void CalcDamage_AtOrBelowGraceDeltaV_IsFree()
        {
            damage.Initialize(volume: 8f, Law(1f));
            Assert.AreEqual(0f, damage.CalcDamage(0f));
            Assert.AreEqual(0f, damage.CalcDamage(1.9f));
            Assert.AreEqual(0f, damage.CalcDamage(2f));
        }

        [Test]
        public void DamageTo_CapsAHardKnockOnThePlayer_ButNotOnAnEnemy()
        {
            damage.Initialize(volume: 8f,
                new CollisionDamageLaw(graceDeltaV: 5f, damagePerDeltaV: 3f, lethality: 2f, playerHitCap: 40f));
            var player = new Struck(new GameObject("[Player]") { tag = TagNames.Player });
            var enemy = new Struck(new GameObject("[Enemy]"));
            try
            {
                Assert.AreEqual(40f, damage.DamageTo(player, 30f), "lethality never lifts the player's cap");
                Assert.AreEqual(150f, damage.DamageTo(enemy, 30f), "an enemy takes the full knock");
                Assert.AreEqual(30f, damage.DamageTo(player, 10f), "a knock under the cap is untouched");
            }
            finally
            {
                Object.DestroyImmediate(player.gameObject);
                Object.DestroyImmediate(enemy.gameObject);
            }
        }

        private sealed class Struck : IDamageable
        {
            public Struck(GameObject gameObject) => this.gameObject = gameObject;
            public GameObject gameObject { get; }
            public float TakeDamage(in DamageInfo hit) => 0f;
        }

        private static CollisionDamageLaw Law(float lethality) =>
            new(graceDeltaV: 2f, damagePerDeltaV: 3f, lethality: lethality);
    }
}
#endif
