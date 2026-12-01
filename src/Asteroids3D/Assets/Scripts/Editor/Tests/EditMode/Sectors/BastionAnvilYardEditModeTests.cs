using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI.Scanning;
using Asteroids.Fields;
using Asteroids.Fields.Core;
using NUnit.Framework;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sectors.Elements.Terrain;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Sectors
{
    /// <summary>The authored Bastion Anvil Yard sector has no manifest drift, passes every trial row check, binds to the Bastion faction asset, and wires its authored giant rock, solid terrain props, stations and patrol loop through the shared field and hunt contracts.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class BastionAnvilYardEditModeTests
    {
        private const string SectorPath = "Assets/Prefabs/Sectors/BastionAnvilSector.prefab";
        private const string BastionPath = "Assets/Settings/Factions/Bastion.asset";
        private const string RunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";

        private readonly List<Object> created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in created)
                if (item) Object.DestroyImmediate(item);
            created.Clear();
        }

        [Test]
        public void BastionAnvilSector_HasNoManifestDrift_AndPassesEveryTrialRow()
        {
            var prefab = LoadSector();
            var drift = prefab.ComputeDrift();
            Assert.IsFalse(drift.HasDrift,
                $"BastionAnvilSector has manifest drift: {drift.UnsyncedChildren} unsynced, {drift.OrphanedEntries} orphaned.");

            var run = AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath);
            var bastion = AssetDatabase.LoadAssetAtPath<Faction>(BastionPath);
            Assert.AreSame(prefab, bastion.sectorPrefab, "Bastion faction loads BastionAnvilSector.");

            for (var i = 0; i < run.Sectors.Count; i++)
            {
                var row = run.Sectors[i].WithFaction(bastion);
                Assert.DoesNotThrow(() => prefab.CheckRow(row), $"BastionAnvilSector passes trial row {i}.");
            }
        }

        [Test]
        public void BastionAnvilSector_WiresStartFringe_GiantRock_FixedTerrain_AuthoredStations_AndPatrolLoop()
        {
            var prefab = LoadSector();
            Assert.Greater(prefab.StartPoint.magnitude, 90f, "Arrival sits out on the fringe, away from the rock core.");

            var spawner = prefab.Spawners.OfType<AsteroidFieldSpawner>().Single();
            var giant = prefab.Spawners.OfType<GiantRock>().Single();
            var fixedTerrain = prefab.Spawners.OfType<FixedTerrain>().Single();
            using (var serialized = new SerializedObject(spawner))
            {
                Assert.AreSame(giant, serialized.FindProperty("giantRock").objectReferenceValue);
                Assert.AreSame(fixedTerrain, serialized.FindProperty("fixedTerrain").objectReferenceValue);
            }

            using (var giantSo = new SerializedObject(giant))
            {
                Assert.IsTrue(giantSo.FindProperty("alwaysSpawn").boolValue);
                Assert.IsTrue(giantSo.FindProperty("useAuthoredPlacement").boolValue);
            }

            using (var terrainSo = new SerializedObject(fixedTerrain))
            {
                Assert.GreaterOrEqual(terrainSo.FindProperty("solidProps").arraySize, 5,
                    "Half slabs and caltrops are baked as solid terrain props.");
                Assert.GreaterOrEqual(terrainSo.FindProperty("propClearings").arraySize, 10,
                    "Decorative buoys, standards, relays and conduits register asteroid clearings.");
            }

            var field = prefab.GetComponentInChildren<UpdatingAsteroidField>(true);
            using (var fieldSo = new SerializedObject(field))
            {
                var zonesProp = fieldSo.FindProperty("densityZones");
                Assert.GreaterOrEqual(zonesProp.arraySize, 6,
                    "Authored density zones sculpt channels, court thinning and flank belts.");
                for (var i = 0; i < zonesProp.arraySize; i++)
                    Assert.IsNotNull(zonesProp.GetArrayElementAtIndex(i).objectReferenceValue,
                        $"Density zone {i} is wired.");
            }

            var hunt = prefab.Spawners.OfType<SectorHunt>().Single();
            using (var huntSo = new SerializedObject(hunt))
                Assert.GreaterOrEqual(huntSo.FindProperty("authoredRoute").arraySize, 4,
                    "Hunt patrols follow an authored Proving Yard loop.");

            var mods = prefab.Modules.OfType<ModStation>().Single();
            var armories = prefab.Modules.OfType<Armory>().Single();
            var repairs = prefab.Modules.OfType<RepairStation>().Single();
            AssertAuthoredPoints(mods, 2, "ModStation");
            AssertAuthoredPoints(armories, 1, "Armory");
            AssertAuthoredPoints(repairs, 2, "RepairStation");
        }

        [Test]
        public void FixedTerrainAndGiantRock_FeedBothObstaclesAndClearings_IntoUpdatingAsteroidField()
        {
            var instance = Track(Object.Instantiate(LoadSector()));
            var spawner = instance.Spawners.OfType<AsteroidFieldSpawner>().Single();
            var field = instance.GetComponentInChildren<UpdatingAsteroidField>(true);
            var giant = instance.Spawners.OfType<GiantRock>().Single();
            var fixedTerrain = instance.Spawners.OfType<FixedTerrain>().Single();

            var run = AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath);
            var bastion = AssetDatabase.LoadAssetAtPath<Faction>(BastionPath);
            var row = run.Sectors[2].WithFaction(bastion);
            var ctx = new SectorBuildContext(null, null, false, instance, default, field, row: row);

            Drive(giant.Build(ctx));
            Drive(fixedTerrain.Build(ctx));
            Drive(spawner.Build(ctx));

            Assert.Greater(giant.Obstacles.Count, 16, "Giant rock produces rim obstacles even when row.giantRock is false.");
            Assert.Greater(fixedTerrain.Obstacles.Count, 6, "Solid props produce AI obstacle circles.");
            Assert.Greater(fixedTerrain.Clearings.Count, 4, "Solid props carve asteroid-field clearings.");

            var samplePropObstacle = fixedTerrain.Obstacles[0];
            var buffer = new DetectedObstacle[64];
            var hits = field.QueryObstacles(samplePropObstacle.position, 2f, buffer);
            Assert.GreaterOrEqual(hits, 1, "Asteroid field reports fixed terrain obstacles beside the giant rock.");
            Assert.AreEqual(LayerIds.Asteroid, samplePropObstacle.collider.gameObject.layer,
                "Solid cover props sit on the Asteroid layer to block sight and shots.");

            var clearings = spawner.Clearings();
            CollectionAssert.Contains(clearings, giant.Moat.Value);
            CollectionAssert.Contains(clearings, fixedTerrain.Clearings[0]);
        }

        private static Sector LoadSector()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Sector>(SectorPath);
            Assert.IsNotNull(prefab, $"Sector prefab missing at {SectorPath}");
            return prefab;
        }

        private static void AssertAuthoredPoints(FindStation station, int expected, string label)
        {
            using var serialized = new SerializedObject(station);
            var prop = serialized.FindProperty("authoredPoints");
            Assert.GreaterOrEqual(prop.arraySize, expected, $"{label} has at least {expected} authored points.");
            for (var i = 0; i < expected; i++)
                Assert.IsNotNull(prop.GetArrayElementAtIndex(i).objectReferenceValue,
                    $"{label} authored point {i} is assigned.");
        }

        private T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
        }

        private static void Drive(IEnumerator routine)
        {
            while (routine.MoveNext()) { }
        }
    }
}
