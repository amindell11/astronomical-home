using System.Linq;
using Asteroids;
using Asteroids.Spawning;
using Asteroids.Visual;
using NUnit.Framework;
using Substrate.Sectors.Elements;
using Substrate.Sessions;
using UnityEditor;

namespace Tests.EditMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class SectorRocksEditModeTests
    {
        private const string RunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";
        private const string StockRocksPath = "Assets/Settings/Asteroids/SpawnSettings.asset";

        [Test]
        public void ShippedRunSectors_VeilAndBastionNameTheirOwnRocks()
        {
            var sectors = AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath).Sectors;
            var stock = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(StockRocksPath);
            foreach (var sector in sectors.Where(s => s.Faction.id != "veil" && s.Faction.id != "bastion"))
                Assert.That(RocksOf(sector), Is.Null, $"{sector.name} keeps the stock rocks.");

            foreach (var id in new[] { "veil", "bastion" })
            {
                var rocks = (AsteroidSpawnSettings)RocksOf(sectors.Single(s => s.Faction.id == id));
                Assert.That(rocks, Is.Not.Null, $"{id} names its own rocks.");
                Assert.That(rocks.asteroidPrefab, Is.Not.SameAs(stock.asteroidPrefab));
                using var appearance = new SerializedObject(rocks.asteroidPrefab.GetComponent<DrawnAsteroidAppearance>());
                var shapes = appearance.FindProperty("shapes");
                Assert.That(shapes.arraySize, Is.EqualTo(rocks.meshInfos.Length),
                    $"{id}: one appearance per mesh: a rock wears the shape at its mesh index.");
                for (var i = 0; i < shapes.arraySize; i++)
                    Assert.That(shapes.GetArrayElementAtIndex(i).FindPropertyRelative("contour").objectReferenceValue, Is.Not.Null,
                        $"{id} shape {i} supplies its smoothed contour mesh.");
            }

            Assert.DoesNotThrow(AsteroidGeometryBuildGate.Validate);
        }

        private static UnityEngine.Object RocksOf(Substrate.Sectors.Sector sector)
        {
            using var spawner = new SerializedObject(sector.GetComponentInChildren<AsteroidFieldSpawner>(true));
            return spawner.FindProperty("rocks").objectReferenceValue;
        }
    }
}
