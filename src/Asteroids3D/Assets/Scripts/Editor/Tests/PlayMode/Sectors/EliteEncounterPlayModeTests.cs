#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Player.Recorders;
using Game.Preview;
using NUnit.Framework;
using Objectives;
using Ships;
using Ships.Loadout;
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
    /// <summary>A phased sector that ends at its elite: the phases' end summons a scaled elite on its faction's elite chassis and announces it with the sector's index and faction id, its hull falling past the first escalation step calls that step's escorts on the minion rank at the minion's scale with this encounter's escort pilot, its death extracts, and teardown clears it and its escorts. For the elite's grace the wave director sends no ships and those already out fly on; past it, each beat sends minions to follow the elite, up to the minion cap, until the elite dies. A sector with no elite keeps refilling. A spawn log watching the encounter marks the elite's life and raises the player's kill of it.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class EliteEncounterPlayModeTests : PlayModeWorldFixture
    {
        private const float Size = 2f;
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

        private static ExtractionZone NewZone(Transform sector, string name)
        {
            var zoneGO = new GameObject(name);
            zoneGO.transform.SetParent(sector, false);
            var collider = zoneGO.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = 4f;
            return zoneGO.AddComponent<ExtractionZone>();
        }

        private const string EscortPilotPath = "Assets/Prefabs/Pilots/AggressorPilot.prefab";

        // The elite and the escorts fly Crimson; escorts at minion scale.
        private (Sector sector, PhaseSpineModule spine, EliteEncounter encounter, ExtractionZone zone) EliteSector(
            Ship hero, EliteProfile profile, string factionId, int sectorIndex, int waveShips = 0,
            bool withElite = true, float waveEvery = 30f)
        {
            var crimson = TestAssets.LoadCrimsonPrefab();
            var vanguard = TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab");
            var pilot = TestAssets.LoadTestPilotMpc();
            var escortPilot = TestAssets.Load<AI.AIFlight>(EscortPilotPath);
            Assert.IsTrue(crimson && crimson.Weapons && crimson.Weapons.PrimaryMountPrefab,
                "test premise: Crimson carries a primary");
            Assert.IsTrue(vanguard && vanguard.Weapons && vanguard.Weapons.PrimaryMountPrefab,
                "test premise: Vanguard carries a primary");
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
                pilot = pilot,
                scale = new ShipScale(0.75f, 1f, 1f, 1f, 0.7f),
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
            encounter.Configure(sectorFaction, escortPilot);
            var pacing = new PacingBlock
            {
                elite = profile,
                phases = new[]
                {
                    new SectorPhase
                    {
                        seconds = 1f,
                        waveEvery = waveEvery,
                        sendsWaves = waveShips > 0,
                        fewestMinions = waveShips > 0 ? waveShips - 1 : 0,
                        mostMinions = waveShips > 0 ? waveShips - 1 : 0,
                    },
                },
            };
            director.Configure(pacing.phases, lullSeconds: 0f, faction: sectorFaction,
                elite: withElite ? encounter : null, eliteGraceSeconds: Grace);

            var zone = NewZone(sectorGO.transform, "Zone");
            var spine = sectorGO.AddComponent<PhaseSpineModule>();
            spine.Bind(director, zone, NewZone(sectorGO.transform, "Beacon"));

            sector.SetManifest(null, new SectorSpawner[] { director }, new SectorModule[] { sectorFaction, spine });
            sector.Initialize(_unitService, _objectives, true, default, hero,
                TestAssets.ScratchDealt(item => Track(item), faction, sector, pacing, sectorIndex));
            return (sector, spine, encounter, zone);
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator PhasesRunOut_SummonAScaledElite_ThatEscalates_AndWhoseDeathExtracts()
        {
            var hero = Track(ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero).gameObject).GetComponent<Ship>();
            var crimson = TestAssets.LoadCrimsonPrefab();
            var vanguard = TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab");

            var profile = Track(ScriptableObject.CreateInstance<EliteProfile>());
            profile.name = "TestElite";
            profile.Configure(new ShipScale(Size, 4f, 4f, 8f, 3f),
                crimson.Weapons.PrimaryMountPrefab, crimson.Weapons.SecondaryMountPrefab, escalation: new[]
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
            Assert.That(Vector3.Distance(crimson.transform.localScale * Size, elite.transform.localScale), Is.LessThan(1e-4f),
                "The elite's root is the template's scaled by its size.");
            Assert.AreEqual(Size * reference.ShipRadius, elite.ShipRadius, .01f * Size * reference.ShipRadius,
                "The clearance radius follows the size.");
            var inertiaScale = 4f * Size * Size;
            Assert.That(Vector3.Distance(reference.Rigidbody.inertiaTensor * inertiaScale, elite.Rigidbody.inertiaTensor),
                Is.LessThan(1e-3f * inertiaScale * reference.Rigidbody.inertiaTensor.magnitude),
                "The inertia follows the mass and the size squared.");

            Ship[] Escorts() => _unitService.ActiveRegistry.ActiveShips
                .Where(ship => ship && ship != elite && ship != reference).ToArray();
            Assert.IsEmpty(Escorts());
            StagedMoments.BringHullTo(elite, .66f);
            yield return null;
            yield return null;
            var escorts = Escorts();
            Assert.AreEqual(2, escorts.Length, "Falling past two thirds calls the first step's escorts, and only those.");
            var escortPilot = TestAssets.Load<AI.AIFlight>(EscortPilotPath);
            Assert.IsTrue(escorts.All(ship => ship.name.StartsWith(crimson.name)), "Escorts fly the minion chassis.");
            Assert.IsTrue(escorts.All(ship => ship.Flight.name.StartsWith(escortPilot.name)),
                "Escorts fly this encounter's escort pilot.");
            Assert.IsTrue(escorts.All(ship =>
                Mathf.Abs(ship.transform.localScale.x - reference.transform.localScale.x * 0.75f) < 1e-3f),
                "Escorts spawn at the minion's size.");
            Assert.IsTrue(escorts.All(ship =>
                Mathf.Abs(ship.Damage.maxHealth - reference.Damage.maxHealth * 0.7f) < 1e-2f),
                "Escorts spawn at the minion's hull.");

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
            var hero = Track(ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero).gameObject).GetComponent<Ship>();
            var crimson = TestAssets.LoadCrimsonPrefab();
            var profile = Track(ScriptableObject.CreateInstance<EliteProfile>());
            profile.name = "TestElite";
            profile.Configure(new ShipScale(1.5f, 1f, 1f, 1f, 1f), crimson.Weapons.PrimaryMountPrefab);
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
        public IEnumerator EliteArrival_SendsNoShipsThroughItsGrace_AndTheShipsAlreadyOutFlyOn()
        {
            var hero = Track(ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero).gameObject).GetComponent<Ship>();
            var (sector, _, _, _) = EliteSector(hero, PlainProfile(), "shoal", sectorIndex: 0, waveShips: 2);
            var director = sector.Spawners.OfType<WaveDirector>().Single();

            yield return sector.Setup();
            yield return AsyncAssert.WaitUntil(() => _objectives.SpineStep == PhaseSpineModule.StepElite, 5f,
                "the phases' end summons the elite");
            Assert.AreEqual(2, director.Spawned.Count, "test premise: the opening wave is out before the elite");
            var downed = director.Spawned[0];
            var survivor = director.Spawned[1];

            StagedMoments.Kill(downed);
            for (var i = 0; i < 10 && director.Spawned.Contains(downed); i++)
                yield return null;
            yield return null;
            yield return null;

            CollectionAssert.AreEqual(new[] { survivor }, director.Spawned, "No wave ship replaces the downed one.");
            Assert.IsTrue(survivor.gameObject.activeInHierarchy, "A wave ship already out flies on.");
            Assert.IsTrue(hero.gameObject.activeInHierarchy, "test premise: the hero lives, so the director ticks");

            yield return sector.Teardown();
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator EliteFight_PastItsGrace_BeatsSendMinionsToTheElite_UpToTheMinionCap_UntilItDies()
        {
            var hero = Track(ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero).gameObject).GetComponent<Ship>();
            const float beat = 10f;
            var (sector, _, encounter, _) = EliteSector(hero, PlainProfile(), "shoal", sectorIndex: 0, waveShips: 2,
                waveEvery: beat);
            var director = sector.Spawners.OfType<WaveDirector>().Single();
            var waves = 0;
            director.WaveSent += (_, _) => waves++;

            yield return sector.Setup();
            yield return AsyncAssert.WaitUntil(() => _objectives.SpineStep == PhaseSpineModule.StepElite, 5f,
                "the phases' end summons the elite");
            var summoned = Time.time;
            var elite = encounter.Ship;
            Assert.AreEqual(2, director.Spawned.Count, "test premise: the opening wave, a rival and a minion, is out");
            var opening = director.Spawned.ToArray();

            director.Tick(summoned + Grace - 1f);
            Assert.AreEqual(2, director.Spawned.Count, "Nothing arrives inside the grace.");

            var at = summoned + Grace;
            for (var i = 0; i < 4; i++)
                director.Tick(at += beat);
            var reinforcements = director.Spawned.Except(opening).ToArray();
            Assert.AreEqual(3, reinforcements.Length, "Three beats add a minion each; the fourth finds the minion cap of 4 full.");
            Assert.AreEqual(1, waves, "Only the opening wave was a wave.");
            var contexts = reinforcements.Select(ship => ((AI.AIFlight)ship.Flight).context).ToArray();
            Assert.IsTrue(contexts.All(context => context.Leader == elite), "Every reinforcement follows the elite.");
            CollectionAssert.AreEquivalent(new[] { -2, -1, 1 }, contexts.Select(context => context.Place),
                "Reinforcements take the elite's free places, -1, +1, then -2.");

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
        public IEnumerator SectorWithNoElite_KeepsRefillingPastThePhasesEnd()
        {
            var hero = Track(ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero).gameObject).GetComponent<Ship>();
            var (sector, _, _, _) = EliteSector(hero, PlainProfile(), "shoal", sectorIndex: 0, waveShips: 1,
                withElite: false, waveEvery: 0f);
            var director = sector.Spawners.OfType<WaveDirector>().Single();

            yield return sector.Setup();
            yield return AsyncAssert.WaitUntil(() => _objectives.SpineStep == PhaseSpineModule.StepExtract, 5f,
                "with no elite the phases' end opens extraction");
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

        private EliteProfile PlainProfile()
        {
            var crimson = TestAssets.LoadCrimsonPrefab();
            var profile = Track(ScriptableObject.CreateInstance<EliteProfile>());
            profile.name = "TestElite";
            profile.Configure(new ShipScale(1.5f, 1f, 1f, 1f, 1f), crimson.Weapons.PrimaryMountPrefab);
            return profile;
        }
    }
}
#endif
