#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using AI;
using Substrate.Sectors;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Substrate.Services;
using Substrate.Services.Units;
using Substrate.Services.Objectives;
using Substrate.Sectors.Elements;
using Substrate.Sessions;

namespace Tests.PlayMode
{
    /// <summary>Sector composition via the serialized manifest (no runtime crawl): sectors are built programmatically, the manifest is populated directly, then Setup() adopts/builds from it.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class SectorCompositionPlayModeTests : PlayModeWorldFixture
    {
        private class TestSector : Sector
        {
            public bool IsBuilt => IsSetUp;
        }

        private class ProbeModule : SectorModule
        {
            public List<string> Log;
            public string Id;
            public override IEnumerator Setup(SectorBuildContext ctx) { Log.Add($"setup:{Id}"); yield break; }
            public override IEnumerator Teardown(SectorBuildContext ctx) { Log.Add($"teardown:{Id}"); yield break; }
        }

        private class EndModule : SectorModule
        {
            public void Fire(SectorResult r) => RequestSectorEnd(r);
        }

        private UnitService _unitService;
        private ObjectiveService _objectiveService;
        private readonly List<GameObject> _created = new();

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();

            var unitServiceGO = TrackGO(new GameObject("UnitService"));
            _unitService = unitServiceGO.AddComponent<UnitService>();

            var objectiveServiceGO = TrackGO(new GameObject("ObjectiveService"));
            _objectiveService = objectiveServiceGO.AddComponent<ObjectiveService>();

            ShipServices.Compose(_unitService, unitServiceGO.transform, presentationEnabled: true);

            // Composition tests observe spawn lifecycle only — whatever brain a sector pilot authors stays parked.
            _unitService.OnShipSpawned += s =>
            {
                var flight = s.Flight as AIFlight;
                if (flight && flight.Brain) flight.Brain.enabled = false;
            };
        }

        [TearDown]
        public override void TearDown()
        {
            _unitService?.Clear();

            foreach (var go in _created)
                if (go != null) Object.DestroyImmediate(go);
            _created.Clear();

            base.TearDown();
        }

        private GameObject TrackGO(GameObject go) { _created.Add(go); return go; }

        private TestSector CreateTestSector()
        {
            var go = TrackGO(new GameObject("TestSector"));
            // Author content under an INACTIVE sector — mirrors Session's inactive holder so authored ships don't Awake before adoption.
            go.SetActive(false);
            var sector = go.AddComponent<TestSector>();
            sector.Initialize(_unitService, _objectiveService, true, default, null, TestAssets.PlainDeal(sector)[0]);
            return sector;
        }

        private static void SetManifest(Sector sector, AdoptedShip[] adopted, SectorSpawner[] spawners)
            => sector.SetManifest(adopted, spawners, null);

        private Ship AddAdoptedShipChild(Transform parent, Ship shipPrefab, Flight flightPrefab, Vector3 localPos = default)
        {
            var ship = Object.Instantiate(shipPrefab, parent);
            ship.transform.localPosition = localPos;
            Object.Instantiate(flightPrefab, ship.transform);
            return ship;
        }

        private ProbeModule AddProbeModule(Sector sector, string id, List<string> log)
        {
            var go = TrackGO(new GameObject($"Module_{id}"));
            go.transform.SetParent(sector.transform);
            var m = go.AddComponent<ProbeModule>();
            m.Log = log;
            m.Id = id;
            return m;
        }

        private static AdoptedShip Entry(Ship target, int team) =>
            new AdoptedShip { target = target, team = team, startActive = true };

        [UnityTest]
        public IEnumerator Adopt_AllShipEntries_RegisteredAtPoses_OnTheirTeams()
        {
            var ship = TestAssets.LoadCrimsonPrefab();
            var cmdr = TestAssets.LoadTestPilotMpc();
            if (!ship || !cmdr) { Assert.Ignore("Required test assets not found."); yield break; }

            var sector = CreateTestSector();
            var positions = new[] { new Vector3(5, 0, 0), new Vector3(-5, 0, 0), new Vector3(0, 0, 5) };
            var entries = new List<AdoptedShip>();
            foreach (var pos in positions)
                entries.Add(Entry(AddAdoptedShipChild(sector.transform, ship, cmdr, pos), team: entries.Count + 1));
            SetManifest(sector, entries.ToArray(), null);

            yield return sector.Setup();

            Assert.AreEqual(3, _unitService.ActiveRegistry.ActiveShips.Count,
                "Each adopt entry must register exactly one ship.");
            foreach (var s in _unitService.ActiveRegistry.ActiveShips)
            {
                var entry = System.Array.FindIndex(positions, p => Vector3.Distance(s.transform.position, p) < 0.5f);
                Assert.GreaterOrEqual(entry, 0, $"Adopted ship at {s.transform.position} is not near any expected pose.");
                Assert.AreEqual(entry + 1, s.teamNumber, "The entry's team wins over the prefab's.");
            }
        }

        [UnityTest]
        public IEnumerator Teardown_DespawnsSpawnedAndAdoptedShips_WithoutForceClear()
        {
            var ship = TestAssets.LoadCrimsonPrefab();
            var cmdr = TestAssets.LoadTestPilotMpc();
            if (!ship || !cmdr) { Assert.Ignore("Required test assets not found."); yield break; }

            var sector = CreateTestSector();
            var spawnerGO = new GameObject("Ring");
            spawnerGO.transform.SetParent(sector.transform);
            var ring = spawnerGO.AddComponent<RingSpawner>();
            ring.Configure(ship, cmdr, count: 3);
            SetManifest(sector, new[] { Entry(AddAdoptedShipChild(sector.transform, ship, cmdr), team: 0) },
                new SectorSpawner[] { ring });

            yield return sector.Setup();
            Assert.IsTrue(sector.IsBuilt);
            Assert.AreEqual(4, _unitService.ActiveRegistry.ActiveShips.Count, "Three ring ships and the adopted one.");

            yield return sector.Teardown();

            Assert.IsFalse(sector.IsBuilt);
            Assert.AreEqual(0, _unitService.ActiveRegistry.ActiveShips.Count,
                "Teardown itself must despawn spawned and adopted ships, or they follow the hero into the next sector.");
            Assert.AreEqual(0, ring.Spawned.Count, "Spawned must be emptied after teardown.");
        }

        [UnityTest]
        public IEnumerator Modules_SetupInListOrder_TeardownReverseOrder()
        {
            var sector = CreateTestSector();
            var log = new List<string>();
            var a = AddProbeModule(sector, "A", log);
            var b = AddProbeModule(sector, "B", log);
            sector.SetManifest(null, null, new SectorModule[] { a, b });

            yield return sector.Setup();
            yield return sector.Teardown();
            _unitService.Clear();

            CollectionAssert.AreEqual(
                new[] { "setup:A", "setup:B", "teardown:B", "teardown:A" }, log,
                "Modules must set up in list order and tear down in reverse.");
        }

        [UnityTest]
        public IEnumerator Module_RequestSectorEnd_AutoWiredToSectorComplete_AndUnsubscribedOnTeardown()
        {
            var sector = CreateTestSector();
            var endGO = TrackGO(new GameObject("EndModule"));
            endGO.transform.SetParent(sector.transform);
            var end = endGO.AddComponent<EndModule>();
            sector.SetManifest(null, null, new SectorModule[] { end });

            SectorResult? got = null;
            ((ISector)sector).OnSectorComplete += r => got = r;

            yield return sector.Setup();

            end.Fire(SectorResult.Failed("boom"));
            Assert.IsTrue(got.HasValue, "Module's RequestSectorEnd must reach the sector's completion sink.");
            Assert.IsFalse(got.Value.Success);

            yield return sector.Teardown();
            _unitService.Clear();
            got = null;
            end.Fire(SectorResult.Extracted(0f));
            Assert.IsFalse(got.HasValue, "Module end signal must be unsubscribed after teardown.");
        }
    }
}
#endif
