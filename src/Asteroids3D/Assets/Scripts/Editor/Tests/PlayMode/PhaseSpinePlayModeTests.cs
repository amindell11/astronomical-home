#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using Objectives;
using Objectives.Presentation;
using Ships;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode
{
    [TestFixture]
    [Category("Sectors")]
    public class PhaseSpinePlayModeTests : PlayModeWorldFixture
    {
        private const float ZoneDistance = 150f;
        private const float BeaconDistance = 150f;

        private UnitService _unitService;
        private ObjectiveService _objectives;
        private readonly List<GameObject> _created = new();
        private readonly List<Object> _assets = new();

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            var unitServiceGO = TrackGO(new GameObject("UnitService"));
            _unitService = unitServiceGO.AddComponent<UnitService>();

            var objectiveServiceGO = TrackGO(new GameObject("ObjectiveService"));
            _objectives = objectiveServiceGO.AddComponent<ObjectiveService>();

            ShipServices.Compose(_unitService, unitServiceGO.transform, presentationEnabled: true);
        }

        [TearDown]
        public override void TearDown()
        {
            if (_unitService) _unitService.Clear();

            foreach (var go in _created)
                if (go != null) Object.DestroyImmediate(go);
            _created.Clear();

            foreach (var asset in _assets)
                if (asset) Object.DestroyImmediate(asset);
            _assets.Clear();

            base.TearDown();
        }

        private GameObject TrackGO(GameObject go) { _created.Add(go); return go; }

        private T TrackAsset<T>(T asset) where T : Object
        {
            _assets.Add(asset);
            return asset;
        }

        // Primitive test ship, not Ship_2: its layer-7 collider needs LFS geometry.
        private Ship SpawnKinematicShip(Vector2 planePos) =>
            TrackGO(ShipTestFactory.CreateKinematicPrimitiveShipAt(planePos).gameObject).GetComponent<Ship>();

        private static ExtractionZone NewZone(Transform sector, string name)
        {
            var zoneGO = new GameObject(name);
            zoneGO.transform.SetParent(sector, false);
            var collider = zoneGO.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = 4f;
            return zoneGO.AddComponent<ExtractionZone>();
        }

        private static FixedJumpGate ShoalJumpGate()
        {
            using var spine = new SerializedObject(
                TestAssets.RunSector("shoal").GetComponentInChildren<PhaseSpineModule>(true));
            return (FixedJumpGate)spine.FindProperty("jumpGate").objectReferenceValue;
        }

        private static IEnumerator WaitSeconds(Func<bool> done, float seconds)
        {
            var deadline = Time.time + seconds;
            while (!done() && Time.time < deadline)
                yield return null;
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator PhasesRunOut_ZoneAppearsAway_AndARequestInsideExtracts()
        {
            var player = SpawnKinematicShip(Vector2.zero);
            var pilot = JumpTestFlight.Fly(player);
            var sectorGO = TrackGO(new GameObject("PhasedSector"));
            var sector = sectorGO.AddComponent<Sector>();

            var directorGO = new GameObject("WaveDirector");
            directorGO.transform.SetParent(sectorGO.transform, false);
            var director = directorGO.AddComponent<WaveDirector>();
            var faction = TrackAsset(ScriptableObject.CreateInstance<Faction>());
            Arm(faction);
            director.Configure(new[] { new SectorPhase { seconds = 1f } }, lullSeconds: 0f,
                faction: sectorGO.AddComponent<SectorFaction>());

            var zone = NewZone(sectorGO.transform, "Zone");

            var spine = sectorGO.AddComponent<PhaseSpineModule>();
            spine.Bind(director, zone, NewZone(sectorGO.transform, "Beacon"));

            sector.SetManifest(null, new SectorSpawner[] { director }, new SectorModule[] { spine });
            sector.Initialize(_unitService, _objectives, true, default, player,
                TestAssets.ScratchDealt(faction, sector));
            SectorResult? got = null;
            ((ISector)sector).OnSectorComplete += r => got = r;

            yield return sector.Setup();
            Assert.AreEqual(PhaseSpineModule.StepSurvive, _objectives.SpineStep);
            Assert.IsFalse(zone.gameObject.activeSelf, "The zone stays hidden while the phases run.");

            yield return WaitSeconds(() => _objectives.SpineStep == PhaseSpineModule.StepExtract, 5f);
            Assert.AreEqual(PhaseSpineModule.StepExtract, _objectives.SpineStep,
                "The spine opens extraction once the phases run out.");
            Assert.IsTrue(zone.gameObject.activeSelf);
            Assert.AreEqual(ZoneDistance,
                Vector2.Distance(GamePlane.WorldPointToPlane(zone.transform.position), Vector2.zero), 0.01f,
                "The zone appears its distance from the player.");

            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(zone.IsPlayerInZone, "The relocated zone has settled outside the player.");
            pilot.RequestJump();
            Assert.IsFalse(got.HasValue, "A request outside the zone must not extract.");
            ShipTestFactory.MoveKinematicShip(player, zone.transform.position);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(got.HasValue, "Entering after a dropped request must not extract.");
            Assert.AreEqual(new InteractionPrompt("F", "JUMP"), _objectives.SpineTracker.CurrentPrompt);
            pilot.RequestJump();

            Assert.IsTrue(got.HasValue, "A request inside must end the sector on the spot.");
            Assert.IsTrue(got.Value.Success, "A request in the eligible zone ends the sector extracted.");
            Assert.AreEqual(zone.DepartureHeading, got.Value.DepartureHeading);

            yield return sector.Teardown();
        }

        [UnityTest]
        [Category("RequiresLfsPng")]
        public IEnumerator SectorTwo_ExtractionDoesNotLandOnAStation([Values(false, true)] bool authored)
        {
            var player = SpawnKinematicShip(Vector2.zero);
            var sectorGO = TrackGO(new GameObject("SectorTwo"));
            var sector = sectorGO.AddComponent<Sector>();
            var faction = TrackAsset(ScriptableObject.CreateInstance<Faction>());
            Arm(faction);
            var director = sectorGO.AddComponent<WaveDirector>();
            director.Configure(new[] { new SectorPhase { seconds = 1f } }, lullSeconds: 0f,
                faction: sectorGO.AddComponent<SectorFaction>());
            var zone = NewZone(sectorGO.transform, "Zone");
            var spine = sectorGO.AddComponent<PhaseSpineModule>();
            spine.Bind(director, zone, NewZone(sectorGO.transform, "Beacon"));
            var mod = Object.Instantiate(TestAssets.Load<ModStation>("Assets/Prefabs/Objectives/Mod Station.prefab"),
                sectorGO.transform);
            mod.Configure(ZoneDistance, modStations: 1);
            if (authored)
            {
                using var serialized = new SerializedObject(mod);
                var offsets = serialized.FindProperty("authoredOffsets");
                offsets.arraySize = 1;
                offsets.GetArrayElementAtIndex(0).vector2Value = new Vector2(ZoneDistance, 0f);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            sector.SetManifest(null, new SectorSpawner[] { director }, new SectorModule[] { mod, spine });
            sector.Initialize(_unitService, _objectives, true, default, player,
                TestAssets.ScratchDealt(faction, sector, position: 1));
            _objectives.enabled = false;
            yield return sector.Setup();

            director.Tick(Time.time);
            director.Tick(Time.time + 2f);
            Assert.IsTrue(director.Phase.Done);
            var station = mod.Stations[0].Position;
            AimFirstExitCandidateAt(player, station);

            _objectives.Tick(0f);
            Assert.AreEqual(PhaseSpineModule.StepExtract, _objectives.SpineStep);
            Assert.AreEqual(ZoneDistance, Vector3.Distance(player.transform.position, zone.transform.position), .01f);
            Assert.GreaterOrEqual(Vector3.Distance(zone.transform.position, station), mod.ClearRadius + 35f,
                "The extraction zone must not overlap the station clearing.");
            yield return sector.Teardown();
        }
        [UnityTest]
        [Category("RequiresLfsPng")]
        public IEnumerator ShippedSecondSector_ExtractionClearsAllStationSites()
        {
            var dealt = TestAssets.Dealt(1);
            Assert.AreEqual("bastion", dealt.Faction.id);
            var holder = TrackGO(new GameObject("Bastion sector"));
            holder.SetActive(false);
            var sector = Object.Instantiate(dealt.Layout, holder.transform);
            var player = SpawnKinematicShip(sector.StartPoint);
            var director = sector.Spawners.OfType<WaveDirector>().Single();
            director.Configure(new[] { new SectorPhase { seconds = 1f } }, lullSeconds: 0f,
                faction: sector.Module<SectorFaction>());
            sector.Initialize(_unitService, _objectives, false, default, player, dealt.Restaged(sector));
            _objectives.enabled = false;
            yield return sector.Setup();
            holder.SetActive(true);
            yield return null;

            director.Tick(Time.time);
            director.Tick(Time.time + 2f);
            Assert.IsTrue(director.Phase.Done);
            var kinds = sector.Modules.OfType<FindStation>().ToArray();
            AimFirstExitCandidateAt(player, kinds.SelectMany(kind => kind.Stations).First().Position);
            _objectives.Tick(0f);
            Assert.AreEqual(PhaseSpineModule.StepExtract, _objectives.SpineStep);
            foreach (var kind in kinds)
            foreach (var station in kind.Stations)
                Assert.GreaterOrEqual(Vector3.Distance(_objectives.SpineTarget.position, station.Position),
                    kind.ClearRadius + 35f, $"The extraction zone clears the {kind.Kind} station.");
            yield return sector.Teardown();
        }

        private static void AimFirstExitCandidateAt(Ship player, Vector3 station)
        {
            UnityEngine.Random.InitState(2011);
            var randomState = UnityEngine.Random.state;
            var angle = UnityEngine.Random.Range(0f, 2f * Mathf.PI);
            var offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ZoneDistance;
            ShipTestFactory.MoveKinematicShip(player,
                station - GamePlane.PlanePointToWorld(offset));
            UnityEngine.Random.state = randomState;
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator PhaseEnd_OpensABeaconAwayFromTheHero_AndFlyingInClaimsIt()
        {
            var player = SpawnKinematicShip(Vector2.zero);
            var sectorGO = TrackGO(new GameObject("LullSector"));
            var sector = sectorGO.AddComponent<Sector>();

            var directorGO = new GameObject("WaveDirector");
            directorGO.transform.SetParent(sectorGO.transform, false);
            var director = directorGO.AddComponent<WaveDirector>();
            // One-second phases sit inside the default lead, so the beacon opens with the sector.
            var phases = new[]
            {
                new SectorPhase { seconds = 1f },
                new SectorPhase { seconds = 1f },
            };
            var faction = TrackAsset(ScriptableObject.CreateInstance<Faction>());
            Arm(faction);
            director.Configure(phases, lullSeconds: 5f, faction: sectorGO.AddComponent<SectorFaction>());

            var beacon = NewZone(sectorGO.transform, "Beacon");
            var spine = sectorGO.AddComponent<PhaseSpineModule>();
            spine.Bind(director, NewZone(sectorGO.transform, "Zone"), beacon);

            sector.SetManifest(null, new SectorSpawner[] { director }, new SectorModule[] { spine });
            sector.Initialize(_unitService, _objectives, true, default, player,
                TestAssets.ScratchDealt(faction, sector));

            yield return sector.Setup();
            yield return WaitSeconds(() => _objectives.SpineTarget == beacon.transform, 5f);
            Assert.AreEqual(beacon.transform, _objectives.SpineTarget, "The phase's end opens a beacon the marker points at.");
            Assert.IsTrue(beacon.gameObject.activeSelf);
            Assert.AreEqual(BeaconDistance,
                Vector2.Distance(GamePlane.WorldPointToPlane(beacon.transform.position), Vector2.zero), 0.01f,
                "The beacon appears its distance from the player.");
            Assert.IsFalse(spine.BeaconClaimed);

            ShipTestFactory.MoveKinematicShip(player, beacon.transform.position);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.IsTrue(spine.BeaconClaimed, "Flying into the beacon claims it.");
            Assert.IsFalse(beacon.gameObject.activeSelf);
            Assert.IsNull(_objectives.SpineTarget);
            yield return null;
            Assert.IsFalse(beacon.gameObject.activeSelf, "A claimed lull's beacon stays closed.");

            yield return sector.Teardown();
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator ClosingLull_OpensABeacon_AndTheEliteArmsTheFixedJumpGate()
        {
            var player = SpawnKinematicShip(Vector2.zero);
            var sectorGO = TrackGO(new GameObject("ClosingLullSector"));
            sectorGO.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            var sector = sectorGO.AddComponent<Sector>();
            var flight = JumpTestFlight.Fly(player);

            var crimson = TestAssets.LoadCrimsonPrefab();
            var pilot = TestAssets.LoadTestPilotMpc();
            var faction = TrackAsset(ScriptableObject.CreateInstance<Faction>());
            faction.id = "shoal";
            faction.signature = new FactionShip { ship = crimson, kit = crimson.Weapons.PrimaryMountPrefab, pilot = pilot };
            faction.minion = new FactionMinion
            {
                ship = crimson,
                kit = crimson.Weapons.PrimaryMountPrefab,
                pilot = pilot,
            };
            faction.elite = new FactionElite { ship = crimson, pilot = pilot };
            var profile = TrackAsset(ScriptableObject.CreateInstance<EliteProfile>());
            profile.name = "TestElite";
            profile.Configure(crimson.Weapons.PrimaryMountPrefab);

            var sectorFaction = sectorGO.AddComponent<SectorFaction>();
            var directorGO = new GameObject("WaveDirector");
            directorGO.transform.SetParent(sectorGO.transform, false);
            var director = directorGO.AddComponent<WaveDirector>();
            var elite = directorGO.AddComponent<EliteEncounter>();
            elite.Configure(sectorFaction);
            director.Configure(new[] { new SectorPhase { seconds = 1f } }, lullSeconds: 1f, faction: sectorFaction,
                elite: elite, eliteProfile: profile);

            var beacon = NewZone(sectorGO.transform, "Beacon");
            var spine = sectorGO.AddComponent<PhaseSpineModule>();
            var shoalGate = ShoalJumpGate();
            spine.Bind(director, NewZone(sectorGO.transform, "Zone"), beacon, graceSeconds: 2f,
                jumpGate: shoalGate);

            sector.SetManifest(null, new SectorSpawner[] { director }, new SectorModule[] { sectorFaction, spine });
            sector.Initialize(_unitService, _objectives, true, default, player,
                TestAssets.ScratchDealt(faction, sector));

            SectorResult? result = null;
            ((ISector)sector).OnSectorComplete += value => result = value;
            yield return sector.Setup();
            var landmark = sector.GetComponentInChildren<FixedJumpGate>();
            Assert.IsNotNull(landmark);
            var position = sector.transform.TransformPoint(shoalGate.transform.localPosition);
            Assert.AreEqual(position, landmark.transform.position);
            var visuals = new SerializedObject(landmark);
            var dormant = (GameObject)visuals.FindProperty("dormant").objectReferenceValue;
            var ready = (GameObject)visuals.FindProperty("ready").objectReferenceValue;
            Assert.IsTrue(dormant.activeInHierarchy);
            Assert.IsFalse(ready.activeInHierarchy);
            yield return WaitSeconds(() => beacon.gameObject.activeSelf, 5f);
            Assert.IsTrue(beacon.gameObject.activeSelf, "The closing lull opens a beacon.");
            Assert.IsFalse(spine.BeaconClaimed);

            yield return WaitSeconds(() => director.Phase.Done, 5f);
            Assert.IsTrue(director.Phase.Done);
            Assert.IsTrue(beacon.gameObject.activeSelf, "The beacon outlives the table by its grace.");

            yield return WaitSeconds(() => !beacon.gameObject.activeSelf, 5f);
            Assert.IsFalse(beacon.gameObject.activeSelf, "The grace into the elite closes it.");

            ShipTestFactory.MoveKinematicShip(player, position);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(landmark.IsPlayerPresent);
            Assert.IsFalse(landmark.IsPlayerInZone);
            flight.RequestJump();
            Assert.IsFalse(result.HasValue);

            TestDamage.Kill(elite.Ship, player);
            yield return WaitSeconds(() => _objectives.SpineStep == PhaseSpineModule.StepExtract, 2f);
            Assert.AreEqual(landmark.transform, _objectives.SpineTarget);
            Assert.AreEqual(position, landmark.transform.position);
            Assert.IsFalse(dormant.activeInHierarchy);
            Assert.IsTrue(ready.activeInHierarchy);
            flight.RequestJump();
            Assert.IsTrue(result.HasValue && result.Value.Success);
            Assert.AreEqual(landmark.DepartureHeading, result.Value.DepartureHeading);

            yield return sector.Teardown();
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator VeilNetwork_RushBranch_SkipsListeningArc_AmbushesPersistThroughSpineAndElite_ThenExtracts()
        {
            var world = new VeilWorld();
            yield return BuildVeil(world);
            AssertVeilOpensOnTheSpine(world);

            var now = 1000f;
            world.Director.Tick(now);
            Assert.AreEqual(0, world.Director.Spawned.Count, "The opening tick only starts the ambush clock.");
            world.Director.Tick(now + VeilNetworkRun.FirstAmbushDelay);
            Assert.Greater(world.Director.Spawned.Count, 0, "A roaming ambush arrives once the first delay elapses.");
            Assert.IsFalse(world.Director.ArcGuardRival);
            Assert.IsFalse(world.Director.SpineGuardRival);
            now += VeilNetworkRun.FirstAmbushDelay;

            Arrive(world, world.SpineAt);
            world.Director.Tick(now);
            var beat = world.Director.SpineGuardRival;
            Assert.IsTrue(beat, "Entering the spine wakes beat 1.");
            TestDamage.Kill(beat, world.Player);
            world.Director.Tick(now);
            var second = world.Director.SpineGuardRival;
            Assert.IsTrue(second, "Clearing beat 1 wakes beat 2.");
            Assert.AreNotSame(beat, second);
            TestDamage.Kill(second, world.Player);
            world.Director.Tick(now);
            var gateCue = Cue();
            Assert.AreEqual(ObjectiveCueKind.JumpGate, gateCue.Kind);
            Assert.IsNull(gateCue.SecondaryTarget);
            AssertNear(gateCue.Target.Value, world.Gate.transform.position);
            Assert.IsFalse(world.Elite.Summoned);

            ShipTestFactory.MoveKinematicShip(world.Player, world.Gate.transform.position);
            _objectives.Tick(0.1f);
            world.Director.Tick(now);
            Assert.IsTrue(world.Elite.Summoned, "Closing on the gate summons the Veil elite.");
            Assert.AreEqual(ObjectiveCueKind.Threat, Cue().Kind);
            var before = world.Director.Spawned.Count;
            world.Director.Tick(now + VeilNetworkRun.EliteArcGraceSeconds + 0.05f);
            Assert.Greater(world.Director.Spawned.Count, before, "The Listening Arc keeps pressing during the elite fight.");

            yield return Extract(world);
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator VeilNetwork_SabotageBranch_SilencesListeningArc_StopsAmbushesAndUnlocksSecondModStation()
        {
            var world = new VeilWorld();
            yield return BuildVeil(world);
            var arcStation = AssertVeilOpensOnTheSpine(world);

            Arrive(world, world.ArcAt);
            var now = 1000f;
            world.Director.Tick(now);
            Assert.IsTrue(world.Director.ArcGuardRival, "Entering the Listening Arc wakes its guard.");
            KillSpawned(world.Director, world.Player);
            world.Director.Tick(now);
            Assert.IsFalse(world.Director.ArcGuardRival);
            Assert.AreEqual(0, world.Director.Spawned.Count);
            Assert.IsNull(Cue().SecondaryTarget, "Silencing the arc drops its marker.");
            Assert.IsTrue(world.Mods.Offered(arcStation), "The arc station opens the moment its guard falls.");

            var later = now + VeilNetworkRun.FirstAmbushDelay + VeilNetworkRun.AmbushInterval * 2f + 1f;
            world.Director.Tick(later);
            Assert.AreEqual(0, world.Director.Spawned.Count, "A silenced arc sends no more roaming ambushes.");

            Arrive(world, world.SpineAt);
            world.Director.Tick(later);
            Assert.IsTrue(world.Director.SpineGuardRival);
            KillSpawned(world.Director, world.Player);
            world.Director.Tick(later);
            Assert.IsTrue(world.Director.SpineGuardRival, "The second spine beat still wakes after the arc is silenced.");
            KillSpawned(world.Director, world.Player);
            world.Director.Tick(later);
            Assert.AreEqual(ObjectiveCueKind.JumpGate, Cue().Kind);

            ShipTestFactory.MoveKinematicShip(world.Player, world.Gate.transform.position);
            _objectives.Tick(0.1f);
            world.Director.Tick(later);
            Assert.IsTrue(world.Elite.Summoned);
            var duringElite = later + VeilNetworkRun.EliteArcGraceSeconds + VeilNetworkRun.AmbushInterval + 1f;
            world.Director.Tick(duringElite);
            Assert.AreEqual(0, world.Director.Spawned.Count, "A silenced arc sends nothing during the elite fight.");

            yield return Extract(world);
        }

        private int AssertVeilOpensOnTheSpine(VeilWorld world)
        {
            world.Hunt.Tick(5000f);
            Assert.AreEqual(0, world.Hunt.LivePatrols, "Veil spawns no opening patrols.");
            Assert.IsFalse(world.Hunt.Alarmed, "Veil never sounds the hunt.");
            Assert.AreEqual(2, world.Mods.Stations.Count);

            var cue = Cue();
            Assert.AreEqual(ObjectiveCueKind.Site, cue.Kind);
            Assert.AreEqual(HuntReading.None, _objectives.SpineTracker.PhaseProgress.Value.Hunt);
            AssertNear(cue.Target.Value, GamePlane.PlanePointToWorld(world.SpineAt));
            AssertNear(cue.SecondaryTarget.Value, GamePlane.PlanePointToWorld(world.ArcAt));

            var arcStation = ClosestStation(world.Mods, world.ArcAt);
            Assert.IsFalse(world.Mods.Offered(arcStation), "The Listening Arc station stays closed.");
            Assert.IsTrue(world.Mods.Offered(1 - arcStation), "The other mod station is open from arrival.");
            return arcStation;
        }

        private IEnumerator Extract(VeilWorld world)
        {
            TestDamage.Kill(world.Elite.Ship, world.Player);
            _objectives.Tick(0.1f);
            Assert.AreEqual(PhaseSpineModule.StepExtract, _objectives.SpineStep);
            Assert.IsTrue(_objectives.SpineTracker.PhaseProgress.Value.ExtractionOpen);
            Assert.IsTrue(world.Gate.Armed, "The fixed jump gate arms when the elite falls.");
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(world.Gate.IsPlayerInZone, "The hero is inside the armed gate.");
            world.Flight.RequestJump();
            Assert.IsTrue(world.Result is { Success: true });
            Assert.AreEqual(world.Gate.DepartureHeading, world.Result.Value.DepartureHeading);
            yield return world.Sector.Teardown();
        }

        private IEnumerator BuildVeil(VeilWorld world)
        {
            world.SpineAt = new Vector2(-120f, 90f);
            world.ArcAt = new Vector2(120f, -90f);
            world.Player = SpawnKinematicShip(Vector2.zero);
            world.Player.Movement.Initialize(null, () => world.Player.KinematicsPoller.Kinematics, null, null,
                world.Player.Status);
            world.Flight = JumpTestFlight.Fly(world.Player);

            var sectorGO = TrackGO(new GameObject("VeilSector"));
            world.Sector = sectorGO.AddComponent<Sector>();
            var faction = TrackAsset(ScriptableObject.CreateInstance<Faction>());
            Arm(faction);
            var pilot = faction.signature.pilot;
            faction.elite = new FactionElite { ship = faction.signature.ship, pilot = pilot };
            var profile = TrackAsset(ScriptableObject.CreateInstance<EliteProfile>());
            profile.Configure(faction.signature.ship.Weapons.PrimaryMountPrefab);

            var sectorFaction = sectorGO.AddComponent<SectorFaction>();
            var directorGO = new GameObject("WaveDirector");
            directorGO.transform.SetParent(sectorGO.transform, false);
            world.Director = directorGO.AddComponent<WaveDirector>();
            world.Elite = directorGO.AddComponent<EliteEncounter>();
            world.Elite.Configure(sectorFaction);

            var feel = TrackAsset(ScriptableObject.CreateInstance<HuntFeelProfile>());
            var wedge = TestAssets.Load<Material>("Assets/Visuals/Ui/Minimap/UI_Minimap_Enemy.mat");
            Assert.IsNotNull(wedge, "Assets/Visuals/Ui/Minimap/UI_Minimap_Enemy.mat");
            var huntGO = new GameObject("Hunt");
            huntGO.transform.SetParent(sectorGO.transform, false);
            world.Hunt = huntGO.AddComponent<SectorHunt>();
            world.Hunt.Configure(feel, sectorFaction, 140f, wedge, patrols: 2, searchSeconds: 5f);

            var wave = new SectorPhase
            {
                seconds = 40f,
                sendsWaves = true,
                fewestMinions = 1,
                mostMinions = 1,
                waveEvery = 30f,
            };
            world.Director.Configure(new[] { wave, wave }, faction: sectorFaction, hunt: world.Hunt,
                elite: world.Elite, eliteProfile: profile, minionCap: 8);

            var spine = sectorGO.AddComponent<PhaseSpineModule>();
            var template = NewVeilGate(new Vector2(0f, 260f));
            spine.Bind(world.Director, NewZone(sectorGO.transform, "Zone"), NewZone(sectorGO.transform, "Beacon"),
                hunt: world.Hunt, jumpGate: template);
            spine.BindVeilNetwork(world.SpineAt, world.ArcAt);

            world.Mods = Object.Instantiate(
                TestAssets.Load<ModStation>("Assets/Prefabs/Objectives/Mod Station.prefab"), sectorGO.transform);
            world.Mods.Configure(40f, modStations: 2);
            var icon = TrackAsset(Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.zero));
            using (var serialized = new SerializedObject(world.Mods))
            {
                serialized.FindProperty("icon").objectReferenceValue = icon;
                var offsets = serialized.FindProperty("authoredOffsets");
                offsets.arraySize = 2;
                offsets.GetArrayElementAtIndex(0).vector2Value = new Vector2(-110f, 80f);
                offsets.GetArrayElementAtIndex(1).vector2Value = new Vector2(110f, -80f);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            world.Sector.SetManifest(null, new SectorSpawner[] { world.Director, world.Hunt },
                new SectorModule[] { sectorFaction, spine, world.Mods });
            world.Sector.Initialize(_unitService, _objectives, true, default, world.Player,
                TestAssets.ScratchDealt(faction, world.Sector));
            ((ISector)world.Sector).OnSectorComplete += result => world.Result = result;

            world.Director.enabled = false;
            world.Hunt.enabled = false;
            _objectives.enabled = false;
            yield return world.Sector.Setup();
            world.Gate = world.Sector.GetComponentInChildren<FixedJumpGate>();
            template.gameObject.SetActive(false);
            Assert.IsNotNull(world.Gate);
        }

        private FixedJumpGate NewVeilGate(Vector2 plane)
        {
            var gateObject = TrackGO(new GameObject("Veil Jump Gate"));
            gateObject.transform.position = GamePlane.PlanePointToWorld(plane);
            var collider = gateObject.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = 4f;
            var gate = gateObject.AddComponent<FixedJumpGate>();
            var dormant = new GameObject("Dormant");
            var ready = new GameObject("Ready");
            dormant.transform.SetParent(gateObject.transform, false);
            ready.transform.SetParent(gateObject.transform, false);
            using var serialized = new SerializedObject(gate);
            serialized.FindProperty("dormant").objectReferenceValue = dormant;
            serialized.FindProperty("ready").objectReferenceValue = ready;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return gate;
        }

        private void Arrive(VeilWorld world, Vector2 plane)
        {
            ShipTestFactory.MoveKinematicShip(world.Player, GamePlane.PlanePointToWorld(plane));
            _objectives.Tick(0.1f);
        }

        private ObjectiveCue Cue() => _objectives.SpineTracker.PhaseProgress.Value.Cue;

        private static int ClosestStation(ModStation mods, Vector2 plane)
        {
            var closest = 0;
            var nearest = float.PositiveInfinity;
            for (var i = 0; i < mods.Stations.Count; i++)
            {
                var distance = (GamePlane.WorldPointToPlane(mods.Stations[i].Position) - plane).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                closest = i;
            }
            return closest;
        }

        private static void KillSpawned(WaveDirector director, Ship player)
        {
            foreach (var ship in director.Spawned.ToArray())
                TestDamage.Kill(ship, player);
        }

        private static void AssertNear(Vector3 actual, Vector3 expected) =>
            Assert.That(Vector3.Distance(actual, expected), Is.LessThan(0.05f));

        private sealed class VeilWorld
        {
            public Sector Sector;
            public WaveDirector Director;
            public SectorHunt Hunt;
            public ModStation Mods;
            public EliteEncounter Elite;
            public Ship Player;
            public JumpTestFlight Flight;
            public FixedJumpGate Gate;
            public Vector2 SpineAt;
            public Vector2 ArcAt;
            public SectorResult? Result;
        }

        private static void Arm(Faction faction)
        {
            var ship = TestAssets.LoadCrimsonPrefab();
            var kit = ship.Weapons.PrimaryMountPrefab;
            var pilot = TestAssets.LoadTestPilotMpc();
            faction.signature = new FactionShip { ship = ship, kit = kit, pilot = pilot };
            faction.minion = new FactionMinion
            {
                ship = ship,
                kit = kit,
                pilot = pilot,
            };
            faction.elite = new FactionElite { ship = ship };
        }
    }
}
#endif
