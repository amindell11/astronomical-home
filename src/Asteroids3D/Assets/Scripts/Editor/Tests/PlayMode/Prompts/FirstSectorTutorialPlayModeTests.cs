#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using AI;
using Cameras;
using Combat.Weapons;
using Game;
using Game.Tutorial;
using NUnit.Framework;
using Ships;
using Ships.Loadout;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UI.Comms;
using UI.Prompts;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Prompts
{
    /// <summary>The guided first sector on a built rig: the goal card and movement lines at once, the goal card reading until the held hunt resumes, the sight-cone card once when the patrol comes into view, the prompt steps and the waves card; and the opening hold, which keeps the wide view and, with the tutorial on, the hunt until the first movement input.</summary>
    [Category("UI")]
    public class FirstSectorTutorialPlayModeTests : PlayModeWorldFixture
    {
        private const string RigPrefabPath = "Assets/Prefabs/MiscObjects/PlayerRig.prefab";
        private const string PatrolPilotPath = "Assets/Prefabs/Pilots/AggressorPilot.prefab";
        private const string PatrolKitPath = "Assets/Prefabs/Weapons/Lasers.prefab";
        private const string SightWedgePath = "Assets/Visuals/Ui/Minimap/UI_Minimap_Enemy.mat";
        private const float SearchSeconds = .5f;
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

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            input = new PlayModeInputTestFixture();
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        [TearDown]
        public override void TearDown()
        {
            if (rig) rig.Teardown();
            if (units) units.Clear();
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
        [Category("RequiresGraphics")]
        public IEnumerator Tutorial_OpensOnTheGoalAndMovement_ThenWeapons_ThenTheWavesCardAtTheAlarm()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = NewTutorial(promptStepSeconds: 60f);
            yield return null;
            CollectionAssert.AreEqual(new[] { "W/S", "A/D", "MOUSE" }, Keys(), "the sector opens on the movement lines alone");
            CollectionAssert.AreEqual(new[] { FirstSectorTutorial.GoalText }, Cards(), "the goal card shows with them");
            Assert.IsNull(observer.ManualCenter, "no camera shot runs");

            input.Set(mouse.position, new Vector2(300f, 300f));
            yield return null;
            yield return null;
            input.Press(keyboard.wKey);
            input.Press(keyboard.dKey);
            input.Set(mouse.position, new Vector2(500f, 300f));
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Contains("SPACE")), Timeout,
                "using every movement key brings up the weapon and keystone lines");
            CollectionAssert.DoesNotContain(Keys(), "W/S", "the movement lines have gone");

            input.Release(keyboard.wKey);
            input.Release(keyboard.dKey);
            input.Press(keyboard.spaceKey);
            input.Press(mouse.leftButton);
            // Two presses on one device in one frame queue two full states, and the second drops the first button.
            yield return null;
            input.Press(mouse.rightButton);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Length == 0), Timeout,
                "using every weapon key clears the weapon lines");
            Assert.IsTrue(hunt.Held, "nothing here resumes the hunt");
            Assert.AreEqual(SearchSeconds, hunt.SearchSecondsLeft, 1e-3f, "the search clock waits full");

            hunt.Resume();
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Cards().Contains(FirstSectorTutorial.WavesText)),
                Timeout, "the first alarm shows the waves card");
            Assert.IsTrue(tutorial.CardsDone, "the alarm ends the tutorial's cards");

            tutorial.End();
            yield return AsyncAssert.WaitUntil(() => Cards().Length == 0, Timeout, "ending the sector clears the cards");
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator Tutorial_StepTimesOut_MovesOnWithoutInput()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = NewTutorial(promptStepSeconds: .5f);
            yield return null;

            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Contains("SPACE")), Timeout,
                "a prompt step times out onto the weapon lines");
            CollectionAssert.DoesNotContain(Keys(), "W/S", "the movement lines have gone");
            CollectionAssert.DoesNotContain(Keys(), "A/D", "the movement lines have gone");
            CollectionAssert.DoesNotContain(Keys(), "MOUSE", "the movement lines have gone");

            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Length == 0), Timeout,
                "the weapon step times out too");
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator Tutorial_StepClockPausesWhileTheCompanionSpeaks()
        {
            yield return BuildRig();
            yield return BuildHunt();
            var tutorial = NewTutorial(promptStepSeconds: .5f);
            yield return null;
            rig.Overlay.CommLine.Show(new CommMessage("Companion", Color.white, "Hold still."), 2f, .4f);

            var spokeUntil = Time.unscaledTime + 1f;
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Time.unscaledTime >= spokeUntil), Timeout,
                "a second passes while the companion speaks");
            CollectionAssert.AreEqual(new[] { "W/S", "A/D", "MOUSE" }, Keys(),
                "the movement lines stay while the companion speaks");

            rig.Overlay.CommLine.Clear();
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Contains("SPACE")), Timeout,
                "the step clock runs once the companion stops");
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator GoalCard_ReadsUntilTheHuntResumes_ThenTheSightConeCardShowsOnce_WhenThePatrolComesIntoView()
        {
            yield return BuildRig();
            yield return BuildHunt(patrols: 1, searchSeconds: 60f);
            var tutorial = NewTutorial(promptStepSeconds: 60f, patrolCardSeconds: .4f);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => hunt.Spawned.Count == 1), Timeout,
                "the hunt spawns its patrol out of view");
            var patrol = hunt.Spawned[0];

            var heldUntil = Time.unscaledTime + .5f;
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Time.unscaledTime >= heldUntil), Timeout,
                "time passes while the hunt is held");
            CollectionAssert.AreEqual(new[] { FirstSectorTutorial.GoalText }, Cards(), "the goal card reads while the hunt is held");

            hunt.Resume();
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Cards().Length == 0), Timeout,
                "the resumed hunt clears the goal card");
            for (var i = 0; i < 5; i++)
            {
                tutorial.Tick();
                yield return null;
            }
            CollectionAssert.IsEmpty(Cards(), "an unseen patrol gets no card");

            MoveShip(patrol, rig.Player.transform.position + GamePlane.Right * 8f);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Cards().Contains(FirstSectorTutorial.IntroText)),
                Timeout, "the patrol coming into view shows the sight-cone card");
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => tutorial.CardsDone && Cards().Length == 0),
                Timeout, "the card reads its time and the cards are done");

            MoveShip(patrol, rig.Player.transform.position + GamePlane.Right * 900f);
            for (var i = 0; i < 3; i++)
            {
                tutorial.Tick();
                yield return null;
            }
            MoveShip(patrol, rig.Player.transform.position + GamePlane.Right * 8f);
            for (var i = 0; i < 5; i++)
            {
                tutorial.Tick();
                yield return null;
            }
            CollectionAssert.IsEmpty(Cards(), "the sight-cone card shows once");
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator OpeningHold_KeepsTheHuntAndTheWideView_UntilTheFirstMovementInput_ThenNarrowsBack()
        {
            yield return BuildRig();
            yield return BuildHunt(held: false);
            var rest = observer.BaseZoom;
            var hold = new OpeningHold(rig.FlightInput, observer, rest * 3f, hunt);
            Assert.IsTrue(hunt.Held, "with the tutorial on, the hold holds the hunt");
            yield return AsyncAssert.WaitUntil(() => Ticked(hold, () => observer.Cam.orthographicSize > rest * 2.95f),
                Timeout, "the view widens");

            input.Set(mouse.position, new Vector2(300f, 300f));
            yield return null;
            input.Set(mouse.position, new Vector2(600f, 300f));
            yield return null;
            hold.Tick();
            Assert.IsTrue(hold.Holding && hunt.Held, "aiming is no movement");

            input.Press(keyboard.wKey);
            yield return AsyncAssert.WaitUntil(() => Ticked(hold, () => !hold.Holding), Timeout,
                "the first thrust releases the hold");
            Assert.IsFalse(hunt.Held, "the hunt resumes with the first movement");
            Assert.IsNull(observer.ManualZoom, "the wide view lets go");
            var wide = observer.Cam.orthographicSize;
            yield return AsyncAssert.WaitUntil(() => observer.Cam.orthographicSize < wide - .5f, Timeout,
                "the view narrows");
            var easing = Time.unscaledTime + .25f;
            while (Time.unscaledTime < easing) yield return null;
            Assert.Greater(observer.Cam.orthographicSize, rest * 2f,
                "a quarter second on it is still easing back over the flight camera's narrow time, not snapping");
            input.Release(keyboard.wKey);
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator OpeningHold_WithTheTutorialOff_WidensTheViewAndLeavesTheHuntRunning()
        {
            yield return BuildRig();
            yield return BuildHunt(held: false);
            var wide = observer.BaseZoom * 3f;
            var hold = new OpeningHold(rig.FlightInput, observer, wide, null);
            Assert.IsFalse(hunt.Held, "without the tutorial nothing holds the hunt");
            Assert.AreEqual(wide, observer.ManualZoom);

            input.Press(keyboard.sKey);
            yield return AsyncAssert.WaitUntil(() => Ticked(hold, () => !hold.Holding), Timeout,
                "the first movement releases the view");
            Assert.IsNull(observer.ManualZoom);
            input.Release(keyboard.sKey);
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
            // A built rig parks its ship inactive, and an inactive ship's flight controls read nothing.
            rig.Player.gameObject.SetActive(true);
        }

        // Its patrols spawn far out and are blind, so only the test moves them into view.
        private IEnumerator BuildHunt(int patrols = 0, bool held = true, float searchSeconds = SearchSeconds)
        {
            feel = ScriptableObject.CreateInstance<HuntFeelProfile>();
            feel.alarmGraceSeconds = 1f;
            feel.sightRadius = 0f;
            feel.closeSightRadius = 0f;
            hunt = new GameObject("Hunt").AddComponent<SectorHunt>();
            sectorGo = new GameObject("Sector");
            if (patrols == 0)
                hunt.Configure(feel, null, 0f);
            else
                hunt.Configure(feel, NewFaction(), 900f, TestAssets.Load<Material>(SightWedgePath));
            yield return hunt.Build(new SectorBuildContext(units, objectives, true, sectorGo.AddComponent<Sector>(),
                default, hero: rig.Player, sectorIndex: 0,
                row: new SectorEntry { searchSeconds = searchSeconds, patrols = patrols }));
            if (held) hunt.Hold();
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

        private FirstSectorTutorial NewTutorial(float promptStepSeconds, float patrolCardSeconds = 30f) =>
            new(rig.Overlay, hunt, observer.Cam, goalCardSeconds: 0f, patrolCardSeconds, wavesCardSeconds: 30f,
                promptStepSeconds);

        private static bool Step(FirstSectorTutorial tutorial, System.Func<bool> until)
        {
            tutorial.Tick();
            return until();
        }

        private static bool Ticked(OpeningHold hold, System.Func<bool> until)
        {
            hold.Tick();
            return until();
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

        private string[] Cards() =>
            rig.Overlay.GetComponentsInChildren<TutorialCard>(true).Select(card => card.Message).ToArray();
    }
}
#endif
