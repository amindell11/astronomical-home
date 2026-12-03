using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ships;
using Ships.Loadout;
using Substrate.Sessions;
using Tests.EditMode.Sectors;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Ships
{
    [TestFixture]
    [Category("Ships")]
    public class RankShipStatsEditModeTests
    {
        [TestCase("ValisMinion",
            36f, 0f, 0f, 0f, 650f, 6500f, 1150f, 2600f, 3250f, 12000f, 16500f, 1650f, 32f, 220f, 239.6875f)]
        [TestCase("ValisRival",
            80f, 50f, 4f, 10f, 650f, 6500f, 1150f, 2600f, 3250f, 12000f, 16500f, 1650f, 32f, 220f, 239.6875f)]
        [TestCase("ValisElite",
            240f, 50f, 4f, 10f, 975f, 9750f, 1725f, 3900f, 4875f, 30000f, 41250f, 4125f, 32f, 220f, 457.46175f)]
        [TestCase("BulwarkMinion",
            38.4f, 0f, 0f, 0f, 1200f, 8100f, 1800f, 3900f, 4800f, 18000f, 28000f, 2800f, 21f, 140f, 540f)]
        [TestCase("BulwarkRival",
            160f, 90f, 6f, 6f, 1200f, 8100f, 1800f, 3900f, 4800f, 18000f, 28000f, 2800f, 21f, 140f, 540f)]
        [TestCase("BulwarkElite",
            800f, 90f, 6f, 6f, 2400f, 16200f, 3600f, 7800f, 9600f, 90000f, 140000f, 14000f, 21f, 140f, 1374.1748f)]
        [TestCase("NightshadeMinion",
            38.25f, 0f, 0f, 0f, 700f, 5700f, 1300f, 3000f, 3700f, 13000f, 17500f, 1750f, 26f, 210f, 281.34476f)]
        [TestCase("NightshadeRival",
            85f, 45f, 2.5f, 15f, 700f, 5700f, 1300f, 3000f, 3700f, 13000f, 17500f, 1750f, 26f, 210f, 281.34476f)]
        [TestCase("NightshadeElite",
            255f, 45f, 2.5f, 15f, 1050f, 8550f, 1950f, 4500f, 5550f, 32500f, 43750f, 4375f, 26f, 210f, 536.9679f)]
        public void Resolve_MatchesTheAuthoredStatsAndYawInertia(
            string shipName,
            float maxHealth, float maxShield, float shieldDelay, float shieldRegen,
            float mass, float forwardForce, float reverseForce, float minStrafeForce, float maxStrafeForce,
            float yawTorque, float bankTorque, float bankDamping,
            float maxSpeed, float maxYawRate, float inertiaZ)
        {
            var ship = AssetDatabase.LoadAssetAtPath<Ship>($"Assets/Prefabs/Ships/{shipName}.prefab");
            Assert.IsTrue(ship, shipName);
            Assert.AreEqual(shipName, ship.name);
            Assert.IsTrue(ship.Engine, shipName);
            Assert.AreEqual(shipName + "_Engine", ship.Engine.name);
            if (shipName.EndsWith("Minion"))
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

        [Test]
        public void DealtFactions_KeepTheirChassis_WhileEachPositionKeepsItsPacingProfile()
        {
            var run = ScratchDeals.ShippedRun();
            Assert.IsTrue(run, "shipped run");
            var pacing = new[] { Pacing("Pacing1"), Pacing("Pacing2"), Pacing("Pacing3") };
            Assert.AreNotSame(pacing[0].block.elite, pacing[2].block.elite,
                "Pacing1 and Pacing3 name different elite profiles");

            var chassis = new Dictionary<string, (Ship minion, Ship rival, Ship elite)>();
            var orders = new HashSet<string>();
            for (var seed = 0; orders.Count < 6 && seed < 200; seed++)
            {
                var dealt = run.Deal(new System.Random(seed));
                var order = string.Join(",", dealt.Select(visit => visit.Faction.id));
                if (!orders.Add(order)) continue;

                for (var position = 0; position < dealt.Count; position++)
                {
                    var visit = dealt[position];
                    Assert.AreSame(pacing[position].block.elite, visit.Pacing.Elite,
                        $"{order}: position {position} keeps {pacing[position].name}'s profile");

                    var id = visit.Faction.id;
                    var ships = (minion: visit.Faction.Minion.ship, rival: visit.Faction.Rival.ship, elite: visit.Faction.EliteShip);
                    if (!chassis.TryGetValue(id, out var known))
                        chassis[id] = ships;
                    else
                    {
                        Assert.AreSame(known.minion, ships.minion, $"{id} minion at position {position}");
                        Assert.AreSame(known.rival, ships.rival, $"{id} rival at position {position}");
                        Assert.AreSame(known.elite, ships.elite, $"{id} elite at position {position}");
                    }
                }
            }

            Assert.AreEqual(6, orders.Count, "the shipped run deals every faction order");
            Assert.IsTrue(orders.Contains("bastion,veil,shoal"),
                "Bastion first and Shoal last still fly their own chassis under Pacing1 and Pacing3");
        }

        private static SectorPacing Pacing(string name)
        {
            var pacing = AssetDatabase.LoadAssetAtPath<SectorPacing>($"Assets/Settings/Game/Pacing/{name}.asset");
            Assert.IsTrue(pacing, name);
            Assert.IsNotNull(pacing.block, name);
            Assert.IsTrue(pacing.block.elite, name);
            return pacing;
        }
    }
}
