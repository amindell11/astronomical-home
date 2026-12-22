#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using Cameras;
using Game;
using Game.Player;
using Game.Runs;
using NUnit.Framework;
using Ships.Loadout;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Services.Locales;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.Locales;
using Tests.PlayMode.Common.SimulatedInput;
using UI.Audio;
using UI.Hangar;
using UI.Hangar.Hardware;
using UI.Recap;
using UI.Screens;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Bootstrap
{
    [Category("Bootstrap")]
    public class TitleFlowPlayModeTests : PlayModeWorldFixture
    {
        public enum SkipInput { Enter, GamepadStart, Click }

        private const string GameHostPrefabPath = "Assets/Prefabs/Game/GameHost.prefab";
        private const string RigPrefabPath = "Assets/Prefabs/MiscObjects/PlayerRig.prefab";
        private const string ObserverCamPrefabPath = "Assets/Prefabs/Cameras/Main Camera.prefab";
        private const string HangarCameraPrefabPath = "Assets/Prefabs/Cameras/Hangar Camera.prefab";
        private const string HangarConsolePath = "Assets/Prefabs/UI/HangarConsole.prefab";
        private const string OfferPath = "Assets/Settings/Ships/PlayerLoadout.asset";
        private const string RecapFeelPath = "Assets/Settings/UI/RecapFeel.asset";
        private const string SectorPrefabPath = "Assets/Prefabs/Sectors/ArenaSector.prefab";
        private const string LocalePath = "Assets/Prefabs/Locales/IllustratedBlue.prefab";

        private GameObject hostGo;
        private GameHost host;
        private GameObject[] templates;
        private string recordPath;
        private string exportFolder;
        private string revealedExport;
        private LightingSnapshot bootLighting;
        private readonly PlayModeInputTestFixture input = new();

        public override void SetUp()
        {
            bootLighting = LightingSnapshot.Capture();
            input.Setup();
            base.SetUp();
        }

        public override void TearDown()
        {
            if (hostGo)
            {
                hostGo.GetComponent<UnitService>().Clear();
                DestroyTestObject(hostGo);
            }
            if (templates != null)
                foreach (var template in templates) DestroyTestObject(template);
            if (recordPath != null && File.Exists(recordPath)) File.Delete(recordPath);
            if (exportFolder != null && Directory.Exists(exportFolder)) Directory.Delete(exportFolder, true);
            bootLighting.Restore();
            base.TearDown();
            input.TearDown();
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator PresentedHost_OpensOnTheTitle_AndPlayPowersUpTheHangar()
        {
            BootPresented();

            yield return AsyncAssert.WaitUntil(() => hostGo.GetComponentInChildren<TitleScreen>(), 60f,
                "the host opens on the title");
            Assert.IsNull(Object.FindFirstObjectByType<HangarConsole>(), "the hangar has not opened");
            var hangarCamera = hostGo.GetComponentInChildren<DriftCam>();
            Assert.IsTrue(hangarCamera && hangarCamera.GetComponent<Camera>().isActiveAndEnabled, "the hangar camera renders");
            Assert.IsNull(host.ActiveSector);

            hostGo.GetComponentInChildren<TitleScreen>().transform.Find("Play").GetComponent<Button>().onClick.Invoke();

            yield return AsyncAssert.WaitUntil(() => hostGo.GetComponentInChildren<HangarConsole>(), 60f,
                "Play opens the hangar");
            yield return null;
            Assert.IsNull(Object.FindFirstObjectByType<TitleScreen>(), "the title is gone");
            var console = hostGo.GetComponentInChildren<HangarConsole>();
            var rest = host.hangarConsolePrefab.HardwareCamera.transform;
            var seat = console.HardwareCamera.transform;
            var raycaster = console.GetComponent<HangarConsoleRaycaster>();
            Assert.AreNotEqual(rest.localPosition, seat.localPosition, "the camera lifts into its seated pose");
            Assert.IsFalse(raycaster.isActiveAndEnabled, "the controls cannot be clicked while waking up");
            Assert.IsFalse(console.ChecklistShown, "the checklist waits until the console is ready");

            yield return AsyncAssert.WaitUntil(() => raycaster.isActiveAndEnabled, 15f,
                "the console takes input when the hologram locks");
            Assert.AreEqual(rest.localPosition, seat.localPosition);
            Assert.AreEqual(rest.localRotation, seat.localRotation);
            Assert.AreEqual(TutorialSetting.On, console.ChecklistShown);
            Assert.IsNull(host.ActiveSector, "the power-up leaves the player in the hangar");
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator ConfirmOrClick_SkipsThePowerUp_WithoutLaunching([Values] SkipInput skip)
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var mouse = InputSystem.AddDevice<Mouse>();
            ButtonControl play = gamepad.buttonSouth;
            ButtonControl confirm = skip switch
            {
                SkipInput.Enter => keyboard.enterKey,
                SkipInput.GamepadStart => gamepad.startButton,
                SkipInput.Click => mouse.leftButton,
                _ => throw new ArgumentOutOfRangeException(nameof(skip))
            };
            BootPresented();
            yield return AsyncAssert.WaitUntil(() => hostGo.GetComponentInChildren<TitleScreen>(), 60f,
                "the host opens on the title");
            input.Press(play);
            yield return AsyncAssert.WaitUntil(() => hostGo.GetComponentInChildren<HangarConsole>(), 60f,
                "the gamepad Play opens the hangar");
            yield return null;
            var console = hostGo.GetComponentInChildren<HangarConsole>();
            var raycaster = console.GetComponent<HangarConsoleRaycaster>();
            Assert.IsFalse(raycaster.isActiveAndEnabled, "holding Play does not skip the power-up");
            input.Release(play);

            if (skip == SkipInput.Click)
            {
                var button = console.LaunchButton.GetComponent<Renderer>().bounds.center;
                var viewport = console.HardwareCamera.WorldToViewportPoint(button);
                var rect = console.CompositeImage.rectTransform;
                var point = Rect.NormalizedToPoint(rect.rect, viewport);
                input.Set(mouse.position, RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(point)));
                yield return null;
            }
            yield return input.Tap(confirm);
            Assert.IsTrue(raycaster.isActiveAndEnabled, "the console is live after the skip tap");
            Assert.IsFalse(console.InputLocked, "the skip press and release do not launch");
            Assert.IsNull(hostGo.GetComponentInChildren<PauseScreen>(), "Start skips without pausing");
            Assert.IsNull(host.ActiveSector);
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator ExportRuns_CopiesIntoTheInjectedFolder_AndPlayOpensTheHangar()
        {
            BootPresented();
            exportFolder = Path.Combine(Path.GetTempPath(), "title-export-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(exportFolder);
            const string body = "{\"schema\":\"run-record-v2\"}\n";
            File.WriteAllText(recordPath, body);
            host.runExportFolder = exportFolder;
            host.revealExportedRun = path => revealedExport = path;

            yield return AsyncAssert.WaitUntil(() => hostGo.GetComponentInChildren<TitleScreen>(), 60f,
                "the host opens on the title");
            hostGo.GetComponentInChildren<TitleScreen>().transform.Find("Export").GetComponent<Button>().onClick.Invoke();

            yield return AsyncAssert.WaitUntil(ExportResultShowing, 60f, "export returns to the title");
            var titles = hostGo.GetComponentsInChildren<TitleScreen>();
            Assert.AreEqual(1, titles.Length, "the title is still up");
            Assert.IsNull(Object.FindFirstObjectByType<HangarConsole>(), "export does not open the hangar");
            Assert.AreEqual(Path.GetFullPath(exportFolder), Path.GetFullPath(Path.GetDirectoryName(revealedExport)));
            Assert.AreEqual(body, ExportedRecords(revealedExport));
            Assert.AreEqual(body, File.ReadAllText(recordPath));
            Assert.AreEqual("Saved to Desktop: " + Path.GetFileName(revealedExport),
                titles[0].transform.Find("ExportResult").GetComponent<Text>().text);

            titles[0].transform.Find("Play").GetComponent<Button>().onClick.Invoke();

            yield return AsyncAssert.WaitUntil(() => hostGo.GetComponentInChildren<HangarConsole>(), 60f,
                "Play opens the hangar");
            yield return null;
            Assert.IsNull(Object.FindFirstObjectByType<TitleScreen>(), "the title is gone");
        }

        [UnityTest]
        public IEnumerator HeadlessHost_NeverShowsTheTitle()
        {
            BootHeadless();

            var deadline = Time.realtimeSinceStartup + 30f;
            while (!host.ActiveSector && Time.realtimeSinceStartup < deadline)
            {
                Assert.IsNull(Object.FindFirstObjectByType<TitleScreen>());
                yield return null;
            }
            Assert.IsTrue(host.ActiveSector, "the headless host reached a sector");
            Assert.IsNull(Object.FindFirstObjectByType<TitleScreen>());
        }

        private void BootPresented()
        {
            hostGo = new GameObject("TestHost");
            hostGo.SetActive(false);
            host = hostGo.AddComponent<GameHost>();
            var prefabAudio = AssetDatabase.LoadAssetAtPath<GameObject>(GameHostPrefabPath).GetComponent<UIScreenAudio>();
            Assert.IsTrue(prefabAudio, "the game host prefab carries screen audio");
            ComponentUtility.CopyComponent(prefabAudio);
            ComponentUtility.PasteComponentAsNew(hostGo);
            host.sessionProfile = new SessionProfile
            {
                run = TestAssets.TrialRun(),
                presentation = true
            };
            host.stagedDeal = TestAssets.StagedEveryRun(TestAssets.PlainDeal(AssetDatabase.LoadAssetAtPath<LocaleSky>(LocalePath), AssetDatabase.LoadAssetAtPath<Sector>(SectorPrefabPath)));
            host.playerRig = AssetDatabase.LoadAssetAtPath<PlayerRig>(RigPrefabPath);
            host.observerCamPrefab = AssetDatabase.LoadAssetAtPath<ObserverCam>(ObserverCamPrefabPath);
            host.hangarCameraPrefab = AssetDatabase.LoadAssetAtPath<DriftCam>(HangarCameraPrefabPath);
            host.hangarConsolePrefab = AssetDatabase.LoadAssetAtPath<HangarConsole>(HangarConsolePath);
            host.hangarOffer = AssetDatabase.LoadAssetAtPath<ItemSubset>(OfferPath);
            host.recapFeel = AssetDatabase.LoadAssetAtPath<RecapFeelProfile>(RecapFeelPath);
            Assert.IsTrue(host.hangarCameraPrefab, $"hangar camera prefab loads from {HangarCameraPrefabPath}");
            host.openOnTitle = true;
            StampIdentity();
            hostGo.SetActive(true);
        }

        private void BootHeadless()
        {
            var locale = AssetDatabase.LoadAssetAtPath<LocaleSky>(LocalePath);
            templates = new[] { NewSectorTemplate("SectorA"), NewSectorTemplate("SectorB") };

            hostGo = new GameObject("TestHost");
            hostGo.SetActive(false);
            host = hostGo.AddComponent<GameHost>();
            host.sessionProfile = new SessionProfile
            {
                run = TestAssets.TrialRun(),
                presentation = false
            };
            host.stagedDeal = TestAssets.StagedEveryRun(TestAssets.PlainDeal(locale, Array.ConvertAll(templates, t => t.GetComponent<Sector>())));
            host.playerRig = AssetDatabase.LoadAssetAtPath<PlayerRig>(RigPrefabPath);
            host.observerCamPrefab = AssetDatabase.LoadAssetAtPath<ObserverCam>(ObserverCamPrefabPath);
            host.openOnTitle = true;
            StampIdentity();
            hostGo.SetActive(true);
        }

        private void StampIdentity()
        {
            recordPath = Path.Combine(Path.GetTempPath(), "title-flow-" + Guid.NewGuid().ToString("N") + ".jsonl");
            host.runRecordPath = recordPath;
            host.buildIdentity = (out BuildIdentity identity, out string failure) =>
            {
                identity = new BuildIdentity { commit = "test-commit" };
                failure = null;
                return true;
            };
        }

        private static string ExportedRecords(string zipPath)
        {
            using var zip = File.OpenRead(zipPath);
            using var archive = new ZipArchive(zip, ZipArchiveMode.Read);
            var entry = archive.GetEntry(RunRecordStore.FileName);
            Assert.IsNotNull(entry);
            using var reader = new StreamReader(entry.Open());
            return reader.ReadToEnd();
        }

        private bool ExportResultShowing()
        {
            var titles = hostGo.GetComponentsInChildren<TitleScreen>();
            if (titles.Length != 1)
                return false;
            var result = titles[0].transform.Find("ExportResult");
            return result && result.GetComponent<Text>().text.StartsWith("Saved to Desktop:");
        }

        // Inactive, so the template never runs; the session instantiates it like a sector prefab.
        private static GameObject NewSectorTemplate(string name)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            var sector = go.AddComponent<Sector>();
            sector.SetManifest(null, null, new SectorModule[] { go.AddComponent<ExtractOnCueModule>() });
            return go;
        }
    }
}
#endif
