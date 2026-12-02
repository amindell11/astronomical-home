#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI;
using Cameras;
using Combat.Weapons;
using Damage;
using Game;
using Game.Moments;
using Game.Moments.Encounters;
using Game.Player;
using Game.Tutorial;
using NUnit.Framework;
using Ships;
using Ships.Loadout;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UI.Prompts;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Prompts
{
    /// <summary>The guided opening on a built rig: one chip at a time, lines raised once, and a hunt hold that releases at the flyby and resumes at the dock.</summary>
    [Category("UI")]
    [Category("RequiresGraphics")]
    public class FirstSectorTutorialPlayModeTests : PlayModeWorldFixture
    {
        private const string RigPrefabPath = "Assets/Prefabs/MiscObjects/PlayerRig.prefab";
        private const string PatrolPilotPath = "Assets/Prefabs/Pilots/AggressorPilot.prefab";
        private const string PatrolKitPath = "Assets/Prefabs/Weapons/Lasers.prefab";
        private const string SightWedgePath = "Assets/Visuals/Ui/Minimap/UI_Minimap_Enemy.mat";
        private const float Timeout = 3f;

        private PlayModeInputTestFixture input;
        private Keyboard keyboard;
        private Mouse mouse;
        private GameObject servicesGo;
        private UnitService units;
        private ObjectiveService objectives;
        private ObserverCam observer;
        private PlayerRig rig;
        private SectorHunt hunt;
        private HuntFeelProfile feel;
        private Faction faction;
        private GameObject sectorGo;
        private ModStation station;
        private RunMomentStream moments;
        private TutorialLessons learned;
        private readonly List<TutorialLessons> recorded = new();

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            input = new PlayModeInputTestFixture();
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            moments = new RunMomentStream();
            learned = TutorialLessons.None;
            recorded.Clear();
        }

        [TearDown]
        public override void TearDown()
        {
            if (rig) rig.Teardown();
            if (units) units.Clear();
            DestroyTestObject(station ? station.gameObject : null);
            DestroyTestObject(hunt ? hunt.gameObject : null);
            DestroyTestObject(sectorGo);
            DestroyTestObject(rig ? rig.gameObject : null);
            DestroyTestObject(observer ? observer.gameObject : null);
            DestroyTestObject(servicesGo);
            if (feel) Object.Destroy(feel);
            if (faction) Object.Destroy(faction);
            input.TearDown();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator MissingStation_Throws()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var player = rig.Player.transform;
            Assert.Throws<System.InvalidOperationException>(() =>
                new FirstSectorTutorial(rig.Overlay, hunt, null, player, moments, new TutorialFeel(), learned, Learn));
            var empty = new GameObject("No stations").AddComponent<ModStation>();
            Assert.Throws<System.InvalidOperationException>(() =>
                new FirstSectorTutorial(rig.Overlay, hunt, empty, player, moments, new TutorialFeel(), learned, Learn));
            DestroyTestObject(empty.gameObject);
        }

        [UnityTest]
        public IEnumerator Chips_ArriveOneAtATime_AndThrustDoesNotReleaseThePatrols()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = Open(flyby: 0.3f);
            yield return null;
            tutorial.Tick();
            CollectionAssert.AreEqual(new[] { "W/S" }, Keys());
            Assert.AreEqual(HuntHold.Patrols, hunt.Holding);
            Assert.AreEqual("opening.destination", Lines().Single().Slot);

            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Length == 1 && Keys()[0] == "MOUSE"),
                Timeout, "using thrust brings the aim chip alone");
            Assert.AreEqual(HuntHold.Patrols, hunt.Holding, "thrust does not release the patrols");
            Assert.IsTrue(learned.HasFlag(TutorialLessons.ThrustHint));

            input.Set(mouse.position, new Vector2(300f, 300f));
            yield return null;
            input.Set(mouse.position, new Vector2(500f, 300f));
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Length == 0), Timeout,
                "aim is learned and strafe waits for the flyby");

            MoveTowardStation(0.4f);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Length == 1 && Keys()[0] == "A/D"),
                Timeout, "the flyby brings the strafe chip");
            Assert.AreEqual(HuntHold.Sight, hunt.Holding, "the flyby releases the patrols with sight still off");
            Assert.IsTrue(Lines().Any(line => line.Slot == "opening.cone"));
        }

        [UnityTest]
        public IEnumerator FiringEarly_LearnsTheWeaponHints_AndDoesNotBarkWithoutAPatrolHit()
        {
            yield return BuildRig();
            yield return BuildHunt(patrols: 1);
            var tutorial = Open(flyby: 1f);
            yield return null;
            tutorial.Tick();

            input.Press(mouse.leftButton);
            yield return null;
            tutorial.Tick();
            input.Release(mouse.leftButton);
            input.Press(mouse.rightButton);
            yield return null;
            tutorial.Tick();
            Assert.IsTrue(learned.HasFlag(TutorialLessons.PrimaryHint), "an early primary shot retires that hint");
            Assert.IsTrue(learned.HasFlag(TutorialLessons.SecondaryHint), "an early secondary shot retires that hint");
            Assert.IsFalse(Lines().Any(line => line.Slot == "opening.early-fight"));

            yield return AsyncAssert.WaitUntil(() => hunt.Spawned.Count == 1, Timeout, "the patrol spawns");
            Hit(hunt.Spawned[0]);
            tutorial.Tick();
            Assert.IsEmpty(Lines().Where(line => line.Slot == "opening.early-fight"),
                "a hit while the patrols are held is not a fight");
        }

        [UnityTest]
        public IEnumerator PatrolHit_RaisesTheEarlyFightLineOnce()
        {
            yield return BuildRig();
            yield return BuildHunt(patrols: 1, hitFill: .2f);
            var tutorial = Open(flyby: 0f);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => hunt.Spawned.Count == 1 && hunt.Holding == HuntHold.Sight),
                Timeout, "the flyby releases the patrols");

            Hit(hunt.Spawned[0]);
            tutorial.Tick();
            Assert.AreEqual(1, Lines().Count(line => line.Slot == "opening.early-fight"));
            Assert.AreEqual(HuntHold.Clock, hunt.Holding);

            Hit(hunt.Spawned[0]);
            tutorial.Tick();
            Assert.AreEqual(1, Lines().Count(line => line.Slot == "opening.early-fight"), "the bark is once");
        }

        [UnityTest]
        public IEnumerator AllLessonsLearned_ShowsNothing_AndDoesNotHold()
        {
            yield return BuildRig();
            yield return BuildHunt();
            learned = AllLessons();
            var tutorial = Open(flyby: 0f);
            tutorial.Tick();
            yield return null;
            tutorial.Tick();
            Assert.IsEmpty(Keys());
            Assert.IsEmpty(Lines());
            Assert.AreEqual(HuntHold.None, hunt.Holding);
        }

        [UnityTest]
        public IEnumerator FlybyThenDock_ResumesTheClock_AndRaisesTheClockLine()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = Open(flyby: 0f);
            tutorial.Tick();
            Assert.AreEqual(HuntHold.Sight, hunt.Holding);

            station.NoteClaim();
            tutorial.Tick();
            Assert.AreEqual(HuntHold.None, hunt.Holding, "the dock resumes the hunt");
            Assert.IsTrue(learned.HasFlag(TutorialLessons.Choreography));
            Assert.IsTrue(Lines().Any(line => line.Slot == "opening.clock"));
            Assert.IsFalse(learned.HasFlag(TutorialLessons.ClockLine), "the clock line is learned when it is heard");
        }

        [UnityTest]
        public IEnumerator WrongWay_IsOnce_AndNeverAfterTheClaim()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = Open(flyby: 1f, margin: 25f);
            tutorial.Tick();
            MoveAway(40f);
            tutorial.Tick();
            Assert.AreEqual(1, Lines().Count(line => line.Slot == "opening.wrong-way"));

            station.NoteClaim();
            MoveAway(80f);
            tutorial.Tick();
            Assert.AreEqual(1, Lines().Count(line => line.Slot == "opening.wrong-way"),
                "a claim ends the wrong-way bark");
        }

        [UnityTest]
        public IEnumerator ForcedAlarm_Barks_AndALaterClaimDoesNotThrow()
        {
            yield return BuildRig();
            yield return BuildHunt(patrols: 1, hitFill: 1f);
            var tutorial = Open(flyby: 0f);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => hunt.Spawned.Count == 1), Timeout,
                "the patrol spawns");
            Hit(hunt.Spawned[0]);
            tutorial.Tick();
            Assert.IsTrue(hunt.Alarmed);
            Assert.AreEqual(HuntHold.None, hunt.Holding);
            Assert.AreEqual(1, Lines().Count(line => line.Slot == "opening.alarm"));

            station.NoteClaim();
            Assert.DoesNotThrow(() => tutorial.Tick());
        }

        [UnityTest]
        public IEnumerator Line_IsLearnedOnlyWhenHeard()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = Open(flyby: 1f);
            tutorial.Tick();
            var line = Lines().Single();
            Assert.AreEqual("opening.destination", line.Slot);
            Assert.IsFalse(learned.HasFlag(TutorialLessons.DestinationLine));
            Assert.IsEmpty(recorded);

            line.Heard(1.5f);
            Assert.IsTrue(learned.HasFlag(TutorialLessons.DestinationLine));
            CollectionAssert.AreEqual(new[] { TutorialLessons.DestinationLine }, recorded);
            tutorial.End();
        }

        [UnityTest]
        public IEnumerator End_Unsubscribes()
        {
            yield return BuildRig();
            yield return BuildHunt(patrols: 1, hitFill: .2f);
            learned = TutorialLessons.ThrustHint | TutorialLessons.AimHint | TutorialLessons.StrafeHint
                | TutorialLessons.KeystoneHint | TutorialLessons.Choreography;
            var tutorial = Open(flyby: 0f);
            tutorial.Tick();
            tutorial.End();

            moments.Raise(new CombatStarted(1, "shoal", false));
            tutorial.Tick();
            Assert.IsEmpty(Keys(), "a combat moment after End shows no chip");

            yield return AsyncAssert.WaitUntil(() => hunt.Spawned.Count == 1, Timeout, "the patrol spawns");
            var before = Lines().Count();
            Hit(hunt.Spawned[0]);
            tutorial.Tick();
            Assert.AreEqual(before, Lines().Count(), "a patrol hit after End raises no line");
        }

        private IEnumerator BuildRig()
        {
            servicesGo = new GameObject("TestServices");
            units = servicesGo.AddComponent<UnitService>();
            objectives = servicesGo.AddComponent<ObjectiveService>();
            ShipServices.Compose(units, servicesGo.transform, presentationEnabled: true);
            observer = TestAssets.NewObserverCam();
            rig = Object.Instantiate(TestAssets.Load<PlayerRig>(RigPrefabPath));
            yield return rig.Build(units, objectives, presentationEnabled: true, observer, servicesGo.transform,
                new SessionFrame(Vector2.zero), onPlayerDeath: null);
            rig.Player.gameObject.SetActive(true);
            station = new GameObject("Mod stations").AddComponent<ModStation>();
            station.PlaceLead(rig.Player.transform.position + GamePlane.Right * 80f);
        }

        private IEnumerator BuildHunt(int patrols = 0, float hitFill = 0f)
        {
            feel = ScriptableObject.CreateInstance<HuntFeelProfile>();
            feel.alarmGraceSeconds = 1f;
            feel.sightRadius = 0f;
            feel.closeSightRadius = 0f;
            feel.hitFill = hitFill;
            hunt = new GameObject("Hunt").AddComponent<SectorHunt>();
            sectorGo = new GameObject("Sector");
            if (patrols == 0)
                hunt.Configure(feel, null, 0f);
            else
                hunt.Configure(feel, NewFaction(), 900f, TestAssets.Load<Material>(SightWedgePath));
            yield return hunt.Build(new SectorBuildContext(units, objectives, true, sectorGo.AddComponent<Sector>(),
                default, hero: rig.Player, sectorIndex: 0,
                row: new SectorEntry { searchSeconds = 30f, patrols = patrols }));
        }

        private SectorFaction NewFaction()
        {
            faction = ScriptableObject.CreateInstance<Faction>();
            var ship = TestAssets.LoadCrimsonPrefab();
            var kit = TestAssets.Load<WeaponComponent>(PatrolKitPath);
            var pilot = TestAssets.Load<AIFlight>(PatrolPilotPath);
            faction.signature = new FactionShip { ship = ship, kit = kit, pilot = pilot };
            faction.minion = new FactionMinion
            {
                ship = ship,
                kit = kit,
                pilot = pilot,
                scale = new ShipScale(.75f, 1f, 1f, 1f, .7f),
            };
            faction.elite = new FactionElite { ship = ship };
            var sectorFaction = sectorGo.AddComponent<SectorFaction>();
            sectorFaction.Bind(faction);
            return sectorFaction;
        }

        private FirstSectorTutorial Open(float flyby, float margin = 25f)
        {
            var opening = new TutorialFeel { flybyProgress = flyby, wrongWayMargin = margin };
            return new FirstSectorTutorial(rig.Overlay, hunt, station, rig.Player.transform, moments, opening,
                learned, Learn);
        }

        private void Learn(TutorialLessons bit)
        {
            learned |= bit;
            recorded.Add(bit);
        }

        private static bool Step(FirstSectorTutorial tutorial, System.Func<bool> until)
        {
            tutorial.Tick();
            return until();
        }

        private void MoveTowardStation(float fraction)
        {
            var from = rig.Player.transform.position;
            var to = station.Stations[0].Position;
            MoveShip(rig.Player, Vector3.Lerp(from, to, fraction));
        }

        private void MoveAway(float extra)
        {
            var from = rig.Player.transform.position;
            var to = station.Stations[0].Position;
            var away = (from - to).normalized;
            if (away.sqrMagnitude < .01f) away = GamePlane.Right;
            MoveShip(rig.Player, from + away * extra);
        }

        private void Hit(Ship patrol) =>
            patrol.Damage.TakeDamage(new DamageInfo(1f, DamageKind.Laser, rig.Player.Id, 0f, Vector3.zero,
                patrol.transform.position));

        private static void MoveShip(Ship ship, Vector3 position)
        {
            ship.transform.position = position;
            ship.Body.position = position;
            ship.Body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private string[] Keys() =>
            rig.Overlay.GetComponentsInChildren<FirstRunPrompt>(true)
                .Select(line => line.GetComponent<KeyPrompt>().Key).ToArray();

        private IEnumerable<OpeningLine> Lines() => moments.Moments.OfType<OpeningLine>();

        private static TutorialLessons AllLessons()
        {
            var all = TutorialLessons.None;
            foreach (TutorialLessons bit in System.Enum.GetValues(typeof(TutorialLessons)))
                all |= bit;
            return all;
        }
    }
}
#endif
