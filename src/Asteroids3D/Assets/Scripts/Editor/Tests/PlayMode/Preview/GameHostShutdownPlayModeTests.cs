using System;
using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using Cameras;
using Game;
using Game.Runs;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Services.Locales;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Preview
{
    [Category("Bootstrap")]
    public sealed class GameHostShutdownPlayModeTests : PlayModeWorldFixture
    {
        private GameHost host;
        private GameObject template;
        private string recordPath;

        [UnityTearDown]
        public IEnumerator ShutdownAfterTest()
        {
            if (host)
            {
                if (host.ActiveSector)
                {
                    var suspended = host.ActiveSector.GetComponent<SuspendedSetupModule>();
                    if (suspended) suspended.AllowFinish = true;
                }
                yield return host.Shutdown();
                Object.Destroy(host.gameObject);
            }
            if (template) Object.Destroy(template);
            yield return null;
            if (File.Exists(recordPath)) File.Delete(recordPath);
        }

        [UnityTest]
        public IEnumerator ShutdownDuringBoot_CompletesCompositionBeforeTeardown()
        {
            BuildHost(withPlayer: false, suspendSetup: false);
            yield return host.Shutdown();
            Assert.That(host.ActiveSector, Is.Null);
            Assert.That(host.transform.childCount, Is.Zero);
            Assert.That(File.Exists(recordPath), Is.False);
            yield return host.Shutdown();
            Assert.That(host.transform.childCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ShutdownDuringSectorSetup_WaitsForTheOwnedOperation()
        {
            BuildHost(withPlayer: false, suspendSetup: true);
            yield return AsyncAssert.WaitUntil(() => host.ActiveSector &&
                host.ActiveSector.GetComponent<SuspendedSetupModule>().Entered, 30f, "sector setup entered");
            var sector = host.ActiveSector;
            var suspended = sector.GetComponent<SuspendedSetupModule>();
            var completed = false;
            IEnumerator RequestShutdown()
            {
                yield return host.Shutdown();
                completed = true;
            }
            host.StartCoroutine(RequestShutdown());
            yield return null;
            Assert.That(completed, Is.False, "shutdown waits for the pending setup");
            Assert.That(sector, Is.Not.Null);
            Assert.That(suspended.Finished, Is.False);
            suspended.AllowFinish = true;
            yield return AsyncAssert.WaitUntil(() => completed, 30f, "shutdown completed after setup released");
            Assert.That(sector == null, Is.True, "the completed sector is destroyed before shutdown returns");
            Assert.That(host.transform.childCount, Is.Zero);
            Assert.That(File.Exists(recordPath), Is.False);
        }

        [UnityTest]
        public IEnumerator ShutdownDuringFlight_RemovesTheRigAndWorld_AndRecordsAnAbandonedRun()
        {
            BuildHost(withPlayer: true, suspendSetup: false);
            PlayerRig rig = null;
            yield return AsyncAssert.WaitUntil(() =>
            {
                rig = host.GetComponentInChildren<PlayerRig>();
                return rig && rig.Tally.SecondsSurvived > 0f;
            }, 30f, "the production run started");
            var player = rig.Player;
            var observer = host.GetComponentInChildren<ObserverCam>();
            yield return host.Shutdown();
            Assert.That(player == null, Is.True);
            Assert.That(rig == null, Is.True);
            Assert.That(observer == null, Is.True);
            Assert.That(host.transform.childCount, Is.Zero);
            var lines = File.ReadAllLines(recordPath);
            Assert.AreEqual(1, lines.Length, "shutdown mid-run appends one record");
            var record = JsonUtility.FromJson<RunRecord>(lines[0]);
            Assert.AreEqual(RunRecord.Abandoned, record.outcome);
            Assert.AreEqual(string.Empty, record.killingBlow.kind);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator ADealEntryOutOfPlace_FaultsTheRun_NamingTheEntry()
        {
            const string expected = "'Shutdown test sector' is entry 0 of the deal but says position 1";
            var logged = string.Empty;
            void Capture(string message, string stack, LogType type)
            {
                if (type == LogType.Exception && message.Contains(expected)) logged = message;
            }
            LogAssert.Expect(LogType.Exception, new Regex(Regex.Escape(expected)));
            Application.logMessageReceived += Capture;
            try
            {
                BuildHost(withPlayer: false, suspendSetup: false, landingOutOfPlace: true);
                yield return AsyncAssert.WaitUntil(() => logged.Length > 0, 10f, "the run faults on the misplaced entry");
            }
            finally
            {
                Application.logMessageReceived -= Capture;
            }
            Assert.That(host.ActiveSector, Is.Null, "no sector loads from a misplaced deal");
            // The faulted host rethrows from Shutdown, so it is destroyed here instead of in the teardown.
            Object.Destroy(host.gameObject);
            host = null;
        }

        private void BuildHost(bool withPlayer, bool suspendSetup, bool landingOutOfPlace = false)
        {
            recordPath = Path.Combine(Path.GetTempPath(), "preview-shutdown-" + Guid.NewGuid().ToString("N") + ".jsonl");
            template = new GameObject("Shutdown test sector");
            template.SetActive(false);
            var sector = template.AddComponent<Sector>();
            sector.SetManifest(null, null, suspendSetup
                ? new SectorModule[] { template.AddComponent<SuspendedSetupModule>() }
                : Array.Empty<SectorModule>());
            var root = new GameObject("Shutdown test host");
            root.SetActive(false);
            host = root.AddComponent<GameHost>();
            host.sessionProfile = new SessionProfile
            {
                presentation = false,
                run = TestAssets.TrialRun()
            };
            var locale = AssetDatabase.LoadAssetAtPath<LocaleSky>("Assets/Prefabs/Locales/IllustratedBlue.prefab");
            host.stagedDeal = TestAssets.StagedEveryRun(landingOutOfPlace
                ? new[] { SectorRun.Stage(sector, 1, locale, new PacingBlock()) }
                : TestAssets.PlainDeal(locale, sector));
            host.observerCamPrefab = AssetDatabase.LoadAssetAtPath<ObserverCam>("Assets/Prefabs/Cameras/Main Camera.prefab");
            if (withPlayer)
                host.playerRig = AssetDatabase.LoadAssetAtPath<PlayerRig>("Assets/Prefabs/MiscObjects/PlayerRig.prefab");
            host.runRecordPath = recordPath;
            host.buildIdentity = (out BuildIdentity identity, out string failure) =>
            {
                identity = new BuildIdentity { commit = "test-commit" };
                failure = null;
                return true;
            };
            root.SetActive(true);
        }
    }
}
