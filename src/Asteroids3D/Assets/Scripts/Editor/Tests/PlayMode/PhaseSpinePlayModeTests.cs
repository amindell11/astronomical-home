#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI;
using Damage;
using NUnit.Framework;
using UnityEditor;
using Objectives;
using Objectives.Presentation;
using Ships;
using Ships.Command;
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
        public IEnumerator Bastion_PresentsTheShieldPylonWithoutAStationBody()
        {
            var dress = TestAssets.Dealt(1).Layout.StationDress;
            var pylon = StrongpointPylon.Spawn(null, Vector2.zero, 1, true, dress);
            TrackGO(pylon.gameObject);
            yield return null;
            Assert.IsTrue(pylon.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled));
        }

        [UnityTest]
        [Category("RequiresLfsPng")]
        public IEnumerator Bastion_BreaksPylonsInEitherOrder_ThenJumpsFromTheFixedGate()
        {
            var dealt = TestAssets.Dealt(1);
            Assert.AreEqual("bastion", dealt.Faction.id);
            var holder = TrackGO(new GameObject("Bastion sector"));
            holder.SetActive(false);
            var sector = Object.Instantiate(dealt.Layout, holder.transform);
            var player = SpawnKinematicShip(sector.StartPoint);
            player.Movement.Initialize(null, () => player.KinematicsPoller.Kinematics, null, null, player.Status);
            player.KinematicsPoller.Poll();
            player.Damage.AlwaysInvulnerable = true;
            var flight = JumpTestFlight.Fly(player);
            var spine = sector.Module<PhaseSpineModule>();
            var director = sector.Spawners.OfType<WaveDirector>().Single();
            var mods = sector.Module<ModStation>();
            var elite = (EliteEncounter)spine.Elite;
            var gate = GamePlane.PlanePointToWorld(spine.FixedGateClearing(sector).Value.Center);
            SectorResult? result = null;
            sector.OnSectorComplete += completed => result = completed;
            sector.Initialize(_unitService, _objectives, false, default, player, dealt.Restaged(sector));
            _objectives.enabled = false;
            yield return sector.Setup();
            holder.SetActive(true);
            yield return null;

            Assert.IsTrue(spine.GuardedSites);
            Assert.IsNull(spine.Hunt);
            var hunt = sector.Spawners.OfType<SectorHunt>().Single();
            Assert.IsFalse(hunt.Alarmed);
            Assert.That(hunt.Spawned, Is.Empty);
            Assert.That(mods.Stations.Count, Is.EqualTo(2));
            var sites = new[] { new Vector2(56f, 146f), new Vector2(66f, 12f), new Vector2(174f, 69f) }
                .Select(offset => GamePlane.PlanePointToWorld(sector.StartPoint + offset)).ToArray();
            var modSites = new[] { new Vector2(30f, 77f), new Vector2(142f, 16f) }
                .Select(offset => GamePlane.PlanePointToWorld(sector.StartPoint + offset)).ToArray();
            Assert.AreEqual(modSites[0], mods.Stations[0].Position);
            Assert.AreEqual(modSites[1], mods.Stations[1].Position);
            for (var i = 0; i < 2; i++)
                Assert.GreaterOrEqual(Vector3.Distance(sites[i], modSites[i]), 70f,
                    $"Strongpoint {i} and its paired mod station occupy distinct sites.");

            Assert.AreEqual(GamePlane.PlanePointToWorld(sector.StartPoint + new Vector2(284f, 236f)), gate);
            var shipsAtArrival = director.Spawned.ToArray();
            var squads = sites.Take(2).Select(site => shipsAtArrival
                .Where(ship => Vector3.Distance(site, ship.Body.position) < 35f).ToArray()).ToArray();
            Assert.That(squads[0], Has.Length.EqualTo(2));
            Assert.That(squads[1], Has.Length.EqualTo(3));
            var leaders = squads.Select(squad => squad.Single(ship => director.IsRival(ship.Id))).ToArray();
            Assert.That(leaders.All(ship => ship.Headstrong.Held), Is.True);
            Assert.That(shipsAtArrival.All(ship => ship.gameObject.activeInHierarchy
                && ship.Flight.enabled && ((AIFlight)ship.Flight).Scout.Unaware), Is.True);

            var sitePylons = sector.GetComponentsInChildren<StrongpointPylon>();
            var pylons = sites.Take(2)
                .Select(site => sitePylons.Single(pylon => pylon.transform.position == site)).ToArray();
            Assert.IsFalse(mods.Offered(0));
            Assert.IsFalse(mods.Offered(1));
            ObjectiveCue Cue() => _objectives.SpineTracker.PhaseProgress.Value.Cue;
            Assert.AreEqual(ObjectiveCueKind.Threat, Cue().Kind);
            Assert.AreEqual("BREAK THE BASTION DEFENSES · 0/2", Cue().Title);
            Assert.AreEqual("DESTROY THE SHIELD PYLONS", Cue().Subtitle);
            Assert.AreEqual((Vector3?)sites[1], Cue().Target);
            Assert.AreEqual((Vector3?)sites[0], Cue().SecondaryTarget);

            var alerts = new List<Ship>();
            director.WaveSent += (_, ship) => alerts.Add(ship);
            ShipTestFactory.MoveKinematicShip(player, leaders[1].Body.position);
            var now = Time.time;
            director.Tick(now);
            Assert.AreEqual((Vector3?)sites[1], Cue().Target);
            Assert.AreEqual((Vector3?)sites[0], Cue().SecondaryTarget);
            pylons[1].TakeDamage(new DamageInfo(1000f, DamageKind.Laser, player.Id, 0f,
                Vector3.zero, sites[1], attacker: player));
            director.Tick(now + 5f);
            Assert.That(pylons[1].IsDestroyed, Is.True);
            Assert.AreEqual(1, director.GuardedSitesCleared);
            Assert.IsFalse(mods.Offered(0));
            Assert.IsTrue(mods.Offered(1));
            Assert.That(squads[1].All(ship => !((AIFlight)ship.Flight).Scout.Unaware), Is.True);
            Assert.AreSame(player, ((AIFlight)leaders[1].Flight).context.Senses.Target);
            Assert.AreEqual("BREAK THE BASTION DEFENSES · 1/2", Cue().Title);
            Assert.AreEqual((Vector3?)sites[0], Cue().Target);
            Assert.IsFalse(Cue().SecondaryTarget.HasValue);
            Assert.IsFalse(elite.Summoned);

            ShipTestFactory.MoveKinematicShip(player, GamePlane.PlanePointToWorld(sector.StartPoint - new Vector2(200f, 0f)));
            director.Tick(now + 10f);
            Assert.That(squads[1].All(ship => ((AIFlight)ship.Flight).Scout.Unaware), Is.True);
            Assert.That(squads[1].All(ship => !((AIFlight)ship.Flight).context.Senses.HasTarget), Is.True);

            ShipTestFactory.MoveKinematicShip(player, leaders[0].Body.position);
            director.Tick(now + 11f);
            Assert.That(squads[0].All(ship => !((AIFlight)ship.Flight).Scout.Unaware), Is.True);
            Assert.That(squads[1].All(ship => ((AIFlight)ship.Flight).Scout.Unaware), Is.True);
            CollectionAssert.AreEqual(new[] { leaders[1], leaders[0] }, alerts);

            var pastLeash = sites[0] + GamePlane.PlaneDirToWorld(new Vector2(-95f, 0f));
            ShipTestFactory.MoveKinematicShip(player, pastLeash);
            director.Tick(now + 13f);
            Assert.That(squads[0].All(ship => !((AIFlight)ship.Flight).Scout.Unaware), Is.True);
            director.Tick(now + 15f);
            Assert.That(squads[0].All(ship => ((AIFlight)ship.Flight).Scout.Unaware), Is.True);
            Assert.That(squads[0].All(ship => !((AIFlight)ship.Flight).context.Senses.HasTarget), Is.True);

            pylons[0].TakeDamage(new DamageInfo(1000f, DamageKind.Laser, player.Id, 0f,
                Vector3.zero, sites[0], attacker: player));
            _objectives.Tick(0f);
            Assert.IsTrue(mods.Offered(0));
            Assert.AreEqual(2, director.GuardedSitesCleared);
            Assert.AreEqual(0, mods.Claims);
            Assert.AreEqual(PhaseSpineModule.StepElite, _objectives.SpineStep);
            Assert.IsTrue(elite.Present);
            Assert.That(Vector3.Distance(sites[2], elite.Ship.Body.position), Is.LessThan(.1f));
            Assert.AreEqual(ObjectiveCueKind.Threat, Cue().Kind);
            Assert.AreEqual("DEFEAT THE BASTION ELITE", Cue().Title);
            Assert.IsNull(Cue().Subtitle);
            Assert.AreEqual((Vector3?)elite.Ship.transform.position, Cue().Target);
            Assert.IsFalse(Cue().SecondaryTarget.HasValue);

            ShipTestFactory.MoveKinematicShip(player, gate);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            flight.RequestJump();
            Assert.IsFalse(result.HasValue, "The gate stays dormant while the elite lives.");

            TestDamage.Kill(elite.Ship, player);
            _objectives.Tick(0f);
            Assert.AreEqual(PhaseSpineModule.StepExtract, _objectives.SpineStep);
            Assert.AreEqual(gate, _objectives.SpineTarget.position);
            foreach (var kind in sector.Modules.OfType<FindStation>())
            foreach (var station in kind.Stations)
                Assert.GreaterOrEqual(Vector3.Distance(gate, station.Position),
                    kind.ClearRadius + 35f, $"The fixed gate clears the {kind.Kind} station.");

            flight.RequestJump();
            Assert.IsTrue(result.HasValue && result.Value.Success);
            yield return sector.Teardown();
        }

        [UnityTest]
        [Category("RequiresLfsPng")]
        public IEnumerator Veil_SpringsCloakedAmbushesAlongTheCorridor_ThenSummonsTheEliteAtTheFixedGate()
        {
            var dealt = TestAssets.Dealt(2);
            Assert.AreEqual("veil", dealt.Faction.id);
            var holder = TrackGO(new GameObject("Veil sector"));
            holder.SetActive(false);
            var sector = Object.Instantiate(dealt.Layout, holder.transform);
            var player = SpawnKinematicShip(sector.StartPoint);
            player.Movement.Initialize(null, () => player.KinematicsPoller.Kinematics, null, null, player.Status);
            player.KinematicsPoller.Poll();
            player.Damage.AlwaysInvulnerable = true;
            var flight = JumpTestFlight.Fly(player);
            var spine = sector.Module<PhaseSpineModule>();
            var director = sector.Spawners.OfType<WaveDirector>().Single();
            var mods = sector.Module<ModStation>();
            var elite = (EliteEncounter)spine.Elite;
            var gate = GamePlane.PlanePointToWorld(spine.FixedGateClearing(sector).Value.Center);
            SectorResult? result = null;
            sector.OnSectorComplete += completed => result = completed;
            sector.Initialize(_unitService, _objectives, false, default, player, dealt.Restaged(sector));
            _objectives.enabled = false;
            yield return sector.Setup();
            holder.SetActive(true);
            yield return null;

            Assert.IsTrue(spine.AmbushRun);
            Assert.IsNull(spine.Hunt);
            var hunt = sector.Spawners.OfType<SectorHunt>().Single();
            Assert.That(hunt.Spawned, Is.Empty);
            Assert.That(mods.Stations.Count, Is.EqualTo(2));
            var modSites = new[] { new Vector2(72f, 192f), new Vector2(154f, 19f) }
                .Select(offset => GamePlane.PlanePointToWorld(sector.StartPoint + offset)).ToArray();
            Assert.AreEqual(modSites[0], mods.Stations[0].Position);
            Assert.AreEqual(modSites[1], mods.Stations[1].Position);
            Assert.IsTrue(mods.Offered(0));
            Assert.IsTrue(mods.Offered(1));
            Assert.AreEqual(GamePlane.PlanePointToWorld(sector.StartPoint + new Vector2(412f, 342f)), gate);

            ObjectiveCue Cue() => _objectives.SpineTracker.PhaseProgress.Value.Cue;
            Assert.AreEqual(ObjectiveCueKind.JumpGate, Cue().Kind);
            Assert.AreEqual("REACH THE JUMP GATE", Cue().Title);
            Assert.AreEqual((Vector3?)gate, Cue().Target);

            var start = sector.StartPoint;
            var gatePlane = GamePlane.WorldPointToPlane(gate);
            void FlyCorridor(float progress)
            {
                ShipTestFactory.MoveKinematicShip(player,
                    GamePlane.PlanePointToWorld(Vector2.Lerp(start, gatePlane, progress)));
                player.KinematicsPoller.Poll();
                _objectives.Tick(0.1f);
            }

            void SendAmbushes(int expectedShips)
            {
                var now = Time.time;
                for (var i = 0; i < 12 && director.Spawned.Count < expectedShips; i++)
                    director.Tick(now + i * 0.05f);
            }

            FlyCorridor(0.15f);
            director.Tick(Time.time);
            Assert.That(director.Spawned, Is.Empty, "Arrival and early flight stay clear.");

            FlyCorridor(0.32f);
            SendAmbushes(3);
            Assert.That(director.Spawned.Count, Is.EqualTo(3));
            var firstAmbush = director.Spawned.ToArray();
            var firstRival = firstAmbush.Single(ship => director.IsRival(ship.Id));
            Assert.IsTrue(firstRival.Lock.IsConcealed);
            Assert.That(firstAmbush.Where(ship => !director.IsRival(ship.Id)).Any(ship =>
                ship.Weapons && ((ship.Weapons.PrimaryMountPrefab && ship.Weapons.PrimaryMountPrefab.name == "VeilIonMines")
                    || (ship.Weapons.SecondaryMountPrefab && ship.Weapons.SecondaryMountPrefab.name == "VeilIonMines"))),
                Is.True);

            ((IJumpDrive)firstRival).RequestJump();
            director.Tick(Time.time + 1f);
            Assert.That(director.Spawned, Has.Member(firstRival), "Ambush ships do not despawn on jump request.");

            FlyCorridor(0.66f);
            SendAmbushes(6);
            Assert.That(director.Spawned.Count, Is.EqualTo(6),
                "Skipping the first ambush still springs the second and keeps the first group.");
            Assert.That(director.Spawned.Count(ship => director.IsRival(ship.Id)), Is.EqualTo(2));
            var secondAmbush = director.Spawned.Except(firstAmbush).ToArray();
            Assert.That(secondAmbush.Where(ship => !director.IsRival(ship.Id)).Any(ship =>
                ship.Weapons && ((ship.Weapons.PrimaryMountPrefab && ship.Weapons.PrimaryMountPrefab.name == "VeilIonMines")
                    || (ship.Weapons.SecondaryMountPrefab && ship.Weapons.SecondaryMountPrefab.name == "VeilIonMines"))),
                Is.True);

            var gateApproachDir = (start - gatePlane).normalized;
            ShipTestFactory.MoveKinematicShip(player,
                GamePlane.PlanePointToWorld(gatePlane + gateApproachDir * (AmbushCorridor.GateAmbushRadius + 3f)));
            player.KinematicsPoller.Poll();
            _objectives.Tick(0.1f);
            director.Tick(Time.time + 2f);
            Assert.AreEqual(PhaseSpineModule.StepSurvive, _objectives.SpineStep,
                "Staying outside the gate ambush radius does not summon the elite.");
            Assert.IsFalse(elite.Present);

            ShipTestFactory.MoveKinematicShip(player,
                GamePlane.PlanePointToWorld(gatePlane + gateApproachDir * (AmbushCorridor.GateAmbushRadius - 5f)));
            player.KinematicsPoller.Poll();
            _objectives.Tick(0.1f);
            director.Tick(Time.time + 2.1f);
            _objectives.Tick(0f);
            Assert.AreEqual(PhaseSpineModule.StepElite, _objectives.SpineStep);
            Assert.IsTrue(elite.Present);
            Assert.AreEqual(ObjectiveCueKind.Threat, Cue().Kind);
            Assert.AreEqual("DEFEAT THE VEIL ELITE", Cue().Title);
            Assert.AreEqual((Vector3?)elite.Ship.transform.position, Cue().Target);

            ShipTestFactory.MoveKinematicShip(player, gate);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            flight.RequestJump();
            Assert.IsFalse(result.HasValue, "The gate stays dormant while the elite lives.");

            TestDamage.Kill(elite.Ship, player);
            _objectives.Tick(0f);
            Assert.AreEqual(PhaseSpineModule.StepExtract, _objectives.SpineStep);
            Assert.AreEqual(gate, _objectives.SpineTarget.position);

            flight.RequestJump();
            Assert.IsTrue(result.HasValue && result.Value.Success);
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
