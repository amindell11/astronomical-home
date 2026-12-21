#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Cameras;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Mods;
using Damage;
using Game;
using Game.Moments;
using Game.Moments.Encounters;
using Game.Runs;
using Game.Travel;
using Objectives;
using Ships.Loadout;
using Ships.Command;
using Substrate.Services.Objectives;
using UI.Hangar.Displays;
using UI.Hangar.Hardware;
using NUnit.Framework;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using Substrate.Services.Locales;
using Substrate.Services.Units;
using UI.Audio;
using UI.PlayerState;
using UI.Recap;
using UI.Screens;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.Locales;
using Tests.PlayMode.Common.SimulatedInput;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Tests.PlayMode.Bootstrap
{
    /// <summary>
    /// A real host over two sectors checks run records, carried hull, the mid-run weapon swap and the return
    /// to play. Graphics cases cover recap timing, a jump with no weapon pick, death effects, HUD
    /// visibility and camera restoration.
    /// </summary>
    [Category("Bootstrap")]
    public class MultiSectorRunPlayModeTests : PlayModeWorldFixture
    {
        private const string GameHostPrefabPath = "Assets/Prefabs/Game/GameHost.prefab";
        private const string RigPrefabPath = "Assets/Prefabs/MiscObjects/PlayerRig.prefab";
        private const string ObserverCamPrefabPath = "Assets/Prefabs/Cameras/Main Camera.prefab";
        private const string LocalePath = "Assets/Prefabs/Locales/IllustratedBlue.prefab";
        private const string RecapFeelPath = "Assets/Settings/UI/RecapFeel.asset";
        private const float StepTimeoutSec = 30f;

        private readonly PlayModeInputTestFixture input = new();
        private GameObject hostGo;
        private GameHost host;
        private GameObject[] templates;
        private string dir;
        private string recordPath;
        private LightingSnapshot bootLighting;
        private bool hadUnlockAll;
        private bool unlockAllPref;

        public override void SetUp()
        {
            input.Setup();
            base.SetUp();
            bootLighting = LightingSnapshot.Capture();
            hadUnlockAll = EditorPrefs.HasKey(ShipUnlocks.UnlockAllPref);
            unlockAllPref = EditorPrefs.GetBool(ShipUnlocks.UnlockAllPref, false);
            EditorPrefs.SetBool(ShipUnlocks.UnlockAllPref, false);
            dir = Path.Combine(Path.GetTempPath(), "multi-sector-run-" + Guid.NewGuid().ToString("N"));
            recordPath = Path.Combine(dir, "run-records.jsonl");
        }

        public override void TearDown()
        {
            if (hostGo) hostGo.GetComponent<UnitService>().Clear();
            DestroyTestObject(hostGo);
            if (templates != null)
                foreach (var template in templates) DestroyTestObject(template);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            if (hadUnlockAll) EditorPrefs.SetBool(ShipUnlocks.UnlockAllPref, unlockAllPref);
            else EditorPrefs.DeleteKey(ShipUnlocks.UnlockAllPref);
            bootLighting.Restore();
            base.TearDown();
            input.TearDown();
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator DeathRanksAgainstTheRunStartHistory_AndAppendsTheRecord()
        {
            Directory.CreateDirectory(dir);
            var earlier = new RunRecord { schema = RunRecord.SchemaId, outcome = RunRecord.Died,
                endedUtc = "2026-12-01T12:00:00Z", sectorsCleared = 3 };
            File.WriteAllLines(recordPath, Enumerable.Repeat(earlier.ToJsonLine(), 500));
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built, presentation: true);
            File.AppendAllText(recordPath, earlier.ToJsonLine() + "\n");

            TestDamage.Kill(rig.Player);
            yield return WaitFor(() => hostGo.GetComponentInChildren<RunRecapScreen>(), "defeat recap");
            var recap = hostGo.GetComponentInChildren<RunRecapScreen>();
            Assert.AreEqual("501 OF 501", recap.transform.Find("Panels/Scoreboard/Corner").GetComponent<Text>().text);
            var lines = File.ReadAllLines(recordPath);
            Assert.AreEqual(502, lines.Length);
            Assert.AreEqual(RunRecord.Died, JsonUtility.FromJson<RunRecord>(lines[501]).outcome);
        }

        [UnityTest]
        public IEnumerator ExtractingChainsTheSectors_KeepingClockAndHull_AndTheLastOneWins()
        {
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built);

            rig.Player.Damage.Health.SetFraction(0.4f);
            var clockBefore = rig.Tally.SecondsSurvived;
            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();

            yield return WaitFor(() => InSector("SectorB"), "extracting from the first sector loads the second");
            // The load resets the ship first; the host puts the run's hull back once the load returns.
            yield return WaitFor(() => Mathf.Abs(rig.Player.Damage.Health.Pct - 0.4f) < 1e-3f,
                "hull carries into the next sector");
            Assert.IsTrue(rig.Player.gameObject.activeSelf, "the player flies on without a hangar stop");
            Assert.Greater(rig.Tally.SecondsSurvived, clockBefore, "the run clock keeps running across sectors");
            Assert.IsFalse(File.Exists(recordPath), "no record until the run ends");

            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();
            yield return WaitFor(() => File.Exists(recordPath), "extracting from the last sector records the run");
            var record = JsonUtility.FromJson<RunRecord>(File.ReadAllLines(recordPath)[0]);
            Assert.AreEqual(RunRecord.Extracted, record.outcome);
            Assert.AreEqual(2, record.sectorsCleared);
            Assert.AreEqual("Sector 2", record.sector, "named by its run row");
            Assert.AreEqual(RunRecord.NoSpawn, record.killingBlow.spawn);

            yield return WaitFor(() => InSector("SectorA"), "the next run starts at the first sector");
            Assert.AreEqual(1f, rig.Player.Damage.Health.Pct, 1e-3f, "a new run starts at full hull");
        }

        [UnityTest]
        public IEnumerator Death_StartsTheNextRunOnAFreshStagedDeal()
        {
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built);
            var staged = host.stagedDeal;
            var deals = 0;
            host.stagedDeal = random =>
            {
                deals++;
                return staged(random);
            };

            TestDamage.Kill(rig.Player);

            yield return WaitFor(() => deals == 1 && rig.Player.gameObject.activeSelf && InSector("SectorA"),
                "the run after the death deals again and starts in its first sector");
        }

        [UnityTest]
        public IEnumerator EachSectorEntry_ReachesTheStream_AndALowCarriedHullIsNoNewCloseCall()
        {
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built);
            var moments = (RunMomentStream)typeof(GameHost)
                .GetField("moments", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(host);

            rig.Player.Damage.Health.SetFraction(0.2f);
            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();
            yield return WaitFor(() => InSector("SectorB"), "extracting from the first sector loads the second");
            yield return WaitFor(() => Mathf.Abs(rig.Player.Damage.Health.Pct - 0.2f) < 1e-3f,
                "hull carries into the next sector");

            CollectionAssert.AreEqual(new[] { 1, 2 }, moments.Moments.OfType<SectorEntered>().Select(m => m.Sector));
            Assert.AreEqual(1, moments.Moments.OfType<CloseCall>().Single().Sector,
                "the reset and carry at the second sector's load are not a new dip");
        }

        [UnityTest]
        public IEnumerator SwapWeapon_MidRun_KeepsHullShieldAndClocks_AndRehandsTheRunsMods()
        {
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built);
            var railgun = AssetDatabase.LoadAssetAtPath<WeaponComponent>("Assets/Prefabs/Weapons/Railgun.prefab");
            var hot = AssetDatabase.LoadAssetAtPath<WeaponMod>("Assets/Settings/Weapons/Mods/HotRounds.asset");
            rig.PickMod(hot);
            rig.Player.Damage.Health.SetFraction(.4f);
            rig.Player.Damage.Shield.SetFraction(.3f);
            var secondary = rig.Player.Weapons.Secondary;
            var hangarPrimary = rig.Loadout.PrimaryWeapon;
            var clockBefore = rig.Tally.SecondsSurvived;

            rig.SwapWeapon(railgun);

            Assert.AreSame(railgun, rig.Player.Weapons.PrimaryMountPrefab);
            Assert.IsInstanceOf<Railguns>(rig.Player.Weapons.Primary);
            Assert.AreSame(secondary, rig.Player.Weapons.Secondary, "the kept mount keeps its live instance");
            Assert.AreEqual(1f + hot.Amount, rig.Player.Weapons.Primary.Mods.Factor(WeaponModField.Damage), 1e-5f,
                "the run's mods ride onto the new mount");
            Assert.AreEqual(.4f, rig.Player.Damage.Health.Pct, 1e-3f, "no hull refill");
            Assert.AreEqual(.3f, rig.Player.Damage.Shield.Pct, 1e-3f, "no shield refill");
            Assert.AreSame(hangarPrimary, rig.Loadout.PrimaryWeapon, "the hangar kit stays for the next run");
            yield return null;
            Assert.Greater(rig.Tally.SecondsSurvived, clockBefore, "the run clock runs on");
        }

        [UnityTest]
        public IEnumerator DyingInALaterSector_RecordsTheSectorsCleared()
        {
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built);

            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();
            yield return WaitFor(() => InSector("SectorB"), "extracting from the first sector loads the second");

            TestDamage.Kill(rig.Player);
            yield return WaitFor(() => File.Exists(recordPath), "the death records the run");
            var record = JsonUtility.FromJson<RunRecord>(File.ReadAllLines(recordPath)[0]);
            Assert.AreEqual(RunRecord.Died, record.outcome);
            Assert.AreEqual(1, record.sectorsCleared);
            Assert.AreEqual("Sector 2", record.sector, "named by its run row");
            Assert.That(record.locales, Is.Empty, "a run without presentation draws no locales");
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator SectorRecapPausesBeforeUnloading_AndVictoryPlaysOnBehindItsRecap()
        {
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built, presentation: true);
            rig.Player.Damage.Health.SetFraction(.4f);
            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();
            yield return WaitFor(() => hostGo.GetComponentInChildren<RunRecapScreen>(), "sector recap appears");
            var recap = hostGo.GetComponentInChildren<RunRecapScreen>();
            Assert.AreEqual("EXTRACTED", recap.transform.Find("Panels/Recap/Body/Outcome").GetComponent<Text>().text);
            Assert.IsTrue(InSector("SectorA"));
            Assert.AreEqual(0f, Time.timeScale);
            var elapsed = rig.Tally.SecondsSurvived;
            yield return new WaitForSecondsRealtime(.15f);
            Assert.AreEqual(elapsed, rig.Tally.SecondsSurvived);
            Assert.IsFalse(File.Exists(recordPath));
            recap.transform.Find("Panels/Actions/Continue").GetComponent<Button>().onClick.Invoke();

            yield return WaitFor(() => InSector("SectorB") && Mathf.Abs(rig.Player.Damage.Health.Pct - .4f) < 1e-3f,
                "next sector finishes loading after dismissal");
            Assert.AreEqual(1f, Time.timeScale);
            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();
            yield return WaitFor(() => File.Exists(recordPath), "victory is recorded");
            Assert.AreEqual(1f, Time.timeScale, "the fight plays on behind victory, as it does behind defeat");
            Assert.IsFalse(rig.Player.Flight.enabled, "the winner stops taking input under the recap");
            Assert.IsTrue(rig.Player.Damage.IsInvulnerable, "nothing left in the sector can shoot the winner down");
            yield return WaitFor(() => hostGo.GetComponentInChildren<RunRecapScreen>(), "final recap appears");
            recap = hostGo.GetComponentInChildren<RunRecapScreen>();
            Assert.AreEqual("VICTORY", recap.GetComponentsInChildren<Text>(true).Single(text => text.name == "Outcome").text);
            Assert.IsNotNull(recap.transform.Find("Panels/Scoreboard/Body/Row1/CurrentRun"));
            Assert.AreEqual(1, File.ReadAllLines(recordPath).Length);
            UnityEngine.Object.Destroy(hostGo);
            yield return null;
            Assert.AreEqual(1f, Time.timeScale, "tearing down a paused host restores the clock");
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator PlaytestVictory_AsksForFeedback_AndKeepsTheWinnerParkedUntilSkipped()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built, presentation: true, playtest: true);
            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();
            yield return WaitFor(() => hostGo.GetComponentInChildren<RunRecapScreen>(), "sector recap appears");
            hostGo.GetComponentInChildren<RunRecapScreen>().transform.Find("Panels/Actions/Continue")
                .GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => InSector("SectorB"), "the next sector loads");
            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();
            yield return WaitFor(() => hostGo.GetComponentInChildren<RunRecapScreen>(), "victory recap appears");
            var recap = hostGo.GetComponentInChildren<RunRecapScreen>();
            Assert.AreEqual("VICTORY", recap.GetComponentsInChildren<Text>(true).Single(text => text.name == "Outcome").text);
            Assert.IsFalse(hostGo.GetComponentInChildren<RunFeedbackScreen>(), "feedback follows the recap");
            var prompt = recap.transform.Find("OutcomeIntro/ContinueHint");
            yield return WaitFor(() => prompt.gameObject.activeInHierarchy, "the victory banner asks to continue");
            input.Press(keyboard.spaceKey);
            yield return null;
            input.Release(keyboard.spaceKey);
            var button = recap.transform.Find("Panels/Actions/Continue").GetComponent<Button>();
            yield return WaitFor(button.IsInteractable, "the recap is ready to dismiss");
            button.onClick.Invoke();
            yield return WaitFor(() => hostGo.GetComponentInChildren<RunFeedbackScreen>(), "victory feedback appears");
            var feedback = hostGo.GetComponentInChildren<RunFeedbackScreen>();
            Assert.AreEqual("HOW DID THE RUN FEEL? WHAT FELT OFF?",
                feedback.transform.Find("Panel/Feedback/Body/Prompt").GetComponent<Text>().text);
            Assert.IsFalse(rig.Player.Flight.enabled);
            Assert.IsTrue(rig.Player.Damage.IsInvulnerable);
            input.Press(keyboard.escapeKey);
            yield return null;
            input.Release(keyboard.escapeKey);
            yield return WaitFor(() => !feedback && !rig.Player.Damage.IsInvulnerable, "skip releases the winner");
            Assert.IsFalse(File.Exists(new RunRecordStore(recordPath).FeedbackPath));
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator HeldMods_ShowOnTheHud_AndCarryIntoTheNextSector()
        {
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built, presentation: true);
            var hot = AssetDatabase.LoadAssetAtPath<WeaponMod>("Assets/Settings/Weapons/Mods/HotRounds.asset");
            rig.PickMod(hot);
            rig.PickMod(hot);
            Assert.AreEqual("×2", HotRoundsCount(rig));

            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();
            yield return WaitFor(() => hostGo.GetComponentInChildren<RunRecapScreen>(), "sector recap appears");
            hostGo.GetComponentInChildren<RunRecapScreen>().transform.Find("Panels/Actions/Continue")
                .GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => InSector("SectorB"), "the next sector loads after the recap");
            Assert.AreEqual("×2", HotRoundsCount(rig));
        }

        private static string HotRoundsCount(PlayerRig rig)
        {
            var readout = rig.Overlay.GetComponentInChildren<HeldModsReadout>(true);
            Assert.IsNotNull(readout);
            GameObject badge = null;
            for (var i = 0; i < readout.transform.childCount; i++)
            {
                var child = readout.transform.GetChild(i);
                if (!child.gameObject.activeSelf || child.name != "Hot rounds") continue;
                badge = child.gameObject;
                break;
            }

            Assert.IsNotNull(badge, "the Hot rounds badge is showing");
            return badge.transform.Find("Count").GetComponent<Text>().text;
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator ProductionJump_LaunchesNormally_HoldsRecap_ArrivesMoving_ThenTheFinalGateJumpsToo()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built, presentation: true, productionJump: true);
            Assert.IsNull(host.Jump, "Hangar launch never enters hyperspace.");
            Assert.IsTrue(rig.Player.Flight.enabled);
            rig.Player.Damage.Health.SetFraction(.6f);
            var first = host.ActiveSector;
            yield return EnterProductionZone(rig);
            Assert.IsNull(host.Jump, "Zone occupancy does not commit extraction.");
            input.Press(keyboard.fKey);
            InputSystem.Update();
            Assert.IsNotNull(host.Jump, "The production spine commits in the F callback.");
            Assert.IsFalse(rig.Player.Flight.enabled);
            input.Release(keyboard.fKey);
            InputSystem.Update();
            yield return WaitFor(() => host.Jump.Holding && hostGo.GetComponentInChildren<RunRecapScreen>(),
                "the extracted recap appears in hyperspace");
            var recap = hostGo.GetComponentInChildren<RunRecapScreen>();
            Assert.AreEqual("EXTRACTED", recap.transform.Find("Panels/Recap/Body/Outcome").GetComponent<Text>().text);
            var button = recap.transform.Find("Panels/Actions/Continue").GetComponent<Button>();
            yield return WaitFor(button.IsInteractable, "Continue waits for the destination and its locale blend");
            Assert.AreNotSame(first, host.ActiveSector);
            Assert.AreEqual(1f, host.Jump.State.LocaleBlend);
            Assert.AreEqual(0f, Time.timeScale);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.IsTrue(host.Jump.Holding, "Hyperspace waits for the player.");
            button.onClick.Invoke();
            yield return WaitFor(() => !host.Jump, "Continue completes arrival");
            Assert.IsTrue(rig.Player.Flight.enabled);
            Assert.Greater(rig.Player.Body.linearVelocity.magnitude, 1f, "Control returns with momentum.");
            Assert.AreEqual(.6f, rig.Player.Damage.Health.Pct, .02f);
            yield return EnterProductionZone(rig);
            input.Press(keyboard.fKey);
            InputSystem.Update();
            Assert.IsNotNull(host.Jump, "The final gate commits the victory jump.");
            input.Release(keyboard.fKey);
            InputSystem.Update();
            yield return WaitFor(() => hostGo.GetComponentInChildren<RunRecapScreen>(), "victory appears");
            recap = hostGo.GetComponentInChildren<RunRecapScreen>();
            Assert.AreEqual("VICTORY", recap.GetComponentsInChildren<Text>(true).Single(text => text.name == "Outcome").text);
            yield return WaitFor(RecapShowing, "the victory banner shows");
            Assert.IsNotNull(host.Jump, "the jump holds through the victory banner");
            var record = JsonUtility.FromJson<RunRecord>(File.ReadAllLines(recordPath)[0]);
            Assert.AreEqual(2, record.sectorsCleared);
            var prompt = recap.transform.Find("OutcomeIntro/ContinueHint");
            yield return WaitFor(() => prompt.gameObject.activeInHierarchy, "the victory banner asks to continue");
            input.Press(keyboard.spaceKey);
            yield return null;
            input.Release(keyboard.spaceKey);
            button = recap.transform.Find("Panels/Actions/Continue").GetComponent<Button>();
            yield return WaitFor(button.IsInteractable, "the recap is ready to dismiss");
            button.onClick.Invoke();
            yield return WaitFor(() => !rig.Player.gameObject.activeInHierarchy, "the run parks");
            Assert.IsNull(host.Jump, "the victory jump is gone once the run parks");
            yield return host.Shutdown();
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator FirstProductionSector_CarriesFactionEliteAndUnlock_ThenDropsTheDeadSector()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built, productionJump: true, presentation: true);
            var moments = (RunMomentStream)typeof(GameHost)
                .GetField("moments", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(host);

            var entered = moments.Moments.OfType<SectorEntered>().First();
            var faction = host.ActiveSector.GetComponentInChildren<SectorFaction>().Faction.id;
            Assert.AreEqual(1, entered.Sector);
            Assert.IsNotEmpty(entered.Faction);
            Assert.AreEqual(faction, entered.Faction);

            var hunt = host.ActiveSector.GetComponentInChildren<SectorHunt>();
            var elite = host.ActiveSector.GetComponentInChildren<EliteEncounter>();
            var first = host.ActiveSector;
            yield return EnterProductionZone(rig, creditPlayer: true);

            var announced = moments.Moments.OfType<EliteAnnounced>().Single();
            var beaten = moments.Moments.OfType<EliteBeaten>().Single();
            Assert.AreEqual(1, announced.Sector);
            Assert.AreEqual(1, beaten.Sector);
            Assert.AreEqual(faction, announced.Faction);
            Assert.AreEqual(faction, beaten.Faction);
            var earned = moments.Moments.OfType<ShipEarned>().Single();
            Assert.AreEqual(1, earned.Sector);
            Assert.AreEqual(faction, earned.Faction);

            input.Press(keyboard.fKey);
            InputSystem.Update();
            Assert.IsNotNull(host.Jump, "The production spine commits in the F callback.");
            input.Release(keyboard.fKey);
            InputSystem.Update();
            yield return WaitFor(() => host.Jump && host.Jump.Holding && hostGo.GetComponentInChildren<RunRecapScreen>(),
                "the extracted recap appears in hyperspace");
            var button = hostGo.GetComponentInChildren<RunRecapScreen>().transform.Find("Panels/Actions/Continue")
                .GetComponent<Button>();
            yield return WaitFor(button.IsInteractable, "the next sector is loaded");
            Assert.AreNotSame(first, host.ActiveSector);

            AssertNoSectorMoments(typeof(SectorHunt), hunt, "PatrolSpotted");
            AssertNoSectorMoments(typeof(SectorHunt), hunt, "AlarmRaised");
            AssertNoSectorMoments(typeof(SectorHunt), hunt, "PatrolSilenced");
            AssertNoSectorMoments(typeof(EliteEncounter), elite, "Announced");
            AssertNoSectorMoments(typeof(EliteEncounter), elite, "Beaten");
            yield return host.Shutdown();
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator JumpTravel_WithAWeaponPool_ShowsNoWeaponPick_AndArrivesWithTheSameKit()
        {
            PlayerRig rig = null;
            var pool = AssetDatabase.LoadAssetAtPath<ItemSubset>("Assets/Settings/Ships/PlayerLoadout.asset");
            yield return BootToTheFirstSector(built => rig = built, presentation: true, jumpTravel: true,
                hangarOffer: pool);
            var carried = new[] { rig.Player.Weapons.PrimaryMountPrefab, rig.Player.Weapons.SecondaryMountPrefab };
            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();
            yield return WaitFor(() => host.Jump && host.Jump.Holding && hostGo.GetComponentInChildren<RunRecapScreen>(),
                "the extracted recap appears in hyperspace");
            var button = hostGo.GetComponentInChildren<RunRecapScreen>().transform.Find("Panels/Actions/Continue")
                .GetComponent<Button>();
            yield return WaitFor(button.IsInteractable, "Continue waits for the destination");
            button.onClick.Invoke();

            yield return WaitFor(() => !host.Jump, "Continue completes arrival with no pick between");
            Assert.IsFalse(hostGo.GetComponentInChildren<WeaponPickScreen>(), "the jump holds no weapon pick");
            CollectionAssert.AreEqual(carried,
                new[] { rig.Player.Weapons.PrimaryMountPrefab, rig.Player.Weapons.SecondaryMountPrefab });
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator DealtSectors_ShowTheirOwnLocales_TheJumpBlendsToTheNext_AndTheRecordNotesBoth()
        {
            var pool = new[] { LocalePath, "Assets/Prefabs/Locales/CopperTurquoise.prefab" }
                .Select(path => AssetDatabase.LoadAssetAtPath<LocaleSky>(path)).ToArray();
            yield return BootToTheFirstSector(_ => { }, presentation: true, jumpTravel: true, locales: pool);
            var first = LocaleInstances.Shown();
            Assert.That(pool.Select(locale => locale.name), Has.Member(first), "the first sector shows its own locale");
            var second = pool.Single(locale => locale.name != first).name;

            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();
            yield return WaitFor(() => host.Jump && host.Jump.Holding && hostGo.GetComponentInChildren<RunRecapScreen>(),
                "the extracted recap appears in hyperspace");
            Assert.IsTrue(LocaleInstances.Loaded(second), "the jump backdrop holds the next sector's drawn locale");
            var button = hostGo.GetComponentInChildren<RunRecapScreen>().transform.Find("Panels/Actions/Continue")
                .GetComponent<Button>();
            yield return WaitFor(button.IsInteractable, "Continue waits for the destination and its locale blend");
            Assert.That(LocaleInstances.Shown(), Is.EqualTo(second), "the next sector shows the jump's locale");
            button.onClick.Invoke();
            yield return WaitFor(() => !host.Jump, "Continue completes arrival");

            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();
            yield return WaitFor(() => File.Exists(recordPath), "the finished run is recorded");
            var record = JsonUtility.FromJson<RunRecord>(File.ReadAllLines(recordPath)[0]);
            Assert.That(record.locales, Is.EqualTo(new[] { first, second }));
            yield return host.Shutdown();
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator FailedSectorWithJumpTravel_TakesTheRecapPathWithoutAJump()
        {
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built, presentation: true, jumpTravel: true);
            host.ActiveSector.GetComponent<ExtractOnCueModule>().Fail();
            Assert.IsNull(host.Jump, "a failed result never starts a jump");
            Assert.IsTrue(rig.Player.Flight.enabled);
            yield return WaitFor(() => hostGo.GetComponentInChildren<RunRecapScreen>(), "the sector recap appears");
            hostGo.GetComponentInChildren<RunRecapScreen>().transform.Find("Panels/Actions/Continue")
                .GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => InSector("SectorB"), "the next sector loads after the recap");
            Assert.IsNull(host.Jump);
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator JumpFromBastionToVeil_ReturnsControlAtTheStart_WithRoomToCoast()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            PlayerRig rig = null;
            var deal = new[] { TestAssets.Dealt("bastion", 0), TestAssets.Dealt("veil", 1) };
            yield return BootToTheFirstSector(built => rig = built, presentation: true, productionJump: true,
                productionDeal: deal);
            yield return EnterProductionZone(rig);
            var direction = host.ActiveSector.GetComponentInChildren<FixedJumpGate>().transform.up;
            input.Press(keyboard.fKey);
            InputSystem.Update();
            input.Release(keyboard.fKey);
            InputSystem.Update();
            yield return WaitFor(() => host.Jump && host.Jump.Holding && hostGo.GetComponentInChildren<RunRecapScreen>(),
                "Bastion extraction reaches the recap");
            var button = hostGo.GetComponentInChildren<RunRecapScreen>().transform.Find("Panels/Actions/Continue")
                .GetComponent<Button>();
            yield return WaitFor(button.IsInteractable, "Veil is loaded");
            Assert.IsTrue(InSector("VeilSector"));
            var ship = rig.Player;
            var start = GamePlane.PlanePointToWorld(host.ActiveSector.StartPoint);
            var velocity = direction * (ship.MaxSpeed * host.jumpFeel.arrivalSpeedFraction);
            button.onClick.Invoke();
            yield return WaitFor(() => !host.Jump, "arrival returns control");
            Assert.IsTrue(ship.Flight.enabled && ship.Movement.enabled);
            Assert.IsTrue(ship.Colliders.Any(c => c.enabled && !c.isTrigger));
            Assert.That(Vector3.Distance(ship.Body.position, start), Is.LessThan(.01f));
            Assert.That(Vector3.Distance(ship.Body.linearVelocity, velocity), Is.LessThan(.1f));

            var hull = ship.Damage.Health.Pct;
            var shield = ship.Damage.Shield.Pct;
            var origin = ship.Body.position;
            ship.Body.linearDamping = 0f;
            for (var i = 0; i < Mathf.CeilToInt(2f / Time.fixedDeltaTime); i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.AreEqual(hull, ship.Damage.Health.Pct);
                Assert.AreEqual(shield, ship.Damage.Shield.Pct);
                Assert.That(Vector3.Distance(ship.Body.linearVelocity, velocity), Is.LessThan(.1f));
            }
            Assert.GreaterOrEqual(Vector3.Dot(ship.Body.position - origin, direction), 1.95f * velocity.magnitude);
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator JumpThatFaultsPartway_ReleasesTheShip_AndShutdownSurfacesTheFault()
        {
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built, presentation: true, jumpTravel: true);
            var destination = templates[1];
            destination.GetComponent<Sector>().SetManifest(null, null,
                new SectorModule[] { destination.AddComponent<ThrowingSetupModule>() });
            var player = rig.Player;
            var colliders = player.Colliders.Select(collider => collider.enabled).ToArray();
            LogAssert.Expect(LogType.Exception, new Regex(Regex.Escape(ThrowingSetupModule.Fault.Message)));
            host.ActiveSector.GetComponent<ExtractOnCueModule>().Extract();
            Assert.IsNotNull(host.Jump, "extraction commits the jump");
            ThrowingSetupModule fault = null;
            yield return WaitFor(() =>
            {
                fault = host.ActiveSector ? host.ActiveSector.GetComponent<ThrowingSetupModule>() : null;
                return fault && fault.Entered;
            }, "the jump transfers into the destination's setup");
            Assert.AreEqual(0f, Time.timeScale, "the hyperspace recap holds the clock");
            Assert.IsTrue(hostGo.GetComponentInChildren<LocaleBackdropPair>(), "the backdrop is built");
            Assert.IsFalse(player.Flight.enabled, "the jump owns the ship");
            var start = GamePlane.PlanePointToWorld(host.ActiveSector.StartPoint);
            fault.AllowThrow = true;
            yield return WaitFor(() => !host.Jump, "the destination setup faults and the jump exits");
            yield return WaitFor(() => !hostGo.GetComponentInChildren<RunRecapScreen>(), "the hyperspace recap closes");
            Assert.IsTrue(player.Flight.enabled && player.Movement.enabled);
            Assert.That(Vector3.Distance(player.Body.position, start), Is.LessThan(.01f));
            Assert.That(player.Colliders.Select(collider => collider.enabled), Is.EqualTo(colliders));
            Assert.IsFalse(player.Damage.IsInvulnerable);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(hostGo.GetComponentInChildren<LocaleBackdropPair>(), "the backdrop is destroyed");
            var shutdown = host.Shutdown();
            Assert.That(Assert.Catch(() => shutdown.MoveNext()), Is.SameAs(ThrowingSetupModule.Fault));
            hostGo.GetComponent<UnitService>().Clear();
            DestroyTestObject(hostGo);
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator SectorLocaleUnlikeTheIdleLocale_KeepsTheShipLockLayer_AndRecordsTheDirectorsShips()
        {
            var idle = AssetDatabase.LoadAssetAtPath<LocaleSky>("Assets/Prefabs/Locales/CopperTurquoise.prefab");
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built, presentation: true, productionJump: true,
                idleLocale: idle);
            Assert.AreNotSame(idle, host.stagedDeal(new System.Random(0))[0].Locale,
                "test premise: the sector's locale differs from the idle locale");
            for (var frame = 0; frame < 30; frame++) yield return null;
            Assert.IsTrue(GameObject.Find("Ship lock overlay"), "the ship lock layer outlives the idle locale");
            yield return SendTheOpeningWave();
            var director = host.ActiveSector.GetComponentInChildren<WaveDirector>();
            var patrols = host.ActiveSector.GetComponentInChildren<SectorHunt>().Spawned;
            var enemies = hostGo.GetComponent<UnitService>().ActiveRegistry.ActiveShips
                .Count(ship => ship != rig.Player && !patrols.Contains(ship));
            Assert.AreEqual(enemies, director.Spawned.Count, "the director records every ship it spawns");
        }

        private IEnumerator EnterProductionZone(PlayerRig rig, bool creditPlayer = false)
        {
            var objectives = host.GetComponent<ObjectiveService>();
            var spine = host.ActiveSector.Module<PhaseSpineModule>();
            var elite = (EliteEncounter)spine.Elite;
            yield return spine.RepairRelays ? RestoreTheRelays(rig, spine, objectives) : BreakThePylons(rig);
            yield return WaitFor(() => elite.Present, "the finished fight summons the sector's elite");
            TestDamage.Kill(elite.Ship, creditPlayer ? rig.Player : null);
            yield return WaitFor(() => objectives.SpineStep == PhaseSpineModule.StepExtract, "the elite's death opens the exit");
            MovePlayer(rig, objectives.SpineTarget.position);
            yield return WaitFor(() => rig.Player.Flight.enabled && objectives.SpineTracker.CurrentPrompt?.Action == "JUMP",
                "the open exit offers the jump, with any rival close-up over");
        }

        private IEnumerator RestoreTheRelays(PlayerRig rig, PhaseSpineModule spine, ObjectiveService objectives)
        {
            yield return SendTheOpeningWave();
            foreach (var ship in spine.Director.Spawned.ToArray()) TestDamage.Kill(ship);
            yield return WaitFor(() => spine.Director.Alive == 0, "the opening wave clears");
            for (var relay = 0; relay < RepairRelayRun.Count; relay++)
            {
                var site = RepairRelayRun.Clearing(host.ActiveSector.StartPoint, relay, 0f).Center;
                MovePlayer(rig, GamePlane.PlanePointToWorld(site));
                objectives.Tick(RepairRelayRun.Seconds);
            }
            MovePlayer(rig, host.ActiveSector.GetComponentInChildren<FixedJumpGate>().transform.position);
            objectives.Tick(.1f);
        }

        private IEnumerator BreakThePylons(PlayerRig rig)
        {
            var pylons = Array.Empty<StrongpointPylon>();
            yield return WaitFor(() =>
            {
                pylons = host.ActiveSector.GetComponentsInChildren<StrongpointPylon>();
                return pylons.Length == PhaseSpineModule.GuardedSiteCount;
            }, "both pylons stand");
            foreach (var pylon in pylons)
                pylon.TakeDamage(new DamageInfo(1000f, DamageKind.Laser, rig.Player.Id, 0f, Vector3.zero,
                    pylon.transform.position, attacker: rig.Player));
        }

        private IEnumerator SendTheOpeningWave()
        {
            var spine = host.ActiveSector.Module<PhaseSpineModule>();
            spine.ModPickClosed();
            yield return WaitFor(() => spine.Director.Spawned.Count > 0, "closing the pick sends the opening wave");
        }

        private static void MovePlayer(PlayerRig rig, Vector3 position)
        {
            rig.Player.transform.position = position;
            rig.Player.Body.position = position;
            rig.Player.Body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private bool InSector(string templateName) =>
            host.ActiveSector && host.ActiveSector.name.StartsWith(templateName, StringComparison.Ordinal);

        // The screen exists before the HUD fades; showing means a visible banner or card.
        private bool RecapShowing()
        {
            var recap = hostGo.GetComponentInChildren<RunRecapScreen>();
            if (!recap) return false;
            var banner = recap.transform.Find("OutcomeIntro");
            return recap.transform.Find("Panels").GetComponent<CanvasGroup>().alpha > 0f
                   || banner && banner.gameObject.activeSelf;
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator Death_CentersTheCameraAndKeepsShipsFlying_ThenRestoresTheNextRun()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built, presentation: true);
            var observer = hostGo.GetComponentInChildren<ObserverCam>();
            var units = hostGo.GetComponent<UnitService>();
            var enemy = units.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 1,
                rig.Player.transform.position + GamePlane.Right * 50f, GamePlane.Rotation, null);
            observer.SetManualZoom(12f);
            yield return new WaitForSecondsRealtime(.5f);
            var deathPosition = rig.Player.transform.position;
            observer.transform.position = deathPosition + GamePlane.Right * 30f - GamePlane.Normal * 10f;
            var initialZoom = observer.Cam.orthographicSize;
            TestDamage.Kill(rig.Player);
            yield return null;
            yield return new WaitForSecondsRealtime(host.recapFeel.HudFadeSeconds + .1f);
            Assert.AreEqual(0f, rig.Overlay.GetComponent<CanvasGroup>().alpha);
            Assert.Less(Vector2.Distance(GamePlane.WorldPointToPlane(observer.transform.position),
                GamePlane.WorldPointToPlane(deathPosition)), 9f, "the camera moves onto the death location");
            Assert.AreEqual(1f, Time.timeScale, "the explosion keeps simulating");
            Assert.IsFalse(RecapShowing(), "the explosion gets an unobstructed beat");
            yield return AsyncAssert.WaitUntil(RecapShowing, 1.1f, "the banner starts before particle cleanup ends");
            var recap = hostGo.GetComponentInChildren<RunRecapScreen>();
            yield return new WaitForSecondsRealtime(host.recapFeel.BannerInSeconds + .1f);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(initialZoom, observer.Cam.orthographicSize, .1f);
            Assert.Less(Vector2.Distance(GamePlane.WorldPointToPlane(observer.transform.position),
                GamePlane.WorldPointToPlane(deathPosition)), .1f);
            enemy.Body.linearVelocity = GamePlane.Right * 10f;
            var enemyPosition = enemy.transform.position;
            yield return new WaitForSecondsRealtime(.25f);
            Assert.Greater(Vector3.Distance(enemyPosition, enemy.transform.position), .5f,
                "surviving ships keep flying behind the banner");
            var details = recap.transform.Find("Panels").GetComponent<CanvasGroup>();
            Assert.AreEqual(0f, details.alpha);
            input.Press(keyboard.enterKey);
            yield return null;
            input.Release(keyboard.enterKey);
            yield return AsyncAssert.WaitUntil(() => details.interactable, 1f, "the tuned transition reveals the breakdown");
            Assert.IsFalse(recap.Continued, "the advancing press does not submit the result");
            Assert.AreEqual(1f, Time.timeScale);
            enemy.Body.linearVelocity = GamePlane.Right * 10f;
            enemyPosition = enemy.transform.position;
            yield return new WaitForSecondsRealtime(.25f);
            Assert.Greater(Vector3.Distance(enemyPosition, enemy.transform.position), .5f,
                "surviving ships keep flying behind the breakdown");
            TestDamage.Kill(enemy);
            observer.transform.position += GamePlane.Right * 5f;
            yield return new WaitForSecondsRealtime(.5f);
            Assert.Less(Vector2.Distance(GamePlane.WorldPointToPlane(observer.transform.position),
                GamePlane.WorldPointToPlane(deathPosition)), .1f, "death framing works without active subjects");
            recap.transform.Find("Panels/Actions/Continue").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => rig.Player.gameObject.activeInHierarchy && rig.Tally.SecondsSurvived > 0f,
                "the next run starts");
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(observer.enabled);
            Assert.AreEqual(12f, observer.ManualZoom);
            Assert.AreEqual(1f, rig.Overlay.GetComponent<CanvasGroup>().alpha);
            Assert.IsTrue(rig.Overlay.GetComponent<Canvas>().enabled);
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator Defeat_ReturnsToAResponsiveHangar_AndRelaunches()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            PlayerRig rig = null;
            var offer = AssetDatabase.LoadAssetAtPath<GameHost>(GameHostPrefabPath).hangarOffer;
            yield return BootToTheFirstSector(built => rig = built, presentation: true, hangarOffer: offer,
                checkHangar: console => ExerciseConsole(console, mouse, keyboard));
            TestDamage.Kill(rig.Player);
            yield return WaitFor(() => hostGo.GetComponentInChildren<RunRecapScreen>(), "defeat recap appears");
            var recap = hostGo.GetComponentInChildren<RunRecapScreen>();
            yield return WaitFor(() => recap.transform.Find("OutcomeIntro/ContinueHint").gameObject.activeInHierarchy,
                "defeat banner awaits input");
            input.Press(keyboard.enterKey);
            yield return null;
            input.Release(keyboard.enterKey);
            var button = recap.transform.Find("Panels/Actions/Continue").GetComponent<Button>();
            yield return WaitFor(button.IsInteractable, "defeat breakdown awaits Continue");
            var rect = (RectTransform)button.transform;
            yield return Click(mouse, RectTransformUtility.WorldToScreenPoint(
                rect.GetComponentInParent<Canvas>().rootCanvas.worldCamera, rect.TransformPoint(rect.rect.center)));
            yield return WaitFor(() => hostGo.GetComponentInChildren<HangarConsole>(), "the hangar returns after defeat");
            Assert.IsFalse(recap);
            var returned = hostGo.GetComponentInChildren<HangarConsole>();
            Assert.IsInstanceOf<Cannons>(returned.Selection.Weapon, "the hangar opens on the prior primary");
            yield return ExerciseConsole(returned, mouse, keyboard);
            yield return WaitFor(() => !returned && rig.Player.gameObject.activeInHierarchy &&
                rig.Tally.SecondsSurvived > 0f && InSector("SectorA"), "relaunch starts a fresh run");
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator LaunchAgain_AfterDefeat_SkipsTheHangar_AndRestartsInTheHangarLoadout()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            PlayerRig rig = null;
            yield return BootToTheFirstSector(built => rig = built, presentation: true);
            var offer = AssetDatabase.LoadAssetAtPath<GameHost>(GameHostPrefabPath).hangarOffer;
            host.hangarOffer = offer;
            host.hangarConsolePrefab =
                AssetDatabase.LoadAssetAtPath<HangarConsole>("Assets/Prefabs/UI/HangarConsole.prefab");
            var hangarPrimary = rig.Loadout.PrimaryWeapon;
            var hangarSecondary = rig.Loadout.SecondaryWeapon;
            var railgun = AssetDatabase.LoadAssetAtPath<WeaponComponent>("Assets/Prefabs/Weapons/Railgun.prefab");
            var hot = AssetDatabase.LoadAssetAtPath<WeaponMod>("Assets/Settings/Weapons/Mods/HotRounds.asset");
            rig.PickMod(hot);
            rig.SwapWeapon(railgun);
            Assert.AreSame(railgun, rig.Player.Weapons.PrimaryMountPrefab);
            Assert.IsNotEmpty(rig.Mods.PickedNames());
            var ended = host.ActiveSector;

            TestDamage.Kill(rig.Player);
            yield return WaitFor(() => hostGo.GetComponentInChildren<RunRecapScreen>(), "defeat recap appears");
            var recap = hostGo.GetComponentInChildren<RunRecapScreen>();
            yield return WaitFor(() => recap.transform.Find("OutcomeIntro/ContinueHint").gameObject.activeInHierarchy,
                "defeat banner awaits input");
            input.Press(keyboard.enterKey);
            yield return null;
            input.Release(keyboard.enterKey);
            var launch = recap.transform.Find("Panels/Actions/LaunchAgain").GetComponent<Button>();
            yield return WaitFor(launch.IsInteractable, "defeat breakdown awaits Launch Again");
            launch.onClick.Invoke();

            yield return WaitFor(() => host.ActiveSector && host.ActiveSector != ended && InSector("SectorA") &&
                rig.Player.gameObject.activeSelf && rig.Tally.SecondsSurvived > 0f &&
                rig.Player.Weapons.PrimaryMountPrefab == hangarPrimary &&
                !hostGo.GetComponentInChildren<HangarConsole>() && !hostGo.GetComponentInChildren<PauseScreen>(),
                "launch again skips the hangar and starts sector 1 in the hangar loadout, unpaused");
            Assert.AreSame(hangarSecondary, rig.Player.Weapons.SecondaryMountPrefab);
            Assert.IsEmpty(rig.Mods.PickedNames());
            Assert.AreEqual(1f, rig.Player.Weapons.Primary.Mods.Factor(WeaponModField.Damage), 1e-4f);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(rig.Player.Flight.enabled);
        }

        private IEnumerator ExerciseConsole(HangarConsole console, Mouse mouse, Keyboard keyboard)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            var ship = console.Selection.Ship;
            yield return ClickControl(console, console.NextButton, mouse);
            Assert.AreNotSame(ship, console.Selection.Ship, "mouse cycles the ship");
            yield return ClickControl(console, console.PreviousButton, mouse);
            Assert.AreSame(ship, console.Selection.Ship, "mouse returns to the starter");
            var weapons = console.WeaponDisplay.GetComponent<HangarWeaponDisplayView>();
            console.WeaponDisplay.DisplayCamera.Render();
            Canvas.ForceUpdateCanvases();
            yield return ClickGlass(console, console.WeaponDisplay, console.WeaponScreenGlass,
                weapons.Tab(WeaponSlot.Secondary), mouse);
            Assert.AreEqual(WeaponSlot.Secondary, console.Selection.ShownWeaponSlot, "mouse selects ordnance");
            var ordnance = console.Selection.Ordnance;
            yield return ClickControl(console, console.WeaponNextButton, mouse);
            Assert.AreNotSame(ordnance, console.Selection.Ordnance, "mouse cycles ordnance");
            yield return ClickControl(console, console.WeaponPreviousButton, mouse);
            Assert.AreSame(ordnance, console.Selection.Ordnance, "mouse returns to prior ordnance");
            input.Press(keyboard.zKey);
            yield return null;
            input.Release(keyboard.zKey);
            Assert.AreEqual(WeaponSlot.Primary, console.Selection.ShownWeaponSlot, "keyboard selects primary");
            var primary = console.Selection.Weapon;
            input.Press(keyboard.eKey);
            yield return null;
            input.Release(keyboard.eKey);
            Assert.AreNotSame(primary, console.Selection.Weapon, "keyboard cycles primary");
            for (var i = 0; i < 10 && !(console.Selection.Weapon as Cannons); i++)
                yield return ClickControl(console, console.WeaponNextButton, mouse);
            Assert.IsInstanceOf<Cannons>(console.Selection.Weapon, "the selected primary is the Cannon");
            yield return ClickControl(console, console.LaunchButton, mouse);
            Assert.IsTrue(console.InputLocked, "mouse launches");
        }

        private IEnumerator ClickGlass(HangarConsole console, HangarDisplay display, MeshRenderer glass, Button button,
            Mouse mouse)
        {
            var rect = (RectTransform)button.transform;
            var pixel = display.DisplayCamera.WorldToScreenPoint(rect.TransformPoint(rect.rect.center));
            var uv = new Vector2(pixel.x / display.Resolution.x, pixel.y / display.Resolution.y);
            var surface = new MeshSurface(glass.GetComponent<MeshFilter>().sharedMesh);
            var viewport = console.HardwareCamera.WorldToViewportPoint(
                glass.transform.TransformPoint(surface.LocalPoint(uv)));
            var frame = console.CompositeImage.rectTransform;
            var local = new Vector2(Mathf.Lerp(frame.rect.xMin, frame.rect.xMax, viewport.x),
                Mathf.Lerp(frame.rect.yMin, frame.rect.yMax, viewport.y));
            yield return Click(mouse, RectTransformUtility.WorldToScreenPoint(null, frame.TransformPoint(local)));
        }

        private IEnumerator ClickControl(HangarConsole console, Transform control, Mouse mouse)
        {
            var viewport = console.HardwareCamera.WorldToViewportPoint(control.GetComponent<Renderer>().bounds.center);
            var rect = console.CompositeImage.rectTransform;
            var local = new Vector2(Mathf.Lerp(rect.rect.xMin, rect.rect.xMax, viewport.x),
                Mathf.Lerp(rect.rect.yMin, rect.rect.yMax, viewport.y));
            yield return Click(mouse, RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(local)));
        }

        private IEnumerator Click(Mouse mouse, Vector2 point)
        {
            input.Set(mouse.position, point);
            yield return null;
            input.Press(mouse.leftButton);
            yield return null;
            input.Release(mouse.leftButton);
            yield return null;
        }

        private IEnumerator BootToTheFirstSector(Action<PlayerRig> onBuilt, bool presentation = false,
            bool productionJump = false, bool jumpTravel = false, ItemSubset hangarOffer = null,
            DealtSector[] productionDeal = null,
            LocaleSky idleLocale = null, LocaleSky[] locales = null, bool playtest = false,
            Func<HangarConsole, IEnumerator> checkHangar = null)
        {
            var locale = AssetDatabase.LoadAssetAtPath<LocaleSky>(LocalePath);
            hostGo = new GameObject("TestHost");
            hostGo.SetActive(false);
            templates = productionJump
                ? Array.Empty<GameObject>()
                : new[] { NewSectorTemplate("SectorA"), NewSectorTemplate("SectorB") };
            foreach (var template in templates) template.SetActive(false);
            foreach (var template in templates) template.transform.SetParent(hostGo.transform);
            host = hostGo.AddComponent<GameHost>();
            if (presentation)
            {
                var prefabAudio = AssetDatabase.LoadAssetAtPath<GameObject>(GameHostPrefabPath).GetComponent<UIScreenAudio>();
                ComponentUtility.CopyComponent(prefabAudio);
                ComponentUtility.PasteComponentAsNew(hostGo);
            }
            // Given locales, each template is its own run sector showing one of them, and the host deals the run.
            host.sessionProfile = new SessionProfile
            {
                run = locales == null
                    ? TestAssets.TrialRun()
                    : SectorRun.Create(templates.Select((t, i) => TestAssets.ScratchRunSector(
                        t.GetComponent<Sector>(), locale: locales[i])).ToArray()),
                idleLocale = idleLocale,
                presentation = presentation
            };
            if (locales == null)
                host.stagedDeal = TestAssets.StagedEveryRun(productionJump
                    ? productionDeal ?? new[] { 0, 1 }.Select(position => TestAssets.Dealt(position).Under(locale)).ToArray()
                    : TestAssets.PlainDeal(locale, Array.ConvertAll(templates, t => t.GetComponent<Sector>())));
            host.playerRig = AssetDatabase.LoadAssetAtPath<PlayerRig>(RigPrefabPath);
            host.observerCamPrefab = AssetDatabase.LoadAssetAtPath<ObserverCam>(ObserverCamPrefabPath);
            host.recapFeel = AssetDatabase.LoadAssetAtPath<RecapFeelProfile>(RecapFeelPath);
            host.runRecordPath = recordPath;
            host.hangarOffer = hangarOffer;
            host.buildIdentity = (out BuildIdentity identity, out string failure) =>
            {
                identity = new BuildIdentity { commit = "test-commit", playtest = playtest };
                failure = null;
                return true;
            };
            if (productionJump || jumpTravel)
            {
                host.jumpFeel = AssetDatabase.LoadAssetAtPath<SectorJumpProfile>("Assets/Settings/Game/SectorJumpTuning.asset");
                host.jumpFeature = AssetDatabase.LoadAssetAtPath<SectorJumpFeature>("Assets/Settings/Rendering/SectorJumpFeature.asset");
            }
            if (productionJump || checkHangar != null)
                host.hangarConsolePrefab = AssetDatabase.LoadAssetAtPath<HangarConsole>("Assets/Prefabs/UI/HangarConsole.prefab");
            if (checkHangar != null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameHost>(GameHostPrefabPath);
                host.hangarCameraPrefab = prefab.hangarCameraPrefab;
                var source = new SerializedObject(prefab).FindProperty("splashPrefab");
                var target = new SerializedObject(host);
                target.FindProperty("splashPrefab").objectReferenceValue = source.objectReferenceValue;
                target.ApplyModifiedPropertiesWithoutUndo();
            }
            hostGo.SetActive(true);
            if (productionJump || checkHangar != null)
            {
                yield return WaitFor(() => hostGo.GetComponentInChildren<HangarConsole>(), "the hangar opens");
                Assert.IsNull(host.Jump);
                var console = hostGo.GetComponentInChildren<HangarConsole>();
                if (checkHangar != null) yield return checkHangar(console);
                else console.Launch();
            }

            PlayerRig rig = null;
            yield return WaitFor(() =>
            {
                rig = hostGo.GetComponentInChildren<PlayerRig>();
                return rig && rig.Tally.SecondsSurvived > 0f &&
                       (productionJump ? InSector(productionDeal?[0].Layout.name ?? "ShoalSector")
                           : InSector("SectorA") || locales != null && InSector("SectorB"));
            }, "the host started a run in the first sector");
            onBuilt(rig);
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

        private static void AssertNoSectorMoments(Type owner, object source, string eventName)
        {
            var field = owner.GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, eventName);
            var handler = (Delegate)field.GetValue(source);
            if (handler == null) return;
            Assert.IsFalse(handler.GetInvocationList().Any(listener => listener.Target is SectorMoments), eventName);
        }

        private static IEnumerator WaitFor(Func<bool> condition, string what) =>
            AsyncAssert.WaitUntil(condition, StepTimeoutSec, what);
    }
}
#endif
