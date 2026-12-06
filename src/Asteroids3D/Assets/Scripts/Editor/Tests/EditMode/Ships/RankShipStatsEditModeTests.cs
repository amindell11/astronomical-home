using NUnit.Framework;
using Ships;
using Substrate.Sectors.Factions;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Ships
{
    [TestFixture]
    [Category("Ships")]
    public class RankShipStatsEditModeTests
    {
        public enum Rank { Minion, Rival, Elite }

        [TestCase("ValisMinion", "Shoal", Rank.Minion)]
        [TestCase("ValisRival", "Shoal", Rank.Rival)]
        [TestCase("ValisElite", "Shoal", Rank.Elite)]
        [TestCase("BulwarkMinion", "Bastion", Rank.Minion)]
        [TestCase("BulwarkRival", "Bastion", Rank.Rival)]
        [TestCase("BulwarkElite", "Bastion", Rank.Elite)]
        [TestCase("NightshadeMinion", "Veil", Rank.Minion)]
        [TestCase("NightshadeRival", "Veil", Rank.Rival)]
        [TestCase("NightshadeElite", "Veil", Rank.Elite)]
        public void Resolve_MatchesTheAuthoredStatsAndYawInertia(
            string shipName, string factionName, Rank rank)
        {
            var ship = AssetDatabase.LoadAssetAtPath<Ship>($"Assets/Prefabs/Ships/{shipName}.prefab");
            Assert.IsTrue(ship, shipName);
            var faction = AssetDatabase.LoadAssetAtPath<Faction>($"Assets/Settings/Factions/{factionName}.asset");
            Assert.IsTrue(faction, factionName);
            var factionShip = rank switch
            {
                Rank.Minion => faction.Minion.ship,
                Rank.Rival => faction.Rival.ship,
                Rank.Elite => faction.EliteShip,
                _ => throw new System.ArgumentOutOfRangeException(nameof(rank)),
            };
            Assert.AreSame(ship, factionShip, $"{factionName} {rank}");
            Assert.AreEqual(shipName, ship.name);
            Assert.AreEqual(rank == Rank.Elite ? 0.5f : 1f, ship.StallDurationScale);
            Assert.IsTrue(ship.Engine, shipName);
            Assert.AreEqual(shipName + "_Engine", ship.Engine.name);

            var resolved = ship.ResolveStats();
            Assert.AreEqual(ship.maxHealth, resolved.maxHealth, 1e-3f, nameof(resolved.maxHealth));
            Assert.AreEqual(ship.mass, resolved.mass, 1e-3f, nameof(resolved.mass));

            var engine = ship.Engine;
            Assert.AreEqual(engine.forwardForce, resolved.forwardForce, 1e-3f, nameof(resolved.forwardForce));
            Assert.AreEqual(engine.reverseForce, resolved.reverseForce, 1e-3f, nameof(resolved.reverseForce));
            Assert.AreEqual(engine.minStrafeForce, resolved.minStrafeForce, 1e-3f, nameof(resolved.minStrafeForce));
            Assert.AreEqual(engine.maxStrafeForce, resolved.maxStrafeForce, 1e-3f, nameof(resolved.maxStrafeForce));
            Assert.AreEqual(engine.yawTorque, resolved.yawTorque, 1e-3f, nameof(resolved.yawTorque));
            Assert.AreEqual(engine.bankTorque, resolved.bankTorque, 1e-3f, nameof(resolved.bankTorque));
            Assert.AreEqual(engine.bankDamping, resolved.bankDamping, 1e-3f, nameof(resolved.bankDamping));
            Assert.AreEqual(engine.maxSpeed, resolved.maxSpeed, 1e-3f, nameof(resolved.maxSpeed));
            Assert.AreEqual(engine.maxYawRate, resolved.maxYawRate, 1e-3f, nameof(resolved.maxYawRate));

            if (rank == Rank.Minion)
            {
                Assert.IsFalse(ship.Shield, shipName);
                Assert.AreEqual(0f, resolved.maxShield, 1e-3f, nameof(resolved.maxShield));
                Assert.AreEqual(0f, resolved.shieldRegenDelay, 1e-3f, nameof(resolved.shieldRegenDelay));
                Assert.AreEqual(0f, resolved.shieldRegenRate, 1e-3f, nameof(resolved.shieldRegenRate));
            }
            else
            {
                Assert.IsTrue(ship.Shield, shipName);
                Assert.AreEqual(shipName + "_Shield", ship.Shield.name);
                Assert.AreEqual(ship.Shield.maxShield, resolved.maxShield, 1e-3f, nameof(resolved.maxShield));
                Assert.AreEqual(ship.Shield.shieldRegenDelay, resolved.shieldRegenDelay, 1e-3f, nameof(resolved.shieldRegenDelay));
                Assert.AreEqual(ship.Shield.shieldRegenRate, resolved.shieldRegenRate, 1e-3f, nameof(resolved.shieldRegenRate));
            }

            var body = ship.GetComponent<Rigidbody>();
            Assert.IsTrue(body, shipName);
            Assert.IsFalse(body.automaticInertiaTensor, shipName);
            Assert.Greater(body.inertiaTensor.x, 0f, shipName);
            Assert.Greater(body.inertiaTensor.y, 0f, shipName);
            Assert.Greater(body.inertiaTensor.z, 0f, shipName);
        }
    }
}
