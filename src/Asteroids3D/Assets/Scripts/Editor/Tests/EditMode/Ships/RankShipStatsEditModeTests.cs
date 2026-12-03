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

        [TestCase("ValisMinion", "Shoal", Rank.Minion,
            36f, 0f, 0f, 0f, 650f, 6500f, 1150f, 2600f, 3250f, 12000f, 16500f, 1650f, 32f, 220f, 239.6875f)]
        [TestCase("ValisRival", "Shoal", Rank.Rival,
            80f, 50f, 4f, 10f, 650f, 6500f, 1150f, 2600f, 3250f, 12000f, 16500f, 1650f, 32f, 220f, 239.6875f)]
        [TestCase("ValisElite", "Shoal", Rank.Elite,
            240f, 50f, 4f, 10f, 975f, 9750f, 1725f, 3900f, 4875f, 30000f, 41250f, 4125f, 32f, 220f, 457.46175f)]
        [TestCase("BulwarkMinion", "Bastion", Rank.Minion,
            38.4f, 0f, 0f, 0f, 1200f, 8100f, 1800f, 3900f, 4800f, 18000f, 28000f, 2800f, 21f, 140f, 540f)]
        [TestCase("BulwarkRival", "Bastion", Rank.Rival,
            160f, 90f, 6f, 6f, 1200f, 8100f, 1800f, 3900f, 4800f, 18000f, 28000f, 2800f, 21f, 140f, 540f)]
        [TestCase("BulwarkElite", "Bastion", Rank.Elite,
            800f, 90f, 6f, 6f, 2400f, 16200f, 3600f, 7800f, 9600f, 90000f, 140000f, 14000f, 21f, 140f, 1374.1748f)]
        [TestCase("NightshadeMinion", "Veil", Rank.Minion,
            38.25f, 0f, 0f, 0f, 700f, 5700f, 1300f, 3000f, 3700f, 13000f, 17500f, 1750f, 26f, 210f, 281.34476f)]
        [TestCase("NightshadeRival", "Veil", Rank.Rival,
            85f, 45f, 2.5f, 15f, 700f, 5700f, 1300f, 3000f, 3700f, 13000f, 17500f, 1750f, 26f, 210f, 281.34476f)]
        [TestCase("NightshadeElite", "Veil", Rank.Elite,
            255f, 45f, 2.5f, 15f, 1050f, 8550f, 1950f, 4500f, 5550f, 32500f, 43750f, 4375f, 26f, 210f, 536.9679f)]
        public void Resolve_MatchesTheAuthoredStatsAndYawInertia(
            string shipName, string factionName, Rank rank,
            float maxHealth, float maxShield, float shieldDelay, float shieldRegen,
            float mass, float forwardForce, float reverseForce, float minStrafeForce, float maxStrafeForce,
            float yawTorque, float bankTorque, float bankDamping,
            float maxSpeed, float maxYawRate, float inertiaZ)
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
            Assert.IsTrue(ship.Engine, shipName);
            Assert.AreEqual(shipName + "_Engine", ship.Engine.name);
            if (rank == Rank.Minion)
                Assert.IsFalse(ship.Shield, shipName);
            else
            {
                Assert.IsTrue(ship.Shield, shipName);
                Assert.AreEqual(shipName + "_Shield", ship.Shield.name);
            }

            var resolved = ship.ResolveStats();

            Assert.AreEqual(maxHealth, resolved.maxHealth, 1e-3f, nameof(resolved.maxHealth));
            Assert.AreEqual(maxShield, resolved.maxShield, 1e-3f, nameof(resolved.maxShield));
            Assert.AreEqual(shieldDelay, resolved.shieldRegenDelay, 1e-3f, nameof(resolved.shieldRegenDelay));
            Assert.AreEqual(shieldRegen, resolved.shieldRegenRate, 1e-3f, nameof(resolved.shieldRegenRate));
            Assert.AreEqual(mass, resolved.mass, 1e-3f, nameof(resolved.mass));
            Assert.AreEqual(forwardForce, resolved.forwardForce, 1e-3f, nameof(resolved.forwardForce));
            Assert.AreEqual(reverseForce, resolved.reverseForce, 1e-3f, nameof(resolved.reverseForce));
            Assert.AreEqual(minStrafeForce, resolved.minStrafeForce, 1e-3f, nameof(resolved.minStrafeForce));
            Assert.AreEqual(maxStrafeForce, resolved.maxStrafeForce, 1e-3f, nameof(resolved.maxStrafeForce));
            Assert.AreEqual(yawTorque, resolved.yawTorque, 1e-3f, nameof(resolved.yawTorque));
            Assert.AreEqual(bankTorque, resolved.bankTorque, 1e-3f, nameof(resolved.bankTorque));
            Assert.AreEqual(bankDamping, resolved.bankDamping, 1e-3f, nameof(resolved.bankDamping));
            Assert.AreEqual(maxSpeed, resolved.maxSpeed, 1e-3f, nameof(resolved.maxSpeed));
            Assert.AreEqual(maxYawRate, resolved.maxYawRate, 1e-3f, nameof(resolved.maxYawRate));

            var body = ship.GetComponent<Rigidbody>();
            Assert.IsTrue(body, shipName);
            Assert.IsFalse(body.automaticInertiaTensor, shipName);
            Assert.AreEqual(inertiaZ, body.inertiaTensor.z, 0.001f, "inertiaTensor.z");
        }
    }
}
