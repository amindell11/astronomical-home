#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cameras;
using Game;
using Game.Moments;
using Game.Moments.Encounters;
using Game.Player;
using Game.Tutorial;
using NUnit.Framework;
using Ships;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Stations;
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
    /// <summary>The guided opening on a built rig: one chip at a time, lines raised once, and the alarm line when the first pick's close sounds the hunt.</summary>
    [Category("UI")]
    [Category("RequiresGraphics")]
    public class FirstSectorTutorialPlayModeTests : PlayModeWorldFixture
    {
        private const string RigPrefabPath = "Assets/Prefabs/MiscObjects/PlayerRig.prefab";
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
        public IEnumerator Chips_ArriveOneAtATime_AndStrafeWaitsForProgressTowardTheStation()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = Open(strafe: 0.3f);
            yield return null;
            tutorial.Tick();
            CollectionAssert.AreEqual(new[] { "W/S" }, Keys());
            Assert.AreEqual("opening.destination", Lines().Single().Slot);

            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Length == 1 && Keys()[0] == "MOUSE"),
                Timeout, "using thrust brings the aim chip alone");
            Assert.IsTrue(learned.HasFlag(TutorialLessons.ThrustHint));

            input.Set(mouse.position, new Vector2(300f, 300f));
            yield return null;
            input.Set(mouse.position, new Vector2(500f, 300f));
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Length == 0), Timeout,
                "aim is learned and strafe waits for progress toward the station");

            MoveTowardStation(0.4f);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Length == 1 && Keys()[0] == "A/D"),
                Timeout, "closing part of the gap brings the strafe chip");
            Assert.IsFalse(hunt.Alarmed, "flying toward the station sounds nothing");
        }

        [UnityTest]
        public IEnumerator ShipSwap_UsesTheNewPlayersFlightInput()
        {
            yield return BuildRig();
            var overlay = rig.Overlay;
            var oldInput = rig.FlightInput;
            Assert.IsFalse(overlay.Used(KeyHint.Thrust));

            rig.Loadout.Ship = TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab");
            rig.ApplyLoadout();
            yield return null;

            Assert.AreSame(overlay, rig.Overlay);
            Assert.AreNotSame(oldInput, rig.FlightInput);
            rig.Player.gameObject.SetActive(true);
            rig.SetInputEnabled(true);
            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => rig.FlightInput.Thrust != 0f, Timeout,
                "the rebuilt player reads thrust");
            Assert.IsTrue(overlay.Used(KeyHint.Thrust), "the overlay reads the rebuilt player's input");
        }

        [UnityTest]
        public IEnumerator FiringEarly_LearnsTheWeaponHints()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = Open(strafe: 1f);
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
        }

        [UnityTest]
        public IEnumerator AllLessonsLearned_ShowsNothing()
        {
            yield return BuildRig();
            yield return BuildHunt();
            learned = AllLessons();
            var tutorial = Open(strafe: 0f);
            tutorial.Tick();
            yield return null;
            tutorial.Tick();
            Assert.IsEmpty(Keys());
            Assert.IsEmpty(Lines());
        }

        [UnityTest]
        public IEnumerator PickClosing_RaisesTheAlarmLineOnce_AndNotBefore()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = Open(strafe: 0f);
            tutorial.Tick();
            yield return null;
            tutorial.Tick();

            station.NoteClaim();
            tutorial.Tick();
            Assert.IsFalse(hunt.Alarmed, "the claim alone sounds nothing while the pick is open");
            Assert.IsEmpty(Lines().Where(line => line.Slot == "opening.alarm"));

            hunt.PickClosed();
            tutorial.Tick();
            Assert.IsTrue(hunt.Alarmed);
            Assert.AreEqual(1, Lines().Count(line => line.Slot == "opening.alarm"));
            Assert.IsFalse(Lines().Single(line => line.Slot == "opening.destination").StillDue,
                "the alarm drops the destination line");

            hunt.PickClosed();
            tutorial.Tick();
            Assert.AreEqual(1, Lines().Count(line => line.Slot == "opening.alarm"), "the alarm line is once");
        }

        [UnityTest]
        public IEnumerator WrongWay_IsOnce_AndNeverAfterTheClaim()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = Open(strafe: 1f, margin: 25f);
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
        public IEnumerator Line_IsLearnedOnlyWhenHeard()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = Open(strafe: 1f);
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
            yield return BuildHunt();
            learned = TutorialLessons.ThrustHint | TutorialLessons.AimHint | TutorialLessons.StrafeHint
                | TutorialLessons.KeystoneHint;
            var tutorial = Open(strafe: 0f);
            tutorial.Tick();
            tutorial.End();

            moments.Raise(new CombatStarted(1, "shoal", false));
            tutorial.Tick();
            Assert.IsEmpty(Keys(), "a combat moment after End shows no chip");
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

        private IEnumerator BuildHunt()
        {
            feel = ScriptableObject.CreateInstance<HuntFeelProfile>();
            feel.alarmGraceSeconds = 1f;
            hunt = new GameObject("Hunt").AddComponent<SectorHunt>();
            sectorGo = new GameObject("Sector");
            hunt.Configure(feel, null, 0f);
            var layout = sectorGo.AddComponent<Sector>();
            yield return hunt.Build(new SectorBuildContext(units, objectives, true, layout, default, hero: rig.Player,
                dealt: TestAssets.Dealt(0).Restaged(layout, new PacingBlock { openingLayout = true })));
        }

        private FirstSectorTutorial Open(float strafe, float margin = 25f)
        {
            var opening = new TutorialFeel { strafeProgress = strafe, wrongWayMargin = margin };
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
