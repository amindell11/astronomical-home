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
    /// <summary>The guided first sector on a built rig: the goal card and movement lines at once, the held hunt resuming at the first thrust or strafe and not on aim, the goal card reading until then, the sight-cone card once when the patrol comes into view, the prompt steps and the waves card.</summary>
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
            input.Set(mouse.position, new Vector2(500f, 300f));
            for (var i = 0; i < 5; i++)
            {
                tutorial.Tick();
                yield return null;
            }
            Assert.AreEqual(HuntHold.Patrols, hunt.Holding, "aiming is no movement, so the hunt stays held");
            Assert.AreEqual(SearchSeconds, hunt.SearchSecondsLeft, 1e-3f, "the search clock waits full");

            input.Press(keyboard.wKey);
            input.Press(keyboard.dKey);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Contains("SPACE")), Timeout,
                "using every movement key brings up the weapon and keystone lines");
            CollectionAssert.DoesNotContain(Keys(), "W/S", "the movement lines have gone");
            Assert.AreEqual(HuntHold.None, hunt.Holding, "the first thrust resumes the hunt");

            input.Release(keyboard.wKey);
            input.Release(keyboard.dKey);
            input.Press(keyboard.spaceKey);
            input.Press(mouse.leftButton);
            // Two presses on one device in one frame queue two full states, and the second drops the first button.
            yield return null;
            input.Press(mouse.rightButton);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Keys().Length == 0), Timeout,
                "using every weapon key clears the weapon lines");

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
        public IEnumerator GoalCard_ReadsUntilTheFirstMovement_ThenTheSightConeCardShowsOnce_WhenThePatrolComesIntoView()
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

            input.Press(keyboard.dKey);
            yield return AsyncAssert.WaitUntil(() => Step(tutorial, () => Cards().Length == 0), Timeout,
                "the first strafe resumes the hunt and clears the goal card");
            input.Release(keyboard.dKey);
            Assert.AreEqual(HuntHold.None, hunt.Holding);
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
        private IEnumerator BuildHunt(int patrols = 0, float searchSeconds = SearchSeconds)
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
            hunt.Hold();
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
            new(rig.Overlay, rig.FlightInput, hunt, observer.Cam, goalCardSeconds: 0f, patrolCardSeconds, wavesCardSeconds: 30f,
                promptStepSeconds);

        private static bool Step(FirstSectorTutorial tutorial, System.Func<bool> until)
        {
            tutorial.Tick();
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
