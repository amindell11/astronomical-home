using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ships;
using Ships.Keystones;
using Ships.Keystones.Kits;
using Ships.Keystones.Tells;
using Ships.Loadout;
using Substrate.Sectors.Factions;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Ships
{
    /// <summary>Rules every flown ship keeps, over the live catalogue, player offer and factions, so a new ship is covered the day it is added.</summary>
    [Category("Ships")]
    public sealed class ShipCatalogRulesEditModeTests
    {
        public static IEnumerable<TestCaseData> Chassis() => ShipAnatomyEditModeTests.MigratedChassis();

        private static Ship[] PlayerShips() =>
            AssetDatabase.LoadAssetAtPath<ItemSubset>("Assets/Settings/Ships/PlayerLoadout.asset").ships;

        private static Faction[] Factions() => AssetDatabase.FindAssets("t:Faction")
            .Select(guid => AssetDatabase.LoadAssetAtPath<Faction>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();

        private static Ship[] Ranks(Faction faction) =>
            new[] { faction.Minion.ship, faction.Rival.ship, faction.EliteShip };

        [TestCaseSource(nameof(Chassis))]
        public void Chassis_HasAnEngineAKeystoneARigAndSaneStats(string path)
        {
            var ship = AssetDatabase.LoadAssetAtPath<Ship>(path);
            Assert.IsTrue(ship.Engine, "engine");
            Assert.IsTrue(ship.KeystonePrefab, "keystone");
            Assert.IsTrue(ship.VisualRig, "visual rig");
            Assert.That(ship.KeystonePrefab.Cooldown, Is.Positive);

            var stats = ship.ResolveStats();
            Assert.That(new[]
            {
                stats.mass, stats.maxHealth, stats.maxSpeed, stats.forwardForce, stats.reverseForce,
                stats.maxStrafeForce, stats.maxYawRate, stats.yawTorque,
            }, Is.All.Positive);
            if (ship.Shield)
                Assert.That(new[] { stats.maxShield, stats.shieldRegenRate, stats.shieldRegenDelay }, Is.All.Positive);
        }

        [TestCaseSource(nameof(Chassis))]
        public void Chassis_CarriesAColliderAnObjectiveTriggerCanSee(string path)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadMainAssetAtPath(path));
            try
            {
                var body = instance.GetComponent<Rigidbody>();
                Assert.That(instance.GetComponentsInChildren<Collider>().Any(c =>
                    c.enabled && !c.isTrigger && c.attachedRigidbody == body
                    && !Physics.GetIgnoreLayerCollision(0, c.gameObject.layer)
                    && (!(c as MeshCollider) || ((MeshCollider)c).sharedMesh)), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [TestCaseSource(nameof(Chassis))]
        public void Chassis_ShowsItsKeystone(string path)
        {
            var kit = AssetDatabase.LoadAssetAtPath<Ship>(path).KeystonePrefab;
            Assert.That(kit.GetComponent<KeystoneFlipbook>() || kit.GetComponent<KeystoneFlash>() || kit.GetComponent<StealthVeil>(),
                Is.True, $"{kit.name} fires with nothing to see");
            // Hosted runs pull no icon art; a wired icon reads missing there but keeps its id.
            Assert.That(kit.Icon.GetInstanceID(), Is.Not.Zero, $"{kit.name} leaves the HUD slot blank");
        }

        [Test]
        public void EveryPlayerShip_HasItsOwnKeystone() =>
            Assert.That(PlayerShips().Select(ship => ship.KeystonePrefab.GetType()), Is.Unique);

        [Test]
        public void EveryKeystoneFlipbook_IsAuthoredToPlay()
        {
            var flipbooks = Chassis().Select(c => AssetDatabase.LoadAssetAtPath<Ship>((string)c.Arguments[0]).KeystonePrefab)
                .Distinct().SelectMany(kit => kit.GetComponents<KeystoneFlipbook>()).ToArray();
            Assert.That(flipbooks, Is.Not.Empty);
            foreach (var flipbook in flipbooks)
                Assert.DoesNotThrow(flipbook.Validate, flipbook.name);
        }

        [Test]
        public void EveryFaction_ShieldsOnlyItsLeaders_StallsItsEliteLess_AndAuthorsEveryInertia()
        {
            var factions = Factions();
            Assert.That(factions, Is.Not.Empty);
            foreach (var faction in factions)
            {
                Assert.IsFalse(faction.Minion.ship.Shield, $"{faction.name} minion");
                Assert.IsTrue(faction.Rival.ship.Shield, $"{faction.name} rival");
                Assert.IsTrue(faction.EliteShip.Shield, $"{faction.name} elite");
                Assert.That(faction.EliteShip.StallDurationScale, Is.LessThan(faction.Minion.ship.StallDurationScale),
                    $"{faction.name}'s elite shakes off a stall sooner");
                foreach (var ship in Ranks(faction))
                {
                    var body = ship.GetComponent<Rigidbody>();
                    Assert.That(body.automaticInertiaTensor, Is.False, $"{ship.name} turns on authored inertia");
                    Assert.That(Mathf.Min(body.inertiaTensor.x, body.inertiaTensor.y, body.inertiaTensor.z), Is.Positive, ship.name);
                }
            }
        }

        [Test]
        public void EnemyRams_WindUpLongerThanThePlayers_AndHoldTheFirst()
        {
            var players = PlayerShips().Select(ship => ship.KeystonePrefab).OfType<RamDash>().ToArray();
            var enemies = Factions().SelectMany(Ranks).Select(ship => ship.KeystonePrefab).OfType<RamDash>().ToArray();
            Assert.That(players, Is.Not.Empty);
            Assert.That(enemies, Is.Not.Empty);
            foreach (var enemy in enemies)
            {
                Assert.That(enemy.BrakeDuration, Is.GreaterThan(players.Max(player => player.BrakeDuration)), enemy.name);
                Assert.That(enemy.FirstEngageHold, Is.Positive, enemy.name);
            }
        }
    }
}
