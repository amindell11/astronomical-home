#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI;
using AI.Pilots;
using AI.Scanning;
using AI.Tactics;
using Combat.Weapons;
using Damage;
using Game.Player.Recorders;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Keystones;
using Ships.Loadout;
using Ships.Weapons;
using Ships.Registry;
using Ships.Presentation;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode
{
    /// <summary>A sector's waves flown by real ships: who arrives, on what kit, where and behind whom, what counts as a kill, and how beats reinforce live rivals once the rival cap is full.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class SurvivalTrialPlayModeTests : PlayModeWorldFixture
    {
        private const float SpawnRadius = 30f;

        private UnitService _unitService;
        private ObjectiveService _objectives;
        private EngineModule _chassisEngine;
        private ShieldModule _chassisShield;
        private readonly List<GameObject> _created = new();
        private readonly List<Object> _assets = new();

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();

            var unitServiceGO = TrackGO(new GameObject("UnitService"));
            _unitService = unitServiceGO.AddComponent<UnitService>();
            _objectives = TrackGO(new GameObject("ObjectiveService")).AddComponent<ObjectiveService>();
            ShipServices.Compose(_unitService, unitServiceGO.transform, presentationEnabled: true);
            _chassisEngine = ScriptableObject.CreateInstance<EngineModule>();
            _chassisShield = ScriptableObject.CreateInstance<ShieldModule>();
        }

        [TearDown]
        public override void TearDown()
        {
            if (_unitService) _unitService.Clear();

            foreach (var go in _created)
                if (go != null) Object.DestroyImmediate(go);
            _created.Clear();

            if (_chassisEngine != null) { Object.DestroyImmediate(_chassisEngine); _chassisEngine = null; }
            if (_chassisShield != null) { Object.DestroyImmediate(_chassisShield); _chassisShield = null; }
            foreach (var asset in _assets)
                if (asset) Object.DestroyImmediate(asset);
            _assets.Clear();

            base.TearDown();
        }

        private GameObject TrackGO(GameObject go) { _created.Add(go); return go; }

        // Primitive test ship, not a Ship_N prefab: their layer-7 colliders need LFS geometry.
        private Ship NewTemplate()
        {
            var template = TrackGO(ShipTestFactory.CreateKinematicPrimitiveShipAt(new Vector2(1000f, 1000f)).gameObject)
                .GetComponent<Ship>();
            template.engine = _chassisEngine;
            template.shield = _chassisShield;
            var rig = template.gameObject.AddComponent<ShipVisualRig>();
            var serialized = new SerializedObject(template);
            serialized.FindProperty("visualRig").objectReferenceValue = rig;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return template;
        }

        private Ship NewArmedTemplate()
        {
            var template = NewTemplate();
            template.gameObject.SetActive(false);
            var weapons = template.gameObject.AddComponent<WeaponsController>();
            Transform Socket(string name)
            {
                var socket = new GameObject(name).transform;
                socket.SetParent(template.transform, false);
                return socket;
            }
            weapons.centreSocket = Socket("Centre");
            weapons.leftSocket = Socket("Left");
            weapons.rightSocket = Socket("Right");
            template.gameObject.SetActive(true);
            return template;
        }

        private WaveDirector NewTrial(Ship template, Ship player, out Sector sector, int fewest = 0, int most = 0,
            int rivalCap = 1, int minionCap = 4, Flight rivalPilot = null, Flight minionPilot = null,
            float spawnRadius = SpawnRadius, float groupSpread = 8f, float waveEvery = 100f, WaveRecipe[] waves = null)
        {
            var sectorGO = TrackGO(new GameObject("TrialSector"));
            sector = sectorGO.AddComponent<Sector>();
            var directorGO = new GameObject("WaveDirector");
            directorGO.transform.SetParent(sectorGO.transform, false);
            var director = directorGO.AddComponent<WaveDirector>();
            var faction = ScriptableObject.CreateInstance<Faction>();
            _assets.Add(faction);
            var kit = TestAssets.Load<WeaponComponent>("Assets/Prefabs/Weapons/Lasers.prefab");
            if (!rivalPilot) rivalPilot = TestAssets.LoadTestPilotMpc();
            if (!minionPilot) minionPilot = rivalPilot;
            faction.signature = new FactionShip { ship = template, kit = kit, pilot = rivalPilot };
            faction.minion = new FactionMinion
            {
                ship = template,
                kit = kit,
                pilot = minionPilot,
            };
            if (waves != null) faction.waves = waves;
            faction.elite = new FactionElite { ship = template };
            var sectorFaction = sectorGO.AddComponent<SectorFaction>();
            sectorFaction.Bind(faction);
            var phases = new[]
            {
                new SectorPhase
                {
                    seconds = 100f,
                    waveEvery = waveEvery,
                    sendsWaves = true,
                    fewestMinions = fewest,
                    mostMinions = most,
                },
            };
            director.Configure(phases, spawnRadius: spawnRadius, faction: sectorFaction,
                rivalCap: rivalCap, minionCap: minionCap, groupSpread: groupSpread);
            sector.SetManifest(null, new SectorSpawner[] { director }, new SectorModule[] { sectorFaction });
            sector.Initialize(_unitService, _objectives, true, default, player,
                TestAssets.ScratchDealt(faction, sector));
            return director;
        }

        [UnityTest]
        public IEnumerator Recipe_SpawnsItsMixedWave_WithAnOrdnanceOnlyMinion_OnTheChassisEngine()
        {
            _chassisEngine.maxSpeed = 7f;
            var template = NewArmedTemplate();
            var player = _unitService.SpawnShip(template, null, 0, GamePlane.PlanePointToWorld(Vector2.zero),
                GamePlane.Rotation, null);
            var lasers = TestAssets.Load<WeaponComponent>("Assets/Prefabs/Weapons/Lasers.prefab");
            var grenades = TestAssets.Load<WeaponComponent>("Assets/Prefabs/Weapons/Grenades.prefab");
            var recipe = new WaveRecipe("Mixed", new WaveEntry(lasers, ArrivalRole.FrontScreen),
                new[] { new WaveEntry(grenades, ArrivalRole.Flank), new WaveEntry(lasers, ArrivalRole.Backline) });
            var director = NewTrial(template, player, out var sector, fewest: 3, most: 3, waves: new[] { recipe });
            yield return sector.Setup();
            for (var i = 0; i < 10 && director.Spawned.Count == 0; i++) yield return null;

            Assert.AreEqual(4, director.Spawned.Count);
            var minions = director.Spawned.Where(ship => !director.IsRival(ship.Id)).ToArray();
            var ordnance = minions.Single(ship => ship.Weapons.SecondaryMountPrefab == grenades);
            Assert.IsFalse(ordnance.Weapons.Primary);
            var backline = minions.Single(ship => Vector2.Distance(ship.Kinematics.pos, player.Kinematics.pos) > SpawnRadius + 5f);
            Assert.AreEqual(SpawnRadius + 10f, Vector2.Distance(backline.Kinematics.pos, player.Kinematics.pos), 1f);
            Assert.AreSame(lasers, backline.Weapons.PrimaryMountPrefab);
            var fill = minions.Single(ship => ship != ordnance && ship != backline);
            Assert.AreSame(lasers, fill.Weapons.PrimaryMountPrefab);
            foreach (var ship in director.Spawned)
            {
                Assert.AreSame(_chassisEngine, ship.Engine, "A kit leaves the chassis's engine in place.");
                Assert.AreSame(_chassisShield, ship.Shield, "A kit leaves the chassis's shield in place.");
                Assert.AreEqual(7f, ((AIFlight)ship.Flight).Navigator.dynamics.maxSpeed, "The pilot plans on that engine.");
            }
            yield return sector.Teardown();
        }

        [UnityTest]
        public IEnumerator AWaveWithNoRoomToArrive_KeepsItsRecipe_SoNoneFliesTwiceRunning()
        {
            var template = NewArmedTemplate();
            var player = _unitService.SpawnShip(template, null, 0, GamePlane.PlanePointToWorld(Vector2.zero),
                GamePlane.Rotation, null);
            WaveRecipe Led(string name)
            {
                var entry = new WaveEntry(TestAssets.Load<WeaponComponent>($"Assets/Prefabs/Weapons/{name}.prefab"),
                    ArrivalRole.FrontScreen);
                return new WaveRecipe(name, entry, new[] { entry });
            }
            var director = NewTrial(template, player, out var sector, waveEvery: 20f,
                waves: new[] { Led("Lasers"), Led("Cannon") });
            yield return sector.Setup();
            for (var i = 0; i < 10 && director.Spawned.Count == 0; i++) yield return null;

            var rocks = new Rocks();
            director.field = rocks;
            var now = Time.time;
            var flown = new List<WeaponComponent> { director.Spawned.Single().Weapons.PrimaryMountPrefab };
            for (var wave = 0; wave < 3; wave++)
            {
                director.Spawned.Single().Damage.TakeDamage(
                    new DamageInfo(1e6f, DamageKind.Laser, player.Id, 0f, Vector3.zero, Vector3.zero));
                director.Tick(now);
                now += director.NextWaveSeconds + .05f;
                rocks.Everywhere = true;
                director.Tick(now);
                Assert.AreEqual(0, director.Alive, "test premise: rocks on every spot hold the wave back");
                rocks.Everywhere = false;
                director.Tick(now);
                flown.Add(director.Spawned.Single().Weapons.PrimaryMountPrefab);
            }

            Assert.That(flown.Zip(flown.Skip(1), (a, b) => a == b), Has.None.True);
            yield return sector.Teardown();
        }

        private sealed class Rocks : IObstacleField
        {
            public bool Everywhere;

            public int QueryObstacles(Vector2 centerPlane, float halfExtent, DetectedObstacle[] buffer) => 0;

            public bool AnyObstacleWithin(Vector2 centerPlane, float radius) => Everywhere;
        }

        [UnityTest]
        public IEnumerator LateClear_PushesBackTheNextWave()
        {
            const float left = .25f;
            var template = NewTemplate();
            var player = _unitService.SpawnShip(template, null, 0, GamePlane.PlanePointToWorld(Vector2.zero),
                GamePlane.Rotation, null);
            var director = NewTrial(template, player, out var sector, waveEvery: 20f);
            yield return sector.Setup();
            for (var i = 0; i < 10 && director.Spawned.Count == 0; i++) yield return null;
            Assert.AreEqual(1, director.Spawned.Count);
            var clearAt = Time.time + director.NextWaveSeconds - left;
            director.Tick(clearAt);
            director.Spawned[0].Damage.TakeDamage(new DamageInfo(1e6f, DamageKind.Laser, player.Id, 0f, Vector3.zero, Vector3.zero));
            director.Tick(clearAt);
            Assert.AreEqual(0, director.Alive);
            var recovery = director.NextWaveSeconds;
            Assert.Greater(recovery, 2f * left, "A clear just before the beat earns time to recover.");
            director.Tick(clearAt + recovery - .05f);
            Assert.AreEqual(0, director.Alive, "Nothing arrives before the countdown ends.");
            director.Tick(clearAt + recovery + .05f);
            Assert.AreEqual(1, director.Alive);
            yield return sector.Teardown();
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator OpeningSpawn_PlayerKill_CountsOnTally_AndDeadProductDespawns()
        {
            var template = NewTemplate();
            var tally = new RunTally();
            Ship player = null;
            tally.Bind(_unitService, () => player.Id);
            player = _unitService.SpawnShip(template, null, 0, GamePlane.PlanePointToWorld(Vector2.zero),
                GamePlane.Rotation, null);

            var director = NewTrial(template, player, out var sector);

            yield return sector.Setup();
            tally.Begin(Time.time);
            for (var i = 0; i < 10 && director.Spawned.Count == 0; i++)
                yield return null;
            Assert.AreEqual(1, director.Spawned.Count, "The phase opens with its wave.");
            var enemy = director.Spawned[0];
            Assert.AreEqual(1, enemy.teamNumber, "Director products are hostile to the team-0 player.");
            Assert.AreEqual(SpawnRadius,
                Vector2.Distance(GamePlane.WorldPointToPlane(enemy.transform.position), Vector2.zero), 0.01f,
                "Products spawn on the ring around the hero.");

            enemy.Damage.TakeDamage(new DamageInfo(1e6f, DamageKind.Laser, player.Id, 0f, Vector3.zero, Vector3.zero));
            Assert.AreEqual(1, tally.Kills, "The player's killing blow counts.");

            for (var i = 0; i < 10 && director.Spawned.Count > 0; i++)
                yield return null;
            Assert.AreEqual(0, director.Spawned.Count, "The director despawns its dead product.");
            // Object.Destroy lands at end of frame.
            yield return null;
            Assert.IsFalse(enemy, "The despawned product is destroyed.");

            yield return sector.Teardown();
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator JumpRequested_DespawnsOnTheNextPass_CountsAsNothingAlive_AndFiresNoDeath()
        {
            var template = NewTemplate();
            var tally = new RunTally();
            Ship player = null;
            tally.Bind(_unitService, () => player.Id);
            player = _unitService.SpawnShip(template, null, 0, GamePlane.PlanePointToWorld(Vector2.zero),
                GamePlane.Rotation, null);
            var director = NewTrial(template, player, out var sector);

            yield return sector.Setup();
            tally.Begin(Time.time);
            for (var i = 0; i < 10 && director.Spawned.Count == 0; i++)
                yield return null;
            Assert.AreEqual(1, director.Spawned.Count, "test premise: the opening wave spawned one product");
            var product = director.Spawned[0];

            ((IJumpDrive)product).RequestJump();
            for (var i = 0; i < 10 && director.Spawned.Contains(product); i++)
                yield return null;
            // Object.Destroy lands at end of frame.
            yield return null;

            Assert.IsFalse(director.Spawned.Contains(product), "The director drops a product that requested a jump.");
            Assert.AreEqual(0, director.Alive, "A jumped product counts as nothing alive.");
            Assert.AreEqual(0, tally.Kills, "A jump records no kill.");
            Assert.IsFalse(product, "The despawned product is destroyed.");

            yield return sector.Teardown();
        }

        [UnityTest]
        public IEnumerator Wave_SendsOneRivalAtTheCentre_AndLedMinionsBesideIt_UpToTheMinionCap()
        {
            const float spacing = 8f;
            const float radius = 120f;
            var template = NewTemplate();
            var player = _unitService.SpawnShip(template, null, 0, GamePlane.PlanePointToWorld(Vector2.zero),
                GamePlane.Rotation, null);
            var rivalPilot = TestAssets.LoadTestPilotMpc();
            var minionPilot = TestAssets.Load<AIFlight>("Assets/Prefabs/Pilots/AggressorPilot.prefab");
            var director = NewTrial(template, player, out var sector, fewest: 4, most: 4, minionCap: 2,
                rivalPilot: rivalPilot, minionPilot: minionPilot, spawnRadius: radius, groupSpread: spacing);

            yield return sector.Setup();
            for (var i = 0; i < 10 && director.Spawned.Count == 0; i++)
                yield return null;

            Assert.AreEqual(3, director.Spawned.Count, "The wave is one rival, and the minion cap trims its four minions to two.");
            var rival = director.Spawned[1];
            Assert.That(rival.Flight.name, Does.StartWith(rivalPilot.name), "The rival takes the arc's centre slot.");
            Assert.AreEqual(radius, Vector2.Distance(rival.Kinematics.pos, player.Kinematics.pos), 0.5f);
            Assert.IsNull(((AIFlight)rival.Flight).context.Leader);

            var side = -Vector2.Perpendicular((player.Kinematics.pos - rival.Kinematics.pos).normalized) * spacing;
            foreach (var (minion, place) in new[] { (director.Spawned[0], -1), (director.Spawned[2], 1) })
            {
                Assert.That(minion.Flight.name, Does.StartWith(minionPilot.name));
                Assert.AreEqual(template.transform.localScale.x, minion.transform.localScale.x, 1e-3f,
                    "A minion keeps its chassis's authored root scale.");
                Assert.AreEqual(template.maxHealth, minion.Damage.maxHealth, 1e-2f,
                    "A minion keeps its chassis's authored hull.");
                Assert.AreSame(rival, ((AIFlight)minion.Flight).context.Leader);
                Assert.AreEqual(place, ((AIFlight)minion.Flight).context.Place);
                Assert.Less(Vector2.Distance(minion.Kinematics.pos, rival.Kinematics.pos + side * place), 1f,
                    "It arrives at the place it will hold.");
            }

            foreach (var ship in director.Spawned)
            {
                var flight = (AIFlight)ship.Flight;
                Assert.IsTrue(flight.context.Senses.SightLimited, $"{ship.Flight.name} hunts by sight.");
                Assert.AreSame(player, flight.context.Senses.Target,
                    $"{ship.Flight.name} starts holding the hero.");
            }

            yield return sector.Teardown();
        }

        [UnityTest]
        public IEnumerator AmbushingRival_ArrivesAhead_Concealed_AndMinionsKeepTheirPlaces()
        {
            var template = NewTemplate();
            var player = _unitService.SpawnShip(template, null, 0, GamePlane.PlanePointToWorld(Vector2.zero),
                GamePlane.Rotation, null);
            CarryStealth(template);
            var rivalPilot = AmbushPilot();
            var minionPilot = TestAssets.Load<AIFlight>("Assets/Prefabs/Pilots/AggressorPilot.prefab");
            var director = NewTrial(template, player, out var sector, fewest: 2, most: 2,
                rivalPilot: rivalPilot, minionPilot: minionPilot);

            yield return sector.Setup();
            for (var i = 0; i < 10 && director.Spawned.Count == 0; i++)
                yield return null;

            var rival = director.Spawned.Single(ship => ship.Flight.name.StartsWith(rivalPilot.name));
            var ahead = new SerializedObject(director).FindProperty("ambushSpawnAhead").floatValue;
            var expected = player.Kinematics.pos + player.Kinematics.Forward * ahead;
            Assert.That(Vector2.Distance(rival.Kinematics.pos, expected), Is.LessThan(0.5f),
                "an ambushing rival arrives ahead of the hero's nose");
            Assert.IsTrue(rival.Lock.IsConcealed, "it is concealed on the spawn frame");
            Assert.IsFalse(rival.Keystone.Ready, "arrival starts the kit's cooldown");

            var places = director.Spawned.Where(ship => ship != rival)
                .Select(ship => ((AIFlight)ship.Flight).context)
                .OrderBy(context => context.Place)
                .ToArray();
            Assert.AreEqual(2, places.Length, "minions still take the arc");
            Assert.AreEqual(-1, places[0].Place);
            Assert.AreEqual(1, places[1].Place);
            Assert.AreSame(rival, places[0].Leader);
            Assert.AreSame(rival, places[1].Leader);
            foreach (var minion in director.Spawned.Where(ship => ship != rival))
                Assert.AreEqual(SpawnRadius, Vector2.Distance(minion.Kinematics.pos, player.Kinematics.pos), 1f);

            yield return sector.Teardown();
        }

        [UnityTest]
        public IEnumerator KilledRival_ReadsAsARival_UntilItDespawns_AndAKilledMinionDoesNot()
        {
            var template = NewTemplate();
            var tally = new RunTally();
            var victims = new List<ShipId>();
            tally.Killed += (victim, _) => victims.Add(victim);
            Ship player = null;
            tally.Bind(_unitService, () => player.Id);
            player = _unitService.SpawnShip(template, null, 0, GamePlane.PlanePointToWorld(Vector2.zero),
                GamePlane.Rotation, null);
            var director = NewTrial(template, player, out var sector, fewest: 1, most: 1);

            yield return sector.Setup();
            tally.Begin(Time.time);
            for (var i = 0; i < 10 && director.Spawned.Count == 0; i++)
                yield return null;
            Assert.AreEqual(2, director.Spawned.Count, "test premise: a rival and one minion");
            var rival = director.Spawned.Single(ship => ((AIFlight)ship.Flight).context.Leader == null);
            var minion = director.Spawned.Single(ship => ship != rival);

            minion.Damage.TakeDamage(new DamageInfo(1e6f, DamageKind.Laser, player.Id, 0f, Vector3.zero, Vector3.zero));
            Assert.IsFalse(director.IsRival(minion.Id), "A minion is no rival.");
            rival.Damage.TakeDamage(new DamageInfo(1e6f, DamageKind.Laser, player.Id, 0f, Vector3.zero, Vector3.zero));
            Assert.IsTrue(director.IsRival(rival.Id), "The rival still reads as one on its killing blow.");
            CollectionAssert.AreEqual(new[] { minion.Id, rival.Id }, victims, "The tally names each victim.");

            var rivalId = rival.Id;
            for (var i = 0; i < 10 && director.Spawned.Count > 0; i++)
                yield return null;
            Assert.IsFalse(director.IsRival(rivalId), "A despawned rival is no longer one.");

            yield return sector.Teardown();
        }

        // Beats are ticked by hand on a long wave-every, so the frame clock never sends one.
        [UnityTest]
        public IEnumerator FullRivalCap_BeatsReinforceTheLeastEscortedRival_AtItsFreePlaces_UpToTheMinionCap()
        {
            var template = NewTemplate();
            var player = _unitService.SpawnShip(template, null, 0, GamePlane.PlanePointToWorld(Vector2.zero),
                GamePlane.Rotation, null);
            var rivalPilot = TestAssets.LoadTestPilotMpc();
            var minionPilot = TestAssets.Load<AIFlight>("Assets/Prefabs/Pilots/AggressorPilot.prefab");
            const float beat = 10f;
            var director = NewTrial(template, player, out var sector, fewest: 1, most: 1, rivalCap: 2, minionCap: 5,
                rivalPilot: rivalPilot, minionPilot: minionPilot, waveEvery: beat);
            var waves = 0;
            director.WaveSent += (_, _) => waves++;
            int[] PlacesBehind(Ship rival) => director.Spawned.Select(ship => ((AIFlight)ship.Flight).context)
                .Where(context => context.Leader == rival).Select(context => context.Place).ToArray();

            yield return sector.Setup();
            for (var i = 0; i < 10 && director.Spawned.Count == 0; i++)
                yield return null;
            var at = Time.time;
            director.Tick(at += beat);
            Assert.AreEqual(4, director.Spawned.Count, "test premise: two waves of a rival and one minion");
            var rivals = director.Spawned.Where(ship => director.IsRival(ship.Id)).ToArray();
            var escort = director.Spawned.Single(ship => ((AIFlight)ship.Flight).context.Leader == rivals[1]);
            escort.Damage.TakeDamage(new DamageInfo(1e6f, DamageKind.Laser, player.Id, 0f, Vector3.zero, Vector3.zero));
            for (var i = 0; i < 10 && director.Spawned.Contains(escort); i++)
                yield return null;
            Assert.AreEqual(3, director.Spawned.Count, "test premise: the second rival's minion is gone");

            director.Tick(at += beat);
            Assert.AreEqual(1, PlacesBehind(rivals[1]).Length, "The beat's minion joins the rival left with none.");

            for (var i = 0; i < 4; i++)
                director.Tick(at += beat);
            Assert.AreEqual(7, director.Spawned.Count, "Three beats add a minion each; the fourth finds the minion cap full.");
            Assert.AreEqual(2, waves, "A reinforcement is no wave.");
            CollectionAssert.AreEquivalent(new[] { 2, 3 }, rivals.Select(rival => PlacesBehind(rival).Length));
            foreach (var rival in rivals)
                CollectionAssert.AllItemsAreUnique(PlacesBehind(rival));
            CollectionAssert.AreEquivalent(new[] { -2, -1, -1, 1, 1 }, rivals.SelectMany(rival => PlacesBehind(rival)),
                "Each joins at the free place nearest its rival.");

            yield return sector.Teardown();
        }

        private Flight AmbushPilot()
        {
            var source = TestAssets.Load<AIFlight>("Assets/Prefabs/Pilots/AggressorPilot.prefab");
            var go = TrackGO(Object.Instantiate(source).gameObject);
            go.name = "AmbushPilot";
            var temper = ScriptableObject.CreateInstance<Temper>();
            _assets.Add(temper);
            temper.ambushes = true;
            var serialized = new SerializedObject(go.GetComponent<Pilot>());
            serialized.FindProperty("tactics").objectReferenceValue = temper;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return go.GetComponent<AIFlight>();
        }

        private static void CarryStealth(Ship template)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Keystones/Nightshade_Stealth.prefab");
            var stealth = root.GetComponent<Keystone>();
            Assert.IsTrue(stealth, "Nightshade's kit prefab");
            var serialized = new SerializedObject(template);
            serialized.FindProperty("keystone").objectReferenceValue = stealth;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
