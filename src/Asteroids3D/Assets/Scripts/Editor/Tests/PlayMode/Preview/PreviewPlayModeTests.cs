using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Cameras;
using Game;
using Game.Audio;
using Game.Preview;
using Game.Runs;
using Game.Travel;
using NUnit.Framework;
using Ships.Keystones.Kits;
using Ships.Loadout;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.Locales;
using Tests.PlayMode.Common.SimulatedInput;
using UI;
using UI.Hangar.Hardware;
using UI.Recap;
using UI.Screens;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Preview
{
    [Category("Bootstrap"), Category("RequiresGraphics")]
    public sealed class PreviewPlayModeTests : PlayModeWorldFixture
    {
        private PreviewHost host;
        private GameObject template;
        private PlayModeInputTestFixture input;
        private Keyboard keyboard;
        private Mouse mouse;
        private PlayerRig rig;

        public override void SetUp()
        {
            base.SetUp();
            input = new PlayModeInputTestFixture();
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        [UnityTearDown]
        public IEnumerator ClosePreview()
        {
            if (host)
            {
                yield return host.Shutdown();
                Object.Destroy(host.gameObject);
            }
            if (template) Object.Destroy(template);
            yield return null;
            input.TearDown();
        }

        [UnityTest]
        public IEnumerator FlightAndEnemyDamage_UseProductionControlsRecapAndIsolatedRecords()
        {
            var normalPath = new RunRecordStore().Path;
            var normalContents = File.Exists(normalPath) ? File.ReadAllBytes(normalPath) : null;
            BuildPreview();
            yield return WaitForFlight();
            var game = host.Playtest;
            var player = rig.Player;
            var start = player.transform.position;
            var shots = 0;
            player.Weapons.Fired += _ => shots++;
            input.Set(mouse.position, new Vector2(Screen.width * .5f, Screen.height * .8f));
            input.Press(keyboard.wKey);
            input.Press(mouse.leftButton);
            yield return AsyncAssert.WaitUntil(
                () => shots > 0 && Vector3.Distance(start, player.transform.position) > .1f, 10f,
                "holding W and the mouse button flies and fires the ship");
            input.Release(keyboard.wKey);
            input.Release(mouse.leftButton);
            yield return new WaitForFixedUpdate();
            Assert.That(host.Subject, Is.Null, "inspection never drives the live game");

            var enemy = game.GetComponent<UnitService>().SpawnShip(TestAssets.LoadCrimsonPrefab(),
                TestAssets.LoadTestPilotMpc(), player.teamNumber + 1, player.transform.position + Vector3.right * 40f,
                Quaternion.identity, Field);
            enemy.Flight.enabled = false;
            enemy.Movement.enabled = false;
            enemy.Rigidbody.linearVelocity = Vector3.right * 5f;
            var enemyStart = enemy.transform.position;
            TestDamage.Kill(player, enemy);
            yield return WaitForBanner();
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(Vector3.Distance(enemyStart, enemy.transform.position), Is.GreaterThan(.1f));
            Assert.That(File.Exists(game.runRecordPath), Is.True);
            Assert.That(game.runRecordPath, Is.Not.EqualTo(normalPath));
            var recap = game.GetComponentInChildren<RunRecapScreen>();
            yield return AdvanceToBreakdown(recap);
            yield return input.Tap(keyboard.enterKey);
            yield return AsyncAssert.WaitUntil(() => game.GetComponentInChildren<RunFeedbackScreen>(), 10f,
                "Launch Again closes the recap, and a playtest asks for a note");
            yield return input.Tap(keyboard.escapeKey);
            yield return WaitForFlight();
            Assert.That(recap == null, Is.True, "Launch Again completed the recap");
            Assert.That(File.ReadAllLines(game.runRecordPath).Length, Is.EqualTo(1));
            if (normalContents == null) Assert.That(File.Exists(normalPath), Is.False);
            else Assert.That(File.ReadAllBytes(normalPath), Is.EqualTo(normalContents));
        }

        [UnityTest]
        public IEnumerator RestartAndEntrySwitch_ReleaseRecapInputAndReplayLocaleOwnership()
        {
            BuildPreview();
            yield return WaitForFlight();
            var combatHost = host.Playtest;
            host.RestartPlaytest();
            yield return AsyncAssert.WaitUntil(() => host.Playtest != combatHost, 30f, "combat restart replaces the run");
            yield return WaitForFlight();
            Assert.That(combatHost == null, Is.True);
            foreach (var breakdown in new[] { false, true })
            {
                var previous = host.Playtest;
                var previousPlayer = rig.Player;
                TestDamage.Kill(previousPlayer);
                yield return WaitForBanner();
                if (breakdown)
                    yield return AdvanceToBreakdown(previous.GetComponentInChildren<RunRecapScreen>());
                host.RestartPlaytest();
                yield return AsyncAssert.WaitUntil(() => host.Playtest != previous, 30f, "a fresh GameHost replaces the run");
                yield return WaitForFlight();
                Assert.That(previous == null, Is.True);
                Assert.That(previousPlayer == null, Is.True);
                Assert.That(Object.FindObjectsByType<GameHost>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                Assert.That(InputSystem.ListEnabledActions().Count(action => action.name == "Continue"), Is.Zero);
                Assert.That(Time.timeScale, Is.EqualTo(1f));
            }

            host.Select(PreviewEntry.SectorJump);
            yield return AsyncAssert.WaitUntil(() => host.IsReady && host.Subject != null, 30f, "jump replay composes");
            Assert.That(host.Playtest, Is.Null);
            Assert.That(Object.FindObjectsByType<GameHost>(FindObjectsSortMode.None), Is.Empty, "the replay replaces the run");
            Assert.That(LocaleInstances.Loaded("CopperTurquoise"), Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            host.Transport.Playing = false;
            host.Transport.Scrub(0, 3f);
            yield return null;
            var state = ((SectorJumpPreviewSubject)host.Subject).State;
            host.Transport.Scrub(0, 1f);
            yield return null;
            host.Transport.Scrub(0, 3f);
            yield return null;
            Assert.That(((SectorJumpPreviewSubject)host.Subject).State, Is.EqualTo(state));

            var game = host.gameHostPrefab;
            host.Select(PreviewEntry.RunRecap);
            yield return AsyncAssert.WaitUntil(() => host.IsReady, 30f, "recap replay composes");
            Assert.That(host.Subject, Is.TypeOf<RecapPreviewSubject>());
            host.Select(PreviewEntry.SectorJump);
            yield return AsyncAssert.WaitUntil(() => host.IsReady, 30f, "jump replay returns");

            host.Select(PreviewEntry.Combat);
            yield return WaitForFlight();
            Assert.That(host.Playtest.recapFeel, Is.SameAs(game.recapFeel));
            Assert.That(LocaleInstances.Loaded("CopperTurquoise"), Is.False);
            Assert.That(LocaleInstances.Shown(), Is.EqualTo("IllustratedBlue"));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(Object.FindObjectsByType<GameHost>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(InputSystem.ListEnabledActions().Count(action => action.name == "Thrust"), Is.EqualTo(1));
            host.Select(PreviewEntry.SectorJump);
            yield return AsyncAssert.WaitUntil(() => host.IsReady, 30f, "replay returns after playtest");
            Assert.That(host.Subject, Is.TypeOf<SectorJumpPreviewSubject>());
        }

        [UnityTest]
        public IEnumerator ComposeFault_FaultsTheHost_AndEntrySwitchRestartAndShutdownRefuseInsteadOfWaiting()
        {
            var bootLighting = LightingSnapshot.Capture();
            BuildPreview(PreviewEntry.SectorJump, jumpFeature: false);
            // After the build, whose scratch run sector queues its own expected log first.
            LogAssert.Expect(LogType.Exception, new Regex("requires a feel profile and jump feature"));
            host.Select(PreviewEntry.Combat);
            yield return AsyncAssert.WaitUntil(() => host.Fault != null, 45f, "the subject's compose faults the host");
            yield return null;
            Assert.That(host.Fault, Is.TypeOf<System.InvalidOperationException>());
            Assert.That(host.IsReady, Is.False);
            Assert.That(host.Playtest, Is.Null, "the entry switch waiting on the compose stops at its fault");
            Assert.Throws<System.InvalidOperationException>(() => host.Select(PreviewEntry.SectorJump));
            Assert.Throws<System.InvalidOperationException>(() => host.RestartPlaytest());
            Assert.Throws<System.InvalidOperationException>(() => host.Select(PreviewEntry.RunRecap));
            var shutdown = host.Shutdown();
            Assert.That(Assert.Catch(() => shutdown.MoveNext()), Is.SameAs(host.Fault));
            // The faulted host never tears its session down, so it never restores the boot lighting.
            var faulted = host.gameObject;
            host = null;
            faulted.GetComponent<UnitService>().Clear();
            Object.Destroy(faulted);
            yield return null;
            bootLighting.Restore();
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator Playtest_RunsTheShippedGameHost_AndTheCrowdedGateSwapsOnlyItsSectors()
        {
            var shipped = TestAssets.Load<GameHost>("Assets/Prefabs/Game/GameHost.prefab");
            var root = new GameObject("Shipped playtest test");
            root.SetActive(false);
            host = root.AddComponent<PreviewHost>();
            host.entry = PreviewEntry.Combat;
            host.gameHostPrefab = shipped;
            host.sessionProfile = new SessionProfile();
            host.crowdedJumpSectors = new[]
            {
                TestAssets.Fixture("CrowdedJumpDeparture"), TestAssets.Fixture("CrowdedJumpArrival"),
            };
            root.SetActive(true);

            var combat = host.Playtest;
            yield return LaunchFromHangar(combat);
            Assert.That(combat.sessionProfile.run, Is.SameAs(shipped.sessionProfile.run));
            Assert.IsTrue(shipped.jumpFeel, "Combat travels between sectors");
            Assert.That(combat.jumpFeel, Is.SameAs(shipped.jumpFeel));
            Assert.That(combat.recapFeel, Is.SameAs(shipped.recapFeel));
            Assert.IsTrue(combat.GetComponentInChildren<GameMusic>(), "the shipped music plays");
            Assert.IsTrue(combat.GetComponentInChildren<LoadingSplash>(true), "the shipped splash covers loads");
            Assert.That(combat.runRecordPath, Is.Not.EqualTo(new RunRecordStore().Path));
            Assert.IsNull(combat.stagedDeal, "Combat with no pick deals the run as the game does");
            Assert.That(shipped.sessionProfile.run.Sectors.Select(sector => sector.name),
                Has.Some.Matches<string>(name => combat.ActiveSector.name.StartsWith(name)));

            host.Select(PreviewEntry.CrowdedJumpGate);
            yield return AsyncAssert.WaitUntil(() => host.IsReady && host.Playtest != combat, 30f,
                "the crowded gate replaces the run");
            var crowded = host.Playtest;
            yield return LaunchFromHangar(crowded);
            Assert.That(combat == null, Is.True);
            Assert.That(crowded.sessionProfile.run, Is.SameAs(shipped.sessionProfile.run));
            Assert.That(crowded.stagedDeal(new System.Random(0)).Select(Shape),
                Is.EqualTo(host.crowdedJumpSectors.Select((fixture, position) => Shape(fixture.Resolve(position)))));
            Assert.That(crowded.sessionProfile.idleLocale, Is.SameAs(shipped.sessionProfile.idleLocale));
            Assert.That(crowded.ActiveSector.name, Does.StartWith("CrowdedJumpDeparture"));
            Assert.That(Object.FindObjectsByType<GameHost>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator EveryReplay_ComposesPlaysAndRestarts_WithoutAFault()
        {
            var replays = Entries().Where(entry => !PreviewHost.IsPlaytest(entry)).ToArray();
            BuildPreview(replays[0]);
            foreach (var replay in replays)
            {
                if (host.Entry != replay) host.Select(replay);
                yield return AsyncAssert.WaitUntil(() => host.IsReady, 45f, $"{replay} composes");
                for (var play = 1; play <= 2; play++)
                {
                    host.Transport.Playing = true;
                    yield return AsyncAssert.WaitUntil(() => host.Transport.Span > 0 || host.Transport.Seconds > .2f, 10f,
                        $"{replay} plays, time {play}");
                    host.Transport.Playing = false;
                    host.RestartReplay();
                    yield return AsyncAssert.WaitUntil(() => host.IsReady, 30f, $"{replay} restarts, time {play}");
                    Assert.That((host.Transport.Span, host.Transport.Seconds), Is.EqualTo((0, 0f)), $"{replay} rewinds");
                }
            }
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator EveryFixturePlaytest_DropsFromTheHangarIntoItsOwnFight([ValueSource(nameof(FixturePlaytests))] PreviewEntry entry)
        {
            var root = new GameObject($"{entry} playtest test");
            root.SetActive(false);
            host = root.AddComponent<PreviewHost>();
            host.entry = entry;
            host.gameHostPrefab = TestAssets.Load<GameHost>("Assets/Prefabs/Game/GameHost.prefab");
            host.sessionProfile = new SessionProfile();
            host.crowdedJumpSectors = new[]
            {
                TestAssets.Fixture("CrowdedJumpDeparture"), TestAssets.Fixture("CrowdedJumpArrival"),
            };
            host.bossSector = TestAssets.Fixture("BossSector");
            host.sector1EliteSector = TestAssets.Fixture("EliteSector1");
            host.sector2EliteSector = TestAssets.Fixture("EliteSector2");
            host.crowdedFightSector = TestAssets.Fixture("CrowdedFightSector");
            root.SetActive(true);

            var game = host.Playtest;
            yield return LaunchFromHangar(game);
            Assert.That(game.ActiveSector.name, Does.StartWith(game.stagedDeal(new System.Random(0))[0].Name));
            var player = game.GetComponentInChildren<PlayerRig>().Player;
            var ships = game.GetComponent<UnitService>().ActiveRegistry.ActiveShips;
            yield return AsyncAssert.WaitUntil(() => ships.Any(ship => ship.teamNumber != player.teamNumber), 15f,
                "the fixture opens on its enemies");
        }

        private static IEnumerable<PreviewEntry> Entries() => System.Enum.GetValues(typeof(PreviewEntry)).Cast<PreviewEntry>();

        // Combat flies the shipped run, not a fixture.
        private static IEnumerable<PreviewEntry> FixturePlaytests() =>
            Entries().Where(entry => PreviewHost.IsPlaytest(entry) && entry != PreviewEntry.Combat);

        [UnityTest]
        public IEnumerator Playtest_PlayerInvulnerable_BlocksEveryHit_UntilARestartWithItUnticked()
        {
            BuildPreview(playerInvulnerable: true);
            yield return WaitForFlight();
            var player = rig.Player;
            var blocks = 0;
            player.Damage.OnBlocked += _ => blocks++;
            TestDamage.Kill(player);
            Assert.That(player.gameObject.activeInHierarchy, Is.True);
            Assert.That(player.Damage.Health.Pct, Is.EqualTo(1f));
            Assert.That(player.Damage.Shield.CurrentValue, Is.EqualTo(player.Damage.Shield.MaxValue));
            Assert.That(blocks, Is.GreaterThan(0));

            host.playerInvulnerable = false;
            var ticked = host.Playtest;
            host.RestartPlaytest();
            yield return AsyncAssert.WaitUntil(() => host.Playtest != ticked, 30f, "Restart Playtest builds a fresh run");
            yield return WaitForFlight();
            TestDamage.Kill(rig.Player);
            Assert.That(rig.Player.gameObject.activeInHierarchy, Is.False, "an unticked player dies");
        }

        private static IEnumerator LaunchFromHangar(GameHost game)
        {
            HangarConsole hangar = null;
            yield return AsyncAssert.WaitUntil(() => (hangar = game.GetComponentInChildren<HangarConsole>()) != null, 45f,
                "the shipped run opens in the hangar");
            Assert.That(LocaleInstances.Shown(), Is.EqualTo(game.sessionProfile.idleLocale.name),
                "the idle locale shows behind the hangar");
            hangar.Launch();
            yield return AsyncAssert.WaitUntil(() => game.ActiveSector != null, 45f, "Launch loads the first sector");
        }

        private IEnumerator WaitForFlight() => AsyncAssert.WaitUntil(() =>
        {
            if (!host.Playtest) return false;
            rig = host.Playtest.GetComponentInChildren<PlayerRig>();
            return rig && rig.Player && rig.Player.gameObject.activeInHierarchy && rig.Tally.SecondsSurvived > 0f;
        }, 45f, "the production player is flying");

        private IEnumerator WaitForBanner() => AsyncAssert.WaitUntil(() =>
        {
            var screen = host.Playtest.GetComponentInChildren<RunRecapScreen>();
            return screen && screen.transform.Find("OutcomeIntro/ContinueHint").gameObject.activeInHierarchy;
        }, 30f, "the recap waits for a fresh press");

        private IEnumerator AdvanceToBreakdown(RunRecapScreen screen)
        {
            yield return null;
            yield return input.Tap(keyboard.tKey);
            yield return AsyncAssert.WaitUntil(() => screen.transform.Find("Panels").GetComponent<CanvasGroup>().interactable,
                15f, "the real recap consumes the fresh press");
        }

        private void BuildPreview(PreviewEntry entry = PreviewEntry.Combat, bool jumpFeature = true,
            bool playerInvulnerable = false)
        {
            template = new GameObject("Preview test templates");
            template.SetActive(false);
            var sectorObject = new GameObject("Playtest selected setup");
            sectorObject.SetActive(false);
            sectorObject.transform.SetParent(template.transform, false);
            var sector = sectorObject.AddComponent<Sector>();
            sector.SetManifest(null, null, System.Array.Empty<SectorModule>());
            // One run sector with one locale: the playtest deals it and the Replays fly it in written order.
            var runSector = TestAssets.ScratchRunSector(sector,
                locale: TestAssets.Load<LocaleSky>("Assets/Prefabs/Locales/IllustratedBlue.prefab"), lookOf: "shoal");
            var profile = new SessionProfile { run = SectorRun.Create(runSector) };
            var game = new GameObject("Playtest game host");
            game.transform.SetParent(template.transform, false);
            var gameHost = game.AddComponent<GameHost>();
            TestAssets.AddScreenAudio(game);
            gameHost.sessionProfile = profile;
            gameHost.playerRig = TestAssets.Load<PlayerRig>("Assets/Prefabs/MiscObjects/PlayerRig.prefab");
            gameHost.observerCamPrefab = TestAssets.Load<ObserverCam>("Assets/Prefabs/Cameras/Main Camera.prefab");
            gameHost.recapFeel = TestAssets.Load<RecapFeelProfile>("Assets/Settings/UI/RecapFeel.asset");
            gameHost.ramImpactFeel = TestAssets.Load<RamImpactFeel>("Assets/Settings/Ships/Keystones/RamImpactFeel.asset");
            gameHost.jumpFeel = TestAssets.Load<SectorJumpProfile>("Assets/Settings/Game/SectorJumpTuning.asset");
            gameHost.jumpFeature = jumpFeature ? TestAssets.Load<SectorJumpFeature>("Assets/Settings/Rendering/SectorJumpFeature.asset") : null;
            gameHost.hangarOffer = TestAssets.Load<ItemSubset>("Assets/Settings/Ships/PlayerLoadout.asset");
            var root = new GameObject("Preview lifecycle test");
            root.SetActive(false);
            host = root.AddComponent<PreviewHost>();
            host.entry = entry;
            host.gameHostPrefab = gameHost;
            host.sessionProfile = profile;
            host.jumpDestination = TestAssets.Load<LocaleSky>("Assets/Prefabs/Locales/CopperTurquoise.prefab");
            host.hudQuietSector = TestAssets.Fixture("HudQuietSector");
            host.hudExtractionSector = TestAssets.Fixture("HudExtractionSector");
            host.playerInvulnerable = playerInvulnerable;
            root.SetActive(true);
        }

        private static (Sector layout, LocaleSky locale, int position, Faction faction) Shape(DealtSector dealt) =>
            (dealt.Layout, dealt.Locale, dealt.Position, dealt.Faction);
    }
}
