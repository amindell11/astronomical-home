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
    public class ShipRespawnDamagePlayModeTests : PlayModeWorldFixture
    {
        private static readonly float[] FramePacings = { 0.005f, 0.0125f, 0.02f, 0.04f };

        private Ship playerShip;
        private Ship enemyShip;
        private DamageController playerDamage;

        [SetUp]
        public override void SetUp()
        {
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
            ShipTestFactory.DestroyShip(playerShip);
            ShipTestFactory.DestroyShip(enemyShip);
            base.TearDown();
        }

        private static DamageInfo Hit(float amount, Ship attacker) =>
            new(amount, DamageKind.Laser, attacker ? attacker.Id : ShipId.Invalid,
                1f, Vector3.zero, Vector3.zero);

        /// <summary>Covers the full Ship.ResetShip path, not just ResetDamageState (the EditMode re-arm test).</summary>
        [UnityTest]
        public IEnumerator EveryLife_ReportsItsOwnDeathOnce_AndAResetStartsTheNext()
        {
            yield return null;

            var deaths = new List<(ShipId victim, ShipId killer)>();
            playerDamage.OnDeath += (victim, blow) => deaths.Add((victim, blow.AttackerId));
            var death = (playerShip.Id, enemyShip.Id);

            TestDamage.Kill(playerShip, enemyShip);
            yield return null;
            Assert.That(deaths, Is.EqualTo(new[] { death }), "the first life ends once, by the enemy");

            playerShip.ResetShip();
            yield return null;
            TestDamage.Kill(playerShip, enemyShip);
            yield return null;
            Assert.That(deaths, Is.EqualTo(new[] { death, death }), "the life after a reset ends too");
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
