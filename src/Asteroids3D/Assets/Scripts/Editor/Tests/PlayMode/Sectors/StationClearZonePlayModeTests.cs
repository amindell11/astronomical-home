#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Asteroids.Fields;
using Asteroids.Fields.Core;
using NUnit.Framework;
using Objectives;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Placement;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sectors.Factions;
using Substrate.Services.Objectives;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Substrate.Sessions;

namespace Tests.PlayMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    [Category("RequiresLfsPng")]
    public class StationClearZonePlayModeTests : PlayModeWorldFixture
    {
        private const string FieldPrefabPath = "Assets/Prefabs/Asteroid/AsteroidController.prefab";
        private const string RepairStationPath = "Assets/Prefabs/Objectives/Repair Station.prefab";
        private const string ModStationPath = "Assets/Prefabs/Objectives/Mod Station.prefab";
        private const float Distance = 60f;
        private const float Spacing = 40f;
        private const float RepairClearRadius = 18f;
        private const float ModClearRadius = 26f;
        private static readonly Vector3 ShoalOrigin = new(130f, 40f, 0f);
        private static readonly Vector2[] ShoalRepairSites = { new(59f, -63f), new(222f, -55f) };
        private static readonly Vector2 BreakerYard = new(154f, 6f);
        private static readonly Vector2[] ShoalModSites = { new(3f, -61f), BreakerYard };

        private readonly List<Object> _created = new();

        [TearDown]
        public override void TearDown()
        {
            foreach (var item in _created)
                if (item) Object.DestroyImmediate(item);
            _created.Clear();
            base.TearDown();
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator AtSectorStart_NoAsteroidSeedsInsideAStationsClearRadius()
        {
            Random.InitState(1419);
            var holder = Track(new GameObject("SectorLoad"));
            holder.SetActive(false);
            var sector = new GameObject("Sector").AddComponent<Sector>();
            sector.transform.SetParent(holder.transform, false);

            var field = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(FieldPrefabPath), sector.transform)
                .GetComponent<UpdatingAsteroidField>();
            var repairs = NewRepairStations(sector.transform);
            var mods = NewModStations(sector.transform, repairs);
            var spawner = field.GetComponent<AsteroidFieldSpawner>();
            using (var serialized = new SerializedObject(spawner))
            {
                serialized.FindProperty("repairs").objectReferenceValue = repairs;
                serialized.FindProperty("mods").objectReferenceValue = mods;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            sector.SetManifest(null, new SectorSpawner[] { spawner }, new SectorModule[] { repairs, mods }, field);
            sector.Initialize(Track(new GameObject("Units")).AddComponent<UnitService>(),
                Track(new GameObject("Objectives")).AddComponent<ObjectiveService>(), false, default, null,
                TestAssets.Dealt("shoal", 0).Restaged(sector));
            yield return sector.Setup();
            holder.SetActive(true);
            yield return null;

            Assert.IsNotNull(field.Model, "The field built its layout on Start.");
            var nearest = float.MaxValue;
            foreach (var station in repairs.Stations)
                nearest = Mathf.Min(nearest, AssertClear(field, station.Position, RepairClearRadius));
            foreach (var station in mods.Stations)
                nearest = Mathf.Min(nearest, AssertClear(field, station.Position, ModClearRadius));
            Assert.Less(nearest, ModClearRadius + 10f, "The dense field packs rocks just outside the clearings.");
        }

        [UnityTest]
        public IEnumerator ShoalField_LeavesTheFixedJumpGateClear()
        {
            Random.InitState(1419);
            var holder = Track(new GameObject("Shoal sector"));
            holder.SetActive(false);
            var dealt = TestAssets.Dealt("shoal", 0);
            var sector = Object.Instantiate(dealt.Layout, holder.transform);
            using (var serialized = new SerializedObject(sector.GetComponentInChildren<AsteroidFieldSpawner>(true)))
            {
                serialized.FindProperty("preset").objectReferenceValue =
                    TestAssets.Load<AsteroidFieldSettings>("Assets/Settings/Asteroids/DenseField.asset");
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            sector.transform.SetPositionAndRotation(new Vector3(130f, 40f, 0f), Quaternion.Euler(0f, 0f, 90f));
            var units = Track(new GameObject("Units")).AddComponent<UnitService>();
            ShipServices.Compose(units, units.transform, false);
            var objectives = Track(new GameObject("Objectives")).AddComponent<ObjectiveService>();
            var hero = ShipTestFactory.CreateKinematicPrimitiveShipAt(sector.StartPoint);
            Track(hero.gameObject);
            sector.Initialize(units, objectives, false, default, hero, dealt.Restaged(sector));
            yield return sector.Setup();
            holder.SetActive(true);
            yield return null;

            var gate = sector.GetComponentInChildren<FixedJumpGate>();
            var field = (UpdatingAsteroidField)sector.ObstacleField;
            var nearest = AssertClear(field, gate.transform.position, 35f);
            Assert.Less(nearest, 70f, "The gate still has nearby rock cover.");
            foreach (var kind in sector.Modules.OfType<FindStation>())
            foreach (var station in kind.Stations)
                Assert.GreaterOrEqual(Vector3.Distance(station.Position, gate.transform.position), kind.ClearRadius + 35f,
                    $"The fixed gate clears the {kind.Kind} station.");
            yield return sector.Teardown();
        }

        [UnityTest]
        public IEnumerator ShoalsAuthoredStation_CannotTakeTheFixedGateSite_BeforeTheGateIsPlaced()
        {
            var dealt = TestAssets.Dealt("shoal", 1);
            var sector = ShoalAt(dealt, copy =>
                Set<RepairStation>(copy, "repairStations", property => property.intValue = 1));
            var gate = (FixedJumpGate)Field<Substrate.Sectors.Elements.Phases.PhaseSpineModule>(sector, "jumpGate")
                .objectReferenceValue;
            var position = GamePlane.WorldPointToPlane(sector.transform.TransformPoint(gate.transform.localPosition));
            Set<RepairStation>(sector, "authoredOffsets", property =>
            {
                property.arraySize = 2;
                property.GetArrayElementAtIndex(0).vector2Value = position - sector.StartPoint;
            });
            var ctx = new SectorBuildContext(null,
                Track(new GameObject("Objective Service")).AddComponent<ObjectiveService>(), false, sector, default,
                dealt: dealt.Restaged(sector));
            var repair = sector.Module<RepairStation>();
            var failure = Assert.Throws<System.InvalidOperationException>(() => repair.Setup(ctx).MoveNext());
            StringAssert.Contains("overlaps the fixed jump gate", failure.Message);
            Assert.IsEmpty(repair.Stations);
            yield break;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ShoalOpening_KeepsTheLeadAndBreakerYard_WhileEitherRepairBerthCanOpen(
            [Values(true, false)] bool repairsSetUpFirst)
        {
            var dealt = TestAssets.Dealt("shoal", 0);
            var sector = ShoalAt(dealt, copy =>
            {
                Set<RepairStation>(copy, "repairStations", property => property.intValue = 1);
                var stations = copy.Modules.OfType<FindStation>().ToArray();
                var ordered = stations.OrderBy(station => station.Kind == StationKind.Repair == repairsSetUpFirst ? 0 : 1);
                copy.SetManifest(null, null, ordered.Concat(copy.Modules.Except(stations)).ToArray());
            });
            Assert.AreEqual(1, Field<RepairStation>(sector, "repairStations").intValue,
                "test premise: one repair station configured on the copy.");
            Assert.IsTrue(sector.GetComponentInChildren<SectorHunt>(true).WaitsForPick, "Shoal's hunt holds for the mod pick.");
            var repairs = sector.Modules.OfType<RepairStation>().Single();
            var mods = sector.Modules.OfType<ModStation>().Single();
            Assert.AreEqual(repairsSetUpFirst, sector.Modules.ToList().IndexOf(repairs) < sector.Modules.ToList().IndexOf(mods),
                "test premise: the station kinds set up in the order asked");
            var lead = GamePlane.PlanePointToWorld(new OpeningLayout(sector.StartPoint).Station);
            var yard = GamePlane.PlanePointToWorld(sector.StartPoint + BreakerYard);
            var drawn = new HashSet<Vector3>();
            for (var seed = 0; seed < 32 && drawn.Count < ShoalRepairSites.Length; seed++)
            {
                Random.InitState(seed);
                yield return sector.Setup();
                CollectionAssert.AreEqual(new[] { lead, yard }, mods.Stations.Select(station => station.Position));
                Assert.AreEqual(1, repairs.Stations.Count);
                Assert.AreNotEqual(lead, repairs.Stations[0].Position, "The repair station never takes the lead point.");
                drawn.Add(repairs.Stations[0].Position);
                yield return sector.Teardown();
            }
            CollectionAssert.AreEquivalent(
                ShoalRepairSites.Select(site => GamePlane.PlanePointToWorld(sector.StartPoint + site)),
                drawn, "The lone station stands at an authored site, and either can be drawn.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator ShoalsTwoRepairAndTwoModStations_StandAtTheirAuthoredSites_InTheFieldsClearings()
        {
            Random.InitState(1830);
            var dealt = TestAssets.Dealt("shoal", 1);
            var sector = ShoalAt(dealt, copy =>
            {
                Set<RepairStation>(copy, "repairStations", property => property.intValue = 2);
                Set<ModStation>(copy, "leadsAhead", property => property.boolValue = false);
            });
            Assert.AreEqual(2, Field<ModStation>(sector, "modStations").intValue, "Shoal places two mod stations.");
            yield return sector.Setup();
            sector.transform.parent.gameObject.SetActive(true);
            yield return null;

            var repairs = sector.Modules.OfType<RepairStation>().Single();
            var mods = sector.Modules.OfType<ModStation>().Single();
            CollectionAssert.AreEquivalent(
                ShoalRepairSites.Select(site => GamePlane.PlanePointToWorld(sector.StartPoint + site)),
                repairs.Stations.Select(station => station.Position));
            CollectionAssert.AreEquivalent(
                ShoalModSites.Select(site => GamePlane.PlanePointToWorld(sector.StartPoint + site)),
                mods.Stations.Select(station => station.Position));
            var field = (UpdatingAsteroidField)sector.ObstacleField;
            foreach (var station in repairs.Stations)
                AssertClear(field, station.Position, repairs.ClearRadius);
            foreach (var station in mods.Stations)
                AssertClear(field, station.Position, mods.ClearRadius);
            yield return sector.Teardown();
        }

        // A copy of Shoal; tune sets a scratch value on the copy's parts before it is dealt.
        private Sector ShoalAt(DealtSector dealt, System.Action<Sector> tune = null)
        {
            var holder = Track(new GameObject("Shoal sector"));
            holder.SetActive(false);
            var sector = Object.Instantiate(dealt.Layout, holder.transform);
            tune?.Invoke(sector);
            sector.transform.position = ShoalOrigin;
            Assert.AreNotEqual(Vector2.zero, sector.StartPoint, "The sites are offsets from a start off the origin.");
            var units = Track(new GameObject("Units")).AddComponent<UnitService>();
            ShipServices.Compose(units, units.transform, false);
            var objectives = Track(new GameObject("Objectives")).AddComponent<ObjectiveService>();
            var hero = ShipTestFactory.CreateKinematicPrimitiveShipAt(sector.StartPoint);
            Track(hero.gameObject);
            sector.Initialize(units, objectives, false, default, hero, dealt.Restaged(sector));
            return sector;
        }

        private static SerializedProperty Field<T>(Sector sector, string name) where T : Component =>
            new SerializedObject(sector.GetComponentInChildren<T>(true)).FindProperty(name);

        private static void Set<T>(Sector sector, string name, System.Action<SerializedProperty> write) where T : Component
        {
            using var serialized = new SerializedObject(sector.GetComponentInChildren<T>(true));
            write(serialized.FindProperty(name));
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static float AssertClear(UpdatingAsteroidField field, Vector3 station, float radius)
        {
            var center = GamePlane.WorldPointToPlane(station);
            var origin = GamePlane.WorldPointToPlane(field.transform.position);
            var reach = new Vector2(radius + 20f, radius + 20f);
            var cellMin = field.Model.Layout.CellOf(center - origin - reach);
            var cellMax = field.Model.Layout.CellOf(center - origin + reach);
            var specs = new List<FieldAsteroidSpec>();
            var nearest = float.MaxValue;
            for (var x = cellMin.x; x <= cellMax.x; x++)
            for (var y = cellMin.y; y <= cellMax.y; y++)
            {
                specs.Clear();
                field.Model.GetChunkContents(new Vector2Int(x, y), specs);
                foreach (var spec in specs)
                    nearest = Mathf.Min(nearest, Vector2.Distance(spec.PlanePosition + origin, center));
            }
            Assert.GreaterOrEqual(nearest, radius, $"No asteroid seeds inside the {radius} u clearing at {center}.");
            return nearest;
        }

        private RepairStation NewRepairStations(Transform parent)
        {
            var feel = Track(ScriptableObject.CreateInstance<RepairStationFeelProfile>());
            var repairs = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RepairStation>(RepairStationPath), parent);
            repairs.Configure(feel, Distance, spacing: Spacing, repairStations: 2);
            SetClearRadius(repairs, RepairClearRadius);
            return repairs;
        }

        private ModStation NewModStations(Transform parent, RepairStation repairs)
        {
            var mods = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ModStation>(ModStationPath), parent);
            mods.Configure(Distance, spacing: Spacing, repairs: repairs, modStations: 2);
            SetClearRadius(mods, ModClearRadius);
            return mods;
        }

        private static void SetClearRadius(Object module, float radius)
        {
            using var serialized = new SerializedObject(module);
            serialized.FindProperty("clearRadius").floatValue = radius;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private T Track<T>(T item) where T : Object
        {
            _created.Add(item);
            return item;
        }
    }
}
#endif
