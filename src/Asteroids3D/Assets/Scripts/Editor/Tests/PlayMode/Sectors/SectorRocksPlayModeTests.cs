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
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Stations;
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
        private const string VeilPath = "Assets/Prefabs/Sectors/Run/VeilSector.prefab";
        private const string ShoalPath = "Assets/Prefabs/Sectors/Run/ShoalSector.prefab";
        private const string BastionPath = "Assets/Prefabs/Sectors/Run/BastionSector.prefab";
        private const string VeilFactionPath = "Assets/Settings/Factions/Veil.asset";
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

        [Test]
        public void VeilActivation_HidesStreamedRockProxiesAndKeepsFixedRocksActive()
        {
            var holder = Track(new GameObject("Veil sector holder"));
            holder.SetActive(false);
            var prefab = AssetDatabase.LoadAssetAtPath<Sector>(VeilPath);
            var sector = Object.Instantiate(prefab, holder.transform);
            var rocks = sector.GetComponentsInChildren<PlacedRock>(true);
            var streamed = rocks.Where(rock => rock.motion != RockMotion.Fixed).ToArray();
            var fixedRocks = rocks.Where(rock => rock.motion == RockMotion.Fixed).ToArray();
            Assert.That(streamed, Is.Not.Empty);
            Assert.That(fixedRocks, Is.Not.Empty);

            holder.SetActive(true);

            Assert.That(streamed.Where(rock => rock.gameObject.activeInHierarchy), Is.Empty);
            Assert.That(fixedRocks.Where(rock => !rock.gameObject.activeInHierarchy), Is.Empty);
        }

        [UnityTest]
        [TestCase(VeilPath, ExpectedResult = null)]
        [TestCase(BastionPath, ExpectedResult = null)]
        public IEnumerator AuthoredSectorRocks_SpawnAndFragmentIntoOwnRocks(string path)
        {
            var rocks = (AsteroidSpawnSettings)Part<AsteroidFieldSpawner>(path, "rocks");
            Assert.That(rocks, Is.Not.Null, $"test premise: {path} names its own rocks");
            var sector = NewSector(rocks, out var field);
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
        [TestCase(ShoalPath, ExpectedResult = null)]
        public IEnumerator RunSectorWithoutRocks_KeepsTheFieldsStockRocks(string path)
        {
            var stock = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(SpawnSettingsPath);
            var rocks = (AsteroidSpawnSettings)Part<AsteroidFieldSpawner>(path, "rocks");
            Assert.That(rocks, Is.Null, $"test premise: {path} names no rocks of its own");
            var sector = NewSector(rocks, out var field);
            yield return sector.Setup();
            sector.transform.parent.gameObject.SetActive(true);
            yield return null;

            var spawner = field.GetComponent<AsteroidSpawner>();
            Assert.That(spawner.Settings, Is.SameAs(stock));
            var laidOut = field.GetComponentsInChildren<AsteroidController>();
            Assert.That(laidOut, Is.Not.Empty, "The field lays out its rocks on Start.");
            Assert.That(laidOut.Select(rock => rock.name), Has.All.StartsWith(stock.asteroidPrefab.name));
        }

        // A bare layout holding only the stock field, which names its own preset, its spawner naming rocks.
        private Sector NewSector(AsteroidSpawnSettings rocks, out UpdatingAsteroidField field)
        {
            var holder = Track(new GameObject("SectorLoad"));
            holder.SetActive(false);
            var sector = new GameObject("Sector").AddComponent<Sector>();
            sector.transform.SetParent(holder.transform, false);
            field = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(FieldPrefabPath), sector.transform)
                .GetComponent<UpdatingAsteroidField>();
            var spawner = field.GetComponent<AsteroidFieldSpawner>();
            spawner.SetLook(rocks, null);
            sector.SetManifest(null, new SectorSpawner[] { spawner }, null, field);
            sector.Initialize(Track(new GameObject("Units")).AddComponent<UnitService>(),
                Track(new GameObject("Objectives")).AddComponent<ObjectiveService>(), false, default, null,
                TestAssets.Dealt(0).Restaged(sector));
            return sector;
        }

        [UnityTest, Category("RequiresLfsPng")]
        public IEnumerator VeilDealtFirst_FliesVeilsOwnPrefab_WithItsOwnEncounterSettings()
        {
            Random.InitState(1681);
            var run = TestAssets.TrialRun();
            var dealt = run.Deal(new System.Random(1681), "veil")[0];
            var veil = AssetDatabase.LoadAssetAtPath<Sector>(VeilPath);
            Assert.That(run.Sectors[0], Is.Not.SameAs(veil), "test premise: Veil is not written first");
            Assert.That(Count<WaveDirector>(VeilPath, "rivalCap"),
                Is.Not.EqualTo(Count<WaveDirector>(ShoalPath, "rivalCap")),
                "test premise: Veil sets a different rival cap from the first-written sector");
            Assert.That(Part<PhaseSpineModule>(VeilPath, "jumpGate"), Is.Not.SameAs(Part<PhaseSpineModule>(ShoalPath, "jumpGate")),
                "test premise: Veil's fixed jump gate is not the first-written sector's");
            Assert.That(dealt.Layout, Is.SameAs(veil), "the deal names Veil's own prefab");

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
            var director = sector.Spawners.OfType<WaveDirector>().Single();
            Assert.That(Serialized(director, "eliteProfile"), Is.SameAs(Part<WaveDirector>(VeilPath, "eliteProfile")),
                "Veil's elite");
            Assert.AreEqual(Values<WaveDirector>(VeilPath, "phases"), Values(director, "phases"), "Veil's phases");
            Assert.AreEqual(Count<WaveDirector>(VeilPath, "rivalCap"), Count(director, "rivalCap"), "Veil's rival cap");
            Assert.AreEqual(Count<WaveDirector>(VeilPath, "minionCap"), Count(director, "minionCap"), "Veil's minion cap");
            var hunt = sector.Spawners.OfType<SectorHunt>().Single();
            Assert.AreEqual(Count<SectorHunt>(VeilPath, "patrols"), Count(hunt, "patrols"), "Veil's patrols");
            var field = (UpdatingAsteroidField)sector.ObstacleField;
            Assert.That(field.GetComponent<AsteroidSpawner>().Settings, Is.SameAs(Part<AsteroidFieldSpawner>(VeilPath, "rocks")),
                "Veil's rocks spawn");
            var gate = sector.GetComponentInChildren<Objectives.FixedJumpGate>();
            StringAssert.StartsWith("Veil Jump Gate", gate.name, "Veil places its own fixed jump gate");
            Assert.That(GamePlane.WorldPointToPlane(gate.transform.position), Is.EqualTo(new Vector2(568f, 472f)),
                "Veil places the jump gate at its authored site");
            var repairs = sector.Module<RepairStation>();
            Assert.AreEqual(Count<RepairStation>(VeilPath, "repairStations"), repairs.Stations.Count,
                "Veil's own count places the repairs");
            Assert.AreEqual(Count<Armory>(VeilPath, "armories"), sector.Module<Armory>().Stations.Count,
                "Veil's own count places the armories");
            var mods = sector.Module<ModStation>();
            Assert.AreEqual(Count<ModStation>(VeilPath, "modStations"), mods.Stations.Count,
                "Veil's own count places the mod stations");
            Assert.That(mods.Stations.Select(station => GamePlane.WorldPointToPlane(station.Position)),
                Is.EquivalentTo(new[] { new Vector2(164f, 218f), new Vector2(298f, 44f) }),
                "Veil places both mod stations at their authored sites");
            var model = mods.Stations[0].Body.GetComponentsInChildren<Substrate.Sectors.Elements.Stations.Visual.StationModel>(true).Single();
            Assert.AreEqual(DressedMod(VeilPath).name, model.name, "Veil's own dress dresses the mod station");
            Assert.AreNotEqual(DressedMod(ShoalPath).name, model.name);

            var live = sector.Module<SectorFaction>();
            Assert.That(live.Faction, Is.SameAs(AssetDatabase.LoadAssetAtPath<Faction>(VeilFactionPath)), "the sector flies Veil");
            Assert.That(VeilLocalePaths.Select(AssetDatabase.LoadAssetAtPath<LocaleSky>), Has.Member(live.Locale),
                "the sector shows one of Veil's locales");
            Assert.That(field.settings, Is.SameAs(Part<AsteroidFieldSpawner>(VeilPath, "preset")), "Veil's field preset");
        }

        [UnityTest, Category("RequiresLfsPng")]
        public IEnumerator VeilSiphonCavern_LaysNoRockOverItsMachine()
        {
            const float machineReach = 12f;
            var holder = Track(new GameObject("Veil sector"));
            holder.SetActive(false);
            var sector = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Sector>(VeilPath), holder.transform);
            var refinery = sector.transform.Find("Veil Sector Field/SW refinery");
            Assert.That(refinery, Is.Not.Null, "Veil has the named refinery artwork");
            var machine = GamePlane.WorldPointToPlane(refinery.position);
            var units = Track(new GameObject("Units")).AddComponent<UnitService>();
            Substrate.Services.ShipServices.Compose(units, units.transform, false);
            var hero = ShipTestFactory.CreateKinematicPrimitiveShipAt(machine);
            Track(hero.gameObject);
            sector.Initialize(units, Track(new GameObject("Objectives")).AddComponent<ObjectiveService>(), false,
                default, hero, SectorRun.Stage(sector, 0, sector.Locales[0]));
            yield return sector.Setup();
            holder.SetActive(true);
            yield return null;

            var near = ((UpdatingAsteroidField)sector.ObstacleField).GetComponentsInChildren<AsteroidController>()
                .Select(rock => (rock, distance: Vector2.Distance(GamePlane.WorldPointToPlane(rock.transform.position), machine)))
                .Where(pair => pair.distance <= 45f).ToArray();
            Assert.That(near.Where(pair => pair.distance >= machineReach), Is.Not.Empty,
                "the field lays out rocks between 12 and 45 units from the machine");
            Assert.That(near.Where(pair => pair.distance - pair.rock.Radius < machineReach).Select(pair => pair.rock.name),
                Is.Empty, "no Veil rock lays out over the Vein Siphon machine in its open cavern");
        }

        // A part's serialized reference on the prefab asset at path, read apart from any dealt sector.
        private static Object Part<T>(string path, string field) where T : Component =>
            Serialized(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<T>(true), field);

        private static Object Serialized(Object owner, string field)
        {
            using var serialized = new SerializedObject(owner);
            return serialized.FindProperty(field).objectReferenceValue;
        }

        // A part's whole-number setting on the prefab asset at path, read apart from any dealt sector.
        private static long Count<T>(string path, string field) where T : Component =>
            Count(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<T>(true), field);

        private static long Count(Object owner, string field)
        {
            using var serialized = new SerializedObject(owner);
            return serialized.FindProperty(field).longValue;
        }

        private static string Values<T>(string path, string field) where T : Component =>
            Values(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<T>(true), field);

        // Every leaf value under the field, one per line, so two parts' lists compare whole.
        private static string Values(Object owner, string field)
        {
            using var serialized = new SerializedObject(owner);
            var property = serialized.FindProperty(field);
            var end = property.GetEndProperty();
            var lines = new List<string>();
            while (property.Next(true) && !SerializedProperty.EqualContents(property, end))
                if (property.propertyType != SerializedPropertyType.Generic)
                    lines.Add($"{property.propertyPath}={Leaf(property)}");
            return string.Join("\n", lines);
        }

        private static string Leaf(SerializedProperty property) => property.propertyType switch
        {
            SerializedPropertyType.Float => property.floatValue.ToString("R"),
            SerializedPropertyType.Boolean => property.boolValue.ToString(),
            _ => property.longValue.ToString(),
        };

        private static Object DressedMod(string path)
        {
            using var serialized = new SerializedObject(AssetDatabase.LoadAssetAtPath<Sector>(path));
            return serialized.FindProperty("stationDress.mod").objectReferenceValue;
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
