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
using Substrate.Services.Locales;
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
        private const string Pacing1Path = "Assets/Settings/Game/Pacing/Pacing1.asset";
        private const string VeilFactionPath = "Assets/Settings/Factions/Veil.asset";
        private const string SparseFieldPath = "Assets/Settings/Asteroids/SparseField.asset";
        private static readonly string[] VeilLocalePaths =
            { "Assets/Prefabs/Locales/CyanAurora.prefab", "Assets/Prefabs/Locales/VerdantGiant.prefab" };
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
        public IEnumerator VeilSector_SpawnsVeilRocks_AndFragmentsIntoVeilRocks()
        {
            var rocks = TestAssets.RunSector("veil").Rocks;
            var sector = NewSector(TestAssets.Dealt("veil", 1), out var field);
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
        [TestCase("bastion", ExpectedResult = null)]
        [TestCase("shoal", ExpectedResult = null)]
        public IEnumerator RunSectorWithoutRocks_KeepsTheFieldsStockRocks(string factionId)
        {
            var stock = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(SpawnSettingsPath);
            var sector = NewSector(TestAssets.Dealt(factionId, 0), out var field);
            yield return sector.Setup();
            sector.transform.parent.gameObject.SetActive(true);
            yield return null;

            var spawner = field.GetComponent<AsteroidSpawner>();
            Assert.That(spawner.Settings, Is.SameAs(stock));
            var laidOut = field.GetComponentsInChildren<AsteroidController>();
            Assert.That(laidOut, Is.Not.Empty, "The field lays out its rocks on Start.");
            Assert.That(laidOut.Select(rock => rock.name), Has.All.StartsWith(stock.asteroidPrefab.name));
        }

        // The dealt sector moved onto a bare layout holding only the stock field, which names its own preset.
        private Sector NewSector(DealtSector dealt, out UpdatingAsteroidField field)
        {
            var holder = Track(new GameObject("SectorLoad"));
            holder.SetActive(false);
            var sector = new GameObject("Sector").AddComponent<Sector>();
            sector.transform.SetParent(holder.transform, false);
            field = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(FieldPrefabPath), sector.transform)
                .GetComponent<UpdatingAsteroidField>();
            sector.SetManifest(null, new SectorSpawner[] { field.GetComponent<AsteroidFieldSpawner>() }, null, field);
            sector.Initialize(Track(new GameObject("Units")).AddComponent<UnitService>(),
                Track(new GameObject("Objectives")).AddComponent<ObjectiveService>(), false, default, null,
                dealt.Restaged(sector, new PacingBlock()));
            return sector;
        }

        [UnityTest, Category("RequiresLfsPng")]
        public IEnumerator VeilDealtFirst_LoadsVeilsWorldLook_AndTheFirstPositionsPacing()
        {
            Random.InitState(1681);
            var run = TestAssets.TrialRun();
            var seed = Enumerable.Range(0, 100).First(candidate => run.Deal(new System.Random(candidate))[0].Faction.id == "veil");
            var dealt = run.Deal(new System.Random(seed))[0];
            var veil = AssetDatabase.LoadAssetAtPath<RunSector>("Assets/Prefabs/Sectors/Run/VeilSector.prefab");
            var shoal = AssetDatabase.LoadAssetAtPath<RunSector>("Assets/Prefabs/Sectors/Run/ShoalSector.prefab");
            var first = AssetDatabase.LoadAssetAtPath<SectorPacing>(Pacing1Path).block;
            Assert.That(run.Sectors[0], Is.SameAs(shoal), "test premise: Shoal is authored first");
            Assert.That(veil.PacingAt(1).block.repairStations, Is.Not.EqualTo(first.repairStations),
                "test premise: Veil's own written position paces differently");
            Assert.IsTrue(shoal.JumpGate && !veil.JumpGate, "test premise: only Shoal sets a fixed jump gate");

            var holder = Track(new GameObject("Dealt sector"));
            holder.SetActive(false);
            var sector = Object.Instantiate(dealt.Layout, holder.transform);
            var units = Track(new GameObject("Units")).AddComponent<UnitService>();
            Substrate.Services.ShipServices.Compose(units, units.transform, false);
            var hero = ShipTestFactory.CreateKinematicPrimitiveShipAt(sector.StartPoint);
            Track(hero.gameObject);
            sector.Initialize(units, Track(new GameObject("Objectives")).AddComponent<ObjectiveService>(), false,
                default, hero, dealt);
            yield return sector.Setup();
            holder.SetActive(true);
            yield return null;

            Assert.AreEqual(0, dealt.Position);
            var field = (UpdatingAsteroidField)sector.ObstacleField;
            Assert.That(field.GetComponent<AsteroidSpawner>().Settings, Is.SameAs(veil.Rocks), "Veil's rocks spawn");
            Assert.IsNull(sector.GetComponentInChildren<Objectives.FixedJumpGate>(), "Veil places no fixed jump gate");
            Assert.IsNull(dealt.Scenery, "Veil draws no scenery");
            var repairs = sector.Module<Substrate.Sectors.Elements.Stations.RepairStation>();
            Assert.AreEqual(first.repairStations, repairs.Stations.Count, "the first position's pacing places the repairs");
            Assert.AreEqual(first.armories, sector.Module<Substrate.Sectors.Elements.Stations.Armory>().Stations.Count);
            var model = repairs.Stations[0].Body.GetComponentsInChildren<Substrate.Sectors.Elements.Stations.Visual.StationModel>(true).Single();
            Assert.AreEqual(veil.StationDress.ModelFor(Substrate.Sectors.Elements.Stations.StationKind.Repair).name, model.name,
                "Veil dresses the repair dock");
            Assert.AreNotEqual(shoal.StationDress.ModelFor(Substrate.Sectors.Elements.Stations.StationKind.Repair).name, model.name);

            var live = sector.Module<SectorFaction>();
            Assert.That(live.Faction, Is.SameAs(AssetDatabase.LoadAssetAtPath<Faction>(VeilFactionPath)), "the sector flies Veil");
            Assert.That(VeilLocalePaths.Select(AssetDatabase.LoadAssetAtPath<LocaleSky>), Has.Member(live.Locale),
                "the sector shows one of Veil's locales");
            Assert.That(field.settings, Is.SameAs(AssetDatabase.LoadAssetAtPath<AsteroidFieldSettings>(SparseFieldPath)),
                "the first position's field preset");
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
