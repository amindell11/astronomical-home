#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Cameras;
using Game;
using Game.Moments;
using Game.Moments.Finds;
using Game.Player;
using Game.Runs;
using Loot;
using NUnit.Framework;
using Ships.Command;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Stations;
using Substrate.Services.Locales;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
#if ASTRO_FMOD
using Tests.PlayMode.Audio;
#endif
using Tests.PlayMode.Common.SimulatedInput;
using UI.Audio;
using UI.Recap;
using UI.Screens;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Bootstrap
{
    /// <summary>
    /// A real host on the trial sector: each mod station claim opens the lull pick once with time stopped and
    /// a taken pick raises mod-pick, a lull beacon claim opens none and raises one cache-claimed with its
    /// bonus key, and a headless host claims stations with no pick. The rig is built without its HUD, so
    /// the presenting host needs no graphics device, except in the guided opening, whose alarm waits out the
    /// first dock's pick, tutorial on or off, and whose alarm line comes as the pick closes.
    /// </summary>
    [Category("Bootstrap")]
    [Category("RequiresLfsPng")]
    public class ModStationLullPickPlayModeTests : PlayModeWorldFixture
    {
        private const string RigPrefabPath = "Assets/Prefabs/MiscObjects/PlayerRig.prefab";
        private const string ObserverCamPrefabPath = "Assets/Prefabs/Cameras/Main Camera.prefab";
        private const string LocalePath = "Assets/Prefabs/Locales/IllustratedBlue.prefab";
        private const string RecapFeelPath = "Assets/Settings/UI/RecapFeel.asset";
        private const string GameHostPrefabPath = "Assets/Prefabs/Game/GameHost.prefab";
        private const string LullModsPath = "Assets/Settings/Weapons/Mods/LullMods.asset";
        private const float StepTimeoutSec = 30f;
        private const int SettleFrames = 10;

        private static readonly FieldInfo MomentsField =
            typeof(GameHost).GetField("moments", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly string[] BonusKeys = { "damage", "fire-rate", "shield", BeaconCache.HullKey };
        private static readonly string[] TutorialKeys =
            { "tutorial.prompts", "tutorial.retired", TutorialSetting.LearnedKey };

        private readonly int?[] savedTutorial = new int?[TutorialKeys.Length];
        private readonly PlayModeInputTestFixture input = new();
        private GameObject hostGo;
        private GameObject rigTemplateRoot;
        private PlayerRig rig;
        private string dir;

        public override void SetUp()
        {
            input.Setup();
            base.SetUp();
            dir = Path.Combine(Path.GetTempPath(), "mod-station-host-" + Guid.NewGuid().ToString("N"));
            for (var i = 0; i < TutorialKeys.Length; i++)
            {
                savedTutorial[i] = PlayerPrefs.HasKey(TutorialKeys[i]) ? PlayerPrefs.GetInt(TutorialKeys[i]) : null;
                PlayerPrefs.DeleteKey(TutorialKeys[i]);
            }
        }

        public override void TearDown()
        {
            if (hostGo) hostGo.GetComponent<UnitService>().Clear();
            DestroyTestObject(hostGo);
            DestroyTestObject(rigTemplateRoot);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Time.timeScale = 1f;
            for (var i = 0; i < TutorialKeys.Length; i++)
            {
                if (savedTutorial[i].HasValue) PlayerPrefs.SetInt(TutorialKeys[i], savedTutorial[i].Value);
                else PlayerPrefs.DeleteKey(TutorialKeys[i]);
            }
            PlayerPrefs.Save();
            base.TearDown();
            input.TearDown();
        }

        private static void AssertMenuMix(bool held)
        {
            Assert.AreEqual(held, Substrate.Audio.MenuMix.Held, "the pick holds the menu mix");
#if ASTRO_FMOD
            Tests.PlayMode.Audio.FmodCapture.AssertWorldPlaysOn();
#endif
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator EachModStationClaim_OpensTheLullPickOnce_AndABeaconClaimOpensNone()
        {
            yield return BootToTheTrialSector(presentation: true);
            OpenTheLaterModWindow();
            var stations = StationsPlaced();
            yield return WaitFor(() => stations.Stations.Count == 2 && stations.Stations[1].Body.activeSelf,
                "both mod stations are placed");
            Assert.IsFalse(Card(), "no card before a claim");

            yield return Claim(stations.Stations[0]);
            yield return WaitFor(() => Card(), "the first claim opens the card");
            Assert.AreEqual(0f, Time.timeScale, "the card stops time");
            AssertMenuMix(true);
            Card().Choose(0);
            yield return WaitFor(() => !Card() && Time.timeScale > 0f, "the pick closes the card and time runs on");
            AssertMenuMix(false);
            Assert.AreEqual(1, Moments().OfType<ModPicked>().Count(), "a taken pick raises mod-pick");

            yield return Settle();
            Assert.IsFalse(Card(), "a claimed station opens no second card");

            yield return FlyInto(stations.Stations[1]);
            yield return WaitFor(() => Card(), "the second station's claim opens the card again");
            AssertMenuMix(true);
            Card().Choose(LullPickScreen.Skip);
            yield return WaitFor(() => !Card(), "the second card closes");
            AssertMenuMix(false);
            Assert.AreEqual(1, Moments().OfType<ModPicked>().Count(), "a skip raises no mod-pick");

            yield return FlyInto(stations.Stations[0]);
            Assert.IsFalse(Card(), "flying back into a spent station opens nothing");
            Assert.AreEqual(2, stations.Claims);

            var spine = hostGo.GetComponent<GameHost>().ActiveSector.Module<PhaseSpineModule>();
            typeof(PhaseSpineModule).GetProperty(nameof(PhaseSpineModule.BeaconClaimed))
                .SetValue(spine, true);
            yield return Settle();
            Assert.IsFalse(Card(), "a lull beacon claim no longer opens the card");
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator EachCacheClaim_RaisesOneCacheClaimed_WithItsBonusKey()
        {
            yield return BootToTheTrialSector(presentation: true);
            var host = hostGo.GetComponent<GameHost>();
            var spine = host.ActiveSector.Module<PhaseSpineModule>();
            var cache = host.ActiveSector.Module<BeaconCache>();

            yield return ClaimBeacon(spine);
            var first = Moments().OfType<CacheClaimed>().ToList();
            Assert.AreEqual(1, first.Count, "one claim raises one cache-claimed");
            Assert.AreEqual(cache.LastBonus, first[0].Bonus, "the moment carries the rolled bonus");
            Assert.AreEqual(1, first[0].Sector);

            yield return ClaimBeacon(spine);
            var both = Moments().OfType<CacheClaimed>().ToList();
            Assert.AreEqual(2, both.Count, "a second claim in the sector raises a second");
            Assert.AreEqual(cache.LastBonus, both[1].Bonus);
            foreach (var moment in both)
                CollectionAssert.Contains(BonusKeys, moment.Bonus);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator AHeadlessHost_ClaimsAModStation_WithNoCard()
        {
            yield return BootToTheTrialSector(presentation: false);
            var stations = StationsPlaced();
            yield return WaitFor(() => stations.Stations.Count > 0 && stations.Stations[0].Body.activeSelf,
                "the mod stations are placed");

            yield return FlyInto(stations.Stations[0]);
            yield return WaitFor(() => stations.Claims == 1, "the headless player claims the station");
            Assert.IsFalse(stations.AwaitingDockConfirm);
            Assert.IsFalse(Card(), "headless runs never open the card");
            Assert.AreEqual(1f, Time.timeScale, "headless runs never stop time");
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator ATakenPickAndASkippedPick_AreBothRecorded()
        {
            yield return BootToTheTrialSector(presentation: true);
            OpenTheLaterModWindow();
            var stations = StationsPlaced();
            yield return WaitFor(() => stations.Stations.Count == 2 && stations.Stations[1].Body.activeSelf,
                "both mod stations are placed");

            yield return Claim(stations.Stations[0]);
            yield return WaitFor(() => Card(), "the first claim opens the card");
            Card().Choose(0);
            yield return WaitFor(() => !Card(), "the taken pick closes");
            var taken = rig.Mods.PickedNames().Single();

            yield return FlyInto(stations.Stations[1]);
            yield return WaitFor(() => Card(), "the second claim opens the card");
            Card().Choose(LullPickScreen.Skip);
            yield return WaitFor(() => !Card(), "the skipped pick closes");

            TestDamage.Kill(rig.Player);
            var recordPath = Path.Combine(dir, "run-records.jsonl");
            yield return WaitFor(() => File.Exists(recordPath), "the death appends the run");
            var record = JsonUtility.FromJson<RunRecord>(File.ReadAllLines(recordPath)[0]);
            Assert.AreEqual(2, record.picks.Count, "each opened pick is a row");
            Assert.AreEqual(RunRecord.PickMod, record.picks[0].kind);
            Assert.AreEqual(1, record.picks[0].sector);
            Assert.AreEqual(taken, record.picks[0].taken);
            CollectionAssert.Contains(record.picks[0].offered, taken);
            Assert.AreEqual(RunRecord.PickMod, record.picks[1].kind);
            Assert.AreEqual(string.Empty, record.picks[1].taken);
            Assert.IsNotEmpty(record.picks[1].offered);
            CollectionAssert.AreEqual(new[] { taken }, record.mods);
        }

        [UnityTest]
        [Timeout(180000)]
        [Category("RequiresGraphics")]
        public IEnumerator OpeningSector_SoundsTheAlarmWhenTheFirstPickCloses([Values(true, false)] bool tutorialOn)
        {
            TutorialSetting.Set(tutorialOn);
            yield return BootToTheTrialSector(presentation: true, guided: true);
            var hunt = hostGo.GetComponent<GameHost>().ActiveSector.Module<PhaseSpineModule>().Hunt;
            Assert.IsTrue(hunt.WaitsForPick, "test premise: Shoal's hunt holds for the mod pick");
            var comm = rig.Overlay.CommLine;
            var alarmLines = 0;
            var alarmedAtLine = false;
            var commPausedAtLine = true;
            ((RunMomentStream)MomentsField.GetValue(hostGo.GetComponent<GameHost>())).Raised += moment =>
            {
                if (moment is not OpeningLine { Slot: "opening.alarm" }) return;
                alarmLines++;
                alarmedAtLine = hunt.Alarmed;
                commPausedAtLine = comm.Paused;
            };
            var stations = StationsPlaced();
            yield return WaitFor(() => stations.Stations.Count > 0 && stations.Stations[0].Body.activeSelf,
                "the lead station is placed");

            yield return FlyInto(stations.Stations[0]);
            yield return WaitFor(() => stations.AwaitingDockConfirm, "the lead station awaits F");
            Assert.AreEqual(0, stations.Claims, "Entering the ring does not claim the station.");
            Assert.IsFalse(Card());
            Assert.IsFalse(Moments().Any(moment => moment.Slot == StationArrived.ModSlot));
            var prompt = hostGo.GetComponent<Substrate.Services.Objectives.ObjectiveService>().SpineTracker.CurrentPrompt;
            Assert.AreEqual("F", prompt?.Key);
            Assert.AreEqual("DOCK", prompt?.Action);
            Assert.IsFalse(rig.Overlay.HoldOpeningObjective, "Being in the ring reveals the objective.");
            if (tutorialOn)
            {
                yield return WaitFor(() => Moments().Any(moment => moment.Slot == "opening.dock"),
                    "lingering in the ring brings the dock reminder");
                Assert.AreEqual(0, stations.Claims);
            }
            var keyboard = InputSystem.AddDevice<Keyboard>();
            input.Press(keyboard.fKey);
            yield return WaitFor(() => Card(), "F docks and opens the pick");
            input.Release(keyboard.fKey);
            Assert.AreEqual(1, stations.Claims);
            Assert.AreEqual(1, Moments().Count(moment => moment.Slot == StationArrived.ModSlot));
            yield return Settle();
            Assert.IsFalse(hunt.Alarmed, "the alarm waits out the pick");
            Assert.AreEqual(0, alarmLines);

            Card().Choose(tutorialOn ? 0 : LullPickScreen.Skip);
            yield return WaitFor(() => hunt.Alarmed, "closing the pick, taken or skipped, sounds the alarm");
            Assert.Greater(Time.timeScale, 0f, "the pick has given the clock back");
            Assert.AreEqual(0, alarmLines, "the alarm line waits after the banner");
            if (!tutorialOn)
            {
                yield return new WaitForSeconds(2.5f);
                Assert.AreEqual(0, alarmLines, "the alarm line is the tutorial's alone");
                yield break;
            }
            yield return WaitFor(() => alarmLines == 1, "the alarm line follows the delay");
            Assert.IsTrue(alarmedAtLine, "the alarm line comes with the alarm");
            Assert.IsFalse(commPausedAtLine, "the alarm line comes after the pick screen gives the comm line back");
        }

#if ASTRO_FMOD
        private const string ThrusterEvent = "event:/Ships/Thruster";
        private const string EngineEvent = "event:/Ships/Engine";

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator LullPick_ReleasesHeldThrusters_AndTheWorldPlaysOn()
        {
            yield return BootToTheTrialSector(presentation: true);
            OpenTheLaterModWindow();
            var stations = StationsPlaced();
            yield return WaitFor(() => stations.Stations.Count == 2 && stations.Stations[1].Body.activeSelf, "both mod stations are placed");
            var keyboard = InputSystem.AddDevice<Keyboard>();
            input.Press(keyboard.dKey);
            InputSystem.Update();
            yield return FmodCapture.Phase("before-pick", 0.3f);
            Assert.That(FmodCapture.Instances(ThrusterEvent), Is.Positive, "held strafe holds thruster instances");
            Assert.That(FmodCapture.Sounding(EngineEvent), Is.Positive, "the engine sounds");
            yield return FmodCapture.Phase("before-pick-hold", 1.7f);
            yield return Claim(stations.Stations[0]);
            yield return WaitFor(() => Card(), "the claim opens the card");
            yield return FmodCapture.Phase("pick", 3f);
            AssertMenuMix(true);
            Assert.AreEqual(0, FmodCapture.Instances(ThrusterEvent), "the menu releases every thruster");
            Assert.That(FmodCapture.Sounding(EngineEvent), Is.Positive, "ongoing world audio plays on through the pick");
            Card().Choose(0);
            yield return WaitFor(() => !Card() && Time.timeScale > 0f, "the pick closes the card and time runs on");
            yield return FmodCapture.Phase("after-pick", 0.3f);
            AssertMenuMix(false);
            Assert.That(FmodCapture.Instances(ThrusterEvent), Is.Positive, "the still-held strafe restarts the thrusters");
            yield return FmodCapture.Phase("after-pick-hold", 1.7f);
            input.Release(keyboard.dKey);
            InputSystem.Update();
        }
#endif

        private IEnumerator BootToTheTrialSector(bool presentation, bool guided = false)
        {
            var dealt = TestAssets.Dealt(0);
            hostGo = new GameObject("TestHost");
            hostGo.SetActive(false);
            var host = hostGo.AddComponent<GameHost>();
            ComponentUtility.CopyComponent(AssetDatabase.LoadAssetAtPath<UIScreenAudio>(GameHostPrefabPath));
            ComponentUtility.PasteComponentAsNew(hostGo);
            host.sessionProfile = new SessionProfile { run = TestAssets.TrialRun(), presentation = presentation };
            host.stagedDeal = TestAssets.StagedEveryRun(new[]
            {
                SectorRun.Stage(dealt.Layout, dealt.Position, AssetDatabase.LoadAssetAtPath<LocaleSky>(LocalePath))
            });
            host.playerRig = guided ? AssetDatabase.LoadAssetAtPath<PlayerRig>(RigPrefabPath) : HudlessRig();
            host.teachFirstSector = guided;
            host.observerCamPrefab = AssetDatabase.LoadAssetAtPath<ObserverCam>(ObserverCamPrefabPath);
            host.recapFeel = AssetDatabase.LoadAssetAtPath<RecapFeelProfile>(RecapFeelPath);
            host.lullMods = AssetDatabase.LoadAssetAtPath<LullModPool>(LullModsPath);
            host.runRecordPath = Path.Combine(dir, "run-records.jsonl");
            host.buildIdentity = (out BuildIdentity identity, out string failure) =>
            {
                identity = new BuildIdentity { commit = "test-commit" };
                failure = null;
                return true;
            };
            hostGo.SetActive(true);

            yield return WaitFor(() =>
            {
                rig = hostGo.GetComponentInChildren<PlayerRig>();
                return rig && rig.Tally.SecondsSurvived > 0f && host.ActiveSector;
            }, "the host started a run in the trial sector");
        }

        // Under an inactive root, so the template never wakes; with no overlay the rig builds no HUD cameras.
        private PlayerRig HudlessRig()
        {
            rigTemplateRoot = new GameObject("RigTemplate");
            rigTemplateRoot.SetActive(false);
            var template = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PlayerRig>(RigPrefabPath),
                rigTemplateRoot.transform);
            using var serialized = new SerializedObject(template);
            serialized.FindProperty("overlayPrefab").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return template;
        }

        // The cache rolls on the claim's rising edge, so each call drops the claim first.
        private static IEnumerator ClaimBeacon(PhaseSpineModule spine)
        {
            var claimed = typeof(PhaseSpineModule).GetProperty(nameof(PhaseSpineModule.BeaconClaimed));
            claimed.SetValue(spine, false);
            yield return Settle();
            claimed.SetValue(spine, true);
            yield return Settle();
        }

        private IReadOnlyList<IRunMoment> Moments() =>
            ((RunMomentStream)MomentsField.GetValue(hostGo.GetComponent<GameHost>())).Moments;

        private ModStation StationsPlaced() => hostGo.GetComponent<GameHost>().ActiveSector.Module<ModStation>();

        private void OpenTheLaterModWindow()
        {
            var director = hostGo.GetComponent<GameHost>().ActiveSector.Spawners.OfType<WaveDirector>().Single();
            director.BeginSchedule(0f);
            var elapsed = 0f;
            while (!director.Phase.InLull || (director.Phase.Index < 2 && !director.Phase.Closing))
            {
                Assert.IsFalse(director.Phase.Done, "The trial row must offer a later mod window.");
                elapsed += director.Phase.SecondsLeft;
                director.Advance(elapsed);
            }
            director.BeginSchedule(Time.time - elapsed);
            director.Advance(Time.time);
        }

        private LullPickScreen Card() => hostGo.GetComponentInChildren<LullPickScreen>();

        private IEnumerator Claim(ModStation.Station station)
        {
            yield return FlyInto(station);
            if (StationsPlaced().AwaitingDockConfirm)
                ((IJumpDrive)rig.Player).RequestJump();
        }

        private IEnumerator FlyInto(ModStation.Station station)
        {
            var player = rig.Player;
            player.transform.position = station.Position;
            player.Body.position = station.Position;
            player.Body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return Settle();
        }

        private static IEnumerator Settle()
        {
            for (var i = 0; i < SettleFrames; i++) yield return null;
        }

        private static IEnumerator WaitFor(Func<bool> condition, string what) =>
            AsyncAssert.WaitUntil(condition, StepTimeoutSec, what);
    }
}
#endif
