#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Player.Recorders;
using Game.Preview;
using NUnit.Framework;
using Objectives;
using Ships;
using Ships.Command;
using Ships.Keystones.Kits;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Substrate.Sessions;

namespace Tests.PlayMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class EliteEncounterPlayModeTests : PlayModeWorldFixture
    {
        private const float Grace = 30f;

        private UnitService _unitService;
        private ObjectiveService _objectives;
        private readonly List<Object> _created = new();

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            var unitServiceGO = Track(new GameObject("UnitService"));
            _unitService = unitServiceGO.AddComponent<UnitService>();
            _objectives = Track(new GameObject("ObjectiveService")).AddComponent<ObjectiveService>();
            ShipServices.Compose(_unitService, unitServiceGO.transform, presentationEnabled: true);
        }

        [TearDown]
        public override void TearDown()
        {
            if (_unitService) _unitService.Clear();
            foreach (var item in _created)
                if (item) Object.DestroyImmediate(item);
            _created.Clear();
            base.TearDown();
        }

        private T Track<T>(T item) where T : Object
        {
            _created.Add(item);
            return item;
        }

        private Ship SpawnHero()
        {
            var hero = Track(ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero).gameObject).GetComponent<Ship>();
            hero.Movement.Initialize(null, () => hero.KinematicsPoller.Kinematics, null, null, hero.Status);
            hero.KinematicsPoller.Poll();
            return hero;
        }

        private static ExtractionZone NewZone(Transform sector, string name)
        {
            var zoneGO = new GameObject(name);
            zoneGO.transform.SetParent(sector, false);
            var collider = zoneGO.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = 4f;
            return zoneGO.AddComponent<ExtractionZone>();
        }

        private const string MinionPilotPath = "Assets/Prefabs/Pilots/AggressorPilot.prefab";

        private (Sector sector, PhaseSpineModule spine, EliteEncounter encounter, ExtractionZone zone) EliteSector(
            Ship hero, EliteProfile profile, string factionId, int sectorIndex, int waveShips = 0,
            bool withElite = true, float waveEvery = 30f)
        {
            var crimson = TestAssets.LoadCrimsonPrefab();
            var vanguard = TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab");
            var pilot = TestAssets.LoadTestPilotMpc();
            var minionPilot = TestAssets.Load<AI.AIFlight>(MinionPilotPath);
            Assert.IsTrue(crimson && crimson.Weapons && crimson.Weapons.PrimaryMountPrefab,
                "test premise: Crimson carries a primary");
            Assert.IsTrue(vanguard && vanguard.Weapons && vanguard.Weapons.PrimaryMountPrefab,
                "test premise: Vanguard carries a primary");
            Assert.AreNotEqual(pilot.name, minionPilot.name,
                "test premise: the minion pilot is not the elite pilot");
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            faction.id = factionId;
            faction.signature = new FactionShip
            {
                ship = crimson, kit = crimson.Weapons.PrimaryMountPrefab, pilot = pilot,
            };
            faction.minion = new FactionMinion
            {
                ship = crimson,
                kit = vanguard.Weapons.PrimaryMountPrefab,
                pilot = minionPilot,
            };
            faction.elite = new FactionElite { ship = crimson, pilot = pilot, displayName = "Test elite" };

            var sectorGO = Track(new GameObject("EliteSector"));
            var sector = sectorGO.AddComponent<Sector>();
            var sectorFaction = sectorGO.AddComponent<SectorFaction>();
            sectorFaction.Bind(faction);
            var directorGO = new GameObject("WaveDirector");
            directorGO.transform.SetParent(sectorGO.transform, false);
            var director = directorGO.AddComponent<WaveDirector>();
            var eliteGO = new GameObject("Elite");
            eliteGO.transform.SetParent(sectorGO.transform, false);
            var encounter = eliteGO.AddComponent<EliteEncounter>();
            encounter.Configure(sectorFaction);
            var phases = new[]
            {
                new SectorPhase
                {
                    seconds = 1f,
                    waveEvery = waveEvery,
                    sendsWaves = waveShips > 0,
                    fewestMinions = waveShips > 0 ? waveShips - 1 : 0,
                    mostMinions = waveShips > 0 ? waveShips - 1 : 0,
                },
            };
            director.Configure(phases, lullSeconds: 0f, faction: sectorFaction,
                elite: withElite ? encounter : null, eliteGraceSeconds: Grace, eliteProfile: profile);

            var zone = NewZone(sectorGO.transform, "Zone");
            var spine = sectorGO.AddComponent<PhaseSpineModule>();
            spine.Bind(director, zone, NewZone(sectorGO.transform, "Beacon"));

            sector.SetManifest(null, new SectorSpawner[] { director }, new SectorModule[] { sectorFaction, spine });
            sector.Initialize(_unitService, _objectives, true, default, hero,
                TestAssets.ScratchDealt(faction, sector, sectorIndex));
            return (sector, spine, encounter, zone);
        }

        [UnityTest]
        public IEnumerator VeilElite_MirageSplitsOnlyAtItsHullThresholds()
        {
            var faction = TestAssets.Load<Faction>("Assets/Settings/Factions/Veil.asset");
            var profile = TestAssets.Load<EliteProfile>("Assets/Settings/Ships/Elites/VeilElite.asset");
            var host = Track(new GameObject("Veil encounter"));
            var sector = host.AddComponent<Sector>();
            var sectorFaction = host.AddComponent<SectorFaction>();
            var encounter = host.AddComponent<EliteEncounter>();
            var hero = SpawnHero();
            hero.Damage.AlwaysInvulnerable = true;
            var ctx = new SectorBuildContext(_unitService, _objectives, true, sector, default, hero: hero,
                dealt: TestAssets.ScratchDealt(faction, sector, lookOf: "veil"));
            yield return sectorFaction.Setup(ctx);
            encounter.Configure(sectorFaction);
            encounter.CheckProfile(profile);
            encounter.Begin(ctx, profile, _ => { });
            encounter.Summon();

            var elite = encounter.Ship;
            var stealth = (Stealth)elite.Keystone;
            Assert.That(stealth.HasMirage, Is.True);
            stealth.ActivateOnArrival(elite.Kinematics);
            stealth.Step(elite.Kinematics, 1f, Time.fixedDeltaTime, out var activated);
            Assert.That(activated, Is.False);
            Assert.That(stealth.TakesPress, Is.False);

            StagedMoments.BringHullTo(elite, 0.66f);
            yield return null;
            yield return null;
            Assert.That(stealth.Activations, Is.Zero);
            Assert.That(elite.Lock.IsConcealed, Is.False);
            Assert.That(stealth.ActiveDecoy, Is.Null);

            StagedMoments.BringHullTo(elite, 0.64f);
            yield return null;
            yield return null;
            Assert.That(stealth.Activations, Is.EqualTo(1));
            Assert.That(elite.Lock.IsConcealed, Is.True);
            Assert.That(stealth.ActiveDecoy, Is.Not.Null);
            Assert.That(stealth.Vanishing, Is.True);
            yield return AsyncAssert.WaitUntil(() => !stealth.Vanishing, 1f, "the first fork appears");

            StagedMoments.BringHullTo(elite, 0.31f);
            yield return null;
            yield return null;
            Assert.That(stealth.Activations, Is.EqualTo(1));
            Assert.That(stealth.ActiveDecoy, Is.Null);
            Assert.That(stealth.CooldownRemaining, Is.Positive);

            StagedMoments.BringHullTo(elite, 0.29f);
            yield return null;
            yield return null;
            Assert.That(stealth.Activations, Is.EqualTo(2));
            Assert.That(elite.Lock.IsConcealed, Is.True);
            Assert.That(stealth.ActiveDecoy, Is.Not.Null);
            Assert.That(stealth.Vanishing, Is.True);
            encounter.End();
            yield return null;
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator PhasesRunOut_SummonsAnElite_ThatEscalates_AndWhoseDeathExtracts()
        {
            var hero = SpawnHero();
            var crimson = TestAssets.LoadCrimsonPrefab();
            var vanguard = TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab");

            var profile = Track(ScriptableObject.CreateInstance<EliteProfile>());
            profile.name = "TestElite";
            profile.Configure(crimson.Weapons.PrimaryMountPrefab, crimson.Weapons.SecondaryMountPrefab, escalation: new[]
                {
                    new EscalationStep { hull = 2f / 3f, escorts = 2 },
                    new EscalationStep { hull = 1f / 3f, escorts = 1 },
                });

            var (sector, spine, encounter, zone) = EliteSector(hero, profile, "bastion", sectorIndex: 2);
            var announced = new List<EliteMoment>();
            var beaten = new List<EliteMoment>();
            encounter.Announced += announced.Add;
            encounter.Beaten += beaten.Add;

            yield return sector.Setup();
            Assert.AreEqual(PhaseSpineModule.StepSurvive, _objectives.SpineStep);
            Assert.IsFalse(spine.Elite.Present, "No elite while the phases run.");

            yield return AsyncAssert.WaitUntil(() => _objectives.SpineStep == PhaseSpineModule.StepElite, 5f,
                "the phases' end summons the elite");
            Assert.IsFalse(zone.gameObject.activeSelf, "The zone stays hidden while the elite lives.");
            Assert.AreEqual(1, announced.Count, "The elite is announced once.");
            Assert.AreEqual(2, announced[0].SectorIndex);
            Assert.AreEqual("bastion", announced[0].FactionId);
            Assert.IsTrue(_unitService.ActiveRegistry.TryGetShip(announced[0].Ship, out var elite),
                "The announced id names the spawned elite.");
            Assert.IsTrue(spine.Elite.Present);
            Assert.AreEqual("Test elite", spine.Elite.Name);

            var reference = _unitService.SpawnShip(crimson, null, 0, GamePlane.PlanePointToWorld(new Vector2(-500f, -500f)),
                elite.transform.rotation, null);
            Assert.That(Vector3.Distance(crimson.transform.localScale, elite.transform.localScale), Is.LessThan(1e-4f),
                "The elite's root is the template's authored scale.");
            Assert.AreEqual(reference.ShipRadius, elite.ShipRadius, 0.01f,
                "The clearance radius is the template's.");
            var inertia = reference.Rigidbody.inertiaTensor;
            Assert.That(Vector3.Distance(inertia, elite.Rigidbody.inertiaTensor),
                Is.LessThan(1e-3f * Mathf.Max(1f, inertia.magnitude)),
                "The inertia is the template's.");

            Ship[] Escorts() => _unitService.ActiveRegistry.ActiveShips
                .Where(ship => ship && ship != elite && ship != reference).ToArray();
            Assert.IsEmpty(Escorts());
            StagedMoments.BringHullTo(elite, .66f);
            yield return null;
            yield return null;
            var escorts = Escorts();
            Assert.AreEqual(2, escorts.Length, "Falling past two thirds calls the first step's escorts, and only those.");
            var minionPilot = TestAssets.Load<AI.AIFlight>(MinionPilotPath);
            Assert.IsTrue(escorts.All(ship => ship.name.StartsWith(crimson.name)), "Escorts fly the minion chassis.");
            Assert.IsTrue(escorts.All(ship => ship.Flight.name.StartsWith(minionPilot.name)),
                "Escorts fly the faction's minion pilot.");
            Assert.IsTrue(escorts.All(ship => !ship.Flight.name.StartsWith(elite.Flight.name)),
                "Escorts do not fly the elite's pilot.");
            Assert.IsTrue(escorts.All(ship => ((AI.AIFlight)ship.Flight).context.Leader == elite),
                "Every escort follows the elite.");
            CollectionAssert.AreEquivalent(new[] { -1, 1 },
                escorts.Select(ship => ((AI.AIFlight)ship.Flight).context.Place).ToArray(),
                "The two escorts take places -1 and +1.");
            Assert.IsTrue(escorts.All(ship =>
                Vector3.Distance(ship.transform.localScale, crimson.transform.localScale) < 1e-3f),
                "Escorts spawn at the minion chassis's authored size.");
            Assert.IsTrue(escorts.All(ship =>
                Mathf.Abs(ship.Damage.maxHealth - crimson.maxHealth) < 1e-2f),
                "Escorts spawn at the minion chassis's authored hull.");

            StagedMoments.Kill(elite);
            Assert.AreEqual(1, beaten.Count, "The elite's death is announced once.");
            Assert.AreEqual(announced[0].Ship, beaten[0].Ship);
            yield return AsyncAssert.WaitUntil(() => _objectives.SpineStep == PhaseSpineModule.StepExtract, 5f,
                "the elite's death opens extraction");
            Assert.IsTrue(zone.gameObject.activeSelf);
            Assert.IsFalse(spine.Elite.Present);

            yield return sector.Teardown();
            yield return null;
            Assert.IsTrue(elite == null, "Teardown despawns the elite.");
            Assert.IsTrue(escorts.All(ship => !ship), "Teardown despawns the escorts.");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator PlayersKillOfTheWatchedElite_IsLoggedElite_AndRaisesEliteKilledOnce()
        {
            var hero = SpawnHero();
            var crimson = TestAssets.LoadCrimsonPrefab();
            var profile = Track(ScriptableObject.CreateInstance<EliteProfile>());
            profile.name = "TestElite";
            profile.Configure(crimson.Weapons.PrimaryMountPrefab);
            var (sector, _, encounter, _) = EliteSector(hero, profile, "veil", sectorIndex: 1);

            var log = new SpawnLog();
            log.Bind(_unitService, () => hero.Id);
            log.Begin(Time.time);
            log.Watch(encounter);
            var kills = new List<SpawnLog.EliteKill>();
            log.EliteKilled += kills.Add;

            yield return sector.Setup();
            yield return AsyncAssert.WaitUntil(() => _objectives.SpineStep == PhaseSpineModule.StepElite, 5f,
                "the phases' end summons the elite");
            var logged = log.Entries();
            Assert.AreEqual(1, logged.Count(entry => entry.Elite), "Only the elite's life is marked elite.");
            Assert.IsTrue(_unitService.ActiveRegistry.TryGetShip(logged.Single(entry => entry.Elite).Id, out var elite));

            TestDamage.Kill(elite, hero);

            Assert.IsTrue(log.Entries().Single(entry => entry.Id == elite.Id).KilledByPlayer);
            Assert.AreEqual(1, kills.Count, "The player's kill of the elite is raised once.");
            Assert.AreEqual(1, kills[0].SectorIndex);
            Assert.AreEqual("veil", kills[0].FactionId);
            Assert.AreEqual(crimson.name, kills[0].Chassis);

            log.Watch(null);
            log.Bind(null, null);
            yield return sector.Teardown();
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator EliteArrival_WaitsForTheClear_AndSendsNoShipsThroughItsGrace()
        {
            var hero = SpawnHero();
            var (sector, _, _, _) = EliteSector(hero, PlainProfile(), "shoal", sectorIndex: 0, waveShips: 2);
            var director = sector.Spawners.OfType<WaveDirector>().Single();

            yield return sector.Setup();
            yield return AsyncAssert.WaitUntil(() => director.HoldsForClear, 5f,
                "the last phase holds for the clear once its wave is out");
            Assert.AreEqual(2, director.Spawned.Count, "test premise: the opening wave is out");
            Assert.AreEqual(PhaseSpineModule.StepSurvive, _objectives.SpineStep, "No elite while wave ships live.");

            yield return ClearUntil(director, () => _objectives.SpineStep == PhaseSpineModule.StepElite,
                "the clear summons the elite");
            for (var i = 0; i < 10; i++)
                yield return null;

            CollectionAssert.IsEmpty(director.Spawned, "No wave ship arrives inside the elite's grace.");
            Assert.IsTrue(hero.gameObject.activeInHierarchy, "test premise: the hero lives, so the director ticks");

            yield return sector.Teardown();
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator EliteFight_PastItsGrace_BeatsSendMinionsToTheElite_UpToTheMinionCap_UntilItDies()
        {
            var hero = SpawnHero();
            const float beat = 10f;
            var (sector, _, encounter, _) = EliteSector(hero, PlainProfile(), "shoal", sectorIndex: 0, waveShips: 2,
                waveEvery: beat);
            var director = sector.Spawners.OfType<WaveDirector>().Single();
            var waves = 0;
            director.WaveSent += (_, _) => waves++;

            yield return sector.Setup();
            yield return ClearUntil(director, () => _objectives.SpineStep == PhaseSpineModule.StepElite,
                "clearing the last phase summons the elite");
            var summoned = Time.time;
            var elite = encounter.Ship;
            for (var i = 0; i < 10 && director.Spawned.Count > 0; i++)
                yield return null;
            CollectionAssert.IsEmpty(director.Spawned, "test premise: the opening wave is cleared before the elite");

            director.Tick(summoned + Grace - 1f);
            CollectionAssert.IsEmpty(director.Spawned, "Nothing arrives inside the grace.");

            var at = summoned + Grace;
            for (var i = 0; i < 5; i++)
                director.Tick(at += beat);
            var reinforcements = director.Spawned.ToArray();
            Assert.AreEqual(4, reinforcements.Length, "Four beats add a minion each; the fifth finds the minion cap of 4 full.");
            Assert.AreEqual(1, waves, "Only the opening wave was a wave.");
            var contexts = reinforcements.Select(ship => ((AI.AIFlight)ship.Flight).context).ToArray();
            Assert.IsTrue(contexts.All(context => context.Leader == elite), "Every reinforcement follows the elite.");
            CollectionAssert.AreEquivalent(new[] { -2, -1, 1, 2 }, contexts.Select(context => context.Place),
                "Reinforcements take the elite's free places, -1, +1, -2, then +2.");

            StagedMoments.Kill(elite);
            var downed = reinforcements[0];
            StagedMoments.Kill(downed);
            for (var i = 0; i < 10 && director.Spawned.Contains(downed); i++)
                yield return null;
            Assert.IsFalse(director.Spawned.Contains(downed), "test premise: a reinforcement is gone, so the minion cap has room");
            var before = director.Spawned.ToArray();
            director.Tick(at += beat);
            CollectionAssert.IsSubsetOf(director.Spawned, before, "A dead elite calls no more minions.");

            yield return sector.Teardown();
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator JumpedEscort_DespawnsNextFrame_AndLaterShipsReuseItsPlace()
        {
            var hero = SpawnHero();
            var crimson = TestAssets.LoadCrimsonPrefab();
            var profile = Track(ScriptableObject.CreateInstance<EliteProfile>());
            profile.name = "TestElite";
            profile.Configure(crimson.Weapons.PrimaryMountPrefab, escalation: new[]
            {
                new EscalationStep { hull = 2f / 3f, escorts = 2 },
                new EscalationStep { hull = 1f / 3f, escorts = 1 },
            });

            const float beat = 10f;
            var (sector, _, encounter, _) = EliteSector(hero, profile, "shoal", sectorIndex: 0, waveShips: 2,
                waveEvery: beat);
            var director = sector.Spawners.OfType<WaveDirector>().Single();

            yield return sector.Setup();
            yield return ClearUntil(director, () => _objectives.SpineStep == PhaseSpineModule.StepElite,
                "clearing the last phase summons the elite");
            var summoned = Time.time;
            var elite = encounter.Ship;
            for (var i = 0; i < 10 && director.Spawned.Count > 0; i++)
                yield return null;
            CollectionAssert.IsEmpty(director.Spawned, "test premise: the opening wave is cleared before the elite");

            StagedMoments.BringHullTo(elite, .66f);
            yield return null;
            yield return null;

            Ship[] LiveEscorts() => _unitService.ActiveRegistry.ActiveShips
                .Where(ship => ship && ship != elite && !director.Spawned.Contains(ship)).ToArray();
            int PlaceOf(Ship ship) => ((AI.AIFlight)ship.Flight).context.Place;

            var first = LiveEscorts();
            Assert.AreEqual(2, first.Length, "The first step calls two escorts.");
            CollectionAssert.AreEquivalent(new[] { -1, 1 }, first.Select(PlaceOf).ToArray(),
                "Those escorts take -1 and +1.");
            var jumped = first.Single(ship => PlaceOf(ship) == -1);

            ((IJumpDrive)jumped).RequestJump();
            StagedMoments.BringHullTo(elite, .33f);
            yield return null;
            Assert.IsFalse(_unitService.ActiveRegistry.ActiveShips.Contains(jumped),
                "A jumped escort leaves the registry on the next frame.");
            yield return null;
            Assert.IsTrue(jumped == null, "The despawned escort is destroyed.");

            var after = LiveEscorts();
            Assert.AreEqual(2, after.Length, "The next step replaces the jumped escort.");
            Assert.IsTrue(after.All(ship => ((AI.AIFlight)ship.Flight).context.Leader == elite),
                "The replacement still follows the elite.");
            CollectionAssert.AreEquivalent(new[] { -1, 1 }, after.Select(PlaceOf).ToArray(),
                "The replacement reuses the freed place -1, beside the escort still holding +1.");

            var at = summoned + Grace;
            for (var i = 0; i < 5; i++)
                director.Tick(at += beat);
            var reinforcements = director.Spawned.ToArray();
            Assert.AreEqual(4, reinforcements.Length,
                "Four beats add a minion each; the fifth finds the minion cap of 4 full.");
            var reinforcementPlaces = reinforcements.Select(PlaceOf).ToArray();
            CollectionAssert.AreEquivalent(new[] { -2, 2, -3, 3 }, reinforcementPlaces,
                "Reinforcements take free places and never an escort's.");
            Assert.IsTrue(reinforcements.All(ship => ((AI.AIFlight)ship.Flight).context.Leader == elite),
                "Every reinforcement follows the elite.");

            yield return sector.Teardown();
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator EscalationEscorts_SkipPlacesAlreadyHeldByDirectorReinforcements()
        {
            var hero = SpawnHero();
            var crimson = TestAssets.LoadCrimsonPrefab();
            var profile = Track(ScriptableObject.CreateInstance<EliteProfile>());
            profile.name = "TestElite";
            profile.Configure(crimson.Weapons.PrimaryMountPrefab, escalation: new[]
            {
                new EscalationStep { hull = 2f / 3f, escorts = 2 },
            });

            const float beat = 10f;
            var (sector, _, encounter, _) = EliteSector(hero, profile, "shoal", sectorIndex: 0, waveShips: 2,
                waveEvery: beat);
            var director = sector.Spawners.OfType<WaveDirector>().Single();

            yield return sector.Setup();
            yield return ClearUntil(director, () => _objectives.SpineStep == PhaseSpineModule.StepElite,
                "clearing the last phase summons the elite");
            var summoned = Time.time;
            var elite = encounter.Ship;
            for (var i = 0; i < 10 && director.Spawned.Count > 0; i++)
                yield return null;
            CollectionAssert.IsEmpty(director.Spawned, "test premise: the opening wave is cleared before the elite");

            var at = summoned + Grace;
            director.Tick(at += beat);
            director.Tick(at += beat);
            int PlaceOf(Ship ship) => ((AI.AIFlight)ship.Flight).context.Place;
            var reinforcements = director.Spawned.ToArray();
            Assert.AreEqual(2, reinforcements.Length, "Two post-grace beats send two reinforcements.");
            CollectionAssert.AreEquivalent(new[] { -1, 1 }, reinforcements.Select(PlaceOf).ToArray(),
                "Reinforcements hold -1 and +1 before escalation.");

            StagedMoments.BringHullTo(elite, .66f);
            yield return null;
            yield return null;
            var escorts = _unitService.ActiveRegistry.ActiveShips
                .Where(ship => ship && ship != elite && !director.Spawned.Contains(ship)).ToArray();
            Assert.AreEqual(2, escorts.Length, "Escalation calls two escorts.");
            CollectionAssert.AreEquivalent(new[] { -2, 2 }, escorts.Select(PlaceOf).ToArray(),
                "Escalation escorts skip places held by director reinforcements.");

            yield return sector.Teardown();
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator SectorWithNoElite_KeepsRefillingPastThePhasesEnd()
        {
            var hero = SpawnHero();
            var (sector, _, _, _) = EliteSector(hero, PlainProfile(), "shoal", sectorIndex: 0, waveShips: 1,
                withElite: false, waveEvery: 0f);
            var director = sector.Spawners.OfType<WaveDirector>().Single();

            yield return sector.Setup();
            yield return ClearUntil(director, () => _objectives.SpineStep == PhaseSpineModule.StepExtract,
                "with no elite, clearing the last phase opens extraction");
            yield return AsyncAssert.WaitUntil(() => director.Spawned.Count > 0, 5f,
                "the done table sends again after the clear");
            Assert.Greater(director.Spawned.Count, 0, "test premise: the done table is still sending");
            var before = director.Spawned.Count;
            var downed = director.Spawned[0];

            StagedMoments.Kill(downed);
            for (var i = 0; i < 10 && (director.Spawned.Contains(downed) || director.Spawned.Count < before); i++)
                yield return null;

            Assert.IsFalse(director.Spawned.Contains(downed), "The director despawns its dead product.");
            Assert.GreaterOrEqual(director.Spawned.Count, before, "The last phase's waves replace the downed ship.");

            yield return sector.Teardown();
        }

        // Kills only once the last phase holds for the clear; an earlier clear just bounds the next wave.
        private static IEnumerator ClearUntil(WaveDirector director, System.Func<bool> done, string what)
        {
            var holdBy = Time.time + 5f;
            while (!director.HoldsForClear && !done() && Time.time < holdBy)
                yield return null;
            var until = Time.time + 5f;
            while (!done() && Time.time < until)
            {
                foreach (var ship in director.Spawned.ToArray())
                    if (ship && ship.gameObject.activeInHierarchy) StagedMoments.Kill(ship);
                yield return null;
            }
            Assert.IsTrue(done(), what);
        }

        private EliteProfile PlainProfile()
        {
            var crimson = TestAssets.LoadCrimsonPrefab();
            var profile = Track(ScriptableObject.CreateInstance<EliteProfile>());
            profile.name = "TestElite";
            profile.Configure(crimson.Weapons.PrimaryMountPrefab);
            return profile;
        }
    }
}
#endif
