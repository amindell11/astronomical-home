#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Asteroids.Fields;
using Asteroids.Fields.Core;
using NUnit.Framework;
using Objectives;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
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
                new SectorEntry
                {
                    repairStations = 2,
                    modStations = 2,
                    kind = AssetDatabase.LoadAssetAtPath<SectorKind>("Assets/Settings/SectorKinds/Shoal.asset")
                });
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
            var row = TestAssets.TrialRow(0).WithLocale(null);
            row.kind = TestAssets.Load<SectorKind>("Assets/Settings/SectorKinds/Shoal.asset");
            row.field = TestAssets.Load<AsteroidFieldSettings>("Assets/Settings/Asteroids/DenseField.asset");
            var sector = Object.Instantiate(row.prefab, holder.transform);
            sector.transform.SetPositionAndRotation(new Vector3(130f, 40f, 0f), Quaternion.Euler(0f, 0f, 90f));
            var units = Track(new GameObject("Units")).AddComponent<UnitService>();
            ShipServices.Compose(units, units.transform, false);
            var objectives = Track(new GameObject("Objectives")).AddComponent<ObjectiveService>();
            var hero = ShipTestFactory.CreateKinematicPrimitiveShipAt(sector.StartPoint);
            Track(hero.gameObject);
            sector.Initialize(units, objectives, false, default, hero, row);
            yield return sector.Setup();
            holder.SetActive(true);
            yield return null;

            var gate = sector.GetComponentInChildren<FixedJumpGate>();
            var field = (UpdatingAsteroidField)sector.ObstacleField;
            var nearest = AssertClear(field, gate.transform.position, 35f);
            Assert.Less(nearest, 70f, "The gate still has nearby rock cover.");
            yield return sector.Teardown();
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
            repairs.Configure(feel, Distance, spacing: Spacing);
            SetClearRadius(repairs, RepairClearRadius);
            return repairs;
        }

        private ModStation NewModStations(Transform parent, RepairStation repairs)
        {
            var mods = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ModStation>(ModStationPath), parent);
            mods.Configure(Distance, spacing: Spacing, repairs: repairs);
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
