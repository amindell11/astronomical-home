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
using Objectives;
using Objectives.Presentation;
using Ships;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Placement;
using Substrate.Sectors.Elements.Stations;
using Substrate.Services;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UI.Prompts;
using UI.Comms;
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
        public IEnumerator Chips_ArriveOneAtATime_AndStrafeWaitsForTravel()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = Open(strafe: 35f, strafeDelay: 60f);
            yield return null;
            tutorial.Tick();
            CollectionAssert.AreEqual(new[] { "W/S" }, Keys());
            Assert.AreEqual("opening.arrival", Lines().Single().Slot);
            Assert.IsTrue(rig.Overlay.HoldOpeningObjective);

            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Length == 1 && Keys()[0] == "MOUSE"),
                Timeout, "using thrust brings the aim chip alone");
            Assert.IsTrue(learned.HasFlag(TutorialLessons.ThrustHint));
            input.Release(keyboard.wKey);

            input.Set(mouse.position, new Vector2(300f, 300f));
            yield return null;
            input.Set(mouse.position, new Vector2(500f, 300f));
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Length == 0), Timeout,
                "aim is learned and strafe waits for flight travel");

            MoveTowardStation(0.4f);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Length == 1 && Keys()[0] == "A/D"),
                Timeout, "travel brings the strafe chip");
            Assert.IsFalse(hunt.Alarmed, "flying toward the station sounds nothing");
        }

        [UnityTest]
        public IEnumerator DockPrompt_TakesPriority_WhileEllisSpeaksAndAfterward()
        {
            yield return BuildRig();
            var overlay = rig.Overlay;
            var chip = overlay.ShowHint(KeyHint.Thrust, () => false);
            var controlGroup = chip.transform.parent.GetComponent<CanvasGroup>();
            Assert.AreEqual(1f, controlGroup.alpha);

            InteractionPrompt? prompt = new InteractionPrompt("F", "DOCK");
            objectives.SetSpineObjective(new MissionDefinition("hold", new Dictionary<string, string>()),
                new Dictionary<string, System.Func<ObjectiveState>> { ["hold"] = () => new HeldState(() => prompt) },
                phaseProgress: () => new SectorPhaseProgress(-1, 1, 40f, false, HuntReading.Held));
            overlay.HoldOpeningObjective = true;
            overlay.CommLine.Show(new CommMessage("Ellis", Color.white, "Dock when ready."), 5f, .1f);
            yield return null;

            var dock = overlay.ObjectiveStatus.GetComponentInChildren<KeyPrompt>();
            Assert.IsTrue(dock);
            Assert.AreEqual("DOCK", dock.Action);
            Assert.AreEqual(0f, controlGroup.alpha);

            overlay.CommLine.Clear();
            yield return null;
            Assert.IsTrue(dock.gameObject.activeSelf);
            Assert.AreEqual(0f, controlGroup.alpha, "Ending comms cannot bring back a control hint over dock.");

            prompt = null;
            yield return null;
            Assert.IsFalse(dock.gameObject.activeSelf);
            Assert.AreEqual(1f, controlGroup.alpha);
            Assert.AreEqual(1f, chip.GetComponent<CanvasGroup>().alpha);
        }

        private sealed class HeldState : ObjectiveState
        {
            private readonly System.Func<InteractionPrompt?> prompt;

            public HeldState(System.Func<InteractionPrompt?> prompt) => this.prompt = prompt;
            public override ObjectiveType StateType => ObjectiveType.Survive;
            public override bool IsComplete => false;
            public override InteractionPrompt? Prompt => prompt();
            public override void Tick(float deltaTime) { }
        }

        [UnityTest]
        public IEnumerator Arrival_HoldsTheObjectiveAndWaitsBeforeTheFirstChip()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = Open(strafe: 35f, arrivalDelay: .6f);
            Assert.IsTrue(rig.Overlay.HoldOpeningObjective, "The objective waits before HUD power-on.");
            tutorial.Tick();
            Assert.IsTrue(rig.Overlay.HoldOpeningObjective);
            Assert.IsEmpty(Keys());
            Assert.IsEmpty(Lines());
            MoveAway(40f);
            tutorial.Tick();
            Assert.IsFalse(Lines().Any(line => line.Slot == "opening.wrong-way"));
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Lines().Any()), Timeout,
                "the arrival line follows quiet flight");
            Assert.AreEqual("opening.arrival", Lines().Single().Slot);
            CollectionAssert.AreEqual(new[] { "W/S" }, Keys());
            tutorial.End();
            Assert.IsFalse(rig.Overlay.HoldOpeningObjective);
        }

        [UnityTest]
        public IEnumerator KitCheck_TeachesWeaponsBeforeKeystone_AndRevealsAfterAcknowledgement()
        {
            yield return BuildRig();
            yield return BuildHunt();
            learned = TutorialLessons.ThrustHint | TutorialLessons.AimHint | TutorialLessons.StrafeHint;
            var tutorial = Open(strafe: 0f);
            tutorial.Tick();
            CollectionAssert.AreEqual(new[] { "LMB" }, Keys());
            Assert.IsTrue(rig.Overlay.HoldOpeningObjective);
            Assert.AreEqual("opening.kit", Lines().Last().Slot);

            input.Press(mouse.leftButton);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().SequenceEqual(new[] { "RMB" })),
                Timeout, "primary fire brings the secondary chip");
            input.Release(mouse.leftButton);
            input.Press(mouse.rightButton);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().SequenceEqual(new[] { "SPACE" })),
                Timeout, "secondary fire brings the keystone chip");
            input.Release(mouse.rightButton);
            input.Press(keyboard.spaceKey);
            var ackSlot = $"opening.kit-done.{rig.Overlay.KeystoneName.ToLowerInvariant()}";
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Lines().Any(line => line.Slot == ackSlot)),
                Timeout, "the keystone ack follows its use");
            Assert.IsTrue(rig.Overlay.HoldOpeningObjective, "The destination waits for the ack.");
            Assert.IsFalse(Lines().Any(line => line.Slot == "opening.destination"));
            rig.Overlay.CommLine.Show(new CommMessage("Ellis", Color.white, "Acknowledgement"), 1f, .1f);
            Lines().Single(line => line.Slot == ackSlot).Heard(1f);
            tutorial.Tick();
            Assert.IsTrue(rig.Overlay.HoldOpeningObjective, "The acknowledgement must finish speaking.");
            rig.Overlay.CommLine.Clear();
            tutorial.Tick();
            Assert.IsFalse(rig.Overlay.HoldOpeningObjective);
            Assert.AreEqual("opening.destination", Lines().Last().Slot);
        }

        [UnityTest]
        public IEnumerator StrafingEarly_DoesNotEnterTheKitCheckBeforeThrustAndAim()
        {
            yield return BuildRig();
            yield return BuildHunt();
            input.Press(keyboard.dKey);
            var tutorial = Open(strafe: 0f);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial,
                () => learned.HasFlag(TutorialLessons.StrafeHint)), Timeout, "early strafe counts");
            Assert.IsFalse(Lines().Any(line => line.Slot == "opening.kit"));
            Assert.IsTrue(rig.Overlay.HoldOpeningObjective);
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
            var tutorial = Open(strafe: 1000f);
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
        public IEnumerator DockingEarly_ClearsMovementChips_AndDefersRemainingKitChipsToCombat()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = Open(strafe: 35f);
            tutorial.Tick();
            CollectionAssert.AreEqual(new[] { "W/S" }, Keys());
            station.NoteClaim();
            tutorial.Tick();
            yield return null;
            Assert.IsEmpty(Keys());
            Assert.IsFalse(rig.Overlay.HoldOpeningObjective);

            hunt.PickClosed();
            tutorial.Tick();
            Assert.IsEmpty(Keys(), "The pick closing does not start the kit chips before combat.");
            moments.Raise(new CombatStarted(1, "shoal", false));
            tutorial.Tick();
            CollectionAssert.AreEqual(new[] { "LMB" }, Keys());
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
            Assert.IsFalse(rig.Overlay.HoldOpeningObjective);
        }

        [UnityTest]
        public IEnumerator PickClosing_RaisesTheAlarmLineOnce_AndNotBefore()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = Open(strafe: 0f, alarmDelay: .6f);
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
            Assert.IsEmpty(Lines().Where(line => line.Slot == "opening.alarm"), "The alarm line waits.");
            Assert.IsFalse(Lines().Single(line => line.Slot == "opening.arrival").StillDue,
                "The dock drops pre-dock lines.");
            Assert.IsFalse(rig.Overlay.HoldOpeningObjective);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial,
                () => Lines().Count(line => line.Slot == "opening.alarm") == 1), Timeout,
                "the alarm line follows the delay");

            hunt.PickClosed();
            tutorial.Tick();
            Assert.AreEqual(1, Lines().Count(line => line.Slot == "opening.alarm"), "the alarm line is once");
        }

        [UnityTest]
        public IEnumerator WrongWay_IsOnce_AndNeverAfterTheClaim()
        {
            yield return BuildRig();
            yield return BuildHunt();
            learned = MovementAndKitLessons();
            var tutorial = Open(strafe: 1000f, margin: 25f, arrivalDelay: 0f);
            tutorial.Tick();
            Assert.IsFalse(rig.Overlay.HoldOpeningObjective);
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
            learned = MovementAndKitLessons();
            var tutorial = Open(strafe: 1000f);
            tutorial.Tick();
            var line = Lines().Single(line => line.Slot == "opening.destination");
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
            yield return null;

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
            station.PlaceLead(rig.Player.transform.position + GamePlane.Right * OpeningLayout.LeadDistance);
        }

        private IEnumerator BuildHunt()
        {
            feel = ScriptableObject.CreateInstance<HuntFeelProfile>();
            feel.alarmGraceSeconds = 1f;
            hunt = new GameObject("Hunt").AddComponent<SectorHunt>();
            sectorGo = new GameObject("Sector");
            hunt.Configure(feel, null, 0f, holdsForModPick: true);
            var layout = sectorGo.AddComponent<Sector>();
            yield return hunt.Build(new SectorBuildContext(units, objectives, true, layout, default, hero: rig.Player,
                dealt: TestAssets.Dealt(0).Restaged(layout)));
        }

        private FirstSectorTutorial Open(float strafe, float margin = 25f, float strafeDelay = 2.5f,
            float arrivalDelay = 0f, float alarmDelay = 0f)
        {
            var opening = new TutorialFeel
            {
                strafeTravelDistance = strafe,
                strafeDelaySeconds = strafeDelay,
                arrivalQuietSeconds = arrivalDelay,
                alarmLineDelaySeconds = alarmDelay,
                wrongWayMargin = margin,
            };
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

        private static TutorialLessons MovementAndKitLessons() =>
            TutorialLessons.ThrustHint | TutorialLessons.AimHint | TutorialLessons.StrafeHint
            | TutorialLessons.PrimaryHint | TutorialLessons.SecondaryHint | TutorialLessons.KeystoneHint;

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
