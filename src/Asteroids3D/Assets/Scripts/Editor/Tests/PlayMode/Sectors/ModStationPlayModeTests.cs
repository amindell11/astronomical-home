#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ships;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Placement;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sectors.Factions;
using Substrate.Services.Objectives;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Substrate.Sessions;

namespace Tests.PlayMode.Sectors
{
    /// <summary>The shipped mod station prefab with scratch counts: finds, claims, arrival events, teardown, the wave director's windows, spacing from repair stations, and the lead station a leading mod station places.</summary>
    [TestFixture]
    [Category("Sectors")]
    [Category("RequiresLfsPng")]
    public class ModStationPlayModeTests : PlayModeWorldFixture
    {
        private const string ModStationPath = "Assets/Prefabs/Objectives/Mod Station.prefab";
        private const string RepairStationPath = "Assets/Prefabs/Objectives/Repair Station.prefab";
        private const float Distance = 40f;
        private const int SectorIndex = 2;
        private const float Spacing = 20f;
        private const float AlarmGrace = 5f;

        private readonly List<Object> _created = new();
        private readonly List<string> _beats = new();
        private ObjectiveService _objectives;
        private Sector _sector;
        private float alarmAt;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            _objectives = Track(new GameObject("Objectives")).AddComponent<ObjectiveService>();
            _sector = Track(new GameObject("Sector")).AddComponent<Sector>();
        }

        [TearDown]
        public override void TearDown()
        {
            foreach (var item in _created)
                if (item) Object.DestroyImmediate(item);
            _created.Clear();
            _beats.Clear();
            base.TearDown();
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator FlyingIn_ClaimsOnce_AndTheStationGoesDark()
        {
            var hero = SpawnHero();
            var module = NewModStation();
            Drive(module.Setup(Context(hero)));
            var station = module.Stations[0];
            Assert.IsFalse(station.Body.activeSelf, "The station hides until a tick places it.");
            yield return null;
            yield return null;

            Assert.IsTrue(station.Body.activeSelf);
            Assert.IsTrue(station.Lit.activeSelf);
            Assert.AreEqual(Distance, PlaneDistance(station.Position, hero.transform.position), .01f,
                "The station is placed its distance from the hero's start.");
            AssertFinds(module, station);
            Assert.AreEqual(0, module.Claims);

            ShipTestFactory.MoveKinematicShip(hero, station.Position);
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.AreEqual(new[] { "arrived Mod", "claimed Mod" }, _beats);
            Assert.AreEqual(1, module.Claims, "The fly-in counts one claim.");
            Assert.IsTrue(station.Spent);
            Assert.IsFalse(station.Lit.activeSelf, "A claimed station goes dark.");
            AssertFinds(module);

            ShipTestFactory.MoveKinematicShip(hero, station.Position + GamePlane.Right * 100f);
            yield return new WaitForFixedUpdate();
            yield return null;
            ShipTestFactory.MoveKinematicShip(hero, station.Position);
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
            Assert.AreEqual(1, module.Claims, "Coming back claims nothing more.");
            Assert.AreEqual(2, _beats.Count, "The claim events fire once.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator Teardown_ClearsTheFinds_AndTheNextSectorStartsUnclaimed()
        {
            var hero = SpawnHero();
            var module = NewModStation();
            Drive(module.Setup(Context(hero)));
            yield return null;
            yield return null;

            var body = module.Stations[0].Body;
            ShipTestFactory.MoveKinematicShip(hero, module.Stations[0].Position);
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.AreEqual(1, module.Claims);

            Drive(module.Teardown(Context(hero)));
            Assert.IsEmpty(_objectives.Finds, "Teardown leaves no finds.");
            Assert.IsFalse(body.activeSelf, "Teardown hides the station.");

            Drive(module.Setup(Context(hero)));
            Assert.AreEqual(0, module.Claims, "A new sector counts its own claims.");
            yield return null;
            yield return null;
            Assert.IsFalse(module.Stations[0].Spent, "A new sector's stations start unclaimed.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator TheDirectorsLulls_WindowTheFirstStation_ThenTheRest_UntilTheElite(
            [Values] bool clearedLulls)
        {
            var hero = SpawnHero();
            var hunt = NewHunt(hero);
            var director = NewDirector(hunt);
            var module = NewModStation(hunt, count: 3, spacing: Spacing);
            Drive(module.Setup(Context(hero)));
            var picked = module.Stations.Select(station => station.Position).ToList();
            var first = module.Stations[0];
            yield return null;
            yield return null;
            AssertWindow(module, first);

            RaiseAlarm(hunt);
            yield return null;
            AssertWindow(module, first);
            ReleaseHunt(hunt);
            yield return null;
            AssertWindow(module);

            Lull(director, clearedLulls, clearedAt: 10f, timedAt: 46f);
            yield return null;
            AssertWindow(module, first);
            Assert.IsFalse(module.Stations[1].Body.activeSelf, "Later stations stay unrevealed until after phase two.");
            At(director, 51f);
            yield return null;
            AssertWindow(module);

            Lull(director, clearedLulls, clearedAt: 52f, timedAt: 92f);
            yield return null;
            AssertWindow(module, module.Stations.ToArray());
            CollectionAssert.AreEqual(picked, module.Stations.Select(station => station.Body.transform.position),
                "A revealed station stands at the point it picked at setup.");
            yield return FlyTo(hero, first.Position);
            Assert.AreEqual(1, module.Claims);

            // Clears that start each lull early pull the rest of the table in by this much.
            var early = clearedLulls ? 38f : 0f;
            At(director, 100f - early);
            yield return null;
            AssertWindow(module);
            At(director, 136f - early);
            yield return null;
            AssertWindow(module, module.Stations[1], module.Stations[2]);
            At(director, 141f - early);
            yield return null;
            AssertWindow(module);
            yield return FlyTo(hero, module.Stations[1].Position);
            Assert.AreEqual(1, module.Claims, "Nothing claims after the closing lull.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator ASectorWithNoHunt_KeepsItsStationLive()
        {
            var hero = SpawnHero();
            var module = NewModStation();
            Drive(module.Setup(Context(hero)));
            var station = module.Stations[0];
            for (var i = 0; i < 10; i++)
                yield return null;
            Assert.IsTrue(station.Lit.activeSelf);
            Assert.IsFalse(station.Spent);

            ShipTestFactory.MoveKinematicShip(hero, station.Position);
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.AreEqual(1, module.Claims, "With no hunt the station can be claimed.");
        }

        [UnityTest]
        public IEnumerator AnOfferedStation_IsAWantedUpgradeFind()
        {
            var hero = SpawnHero();
            var module = NewModStation();
            Drive(module.Setup(Context(hero)));
            yield return null;
            yield return null;

            Assert.AreEqual(1, _objectives.Finds.Count);
            Assert.AreEqual(FindOffer.Upgrade, _objectives.Finds[0].Offer);
            Assert.IsTrue(_objectives.Finds[0].Wanted, "An offered mod station is open for a pick.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator AnInactiveHunt_KeepsEveryStationLive_ThoughTheDirectorRuns()
        {
            var hero = SpawnHero();
            var hunt = NewHunt(hero);
            hunt.gameObject.SetActive(false);
            NewDirector(hunt);
            var module = NewModStation(hunt, count: 2, spacing: Spacing);
            Drive(module.Setup(Context(hero)));
            yield return null;
            yield return null;
            AssertWindow(module, module.Stations.ToArray());
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator AtSetup_ModStationsPickSpacedFromTheRepairStationsAndEachOther()
        {
            Random.InitState(1402);
            var hero = SpawnHero();
            var repairs = NewRepairStations(count: 2);
            var module = NewModStation(count: 2, spacing: Spacing, repairs: repairs);
            Drive(repairs.Setup(Context(hero)));
            Drive(module.Setup(Context(hero)));
            var picked = module.Stations.Select(station => station.Position).ToList();
            Assert.IsTrue(module.Stations.All(station => !station.Body.activeSelf),
                "The stations pick at setup and hide until a tick shows them.");

            yield return null;
            yield return null;
            Assert.IsTrue(repairs.Stations.All(station => station.Body.activeSelf));
            Assert.IsTrue(module.Stations.All(station => station.Body.activeSelf));
            CollectionAssert.AreEqual(picked, module.Stations.Select(station => station.Body.transform.position),
                "Each station shows at the point it picked at setup.");
            var points = repairs.Stations.Select(station => station.Position)
                .Concat(module.Stations.Select(station => station.Position)).ToList();
            for (var i = 0; i < points.Count; i++)
            for (var j = i + 1; j < points.Count; j++)
                Assert.GreaterOrEqual(PlaneDistance(points[i], points[j]), Spacing,
                    "No mod station lands within its spacing of a repair station or another mod station.");
            foreach (var station in module.Stations)
                Assert.AreEqual(Distance, PlaneDistance(station.Position, hero.transform.position), .01f);
            Assert.AreEqual(4, _objectives.Finds.Count, "Both repair stations and both mod stations are finds.");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator AtSetup_ALeadingModStation_PutsItsFirstStationAtTheLeadPoint_AndSpacesEveryOtherStationFromIt_WhateverTheHuntHolds(
            [Values(true, false)] bool leadsAhead, [Values(true, false)] bool holdsForModPick)
        {
            Random.InitState(1871);
            var hero = SpawnHero();
            var hunt = NewHunt(hero, holdsForModPick);
            var lead = GamePlane.PlanePointToWorld(new OpeningLayout(_sector.StartPoint).Station);
            var repairs = NewRepairStations(count: 3, distance: OpeningLayout.LeadDistance);
            var module = NewModStation(count: 3, spacing: Spacing, repairs: repairs, distance: OpeningLayout.LeadDistance,
                leadsAhead: leadsAhead);
            _sector.SetManifest(null, null, new SectorModule[] { repairs, module });
            Drive(repairs.Setup(Context(hero)));
            Drive(module.Setup(Context(hero)));

            Assert.AreEqual(holdsForModPick, hunt.WaitsForPick, "The hunt's own setting alone decides whether it waits.");
            Assert.AreEqual(leadsAhead, PlaneDistance(module.Stations[0].Position, lead) < .01f,
                "Only a leading mod station puts its first station at the lead point, whatever the hunt holds.");
            var others = repairs.Stations.Concat(module.Stations.Skip(1)).Select(station => station.Position);
            if (leadsAhead)
                foreach (var point in others)
                    Assert.GreaterOrEqual(PlaneDistance(point, lead), Spacing,
                        "Every other station, the earlier-placed repair stations too, keeps its spacing from the lead point.");
            yield break;
        }

        private Ship SpawnHero() =>
            Track(ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero).gameObject).GetComponent<Ship>();

        private SectorHunt NewHunt(Ship hero, bool holdsForModPick = false)
        {
            var feel = Track(ScriptableObject.CreateInstance<HuntFeelProfile>());
            feel.alarmGraceSeconds = AlarmGrace;
            var hunt = Track(new GameObject("Hunt")).AddComponent<SectorHunt>();
            hunt.Configure(feel, null, 0f, searchSeconds: 1000f, holdsForModPick: holdsForModPick);
            Drive(hunt.Build(Context(hero)));
            return hunt;
        }

        private void RaiseAlarm(SectorHunt hunt)
        {
            alarmAt = Time.time + 2000f;
            hunt.Tick(alarmAt);
            Assert.IsTrue(hunt.Alarmed, "The search clock ran out.");
            Assert.IsFalse(hunt.Released, "The gap after the alarm has not elapsed.");
        }

        private void ReleaseHunt(SectorHunt hunt)
        {
            hunt.Tick(alarmAt + AlarmGrace);
            Assert.IsTrue(hunt.Released, "The gap after the alarm has elapsed.");
        }

        // Three 40 s phases from a 5 s opening lull, 5 s lulls between, and a closing lull before the elite.
        private WaveDirector NewDirector(SectorHunt hunt)
        {
            var phase = new SectorPhase { seconds = 40f, waveEvery = 100f, sendsWaves = true, fewestMinions = 1, mostMinions = 1 };
            var director = Track(new GameObject("WaveDirector")).AddComponent<WaveDirector>();
            director.Configure(new[] { phase, phase, phase }, lullSeconds: 5f, openingLullSeconds: 5f, hunt: hunt,
                elite: director.gameObject.AddComponent<EliteEncounter>());
            director.BeginSchedule(0f);
            _sector.SetManifest(null, new SectorSpawner[] { director }, null);
            return director;
        }

        private static void At(WaveDirector director, float time)
        {
            director.Advance(time);
            director.Observe(time, 1);
        }

        // A cleared lull starts once its phase's wave is out and nothing is alive; a timed one follows the authored end.
        private static void Lull(WaveDirector director, bool cleared, float clearedAt, float timedAt)
        {
            if (!cleared)
            {
                At(director, timedAt);
                return;
            }
            director.Advance(clearedAt);
            director.WaveDue(clearedAt);
            director.Arrived(clearedAt);
            director.Advance(clearedAt, 0);
            director.Observe(clearedAt, 0);
            Assert.IsTrue(director.Phase.InLull);
        }

        private static IEnumerator FlyTo(Ship hero, Vector3 point)
        {
            ShipTestFactory.MoveKinematicShip(hero, point);
            yield return new WaitForFixedUpdate();
            yield return null;
            ShipTestFactory.MoveKinematicShip(hero, Vector3.zero);
            yield return new WaitForFixedUpdate();
        }

        private ModStation NewModStation(SectorHunt hunt = null, int count = 1, float spacing = 0f,
            RepairStation repairs = null, float distance = Distance, bool leadsAhead = false)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<ModStation>(ModStationPath);
            var module = Track(Object.Instantiate(prefab.gameObject)).GetComponent<ModStation>();
            module.Configure(distance, hunt, spacing, repairs, count, leadsAhead);
            module.Arrived += kind => _beats.Add($"arrived {kind}");
            module.FindClaimed += kind => _beats.Add($"claimed {kind}");
            return module;
        }

        private RepairStation NewRepairStations(int count, float distance = Distance)
        {
            var feel = Track(ScriptableObject.CreateInstance<RepairStationFeelProfile>());
            var prefab = AssetDatabase.LoadAssetAtPath<RepairStation>(RepairStationPath);
            var repairs = Track(Object.Instantiate(prefab.gameObject)).GetComponent<RepairStation>();
            repairs.Configure(feel, distance, spacing: Spacing, repairStations: count);
            return repairs;
        }

        // Dealt onto a bare layout: the sector's scratch director wires no elite profile, so its own deal check would refuse.
        private SectorBuildContext Context(Ship hero)
        {
            var dealt = TestAssets.Dealt("shoal", SectorIndex).Restaged(Track(new GameObject("Layout")).AddComponent<Sector>());
            _sector.SetIdentity(dealt.Faction, dealt.Layout.StationDress);
            return new SectorBuildContext(null, _objectives, true, _sector, default, hero: hero, dealt: dealt);
        }

        // Exactly the offered stations are lit and marked; the rest are dark or not yet revealed.
        private void AssertWindow(ModStation module, params ModStation.Station[] live)
        {
            AssertFinds(module, live);
            for (var i = 0; i < module.Stations.Count; i++)
            {
                var station = module.Stations[i];
                Assert.AreEqual(live.Contains(station), module.Offered(i));
                Assert.AreEqual(live.Contains(station), station.Lit.activeInHierarchy);
            }
        }

        // Exactly the live stations are finds, in the kind's colour, with the module's icon and find-layer markers.
        private void AssertFinds(ModStation module, params ModStation.Station[] live)
        {
            using var serialized = new SerializedObject(module);
            var icon = (Sprite)serialized.FindProperty("icon").objectReferenceValue;
            Assert.IsTrue(icon, "The module carries its find icon.");
            CollectionAssert.AreEquivalent(live.Select(station => station.Body.transform),
                _objectives.Finds.Select(find => find.Target), "Exactly the live stations are finds.");
            var colour = FindColours.Of(module.Kind);
            foreach (var find in _objectives.Finds)
            {
                Assert.AreSame(icon, find.Icon);
                Assert.AreEqual(colour, find.Colour);
            }
            foreach (var station in live)
            {
                var marker = station.Marker;
                Assert.IsTrue(marker.enabled && marker.gameObject.activeInHierarchy, "A live find shows its minimap marker.");
                Assert.AreEqual(LayerMask.NameToLayer("Minimap_Find"), marker.gameObject.layer);
                var block = new MaterialPropertyBlock();
                marker.GetPropertyBlock(block);
                var tint = block.GetColor("_BaseColor");
                Assert.AreEqual(colour.r, tint.r, 1e-3f);
                Assert.AreEqual(colour.g, tint.g, 1e-3f);
                Assert.AreEqual(colour.b, tint.b, 1e-3f);
                Assert.AreEqual(colour.a, tint.a, 1e-3f);
            }
        }

        private static float PlaneDistance(Vector3 a, Vector3 b) => Vector2.Distance(
            GamePlane.WorldPointToPlane(a), GamePlane.WorldPointToPlane(b));

        private static void Drive(IEnumerator routine)
        {
            while (routine.MoveNext()) { }
        }

        private T Track<T>(T item) where T : Object
        {
            _created.Add(item);
            return item;
        }
    }
}
#endif
