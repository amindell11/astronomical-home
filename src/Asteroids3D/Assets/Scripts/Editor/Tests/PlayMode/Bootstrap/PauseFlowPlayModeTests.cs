#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Cameras;
using Game;
using Game.Player;
using Game.Runs;
using Loot;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Services.Locales;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.Locales;
using Tests.PlayMode.Common.SimulatedInput;
#if ASTRO_FMOD
using Tests.PlayMode.Audio;
#endif
using UI.Audio;
using UI.Hangar.Displays;
using UI.Hangar.Hardware;
using Ships.Command;
using UI.Recap;
using UI.Screens;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Tests.PlayMode.Bootstrap
{
    /// <summary>
    /// A presenting host over two sectors, opened from the title with a HUD-less rig: pause holds the
    /// flight, quit run returns to title with an abandoned record, playtest feedback saves before
    /// the run ends, and pause stays out of the recap.
    /// </summary>
    [Category("Bootstrap")]
    public class PauseFlowPlayModeTests : PlayModeWorldFixture
    {
        private const string RigPrefabPath = "Assets/Prefabs/MiscObjects/PlayerRig.prefab";
        private const string GameHostPrefabPath = "Assets/Prefabs/Game/GameHost.prefab";
        private const string ObserverCamPrefabPath = "Assets/Prefabs/Cameras/Main Camera.prefab";
        private const string LocalePath = "Assets/Prefabs/Locales/IllustratedBlue.prefab";
        private const string LullModsPath = "Assets/Settings/Weapons/Mods/LullMods.asset";
        private const string RecapFeelPath = "Assets/Settings/UI/RecapFeel.asset";
        private const float StepTimeoutSec = 30f;

        private readonly PlayModeInputTestFixture input = new();
        private GameObject hostGo;
        private GameHost host;
        private GameObject[] templates;
        private GameObject rigTemplateRoot;
        private PlayerRig rig;
        private Keyboard keyboard;
        private string dir;
        private string recordPath;
        private LightingSnapshot bootLighting;
        private bool assistHad;
        private int assistStored;
        private int? tutorialStored;
        private int? learnedStored;
        private bool hadUnlockAll;
        private bool unlockAllPref;
        private SectorRun orderRun;
        private GameObject orderLocales;

        public override void SetUp()
        {
            hadUnlockAll = EditorPrefs.HasKey(ShipUnlocks.UnlockAllPref);
            unlockAllPref = EditorPrefs.GetBool(ShipUnlocks.UnlockAllPref, false);
            EditorPrefs.SetBool(ShipUnlocks.UnlockAllPref, false);
            assistHad = PlayerPrefs.HasKey("flight.assist");
            if (assistHad) assistStored = PlayerPrefs.GetInt("flight.assist");
            tutorialStored = PlayerPrefs.HasKey("tutorial.prompts") ? PlayerPrefs.GetInt("tutorial.prompts") : null;
            learnedStored = PlayerPrefs.HasKey(TutorialSetting.LearnedKey) ? PlayerPrefs.GetInt(TutorialSetting.LearnedKey) : null;
            input.Setup();
            base.SetUp();
            bootLighting = LightingSnapshot.Capture();
            dir = Path.Combine(Path.GetTempPath(), "pause-flow-" + Guid.NewGuid().ToString("N"));
            recordPath = Path.Combine(dir, "run-records.jsonl");
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        public override void TearDown()
        {
            if (hadUnlockAll) EditorPrefs.SetBool(ShipUnlocks.UnlockAllPref, unlockAllPref);
            else EditorPrefs.DeleteKey(ShipUnlocks.UnlockAllPref);
            if (assistHad) PlayerPrefs.SetInt("flight.assist", assistStored);
            else PlayerPrefs.DeleteKey("flight.assist");
            if (tutorialStored.HasValue) PlayerPrefs.SetInt("tutorial.prompts", tutorialStored.Value);
            else PlayerPrefs.DeleteKey("tutorial.prompts");
            if (learnedStored.HasValue) PlayerPrefs.SetInt(TutorialSetting.LearnedKey, learnedStored.Value);
            else PlayerPrefs.DeleteKey(TutorialSetting.LearnedKey);
            PlayerPrefs.Save();
            if (hostGo) hostGo.GetComponent<UnitService>().Clear();
            DestroyTestObject(hostGo);
            if (orderRun) UnityEngine.Object.DestroyImmediate(orderRun);
            DestroyTestObject(orderLocales);
            if (templates != null)
                foreach (var template in templates) DestroyTestObject(template);
            DestroyTestObject(rigTemplateRoot);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            bootLighting.Restore();
            Time.timeScale = 1f;
            base.TearDown();
            input.TearDown();
        }

        [UnityTest]
        public IEnumerator Escape_PausesFlight_AndResumeRestoresIt()
        {
            yield return BootToFlight();
            var sector = host.ActiveSector;
            Assert.IsTrue(rig.Player.Flight.enabled, "flight starts under the player's control");

            TapEscape();
            yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "escape opens pause");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsFalse(rig.Player.Flight.enabled);
            AssertMenuMix(true);

            var pause = hostGo.GetComponentInChildren<PauseScreen>();
            Assert.IsNull(pause.transform.Find("LeaveFeedback"), "regular builds do not offer feedback");
            TapKey(keyboard.fKey);
            yield return null;
            Assert.IsFalse(hostGo.GetComponentInChildren<RunFeedbackScreen>());
            Assert.IsFalse(pause.Choice.HasValue);

            pause.transform.Find("Resume").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => !hostGo.GetComponentInChildren<PauseScreen>(), "resume closes pause");
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(rig.Player.Flight.enabled);
            Assert.AreSame(sector, host.ActiveSector);
            AssertMenuMix(false);

            yield return null;
            TapEscape();
            yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "escape reopens pause");
            AssertMenuMix(true);
            hostGo.GetComponentInChildren<PauseScreen>().transform.Find("Resume").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => !hostGo.GetComponentInChildren<PauseScreen>(), "resume closes the second pause");
            Assert.AreEqual(1f, Time.timeScale);
            AssertMenuMix(false);
        }

#if ASTRO_FMOD
        private const string ThrusterEvent = "event:/Ships/Thruster";
        private const string EngineEvent = "event:/Ships/Engine";

        [UnityTest]
        public IEnumerator Pause_ReleasesHeldThrusters_AndTheWorldPlaysOn()
        {
            yield return BootToFlight();
            input.Press(keyboard.dKey);
            InputSystem.Update();
            yield return FmodCapture.Phase("before-pause", 0.3f);
            Assert.That(FmodCapture.Sounding(ThrusterEvent), Is.Positive, "held strafe sounds the thrusters");
            Assert.That(FmodCapture.Sounding(EngineEvent), Is.Positive, "the engine sounds");
            yield return FmodCapture.Phase("before-pause-hold", 1.7f);
            Assert.That(FmodCapture.Sounding(ThrusterEvent), Is.Positive, "the held strafe still sounds two seconds in");
            TapEscape();
            yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "escape opens pause");
            yield return FmodCapture.Phase("pause", 3f);
            AssertMenuMix(true);
            Assert.AreEqual(0, FmodCapture.Instances(ThrusterEvent), "the menu releases every thruster");
            Assert.That(FmodCapture.Sounding(EngineEvent), Is.Positive, "ongoing world audio plays on through pause");
            hostGo.GetComponentInChildren<PauseScreen>().transform.Find("Resume").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => !hostGo.GetComponentInChildren<PauseScreen>(), "resume closes pause");
            yield return FmodCapture.Phase("after-pause", 0.3f);
            AssertMenuMix(false);
            Assert.That(FmodCapture.Sounding(ThrusterEvent), Is.Positive, "the still-held strafe restarts the thrusters");
            yield return FmodCapture.Phase("after-pause-hold", 1.7f);
            input.Release(keyboard.dKey);
            InputSystem.Update();
        }
#endif

        [UnityTest]
        public IEnumerator PlaytestPauseFeedback_SavesImmediately_AndReturnsToPause()
        {
            yield return BootToFlight(playtest: true);
            var sector = host.ActiveSector;
            var feedbackPath = new RunRecordStore(recordPath).FeedbackPath;

            TapEscape();
            yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "escape opens pause");
            var pause = hostGo.GetComponentInChildren<PauseScreen>();
            Assert.AreEqual("LEAVE FEEDBACK", pause.transform.Find("LeaveFeedback/Option").GetComponent<Text>().text);

            TapKey(keyboard.fKey);
            yield return WaitFor(FeedbackReplacesPause, "feedback replaces pause");
            var feedback = hostGo.GetComponentInChildren<RunFeedbackScreen>();
            Assert.AreEqual("HOW IS THE RUN FEELING? WHAT FEELS OFF?",
                feedback.transform.Find("Panel/Feedback/Body/Prompt").GetComponent<Text>().text);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsFalse(rig.Player.Flight.enabled);
            AssertMenuMix(true);

            TapKey(keyboard.sKey);
            TapKey(keyboard.qKey);
            yield return null;
            Assert.IsTrue(feedback && !hostGo.GetComponentInChildren<SettingsScreen>());

            feedback.transform.Find("Panel/Feedback/Body/Field").GetComponent<InputField>().text = "  shields felt slow  ";
            var beforeSave = DateTime.UtcNow.AddSeconds(-1);
            feedback.transform.Find("Panel/Save").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(PauseReplacesFeedback, "saving returns to pause");

            Assert.IsFalse(File.Exists(recordPath), "the run is still in progress");
            var notes = File.ReadAllLines(feedbackPath);
            Assert.AreEqual(1, notes.Length);
            var note = JsonUtility.FromJson<RunFeedback>(notes[0]);
            Assert.AreEqual(RunFeedback.SchemaId, note.schema);
            Assert.AreEqual("shields felt slow", note.note);
            Assert.AreEqual("in-progress", note.outcome);
            Assert.AreEqual(string.Empty, note.runEndedUtc);
            Assert.AreEqual("Sector 1", note.sector);
            Assert.AreEqual("test-commit", note.buildIdentity.commit);
            Assert.IsTrue(note.buildIdentity.playtest);
            var writtenAt = DateTime.ParseExact(note.writtenUtc, RunRecord.EndedUtcFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
            Assert.That(writtenAt, Is.InRange(beforeSave, DateTime.UtcNow));

            OpenPauseFeedback();
            yield return WaitFor(FeedbackReplacesPause, "feedback can be reopened");
            feedback = hostGo.GetComponentInChildren<RunFeedbackScreen>();
            feedback.transform.Find("Panel/Feedback/Body/Field").GetComponent<InputField>().text = "discard this";
            TapEscape();
            yield return WaitFor(PauseReplacesFeedback, "escape skips feedback and returns to pause");

            OpenPauseFeedback();
            yield return WaitFor(FeedbackReplacesPause, "feedback can be reopened again");
            feedback = hostGo.GetComponentInChildren<RunFeedbackScreen>();
            feedback.transform.Find("Panel/Feedback/Body/Field").GetComponent<InputField>().text = "   ";
            feedback.transform.Find("Panel/Save").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(PauseReplacesFeedback, "blank save returns to pause");
            CollectionAssert.AreEqual(notes, File.ReadAllLines(feedbackPath), "skip and blank save add no notes");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsFalse(rig.Player.Flight.enabled);
            Assert.AreSame(sector, host.ActiveSector);
            AssertMenuMix(true);

            hostGo.GetComponentInChildren<PauseScreen>().transform.Find("Resume").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => !hostGo.GetComponentInChildren<PauseScreen>(), "resume closes pause");
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(rig.Player.Flight.enabled);
            Assert.AreSame(sector, host.ActiveSector);
            AssertMenuMix(false);
        }

        private void OpenPauseFeedback() =>
            hostGo.GetComponentInChildren<PauseScreen>().transform.Find("LeaveFeedback").GetComponent<Button>().onClick.Invoke();

        private bool FeedbackReplacesPause() =>
            hostGo.GetComponentInChildren<RunFeedbackScreen>() && !hostGo.GetComponentInChildren<PauseScreen>();

        private bool PauseReplacesFeedback() =>
            hostGo.GetComponentInChildren<PauseScreen>() && !hostGo.GetComponentInChildren<RunFeedbackScreen>();

        [UnityTest]
        public IEnumerator QuitRun_LandsOnTheTitle_AndAppendsAnAbandonedRecord()
        {
            yield return BootToFlight();

            TapEscape();
            yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "escape opens pause");
            hostGo.GetComponentInChildren<PauseScreen>().transform.Find("QuitRun").GetComponent<Button>().onClick.Invoke();

            yield return WaitFor(() => hostGo.GetComponentInChildren<TitleScreen>(), "quit run returns to the title");
            Assert.IsNull(host.ActiveSector);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(hostGo.GetComponentInChildren<RunRecapScreen>(), "an abandoned run has no recap");
            var lines = File.ReadAllLines(recordPath);
            Assert.AreEqual(1, lines.Length);
            var record = JsonUtility.FromJson<RunRecord>(lines[0]);
            Assert.AreEqual(RunRecord.Abandoned, record.outcome);
            Assert.AreEqual(string.Empty, record.killingBlow.kind);
            Assert.AreEqual(RunRecord.NoSpawn, record.killingBlow.spawn);
        }

        [UnityTest]
        public IEnumerator Pause_DoesNotOpenOverTheRecap()
        {
            yield return BootToFlight();
            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();
            yield return WaitFor(() => hostGo.GetComponentInChildren<RunRecapScreen>(), "extraction opens the recap");

            TapEscape();
            for (var frame = 0; frame < 5; frame++) yield return null;
            Assert.IsFalse(hostGo.GetComponentInChildren<PauseScreen>());
        }

        [UnityTest]
        public IEnumerator Settings_FromPause_ReturnsToPause()
        {
            yield return BootToFlight();

            TapEscape();
            yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "escape opens pause");
            hostGo.GetComponentInChildren<PauseScreen>().transform.Find("Settings").GetComponent<Button>().onClick.Invoke();

            yield return WaitFor(() => hostGo.GetComponentInChildren<SettingsScreen>()
                && !hostGo.GetComponentInChildren<PauseScreen>(), "settings replaces pause");
            Assert.AreEqual(0f, Time.timeScale);
            hostGo.GetComponentInChildren<SettingsScreen>().Close();

            yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "closing settings returns to pause");
            Assert.AreEqual(0f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator AssistToggle_InSettings_SetsTheLiveShip()
        {
            AssistSetting.Set(true);
            yield return BootToFlight();

            TapEscape();
            yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "escape opens pause");
            hostGo.GetComponentInChildren<PauseScreen>().transform.Find("Settings").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => hostGo.GetComponentInChildren<SettingsScreen>()
                && !hostGo.GetComponentInChildren<PauseScreen>(), "settings replaces pause");

            var row = FlightAssistRow(hostGo.GetComponentInChildren<SettingsScreen>());
            Assert.IsNotNull(row);
            Assert.AreEqual("ON", row.Find("Value").GetComponent<Text>().text);
            Assert.IsTrue(AssistOn(rig));
            row.Find("Control").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("OFF", row.Find("Value").GetComponent<Text>().text);
            Assert.IsFalse(AssistOn(rig));
        }

        [UnityTest]
        public IEnumerator AssistOff_BeforeBoot_StartsTheFirstSectorOff()
        {
            AssistSetting.Set(false);
            yield return BootToFlight();
            Assert.IsFalse(AssistOn(rig));
        }

        [UnityTest]
        public IEnumerator Settings_HidesDeveloperOptions_WhenTheBuildIsNotPlaytest()
        {
            yield return BootToFlight();
            TapEscape();
            yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "escape opens pause");
            hostGo.GetComponentInChildren<PauseScreen>().transform.Find("Settings").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => hostGo.GetComponentInChildren<SettingsScreen>()
                && !hostGo.GetComponentInChildren<PauseScreen>(), "settings replaces pause");

            var settings = hostGo.GetComponentInChildren<SettingsScreen>();
            Assert.IsNull(SettingsContent(settings).Find("Section0"));
            Assert.IsNull(SettingsLabel(settings, "DEVELOPER OPTIONS"));
            Assert.IsNull(SettingsLabel(settings, "UNLOCK ALL SHIPS"));
            Assert.IsNull(SettingsLabel(settings, "RANDOMIZE SECTOR ORDER"));
        }

        [UnityTest]
        public IEnumerator PlaytestSettings_UnlocksAllShips_AndKeepsThemUnlocked()
        {
            yield return BootToFlight(playtest: true);
            Assert.IsTrue(host.sessionProfile.run.ShuffleOrder, "test premise: the shipped run shuffles");
            Assert.IsFalse(host.unlocks.AllUnlocked, "test premise: ships start locked");
            TapEscape();
            yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "escape opens pause");
            hostGo.GetComponentInChildren<PauseScreen>().transform.Find("Settings").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => hostGo.GetComponentInChildren<SettingsScreen>()
                && !hostGo.GetComponentInChildren<PauseScreen>(), "settings replaces pause");

            var settings = hostGo.GetComponentInChildren<SettingsScreen>();
            Assert.AreEqual("DEVELOPER OPTIONS", SettingsContent(settings).Find("Section0/Label").GetComponent<Text>().text);
            var unlock = SettingsLabel(settings, "UNLOCK ALL SHIPS");
            var randomize = SettingsLabel(settings, "RANDOMIZE SECTOR ORDER");
            Assert.IsNotNull(unlock);
            Assert.IsNotNull(randomize);
            Assert.AreEqual("UNLOCK", unlock.Find("Value").GetComponent<Text>().text);
            Assert.AreEqual("ON", randomize.Find("Value").GetComponent<Text>().text);
            Assert.IsTrue(RandomizeSectorOrder());

            unlock.Find("Control").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("UNLOCKED", unlock.Find("Value").GetComponent<Text>().text);
            Assert.IsFalse(unlock.Find("Control").GetComponent<Button>().interactable);
            Assert.IsTrue(host.unlocks.AllUnlocked);

            settings.Close();
            yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>()
                && !hostGo.GetComponentInChildren<SettingsScreen>(), "closing settings returns to pause");
            hostGo.GetComponentInChildren<PauseScreen>().transform.Find("Settings").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => hostGo.GetComponentInChildren<SettingsScreen>()
                && !hostGo.GetComponentInChildren<PauseScreen>(), "settings reopens");
            var reopened = SettingsLabel(hostGo.GetComponentInChildren<SettingsScreen>(), "UNLOCK ALL SHIPS");
            Assert.AreEqual("UNLOCKED", reopened.Find("Value").GetComponent<Text>().text);
            Assert.IsFalse(reopened.Find("Control").GetComponent<Button>().interactable);
            Assert.IsTrue(host.unlocks.AllUnlocked);
        }

        [UnityTest]
        public IEnumerator PlaytestSettings_ModOffers_OpensThePinList_AndReturnsToSettings()
        {
            yield return BootToFlight(playtest: true);
            host.lullMods = AssetDatabase.LoadAssetAtPath<LullModPool>(LullModsPath);
            TapEscape();
            yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "escape opens pause");
            hostGo.GetComponentInChildren<PauseScreen>().transform.Find("Settings").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => hostGo.GetComponentInChildren<SettingsScreen>()
                && !hostGo.GetComponentInChildren<PauseScreen>(), "settings replaces pause");

            var settings = hostGo.GetComponentInChildren<SettingsScreen>();
            var link = SettingsLabel(settings, "MOD OFFERS");
            Assert.IsNotNull(link);
            Assert.AreEqual("EDIT", link.Find("Value").GetComponent<Text>().text);
            link.Find("Control").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => ScreenTitled("MOD OFFERS"), "MOD OFFERS opens the pin list");

            var offers = ScreenTitled("MOD OFFERS");
            var firstMod = host.lullMods.mods.First(mod => mod).DisplayName;
            var pin = SettingsLabel(offers, firstMod);
            Assert.IsNotNull(pin);
            Assert.AreEqual("NORMAL", pin.Find("Value").GetComponent<Text>().text);
            pin.Find("Control").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("ALWAYS", pin.Find("Value").GetComponent<Text>().text);

            offers.Close();
            yield return WaitFor(() => ScreenTitled("SETTINGS"), "closing the pin list returns to settings");
            var back = ScreenTitled("SETTINGS");
            Assert.AreEqual("MOD OFFERS",
                SettingsContent(back).Find("Row" + back.Selected + "/Label").GetComponent<Text>().text);

            SettingsLabel(back, "MOD OFFERS").Find("Control").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => ScreenTitled("MOD OFFERS"), "the pin list reopens");
            Assert.AreEqual("ALWAYS",
                SettingsLabel(ScreenTitled("MOD OFFERS"), firstMod).Find("Value").GetComponent<Text>().text);
        }

        [UnityTest]
        public IEnumerator PlaytestSettings_RandomizeOff_DealsWrittenOrder_WithoutChangingTheRun()
        {
            Assert.IsTrue(string.IsNullOrEmpty(Game.Dev.LaunchArgs.FirstFaction(Environment.GetCommandLineArgs())),
                "test premise: the run is not pinned to a first faction");
            yield return BootShuffledRunToTitle();
            Assert.IsTrue(orderRun.ShuffleOrder);
            Assert.IsTrue(RandomizeSectorOrder(), "the session starts from the run's shuffle");

            hostGo.GetComponentInChildren<TitleScreen>().transform.Find("Settings").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => hostGo.GetComponentInChildren<SettingsScreen>()
                && !hostGo.GetComponentInChildren<TitleScreen>(), "settings replaces the title");
            var randomize = SettingsLabel(hostGo.GetComponentInChildren<SettingsScreen>(), "RANDOMIZE SECTOR ORDER");
            Assert.AreEqual("ON", randomize.Find("Value").GetComponent<Text>().text);
            randomize.Find("Control").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("OFF", randomize.Find("Value").GetComponent<Text>().text);
            Assert.IsFalse(RandomizeSectorOrder());
            Assert.IsTrue(orderRun.ShuffleOrder, "the setting does not write the run");

            hostGo.GetComponentInChildren<SettingsScreen>().Close();
            yield return WaitFor(() => hostGo.GetComponentInChildren<TitleScreen>()
                && !hostGo.GetComponentInChildren<SettingsScreen>(), "closing settings returns to the title");
            hostGo.GetComponentInChildren<TitleScreen>().transform.Find("Play").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() =>
            {
                rig = hostGo.GetComponentInChildren<PlayerRig>();
                return rig && rig.Player && rig.Tally.SecondsSurvived > 0f && host.ActiveSector;
            }, "the host starts the dealt sector");

            var deal = HostDeal();
            Assert.AreEqual(3, deal.Count);
            Assert.AreEqual("WrittenA", deal[0].Name);
            Assert.AreEqual("WrittenB", deal[1].Name);
            Assert.AreEqual("WrittenC", deal[2].Name);
            Assert.AreEqual(0, deal[0].Position);
            Assert.AreEqual(1, deal[1].Position);
            Assert.AreEqual(2, deal[2].Position);
            Assert.IsTrue(InSector("WrittenA"));

            var orders = new HashSet<string>();
            for (var seed = 0; seed < 200; seed++)
            {
                var written = orderRun.Deal(new System.Random(seed), shuffleOrder: false);
                Assert.AreEqual("WrittenA", written[0].Name, $"seed {seed}");
                Assert.AreEqual("WrittenB", written[1].Name, $"seed {seed}");
                Assert.AreEqual("WrittenC", written[2].Name, $"seed {seed}");
                var shuffled = orderRun.Deal(new System.Random(seed), shuffleOrder: true);
                orders.Add(shuffled[0].Name + "," + shuffled[1].Name + "," + shuffled[2].Name);
            }

            Assert.AreEqual(6, orders.Count, "the run still shuffles when a deal asks it to");
            Assert.IsTrue(orderRun.ShuffleOrder);
            Assert.IsFalse(RandomizeSectorOrder());
        }

        private static Transform SettingsContent(SettingsScreen settings) =>
            settings.transform.Find("Viewport/Content");

        private SettingsScreen ScreenTitled(string title)
        {
            var screen = hostGo.GetComponentInChildren<SettingsScreen>();
            return screen && screen.transform.Find("Title").GetComponent<Text>().text == title ? screen : null;
        }

        private static Transform FlightAssistRow(SettingsScreen settings)
        {
            for (var i = 0; ; i++)
            {
                var row = SettingsContent(settings).Find("Row" + i);
                if (!row) return null;
                if (row.Find("Label").GetComponent<Text>().text == "FLIGHT ASSIST") return row;
            }
        }

        private static bool AssistOn(PlayerRig playerRig)
        {
            var flight = playerRig.Player.Flight as PlayerFlight;
            Assert.IsNotNull(flight);
            return (bool)typeof(PlayerFlight)
                .GetField("assistOn", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(flight);
        }

        private void TapEscape() => TapKey(keyboard.escapeKey);

        private void TapKey(KeyControl key)
        {
            input.Press(key);
            InputSystem.Update();
            input.Release(key);
            InputSystem.Update();
        }

        private static void AssertMenuMix(bool held)
        {
            Assert.AreEqual(held, Substrate.Audio.MenuMix.Held, "pause holds the menu mix");
#if ASTRO_FMOD
            Tests.PlayMode.Audio.FmodCapture.AssertWorldPlaysOn();
#endif
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator HangarPause_PreservesThePendingLoadout_AndOwnsInputUntilResume()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var mouse = InputSystem.AddDevice<Mouse>();
            yield return BootToFlight(playtest: true, checkHangar: ExerciseHangarPause);
            Assert.IsNull(hostGo.GetComponentInChildren<HangarConsole>());
            Assert.IsTrue(rig.Player.Flight.enabled);
            Assert.AreEqual(1f, Time.timeScale);

            IEnumerator ExerciseHangarPause(HangarConsole console)
            {
                yield return null;
                TapKey(keyboard.cKey);
                TapKey(keyboard.eKey);
                var tutorial = TutorialSetting.On;
                var checklist = Array.Find(console.GetComponentsInChildren<CanvasGroup>(true), group => group.name == "Checklist");
                Assert.IsNotNull(checklist);
                Assert.AreEqual(tutorial, checklist.gameObject.activeSelf);
                var ship = console.Selection.Ship;
                var primary = console.Selection.Weapon;
                var ordnance = console.Selection.Ordnance;
                Assert.AreEqual(WeaponSlot.Secondary, console.Selection.ShownWeaponSlot);
                TapEscape();
                yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "Escape opens hangar pause");
                var pause = hostGo.GetComponentInChildren<PauseScreen>();
                Assert.IsNull(pause.transform.Find("QuitRun"));
                Assert.IsNotNull(pause.transform.Find("QuitToMainMenu"));
                Assert.IsNotNull(pause.transform.Find("LeaveFeedback"));
                Assert.AreEqual(0f, Time.timeScale);
                Assert.IsFalse(rig.Player.gameObject.activeSelf);
                AssertMenuMix(true);

                TapKey(keyboard.eKey);
                TapKey(keyboard.zKey);
                TapKey(keyboard.dKey);
                TapKey(keyboard.enterKey);
                yield return ClickHangarControl(console, console.NextButton, mouse);
                yield return ClickHangarControl(console, console.LaunchButton, mouse);
                Assert.IsFalse(pause.Choice.HasValue, "hangar shortcuts cannot answer pause");
                AssertSelection();

                TapKey(keyboard.sKey);
                yield return WaitFor(() => hostGo.GetComponentInChildren<SettingsScreen>() &&
                    !hostGo.GetComponentInChildren<PauseScreen>(), "settings replaces pause");
                TapKey(keyboard.dKey);
                TapKey(keyboard.enterKey);
                yield return ClickHangarControl(console, console.LaunchButton, mouse);
                AssertSelection();
                var settings = hostGo.GetComponentInChildren<SettingsScreen>();
                var tutorialRow = Array.Find(settings.GetComponentsInChildren<Text>(), label => label.text == "TUTORIAL PROMPTS").transform.parent;
                tutorialRow.Find("Control").GetComponent<Button>().onClick.Invoke();
                Assert.AreEqual(!tutorial, TutorialSetting.On);
                TapEscape();
                yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>() &&
                    !hostGo.GetComponentInChildren<SettingsScreen>(), "Back returns to pause");
                yield return null;
                var reopened = hostGo.GetComponentInChildren<PauseScreen>();
                Assert.IsTrue(reopened, "pause remains open after returning from settings");
                Assert.IsFalse(reopened.Choice.HasValue, "the Settings Back press does not answer the new pause");
                input.Press(keyboard.fKey);
                InputSystem.Update();
                Assert.AreEqual(PauseScreen.Option.LeaveFeedback, reopened.Choice, "F opens feedback from the new pause");
                yield return null;
                input.Release(keyboard.fKey);
                yield return WaitFor(FeedbackReplacesPause, "feedback replaces pause");
                var feedback = hostGo.GetComponentInChildren<RunFeedbackScreen>();
                Assert.AreEqual("HOW IS THE HANGAR FEELING? WHAT FEELS OFF?",
                    feedback.transform.Find("Panel/Feedback/Body/Prompt").GetComponent<Text>().text);
                TapKey(keyboard.dKey);
                yield return ClickHangarControl(console, console.LaunchButton, mouse);
                AssertSelection();
                feedback.transform.Find("Panel/Feedback/Body/Field").GetComponent<InputField>().text = "hangar note";
                feedback.transform.Find("Panel/Save").GetComponent<Button>().onClick.Invoke();
                yield return WaitFor(PauseReplacesFeedback, "save returns to pause");
                var note = JsonUtility.FromJson<RunFeedback>(File.ReadAllLines(new RunRecordStore(recordPath).FeedbackPath)[0]);
                Assert.AreEqual("hangar note", note.note);
                Assert.AreEqual("between-runs", note.outcome);
                Assert.AreEqual("Hangar", note.sector);
                Assert.AreEqual(string.Empty, note.runEndedUtc);
                Assert.IsFalse(File.Exists(recordPath), "no run has started");
                TapEscape();
                yield return WaitFor(() => !hostGo.GetComponentInChildren<PauseScreen>(), "Escape resumes hangar");
                AssertSelection();
                Assert.AreEqual(1f, Time.timeScale);
                Assert.AreEqual(!tutorial, checklist.gameObject.activeSelf, "resuming refreshes the tutorial checklist");
                AssertMenuMix(false);

                input.Press(gamepad.startButton);
                InputSystem.Update();
                input.Release(gamepad.startButton);
                InputSystem.Update();
                yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "Start opens hangar pause");
                input.Press(gamepad.startButton);
                InputSystem.Update();
                input.Release(gamepad.startButton);
                InputSystem.Update();
                yield return WaitFor(() => !hostGo.GetComponentInChildren<PauseScreen>(), "Start resumes hangar");
                AssertSelection();
                TapKey(keyboard.qKey);
                Assert.AreNotSame(ordnance, console.Selection.Ordnance, "selection keys work after resume");
                TapKey(keyboard.enterKey);
                Assert.IsTrue(console.InputLocked, "launch works after resume");

                void AssertSelection()
                {
                    Assert.AreSame(console, hostGo.GetComponentInChildren<HangarConsole>());
                    Assert.AreSame(ship, console.Selection.Ship);
                    Assert.AreSame(primary, console.Selection.Weapon);
                    Assert.AreSame(ordnance, console.Selection.Ordnance);
                    Assert.AreEqual(WeaponSlot.Secondary, console.Selection.ShownWeaponSlot);
                    Assert.IsFalse(console.InputLocked);
                    Assert.IsNull(host.ActiveSector);
                }
            }
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator HangarPause_UnlockAllShips_ClearsTheLockOnResume()
        {
            yield return BootToFlight(playtest: true, checkHangar: ExerciseUnlock);

            IEnumerator ExerciseUnlock(HangarConsole console)
            {
                yield return null;
                var view = console.GetComponentInChildren<HangarMainDisplayView>();
                Assert.IsNotNull(view);
                var steps = 0;
                while (!console.Selection.ShipLocked)
                {
                    TapKey(keyboard.dKey);
                    steps++;
                    Assert.Less(steps, console.Selection.Ships.Count, "a locked ship is in the offer");
                }

                var lockedShip = console.Selection.Ship;
                Assert.IsTrue(view.Locked);
                Assert.IsFalse(console.Selection.CanLaunch);

                TapEscape();
                yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "escape opens hangar pause");
                hostGo.GetComponentInChildren<PauseScreen>().transform.Find("Settings").GetComponent<Button>().onClick.Invoke();
                yield return WaitFor(() => hostGo.GetComponentInChildren<SettingsScreen>()
                    && !hostGo.GetComponentInChildren<PauseScreen>(), "settings replaces pause");
                var unlock = SettingsLabel(hostGo.GetComponentInChildren<SettingsScreen>(), "UNLOCK ALL SHIPS");
                Assert.AreEqual("UNLOCK", unlock.Find("Value").GetComponent<Text>().text);
                unlock.Find("Control").GetComponent<Button>().onClick.Invoke();
                Assert.AreEqual("UNLOCKED", unlock.Find("Value").GetComponent<Text>().text);
                Assert.IsTrue(host.unlocks.AllUnlocked);

                TapEscape();
                yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>()
                    && !hostGo.GetComponentInChildren<SettingsScreen>(), "back returns to hangar pause");
                TapEscape();
                yield return WaitFor(() => !hostGo.GetComponentInChildren<PauseScreen>()
                    && !view.Locked && console.Selection.CanLaunch, "resume clears the lock");
                Assert.AreSame(lockedShip, console.Selection.Ship);
                Assert.IsFalse(view.Locked);
                Assert.IsTrue(console.Selection.CanLaunch);

                TapKey(keyboard.enterKey);
                Assert.IsTrue(console.InputLocked, "the unlocked ship can launch");
            }
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator HangarQuitToMainMenu_DoesNotRecordRun_AndPlayReopensHangar()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            yield return BootToFlight(playtest: true, checkHangar: ExerciseQuit);
            Assert.IsTrue(rig.Player.Flight.enabled);
            Assert.IsFalse(File.Exists(recordPath));

            IEnumerator ExerciseQuit(HangarConsole console)
            {
                yield return null;
                TapKey(keyboard.cKey);
                TapKey(keyboard.eKey);
                var ship = console.Selection.Ship;
                var primary = console.Selection.Weapon;
                var ordnance = console.Selection.Ordnance;

                for (var attempt = 0; attempt < 2; attempt++)
                {
                    TapEscape();
                    yield return WaitFor(() => hostGo.GetComponentInChildren<PauseScreen>(), "hangar pause opens");
                    var pause = hostGo.GetComponentInChildren<PauseScreen>();
                    Assert.AreEqual("QUIT TO MAIN MENU", pause.transform.Find("QuitToMainMenu/Option").GetComponent<Text>().text);
                    Assert.IsNull(pause.transform.Find("QuitRun"));

                    if (attempt == 0) TapKey(keyboard.qKey);
                    else
                    {
                        input.Press(gamepad.buttonWest);
                        InputSystem.Update();
                        input.Release(gamepad.buttonWest);
                        InputSystem.Update();
                    }
                    yield return WaitFor(() => hostGo.GetComponentInChildren<TitleScreen>() && !console && !pause,
                        "quit destroys the hangar and pause and restores the title");
                    Assert.IsNull(host.ActiveSector);
                    Assert.IsFalse(File.Exists(recordPath));
                    Assert.AreEqual(1f, Time.timeScale);
                    AssertMenuMix(false);
                    var title = hostGo.GetComponentInChildren<TitleScreen>();
                    Assert.IsFalse(title.Choice.HasValue);
                    title.transform.Find("Play").GetComponent<Button>().onClick.Invoke();

                    yield return WaitFor(() => hostGo.GetComponentInChildren<HangarConsole>() && !title, "Play reopens hangar");
                    console = hostGo.GetComponentInChildren<HangarConsole>();
                    Assert.IsFalse(console.InputLocked);
                    Assert.IsFalse(hostGo.GetComponentInChildren<PauseScreen>());
                    Assert.AreSame(ship, console.Selection.Ship);
                    Assert.AreSame(primary, console.Selection.Weapon);
                    Assert.AreSame(ordnance, console.Selection.Ordnance);
                }

                TapKey(keyboard.cKey);
                TapKey(keyboard.qKey);
                Assert.AreNotSame(ordnance, console.Selection.Ordnance, "selection keys work after returning");
                TapKey(keyboard.enterKey);
                Assert.IsTrue(console.InputLocked, "launch works after returning");
            }
        }

        private IEnumerator ClickHangarControl(HangarConsole console, Transform control, Mouse mouse)
        {
            var viewport = console.HardwareCamera.WorldToViewportPoint(control.GetComponent<Renderer>().bounds.center);
            var rect = console.CompositeImage.rectTransform;
            var local = new Vector2(Mathf.Lerp(rect.rect.xMin, rect.rect.xMax, viewport.x),
                Mathf.Lerp(rect.rect.yMin, rect.rect.yMax, viewport.y));
            input.Set(mouse.position, RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(local)));
            yield return null;
            input.Press(mouse.leftButton);
            yield return null;
            input.Release(mouse.leftButton);
            yield return null;
        }

        private IEnumerator BootShuffledRunToTitle()
        {
            var shipped = TestAssets.TrialRun().Sectors;
            Assert.AreEqual(3, shipped.Count, "test premise: the shipped run has three sectors");
            hostGo = new GameObject("TestHost");
            hostGo.SetActive(false);
            host = hostGo.AddComponent<GameHost>();
            orderLocales = new GameObject("OrderLocales");
            orderLocales.SetActive(false);
            var localePrefab = AssetDatabase.LoadAssetAtPath<LocaleSky>(LocalePath);
            var layouts = new Sector[shipped.Count];
            for (var i = 0; i < shipped.Count; i++)
            {
                var template = NewSectorTemplate("Written" + (char)('A' + i));
                template.transform.SetParent(hostGo.transform, false);
                var locale = UnityEngine.Object.Instantiate(localePrefab, orderLocales.transform);
                locale.name = "OrderLocale" + (char)('A' + i);
                template.GetComponent<Sector>().SetIdentity(shipped[i].Faction, shipped[i].StationDress,
                    new[] { locale });
                layouts[i] = template.GetComponent<Sector>();
            }

            orderRun = SectorRun.Create(layouts);
            orderRun.name = "ShuffledOrderRun";
            typeof(SectorRun).GetField("shuffleOrder", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(orderRun, true);
            Assert.IsTrue(orderRun.ShuffleOrder);
            orderRun.Check();

            var prefabAudio = AssetDatabase.LoadAssetAtPath<GameObject>(GameHostPrefabPath).GetComponent<UIScreenAudio>();
            ComponentUtility.CopyComponent(prefabAudio);
            ComponentUtility.PasteComponentAsNew(hostGo);
            host.sessionProfile = new SessionProfile { run = orderRun, presentation = true };
            host.playerRig = HudlessRig();
            host.observerCamPrefab = AssetDatabase.LoadAssetAtPath<ObserverCam>(ObserverCamPrefabPath);
            host.recapFeel = AssetDatabase.LoadAssetAtPath<RecapFeelProfile>(RecapFeelPath);
            host.runRecordPath = recordPath;
            host.openOnTitle = true;
            host.titleFont = TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Michroma.ttf");
            host.titleLabelFont = TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Rajdhani-Medium.ttf");
            host.buildIdentity = (out BuildIdentity identity, out string failure) =>
            {
                identity = new BuildIdentity { commit = "test-commit", playtest = true };
                failure = null;
                return true;
            };
            hostGo.SetActive(true);
            yield return WaitFor(() => hostGo.GetComponentInChildren<TitleScreen>(), "the host opens on the title");
        }

        private IEnumerator BootToFlight(bool playtest = false, Func<HangarConsole, IEnumerator> checkHangar = null)
        {
            var locale = AssetDatabase.LoadAssetAtPath<LocaleSky>(LocalePath);
            hostGo = new GameObject("TestHost");
            hostGo.SetActive(false);
            templates = new[] { NewSectorTemplate("SectorA"), NewSectorTemplate("SectorB") };
            foreach (var template in templates) template.transform.SetParent(hostGo.transform);
            host = hostGo.AddComponent<GameHost>();
            var prefabAudio = AssetDatabase.LoadAssetAtPath<GameObject>(GameHostPrefabPath).GetComponent<UIScreenAudio>();
            ComponentUtility.CopyComponent(prefabAudio);
            ComponentUtility.PasteComponentAsNew(hostGo);
            host.sessionProfile = new SessionProfile
            {
                run = TestAssets.TrialRun(),
                presentation = true
            };
            host.stagedDeal = TestAssets.StagedEveryRun(TestAssets.PlainDeal(locale, Array.ConvertAll(templates, t => t.GetComponent<Sector>())));
            host.playerRig = checkHangar == null ? HudlessRig() : AssetDatabase.LoadAssetAtPath<PlayerRig>(RigPrefabPath);
            host.observerCamPrefab = AssetDatabase.LoadAssetAtPath<ObserverCam>(ObserverCamPrefabPath);
            host.recapFeel = AssetDatabase.LoadAssetAtPath<RecapFeelProfile>(RecapFeelPath);
            host.runRecordPath = recordPath;
            host.openOnTitle = true;
            host.titleFont = TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Michroma.ttf");
            host.titleLabelFont = TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Rajdhani-Medium.ttf");
            host.buildIdentity = (out BuildIdentity identity, out string failure) =>
            {
                identity = new BuildIdentity { commit = "test-commit", playtest = playtest };
                failure = null;
                return true;
            };
            if (checkHangar != null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameHost>(GameHostPrefabPath);
                host.hangarConsolePrefab = prefab.hangarConsolePrefab;
                host.hangarCameraPrefab = prefab.hangarCameraPrefab;
                host.hangarOffer = prefab.hangarOffer;
                host.sessionProfile.idleLocale = prefab.sessionProfile.idleLocale;
            }
            hostGo.SetActive(true);

            yield return WaitFor(() => hostGo.GetComponentInChildren<TitleScreen>(), "the host opens on the title");
            hostGo.GetComponentInChildren<TitleScreen>().transform.Find("Play").GetComponent<Button>().onClick.Invoke();
            if (checkHangar != null)
            {
                yield return WaitFor(() => hostGo.GetComponentInChildren<HangarConsole>(), "hangar opens");
                rig = hostGo.GetComponentInChildren<PlayerRig>();
                yield return checkHangar(hostGo.GetComponentInChildren<HangarConsole>());
            }
            yield return WaitFor(() =>
            {
                rig = hostGo.GetComponentInChildren<PlayerRig>();
                return rig && rig.Player && rig.Tally.SecondsSurvived > 0f && InSector("SectorA");
            }, "the host started a run in the first sector");
        }

        // Under an inactive root, so the template never wakes; with no overlay the rig builds no HUD cameras.
        private PlayerRig HudlessRig()
        {
            rigTemplateRoot = new GameObject("RigTemplate");
            rigTemplateRoot.SetActive(false);
            var template = UnityEngine.Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<PlayerRig>(RigPrefabPath), rigTemplateRoot.transform);
            using var serialized = new SerializedObject(template);
            serialized.FindProperty("overlayPrefab").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return template;
        }

        private static GameObject NewSectorTemplate(string name)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            var sector = go.AddComponent<Sector>();
            sector.SetManifest(null, null, new SectorModule[] { go.AddComponent<ExtractOnCueModule>() });
            return go;
        }

        private bool InSector(string templateName) =>
            host.ActiveSector && host.ActiveSector.name.StartsWith(templateName, StringComparison.Ordinal);

        private bool RandomizeSectorOrder() =>
            (bool)typeof(GameHost).GetField("randomizeSectorOrder", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(host);

        private IReadOnlyList<DealtSector> HostDeal() =>
            (IReadOnlyList<DealtSector>)typeof(GameHost).GetField("deal", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(host);

        private static Transform SettingsLabel(Component settings, string label)
        {
            var labels = settings.GetComponentsInChildren<Text>(true);
            for (var i = 0; i < labels.Length; i++)
                if (labels[i].name == "Label" && labels[i].text == label)
                    return labels[i].transform.parent;
            return null;
        }

        private static IEnumerator WaitFor(Func<bool> condition, string what) =>
            AsyncAssert.WaitUntil(condition, StepTimeoutSec, what);
    }
}
#endif
