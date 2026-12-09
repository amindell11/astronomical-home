using System.Collections;
using System.Collections.Generic;
using Damage;
using NUnit.Framework;
using Ships;
using Ships.Damage;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Ships.Registry;

namespace Tests.PlayMode
{
    /// <summary>Damage attribution, respawn and damage clocks that need real ships in the player loop.</summary>
    [Category("Damage")]
    [Category("Slow")]
    public class ShipRespawnDamagePlayModeTests : PlayModeWorldFixture
    {
        private static readonly float[] FramePacings = { 0.005f, 0.0125f, 0.02f, 0.04f };

        private Ship playerShip;
        private Ship enemyShip;
        private DamageController playerDamage;
        private float savedCaptureDelta;

        [SetUp]
        public override void SetUp()
        {
            savedCaptureDelta = Time.captureDeltaTime;
            base.SetUp();

#if UNITY_EDITOR
            playerShip = ShipTestFactory.CreateDefaultShip(Projectiles, team: 0);
            playerDamage = playerShip.Damage;

            enemyShip = ShipTestFactory.CreateDefaultShipAt(
                new Vector3(10, 0, 0),
                Quaternion.identity,
                Projectiles,
                team: 1);

            Assert.IsNotNull(playerShip, "Player ship failed to instantiate");
            Assert.IsNotNull(playerDamage, "DamageController not found on player ship");
            Assert.IsNotNull(enemyShip, "Enemy ship failed to instantiate");
#else
            Assert.Ignore("ShipRespawnDamagePlayModeTests requires the Unity Editor (uses AssetDatabase).");
#endif
        }

        [TearDown]
        public override void TearDown()
        {
            Time.captureDeltaTime = savedCaptureDelta;
            ShipTestFactory.DestroyShip(playerShip);
            ShipTestFactory.DestroyShip(enemyShip);
            base.TearDown();
        }

        private static DamageInfo Hit(float amount, Ship attacker) =>
            new(amount, DamageKind.Laser, attacker ? attacker.Id : ShipId.Invalid,
                1f, Vector3.zero, Vector3.zero);

        /// <summary>Covers the full Ship.ResetShip path, not just ResetDamageState (the EditMode re-arm test).</summary>
        [UnityTest]
        public IEnumerator AfterReset_DeathLatchRearms_OnDeathFiresAgain()
        {
            yield return null;

            var deaths = 0;
            void HandleDeath(ShipId _victim, DamageInfo _blow) => deaths++;
            playerDamage.OnDeath += HandleDeath;

            TestDamage.Kill(playerShip, enemyShip);
            yield return null;
            Assert.AreEqual(1, deaths, "First life should fire OnDeath once");

            playerShip.ResetShip();
            yield return null;

            TestDamage.Kill(playerShip, enemyShip);
            yield return null;

            playerDamage.OnDeath -= HandleDeath;
            Assert.AreEqual(2, deaths, "OnDeath should fire again after ResetShip re-arms the latch");
        }

        /// <summary>Victim and attacker ids need real ships with registered ids.</summary>
        [UnityTest]
        public IEnumerator OnDeath_PublishesVictimAndKillingBlow()
        {
            yield return null;

            ShipId victimId = ShipId.Invalid;
            DamageInfo killingBlow = default;
            var eventRaised = false;

            void HandleDeath(ShipId victim, DamageInfo blow)
            {
                eventRaised = true;
                victimId = victim;
                killingBlow = blow;
            }

            playerDamage.OnDeath += HandleDeath;

            var maxShield = playerDamage.Shield.MaxValue;
            var maxHealth = playerDamage.Health.MaxValue;

            playerDamage.TakeDamage(Hit(maxShield + 100f, enemyShip));
            yield return null;
            playerDamage.TakeDamage(Hit(maxHealth + 100f, enemyShip));
            yield return null;

            playerDamage.OnDeath -= HandleDeath;

            Assert.IsTrue(eventRaised, "OnDeath should be raised when ship health reaches zero");
            Assert.AreEqual(playerShip.Id, victimId, "OnDeath victim id should match the damaged ship id");
            Assert.AreEqual(enemyShip.Id, killingBlow.AttackerId,
                "The killing blow's attacker should be the attacking ship id");
            Assert.AreEqual(DamageKind.Laser, killingBlow.Kind,
                "The killing blow should preserve the producer's damage kind");
        }

        [UnityTest]
        public IEnumerator ShieldRegenAndInvulnerability_TickTheSameAtEveryFramePacing()
        {
            var damage = playerDamage.Shield.MaxValue / 2f;
            var regenSeconds = playerDamage.shieldRegenDelay + damage / playerDamage.shieldRegenRate;
            var steps = Mathf.CeilToInt(regenSeconds / Time.fixedDeltaTime) + 10;
            // Mid-step expiry keeps rounding from crossing a step boundary.
            var invulnerableSeconds = (steps / 2 + 0.5f) * Time.fixedDeltaTime;
            List<float> referenceShield = null;
            List<bool> referenceInvulnerable = null;
            foreach (var pacing in FramePacings)
            {
                Time.captureDeltaTime = pacing;
                yield return new WaitForFixedUpdate();
                playerDamage.ResetDamageState();
                playerDamage.TakeDamage(Hit(damage, enemyShip));
                playerDamage.SetInvulnerability(invulnerableSeconds);

                var shield = new List<float>(steps);
                var invulnerable = new List<bool>(steps);
                for (var step = 0; step < steps; step++)
                {
                    yield return new WaitForFixedUpdate();
                    shield.Add(playerDamage.Shield.CurrentValue);
                    invulnerable.Add(playerDamage.IsInvulnerable);
                }

                if (referenceShield == null)
                {
                    referenceShield = shield;
                    referenceInvulnerable = invulnerable;
                    continue;
                }

                Assert.That(shield, Is.EqualTo(referenceShield), $"pacing {pacing}: shield per fixed step");
                Assert.That(invulnerable, Is.EqualTo(referenceInvulnerable), $"pacing {pacing}: invulnerability per fixed step");
            }

            Assert.That(referenceShield[0], Is.LessThan(playerDamage.Shield.MaxValue), "the hit landed on the shield");
            Assert.That(referenceShield[steps - 1], Is.EqualTo(playerDamage.Shield.MaxValue), "the shield regenerated in the window");
            Assert.That(referenceInvulnerable[0], Is.True);
            Assert.That(referenceInvulnerable[steps - 1], Is.False, "invulnerability expired in the window");
        }
    }
}
