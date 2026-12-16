using System.Collections.Generic;
using System.Linq;
using Asteroids.Spawning;
using Asteroids.Visual;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode
{
    [TestFixture]
    [Category("Asteroids")]
    public class AsteroidSpawnSettingsEditModeTests
    {
        private static IEnumerable<string> RockSets() =>
            AssetDatabase.FindAssets($"t:{nameof(AsteroidSpawnSettings)}").Select(AssetDatabase.GUIDToAssetPath);

        [TestCaseSource(nameof(RockSets))]
        public void EveryRockSet_CollidesByItsMeshHullOnly_AndHasALookForEachMesh(string path)
        {
            var rocks = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(path);
            Assert.That(rocks.asteroidPrefab.GetComponentsInChildren<Collider>(true),
                Is.Not.Empty.And.All.InstanceOf<MeshCollider>(), "A sphere would stop shots short of the rock.");
            Assert.That(LooksOf(rocks), Is.EqualTo(rocks.meshInfos.Length), "A rock wears the look at its mesh index.");
        }

        private static int LooksOf(AsteroidSpawnSettings rocks)
        {
            using var appearance = new SerializedObject(rocks.asteroidPrefab.GetComponent<DrawnAsteroidAppearance>());
            return appearance.FindProperty("shapes").arraySize;
        }
    }
}
