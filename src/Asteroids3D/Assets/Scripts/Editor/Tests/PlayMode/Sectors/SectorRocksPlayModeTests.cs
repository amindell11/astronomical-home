#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Asteroids;
using Asteroids.Fields;
using Asteroids.Spawning;
using Damage;
using NUnit.Framework;
using Ships.Registry;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Factions;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class SectorRocksPlayModeTests : PlayModeWorldFixture
    {
        private const string FieldPrefabPath = "Assets/Prefabs/Asteroid/AsteroidController.prefab";
        private const string SpawnSettingsPath = "Assets/Settings/Asteroids/SpawnSettings.asset";
        private const string VeilFactionPath = "Assets/Settings/Factions/Veil.asset";
        private const string BastionFactionPath = "Assets/Settings/Factions/Bastion.asset";
        private const string ShoalFactionPath = "Assets/Settings/Factions/Shoal.asset";
        private const uint BreakSeed = 713;

        private readonly List<Object> created = new();

        [TearDown]
        public override void TearDown()
        {
            foreach (var item in created)
                if (item) Object.DestroyImmediate(item);
            created.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator VeilFaction_SpawnsVeilRocks_AndFragmentsIntoVeilRocks()
        {
            var veil = AssetDatabase.LoadAssetAtPath<Faction>(VeilFactionPath);
            var rocks = veil.rocks;
            var sector = NewSector(new SectorEntry { faction = veil }, out var field);
            yield return sector.Setup();
            sector.transform.parent.gameObject.SetActive(true);
            yield return null;

            var spawner = field.GetComponent<AsteroidSpawner>();
            Assert.That(spawner.Settings, Is.SameAs(rocks));
            var laidOut = field.GetComponentsInChildren<AsteroidController>();
            Assert.That(laidOut, Is.Not.Empty, "The field lays out its rocks on Start.");
            Assert.That(laidOut.Select(rock => rock.name), Has.All.StartsWith(rocks.asteroidPrefab.name));

            var fragments = new List<AsteroidController>();
            spawner.OnFragmentSpawned += fragments.Add;
            Break(spawner, rocks);
            Assert.That(fragments, Is.Not.Empty, "Lethal damage must fragment the rock.");
            Assert.That(fragments.Select(rock => rock.name), Has.All.StartsWith(rocks.asteroidPrefab.name));
        }

        [UnityTest]
        [TestCase(BastionFactionPath, ExpectedResult = null)]
        [TestCase(ShoalFactionPath, ExpectedResult = null)]
        public IEnumerator FactionWithoutRocks_KeepsTheFieldsStockRocks(string factionPath)
        {
            var stock = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(SpawnSettingsPath);
            var faction = AssetDatabase.LoadAssetAtPath<Faction>(factionPath);
            var sector = NewSector(new SectorEntry { faction = faction }, out var field);
            yield return sector.Setup();
            sector.transform.parent.gameObject.SetActive(true);
            yield return null;

            var spawner = field.GetComponent<AsteroidSpawner>();
            Assert.That(spawner.Settings, Is.SameAs(stock));
            var laidOut = field.GetComponentsInChildren<AsteroidController>();
            Assert.That(laidOut, Is.Not.Empty, "The field lays out its rocks on Start.");
            Assert.That(laidOut.Select(rock => rock.name), Has.All.StartsWith(stock.asteroidPrefab.name));
        }

        private Sector NewSector(SectorEntry row, out UpdatingAsteroidField field)
        {
            var holder = Track(new GameObject("SectorLoad"));
            holder.SetActive(false);
            var sector = new GameObject("Sector").AddComponent<Sector>();
            sector.transform.SetParent(holder.transform, false);
            field = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(FieldPrefabPath), sector.transform)
                .GetComponent<UpdatingAsteroidField>();
            sector.SetManifest(null, new SectorSpawner[] { field.GetComponent<AsteroidFieldSpawner>() }, null, field);
            sector.Initialize(Track(new GameObject("Units")).AddComponent<UnitService>(),
                Track(new GameObject("Objectives")).AddComponent<ObjectiveService>(), false, default, null, row);
            return sector;
        }

        private static void Break(AsteroidSpawner spawner, AsteroidSpawnSettings rocks)
        {
            var info = rocks.meshInfos[0];
            const float scale = 1.65f;
            var rock = spawner.Spawn(new Pose(new Vector3(500f, 0f, 0f), Quaternion.identity),
                new AsteroidAttributes(info, 0, info.cachedVolume * scale * scale * scale * rocks.density, scale,
                    Vector3.zero, Vector3.zero), BreakSeed);
            rock.Damage.TakeDamage(new DamageInfo(rock.Damage.MaxHealth + 1, DamageKind.Collision, ShipId.Invalid, 2,
                new Vector3(4f, 1f, 0f), rock.transform.position));
        }

        private T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
        }
    }
}
#endif
