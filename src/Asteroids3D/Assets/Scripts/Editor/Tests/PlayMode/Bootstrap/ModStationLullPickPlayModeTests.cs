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
using Objectives.Presentation;
using Ships.Command;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Stations;
using Substrate.Services.Locales;
using Substrate.Services.Objectives;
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
    /// first dock's pick and introduces the wave that the player clears before repairing the first relay.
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
        public IEnumerator OpeningSector_ClosingThePickIntroducesTheWaveBeforeTheRelays([Values(true, false)] bool tutorialOn)
        {
            TutorialSetting.Set(tutorialOn);
            yield return BootToTheTrialSector(presentation: true, guided: true, authoredRelays: true);
            rig.Player.Damage.AlwaysInvulnerable = true;
            var hunt = ActiveSector().Module<PhaseSpineModule>().Hunt;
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
            yield return WaitFor(() => hunt.Alarmed, "closing the pick, taken or skipped, sounds the opening alarm");
            Assert.Greater(Time.timeScale, 0f, "the pick has given the clock back");
            Assert.IsFalse(Cue().Active, "The alarm introduces the wave with no relay objective.");
            Assert.AreEqual(0, alarmLines, "the alarm line waits after the banner");
            var director = ActiveSector().Spawners.OfType<WaveDirector>().Single();
            yield return WaitFor(() => director.Spawned.Count > 0, "the opening wave arrives after the alarm");
            Assert.IsTrue(hunt.Released);
            Assert.IsFalse(Cue().Active, "The relay stays hidden while the wave is alive.");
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

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator ShoalRelays_PauseRepair_PreserveAttackers_AndUnlockFixedExtraction()
        {
            yield return BootToTheTrialSector(presentation: false, authoredRelays: true);
            rig.Player.Damage.AlwaysInvulnerable = true;
            var sector = ActiveSector();
            var stations = StationsPlaced();
            var director = sector.Spawners.OfType<WaveDirector>().Single();
            var spine = sector.Module<PhaseSpineModule>();
            var objectives = hostGo.GetComponent<ObjectiveService>();
            var elite = (EliteEncounter)spine.Elite;
            var first = GamePlane.PlanePointToWorld(spine.RelayPosition(sector, 0));
            var second = GamePlane.PlanePointToWorld(spine.RelayPosition(sector, 1));

            yield return FlyInto(stations.Stations[0]);
            yield return WaitFor(() => director.Spawned.Count > 0, "the headless claim introduces the opening wave");
            Assert.IsTrue(spine.Hunt.Alarmed && spine.Hunt.Released);
            var opening = director.Spawned.ToArray();
            Assert.That(opening.Length, Is.GreaterThan(1), "The opening wave has a leader and escorts.");
            var hero = rig.Player.transform.position;
            foreach (var ship in opening)
                Assert.That(Vector3.Angle(ship.transform.position - hero, first - hero), Is.LessThan(60f),
                    "The opening wave arrives from the first relay's side.");

            MovePlayer(first);
            objectives.Tick(30f);
            Assert.IsFalse(Cue().Active, "The relay has no HUD reading during the opening wave.");
            Assert.IsNull(objectives.SpineTarget, "The relay has no target during the wave.");
            director.Tick(Time.time + 120f);
            CollectionAssert.AreEquivalent(opening, director.Spawned, "Moving onto the relay during the opening fight sends no additional attackers.");

            TestDamage.Kill(opening[0], rig.Player);
            director.Tick(Time.time);
            Assert.IsFalse(Cue().Active, "The whole opening wave must clear.");
            foreach (var ship in opening.Skip(1).SkipLast(1)) TestDamage.Kill(ship, rig.Player);
            ((IJumpDrive)opening[^1]).RequestJump();
            director.Tick(Time.time);
            Assert.IsTrue(Cue().Active, "Deaths and departures both clear the opening wave.");
            Assert.AreEqual(ObjectiveCueKind.Site, Cue().Kind);
            Assert.AreEqual("RESTORE POWER TO THE JUMP GATE · 0/2", Cue().Title);
            Assert.AreEqual(first, Cue().Target.Value);
            Assert.AreEqual(25f, Cue().RingRadius);
            Assert.AreEqual(0f, Cue().Fill.Value);
            Assert.IsFalse(Cue().RingActive);
            Assert.IsFalse(stations.Offered(1));

            MovePlayer(second);
            objectives.Tick(30f);
            director.Tick(Time.time + 120f);
            Assert.IsEmpty(director.Spawned, "The route sends no timed follow-ups before the first relay.");
            Assert.AreEqual(0f, Cue().Fill.Value, "The second relay cannot trigger out of order.");

            MovePlayer(first);
            objectives.Tick(0f);
            Assert.IsFalse(Cue().RingActive, "Paused time cannot trigger repair.");
            objectives.Tick(4f);
            yield return WaitFor(() => director.Spawned.Count > 0, "the first relay sends a wave immediately");
            var originalRival = director.Spawned.First(ship => director.IsRival(ship.Id));
            var fill = Cue().Fill.Value;
            Assert.IsTrue(Cue().RingActive);
            Assert.That(fill, Is.InRange(0.4f, 0.6f));

            MovePlayer(second);
            objectives.Tick(30f);
            Assert.AreEqual(fill, Cue().Fill.Value, "leaving the active relay preserves accumulated time");
            Assert.IsFalse(Cue().RingActive);
            Assert.IsFalse(elite.Summoned);
            MovePlayer(first);
            objectives.Tick(6f);
            Assert.AreEqual(ObjectiveCueKind.Site, Cue().Kind);
            Assert.AreEqual("RESTORE POWER TO THE JUMP GATE · 1/2", Cue().Title);
            Assert.AreEqual(second, Cue().Target.Value);
            Assert.AreEqual(25f, Cue().RingRadius);
            Assert.IsTrue(Cue().Active);
            Assert.IsTrue(stations.Offered(1), "the second mod station is optional during relay two");

            var shipsBefore = director.Spawned.ToArray();
            MovePlayer(GamePlane.PlanePointToWorld(sector.StartPoint));
            director.Tick(Time.time + 120f);
            CollectionAssert.AreEquivalent(shipsBefore, director.Spawned, "transit sends no new ships");
            Assert.IsFalse(spine.BeaconClaimed);
            Assert.IsFalse(elite.Summoned);

            MovePlayer(second);
            objectives.Tick(1f);
            yield return WaitFor(() => director.Spawned.Except(shipsBefore).Any(), "the second relay sends fresh attackers");
            CollectionAssert.Contains(director.Spawned, originalRival, "survivors stay in play");
            Assert.IsFalse(elite.Summoned);
            objectives.Tick(9f);
            Assert.IsTrue(Cue().Active);
            Assert.AreEqual(ObjectiveCueKind.JumpGate, Cue().Kind);
            Assert.AreEqual("GET TO THE JUMP GATE", Cue().Title);
            Assert.AreEqual(0f, Cue().RingRadius);
            Assert.IsFalse(Cue().RingActive);
            Assert.IsFalse(Cue().Fill.HasValue);
            Assert.IsFalse(stations.Offered(1));
            Assert.IsFalse(elite.Summoned);
            var gate = Cue().Target.Value;
            var shipsBeforeGate = director.Spawned.ToArray();
            director.Tick(Time.time + 120f);
            CollectionAssert.AreEquivalent(shipsBeforeGate, director.Spawned,
                "standing off the jump gate sends no new ships");
            Assert.IsFalse(elite.Summoned, "the elite waits until the jump gate is approached");

            MovePlayer(gate);
            objectives.Tick(0.1f);
            yield return WaitFor(() => elite.Present, "approaching the jump gate summons the elite");
            Assert.IsTrue(Cue().Active);
            Assert.AreEqual(ObjectiveCueKind.Threat, Cue().Kind);
            Assert.AreEqual("DEFEAT THE SHOAL ELITE", Cue().Title);
            Assert.AreEqual(gate, Cue().Target.Value);
            Assert.AreEqual(0f, Cue().RingRadius);
            Assert.IsFalse(Cue().RingActive);
            Assert.That(Vector3.Distance(gate, elite.Ship.transform.position), Is.InRange(20f, 40f));

            var shipsAtSummon = director.Spawned.ToArray();
            var minion = shipsAtSummon.First(ship => !director.IsRival(ship.Id));
            TestDamage.Kill(minion, rig.Player);
            director.Tick(Time.time + 1f);
            var shipsDuringGrace = director.Spawned.ToArray();
            CollectionAssert.AreEquivalent(shipsAtSummon.Where(ship => ship != minion), shipsDuringGrace,
                "the elite's grace leaves a free minion slot unfilled");
            yield return WaitFor(() =>
            {
                director.Tick(Time.time + 120f);
                return director.Spawned.Except(shipsDuringGrace).Any();
            }, "the elite calls reinforcements after its grace");

            TestDamage.Kill(elite.Ship, rig.Player);
            yield return WaitFor(() => objectives.SpineStep == PhaseSpineModule.StepExtract, "the elite's defeat arms the fixed exit");
            Assert.IsFalse(Cue().Active);
            Assert.AreEqual(gate, objectives.SpineTarget.position);
            MovePlayer(gate);
            yield return WaitFor(() => objectives.SpineTracker.CurrentPrompt?.Action == "JUMP", "the armed gate accepts F");
            ((IJumpDrive)rig.Player).RequestJump();
            objectives.Tick(0f);
            Assert.AreEqual(PhaseSpineModule.StepCompleted, objectives.SpineStep);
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

        private IEnumerator BootToTheTrialSector(bool presentation, bool guided = false, bool authoredRelays = false)
        {
            var dealt = TestAssets.Dealt(0);
            hostGo = new GameObject("TestHost");
            hostGo.SetActive(false);
            var host = hostGo.AddComponent<GameHost>();
            ComponentUtility.CopyComponent(AssetDatabase.LoadAssetAtPath<UIScreenAudio>(GameHostPrefabPath));
            ComponentUtility.PasteComponentAsNew(hostGo);
            host.sessionProfile = new SessionProfile { run = TestAssets.TrialRun(), presentation = presentation };
            var layout = authoredRelays ? dealt.Layout : WithoutRelays(dealt.Layout);
            host.stagedDeal = TestAssets.StagedEveryRun(new[]
            {
                SectorRun.Stage(layout, dealt.Position, AssetDatabase.LoadAssetAtPath<LocaleSky>(LocalePath))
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

        private Sector WithoutRelays(Sector layout)
        {
            var template = Object.Instantiate(layout, TemplateRoot());
            using var serialized = new SerializedObject(template.Module<PhaseSpineModule>());
            serialized.FindProperty("repairRelays").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return template;
        }

        private Transform TemplateRoot()
        {
            if (rigTemplateRoot) return rigTemplateRoot.transform;
            rigTemplateRoot = new GameObject("Templates");
            rigTemplateRoot.SetActive(false);
            return rigTemplateRoot.transform;
        }

        private PlayerRig HudlessRig()
        {
            var template = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PlayerRig>(RigPrefabPath), TemplateRoot());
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

        private Sector ActiveSector() => hostGo.GetComponent<GameHost>().ActiveSector;

        private ModStation StationsPlaced() => ActiveSector().Module<ModStation>();

        private ObjectiveCue Cue() =>
            hostGo.GetComponent<ObjectiveService>().SpineTracker.PhaseProgress.Value.Cue;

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
            MovePlayer(station.Position);
            yield return Settle();
        }

        private void MovePlayer(Vector3 position)
        {
            var player = rig.Player;
            player.transform.position = position;
            player.Body.position = position;
            player.Body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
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
