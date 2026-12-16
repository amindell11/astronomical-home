#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Asteroids.Fields;
using Asteroids.Fields.Core;
using NUnit.Framework;
using Objectives;
using Substrate;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Stations;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class StationClearZonePlayModeTests : FindStationFixture
    {
        private const float RepairClearRadius = 18f;
        private const float ModClearRadius = 26f;

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator AtSectorStart_NoAsteroidSeedsInsideAStationsClearRadius()
        {
            Random.InitState(1419);
            var holder = Track(new GameObject("SectorLoad"));
            holder.SetActive(false);
            Sector.transform.SetParent(holder.transform, false);

            var field = Object.Instantiate(
                    TestAssets.Load<GameObject>("Assets/Prefabs/Asteroid/AsteroidController.prefab"), Sector.transform)
                .GetComponent<UpdatingAsteroidField>();
            var repairs = NewStation<RepairStation>("Repair Station");
            repairs.Configure(Track(ScriptableObject.CreateInstance<RepairStationFeelProfile>()), 60f, spacing: 40f,
                repairStations: 2);
            Set(repairs, "clearRadius", property => property.floatValue = RepairClearRadius);
            var mods = NewStation<ModStation>("Mod Station");
            mods.Configure(60f, spacing: 40f, repairs: repairs, modStations: 2);
            Set(mods, "clearRadius", property => property.floatValue = ModClearRadius);
            var spawner = field.GetComponent<AsteroidFieldSpawner>();
            Set(spawner, "repairs", property => property.objectReferenceValue = repairs);
            Set(spawner, "mods", property => property.objectReferenceValue = mods);

            Sector.SetManifest(null, new SectorSpawner[] { spawner }, new SectorModule[] { repairs, mods }, field);
            Sector.Initialize(Track(new GameObject("Units")).AddComponent<UnitService>(), Objectives, false, default, null,
                TestAssets.Dealt("shoal", 0).Restaged(Sector));
            yield return Sector.Setup();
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
        [Timeout(120000)]
        public IEnumerator EveryRunSector_KeepsRocksOffItsJumpGate_AndOffEveryStationItPlaces([Values(0, 1, 2)] int position)
        {
            Random.InitState(1419);
            var dealt = TestAssets.Dealt(position);
            var holder = Track(new GameObject("SectorLoad"));
            holder.SetActive(false);
            var sector = Object.Instantiate(dealt.Layout, holder.transform);
            sector.transform.position = new Vector3(130f, 40f, 0f);
            foreach (var kind in sector.GetComponentsInChildren<FindStation>(true)) GiveIcon(kind);
            Set(sector.GetComponentInChildren<AsteroidFieldSpawner>(true), "preset", property => property.objectReferenceValue =
                TestAssets.Load<AsteroidFieldSettings>("Assets/Settings/Asteroids/DenseField.asset"));
            // Only the parts that place or clear: no wave, hunt or elite wakes.
            sector.SetManifest(null, sector.Spawners.Where(spawner => spawner as AsteroidFieldSpawner).ToArray(),
                sector.Modules.Where(module => module as FindStation || module as PhaseSpineModule).ToArray());
            sector.Initialize(Track(new GameObject("Units")).AddComponent<UnitService>(), Objectives, false, default, null,
                dealt.Restaged(sector));
            yield return sector.Setup();
            holder.SetActive(true);
            yield return null;

            var field = (UpdatingAsteroidField)sector.ObstacleField;
            var gate = sector.GetComponentInChildren<FixedJumpGate>();
            var clearing = sector.Module<PhaseSpineModule>().FixedGateClearing(sector);
            Assert.AreEqual(clearing.HasValue, (bool)gate, "A sector that clears a gate site places the gate.");
            var nearest = gate ? AssertClear(field, gate.transform.position, clearing.Value.Radius) : float.MaxValue;
            foreach (var kind in sector.Modules.OfType<FindStation>())
            foreach (var station in kind.Stations)
            {
                nearest = Mathf.Min(nearest, AssertClear(field, station.Position, kind.ClearRadius));
                if (gate)
                    Assert.GreaterOrEqual(PlaneDistance(station.Position, gate.transform.position),
                        kind.ClearRadius + clearing.Value.Radius, $"The {kind.Kind} station crowds the jump gate.");
            }
            Assert.Less(nearest, float.MaxValue, "test premise: rocks seed around what the sector clears");
            yield return sector.Teardown();
        }

        private static float AssertClear(UpdatingAsteroidField field, Vector3 point, float radius)
        {
            var center = GamePlane.WorldPointToPlane(point);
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
    }
}
#endif
