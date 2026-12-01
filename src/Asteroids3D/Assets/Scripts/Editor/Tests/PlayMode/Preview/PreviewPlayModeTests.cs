using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Cameras;
using Damage;
using Game;
using Game.Audio;
using Game.Preview;
using Game.Preview.Fixtures;
using Game.Player;
using Game.Runs;
using Game.Travel;
using NUnit.Framework;
using Ships;
using Ships.Keystones.Kits;
using Ships.Loadout;
using Ships.Registry;
using Ships.Visuals.Breakup;
using Asteroids.Fields;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.Locales;
using Tests.PlayMode.Common.SimulatedInput;
using UI;
using UI.Hangar.Hardware;
using UI.PlayerState;
using UI.Recap;
using UI.Projection;
using UI.Screens;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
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
        private CanopyProjectionProfile canopy;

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
            if (canopy) Object.Destroy(canopy);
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
            yield return new WaitForSecondsRealtime(.4f);
            input.Release(keyboard.wKey);
            input.Release(mouse.leftButton);
            yield return new WaitForFixedUpdate();
            Assert.That(Vector3.Distance(start, player.transform.position), Is.GreaterThan(.1f));
            Assert.That(shots, Is.GreaterThan(0));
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
            var button = recap.transform.Find("Panels/Actions/Continue").GetComponent<Button>();
            var rect = (RectTransform)button.transform;
            input.Set(mouse.position, RectTransformUtility.WorldToScreenPoint(rect.GetComponentInParent<Canvas>().rootCanvas.worldCamera,
                rect.TransformPoint(rect.rect.center)));
            yield return null;
            input.Press(mouse.leftButton);
            yield return null;
            input.Release(mouse.leftButton);
            yield return WaitForFlight();
            Assert.That(recap == null, Is.True, "a real UI click completed the recap");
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
        public IEnumerator Playtest_RunsTheGameHostsOwnFeels_ThroughARestart()
        {
            BuildPreview();
            yield return WaitForFlight();
            var game = host.gameHostPrefab;
            var combat = host.Playtest;
            Assert.That(combat.recapFeel, Is.SameAs(game.recapFeel), "Playtest runs the feels its GameHost ships");
            Assert.That(combat.jumpFeel, Is.SameAs(game.jumpFeel));

            host.RestartPlaytest();
            yield return AsyncAssert.WaitUntil(() => host.IsReady && host.Playtest != combat, 30f, "Combat restarts");
            Assert.That(host.Playtest.recapFeel, Is.SameAs(game.recapFeel));
            Assert.That(host.Playtest.jumpFeel, Is.SameAs(game.jumpFeel));
        }

        [UnityTest]
        public IEnumerator DamageReplay_HitsThroughTakeDamageOnPlay_RestagesOnRestart_AndDrivesTheSimulationClock()
        {
            BuildPreview(PreviewEntry.Damage);
            yield return AsyncAssert.WaitUntil(() => host.IsReady, 45f, "the damage replay composes");
            var damage = host.GetComponentInChildren<PlayerRig>().Player.Damage;
            var hits = new List<(float hull, float shield)>();
            damage.OnDamaged += _ => hits.Add((damage.Health.CurrentValue, damage.Shield.CurrentValue));
            yield return null;
            Assert.That(Time.timeScale, Is.Zero, "a paused replay stops the simulation clock");
            Assert.That(hits, Is.Empty, "the hit waits for Play");

            host.Transport.Speed = .25f;
            host.Transport.Playing = true;
            yield return AsyncAssert.WaitUntil(() => hits.Count == 1, 10f, "the played replay lands its hit");
            Assert.That(Time.timeScale, Is.EqualTo(.25f));
            Assert.That(hits[0].shield, Is.Zero, "the hit breaks the shield");
            Assert.That(hits[0].hull, Is.LessThan(damage.Health.MaxValue), "and takes some hull");

            host.RestartReplay();
            yield return AsyncAssert.WaitUntil(() => hits.Count == 2, 30f, "the restart re-stages the hit");
            Assert.That(hits[1], Is.EqualTo(hits[0]));

            host.Select(PreviewEntry.Combat);
            yield return WaitForFlight();
            Assert.That(Time.timeScale, Is.EqualTo(1f), "leaving the replay restores the clock");
        }

        [UnityTest]
        public IEnumerator BulwarkRamReplay_HoldsBothShipsAtContact_AndRestartsWithZeroHold()
        {
            var feel = ScriptableObject.CreateInstance<RamImpactFeel>();
            try
            {
                feel.holdSeconds = 1f;
                BuildPreview(PreviewEntry.BulwarkRam, ramFeel: feel);
                var arrivals = new List<Ship>();
                host.GetComponent<UnitService>().OnShipSpawned += arrivals.Add;
                yield return AsyncAssert.WaitUntil(() => host.IsReady, 45f, "the ram fixture composes");
                var rammer = host.Observer.Subject.GetComponent<Ship>();
                var target = arrivals.Last(ship => ship.teamNumber == 1);
                host.Transport.Playing = true;
                yield return AsyncAssert.WaitUntil(() => rammer.Keystone.Hits == 1, 10f, "Bulwark reaches the target");
                var fixedAtHit = Time.fixedTimeAsDouble;
                var rammerAtHit = rammer.Rigidbody.position;
                var targetAtHit = target.Rigidbody.position;
                yield return new WaitForSecondsRealtime(.3f);
                Assert.That(Time.timeScale, Is.Zero);
                Assert.That(Time.fixedTimeAsDouble, Is.EqualTo(fixedAtHit));
                Assert.That(rammer.Rigidbody.position, Is.EqualTo(rammerAtHit));
                Assert.That(target.Rigidbody.position, Is.EqualTo(targetAtHit));
                yield return AsyncAssert.WaitUntil(() => Vector3.Distance(target.Rigidbody.position, targetAtHit) > .1f,
                    4f, "the target recoils after the hold");

                feel.holdSeconds = 0f;
                host.RestartReplay();
                yield return AsyncAssert.WaitUntil(() => host.IsReady, 10f, "restart stages another ram");
                var next = host.Observer.Subject.GetComponent<Ship>();
                Assert.That(next, Is.Not.SameAs(rammer));
                float? scaleAtContact = null;
                ((RamDash)next.Keystone).Contacted += _ => scaleAtContact = Time.timeScale;
                yield return AsyncAssert.WaitUntil(() => scaleAtContact.HasValue, 10f, "the next ram hits");
                Assert.That(scaleAtContact, Is.EqualTo(1f));
            }
            finally { Object.Destroy(feel); }
        }

        [UnityTest]
        public IEnumerator EnemyDeathReplay_KillsThroughTakeDamageOnPlay_RestagesAFreshVictim_AndSpawnsThePickedShip()
        {
            BuildPreview(PreviewEntry.EnemyDeath);
            var victims = new List<Ship>();
            host.GetComponent<UnitService>().OnShipSpawned += victims.Add;
            yield return AsyncAssert.WaitUntil(() => host.IsReady, 45f, "the enemy death replay composes");
            victims.Remove(host.GetComponentInChildren<PlayerRig>().Player);
            Assert.That(victims, Has.Count.EqualTo(1));
            yield return DiesOnPlay(victims[0]);

            host.Transport.Playing = false;
            host.RestartReplay();
            yield return AsyncAssert.WaitUntil(() => host.IsReady, 30f, "the restart re-stages the replay");
            Assert.That(victims, Has.Count.EqualTo(2));
            Assert.That(victims[0] == null, Is.True, "the restart despawns the dead victim");
            yield return DiesOnPlay(victims[1]);

            host.Transport.Playing = false;
            host.Subject.SelectFixture(2);
            host.RestartReplay();
            yield return AsyncAssert.WaitUntil(() => host.IsReady, 30f, "the picked ship re-stages the replay");
            Assert.That(victims, Has.Count.EqualTo(3));
            Assert.That(host.Subject.Fixture, Is.EqualTo(2), "the restart keeps the pick");
            Assert.That(victims[2].name, Does.StartWith(host.gameHostPrefab.hangarOffer.ships[2].name));
        }

        private IEnumerator DiesOnPlay(Ship victim)
        {
            var events = new List<string>();
            victim.Damage.OnDamaged += _ => events.Add("damaged");
            victim.Damage.OnDeath += (_, _) => events.Add("death");
            var debris = Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsSortMode.None);
            yield return null;
            Assert.That(events, Is.Empty, "the kill waits for Play");

            host.Transport.Playing = true;
            yield return AsyncAssert.WaitUntil(() => events.Contains("death"), 10f, "the played replay kills the victim");
            Assert.That(events[0], Is.EqualTo("damaged"), "the death arrives through TakeDamage");
            Assert.That(Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsSortMode.None).Except(debris), Is.Not.Empty,
                "the victim breaks up");
        }

        [UnityTest]
        public IEnumerator LowHullReplay_ArrivesThroughTakeDamage_AndCanopyKnobsAndBothOffSwitchesApplyLive()
        {
            BuildPreview(PreviewEntry.LowHull);
            yield return AsyncAssert.WaitUntil(() => host.IsReady, 45f, "the low hull replay composes");
            var projection = host.GetComponentInChildren<CanopyProjection>();
            Assert.That(projection.Profile, Is.SameAs(canopy), "the replay runs the profile its rig ships");
            var damage = host.GetComponentInChildren<PlayerRig>().Player.Damage;
            var damaged = false;
            damage.OnDamaged += _ => damaged = true;
            canopy.lowHull.fields = CanopyFields.Glow;
            canopy.lowHull.settings.glow = 0f;
            canopy.lowHull.blendInSeconds = 0f;
            host.Transport.Playing = true;
            yield return AsyncAssert.WaitUntil(() => projection.ActiveState == CanopyState.LowHull, 10f,
                "the canopy reaches low hull");
            Assert.That(damaged, Is.True, "low hull arrives through TakeDamage");
            Assert.That(damage.Health.Pct, Is.GreaterThan(0f).And.LessThanOrEqualTo(StatusBarUI.LowThreshold));
            Assert.That(projection.Settings.glow, Is.Zero);
            Assert.That(projection.Settings.aberration, Is.EqualTo(canopy.baseSettings.aberration));
            canopy.lowHull.settings.glow = .7f;
            yield return null;
            Assert.That(projection.Settings.glow, Is.EqualTo(.7f), "a knob edit applies live");
            canopy.personalityEnabled = false;
            Assert.That(projection.EffectsEnabled, Is.False);
            canopy.personalityEnabled = true;
            projection.PersonalityEnabled = false;
            Assert.That(projection.EffectsEnabled, Is.False);
            projection.PersonalityEnabled = true;
            Assert.That(projection.EffectsEnabled, Is.True);
        }

        [UnityTest]
        public IEnumerator ExtractionReplay_FiresTheSpinesExtractStep()
        {
            BuildPreview(PreviewEntry.Extraction);
            var steps = new List<string>();
            host.GetComponent<ObjectiveService>().OnSpineStepChanged += steps.Add;
            yield return AsyncAssert.WaitUntil(() => host.IsReady, 45f, "the extraction replay composes");
            host.Transport.Playing = true;
            yield return AsyncAssert.WaitUntil(() => steps.Contains(PhaseSpineModule.StepExtract), 10f,
                "the real spine opens extraction");
        }

        [UnityTest]
        public IEnumerator ReplayExtractionRecap_LeavesTheHudAndClockToTheJump()
        {
            BuildPreview(PreviewEntry.RunRecap);
            yield return AsyncAssert.WaitUntil(() => host.IsReady, 45f, "recap replay composes");
            host.Transport.Playing = false;
            var recap = (RecapPreviewSubject)host.Subject;
            var hud = host.GetComponentInChildren<PlayerRig>().Overlay.GetComponent<CanvasGroup>();
            var extractions = Enumerable.Range(0, recap.Fixtures.Count)
                .Where(fixture => recap.Fixtures[fixture].StartsWith("Extraction")).ToArray();
            Assert.That(extractions, Is.Not.Empty);
            foreach (var fixture in extractions)
            {
                recap.SelectFixture(fixture);
                for (var span = 0; span < recap.SpanCount; span++)
                {
                    host.Transport.Scrub(span, host.Transport.Length(recap.Span(span)));
                    yield return null;
                    var at = $"{recap.Fixtures[fixture]}, {recap.Span(span).Name}";
                    Assert.That(Time.timeScale, Is.EqualTo(1f), at);
                    Assert.That(hud.alpha, Is.EqualTo(1f), at);
                }
            }
        }

        [UnityTest]
        public IEnumerator ComposeFault_FaultsTheHost_AndEntrySwitchRestartAndShutdownRefuseInsteadOfWaiting()
        {
            LogAssert.Expect(LogType.Exception, new Regex("requires a feel profile and jump feature"));
            var bootLighting = LightingSnapshot.Capture();
            BuildPreview(PreviewEntry.SectorJump, jumpFeature: false);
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
            host.crowdedJumpSectors = new[] { ("CrowdedJumpDeparture", "IllustratedBlue"), ("CrowdedJumpArrival", "CopperTurquoise") }
                .Select(row => new PreviewFixture
                {
                    layout = TestAssets.Load<Sector>($"Assets/Prefabs/Sectors/Preview/{row.Item1}.prefab"),
                    link = PreviewFixture.Unlinked,
                    values = new SectorEntry
                    {
                        locale = TestAssets.Load<LocaleSky>($"Assets/Prefabs/Locales/{row.Item2}.prefab")
                    }
                }).ToArray();
            root.SetActive(true);

            var combat = host.Playtest;
            yield return LaunchFromHangar(combat);
            Assert.That(combat.sessionProfile.run, Is.SameAs(shipped.sessionProfile.run));
            Assert.IsTrue(shipped.jumpFeel, "Combat travels between sectors");
            Assert.That(combat.jumpFeel, Is.SameAs(shipped.jumpFeel));
            Assert.IsTrue(combat.GetComponentInChildren<GameMusic>(), "the shipped music plays");
            Assert.IsTrue(combat.GetComponentInChildren<LoadingSplash>(true), "the shipped splash covers loads");
            Assert.That(combat.runRecordPath, Is.Not.EqualTo(new RunRecordStore().Path));
            Assert.That(combat.ActiveSector.name, Does.StartWith(shipped.sessionProfile.run.Sectors[0].prefab.name));

            host.Select(PreviewEntry.CrowdedJumpGate);
            yield return AsyncAssert.WaitUntil(() => host.IsReady && host.Playtest != combat, 30f,
                "the crowded gate replaces the run");
            var crowded = host.Playtest;
            yield return LaunchFromHangar(crowded);
            Assert.That(combat == null, Is.True);
            Assert.That(crowded.sessionProfile.run.Sectors.Select(Shape),
                Is.EqualTo(host.crowdedJumpSectors.Select(fixture => Shape(fixture.Resolve(shipped.sessionProfile.run)))));
            Assert.That(crowded.sessionProfile.idleLocale, Is.SameAs(shipped.sessionProfile.idleLocale));
            Assert.That(crowded.ActiveSector.name, Does.StartWith("CrowdedJumpDeparture"));
            Assert.That(Object.FindObjectsByType<GameHost>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator Playtest_EliteFixture_RunsOnlyThatFixture_AndDropsStraightIntoTheElite(
            [ValueSource(nameof(EliteFixtures))] EliteFixtureCase fixture)
        {
            var root = new GameObject($"{fixture.Name} playtest test");
            root.SetActive(false);
            host = root.AddComponent<PreviewHost>();
            host.entry = fixture.Entry;
            host.gameHostPrefab = TestAssets.Load<GameHost>("Assets/Prefabs/Game/GameHost.prefab");
            host.sessionProfile = new SessionProfile();
            var row = TestAssets.FixtureRow(fixture.Name)
                .WithLocale(TestAssets.Load<LocaleSky>("Assets/Prefabs/Locales/IllustratedBlue.prefab"));
            var entry = new PreviewFixture { layout = row.prefab, link = PreviewFixture.Unlinked, values = row };
            switch (fixture.Entry)
            {
                case PreviewEntry.Boss:
                    host.bossSector = entry;
                    break;
                case PreviewEntry.Sector1Elite:
                    host.sector1EliteSector = entry;
                    break;
                case PreviewEntry.Sector2Elite:
                    host.sector2EliteSector = entry;
                    break;
            }
            root.SetActive(true);

            var game = host.Playtest;
            yield return LaunchFromHangar(game);
            Assert.That(game.sessionProfile.run.Sectors.Select(Shape), Is.EqualTo(new[] { Shape(row) }));
            Assert.That(game.sessionProfile.run.LocalePool, Is.EqualTo(host.gameHostPrefab.sessionProfile.run.LocalePool));
            Assert.That(game.ActiveSector.name, Does.StartWith(fixture.Name));
            var spine = game.ActiveSector.Module<PhaseSpineModule>();
            var objectives = game.GetComponent<ObjectiveService>();
            yield return AsyncAssert.WaitUntil(
                () => objectives.SpineStep == PhaseSpineModule.StepElite && spine.Elite.Present, 15f,
                "the fixture summons its elite at once");
        }

        private static System.Collections.IEnumerable EliteFixtures()
        {
            yield return new EliteFixtureCase(PreviewEntry.Boss, "BossSector");
            yield return new EliteFixtureCase(PreviewEntry.Sector1Elite, "EliteSector1");
            yield return new EliteFixtureCase(PreviewEntry.Sector2Elite, "EliteSector2");
        }

        public sealed class EliteFixtureCase
        {
            public EliteFixtureCase(PreviewEntry entry, string name)
            {
                Entry = entry;
                Name = name;
            }

            public PreviewEntry Entry { get; }
            public string Name { get; }
            public override string ToString() => Name;
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator Playtest_CrowdedFight_RunsOnlyItsFixture_AndItsShipsFlyTactics()
        {
            var root = new GameObject("Crowded fight playtest test");
            root.SetActive(false);
            host = root.AddComponent<PreviewHost>();
            host.entry = PreviewEntry.CrowdedFight;
            host.gameHostPrefab = TestAssets.Load<GameHost>("Assets/Prefabs/Game/GameHost.prefab");
            host.sessionProfile = new SessionProfile();
            host.crowdedFightSector = TestAssets.Fixture("CrowdedFightSector");
            root.SetActive(true);

            var fight = host.Playtest;
            yield return LaunchFromHangar(fight);
            var gameRun = host.gameHostPrefab.sessionProfile.run;
            Assert.That(fight.sessionProfile.run.Sectors.Select(Shape),
                Is.EqualTo(new[] { Shape(host.crowdedFightSector.Resolve(gameRun)) }));
            Assert.That(fight.sessionProfile.run.LocalePool, Is.EqualTo(gameRun.LocalePool));
            Assert.That(fight.ActiveSector.name, Does.StartWith("CrowdedFightSector"));
            var ships = fight.GetComponent<UnitService>().ActiveRegistry.ActiveShips;
            yield return AsyncAssert.WaitUntil(
                () => ships.Count(FliesATactic) >= 4, 15f, "the fixture's waves fill with archetype pilots flying tactics");
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator Playtest_FormationLab_IsAnEmptyField_WhereAWaveComesOnlyWhenSent()
        {
            var root = new GameObject("Formation lab playtest test");
            root.SetActive(false);
            host = root.AddComponent<PreviewHost>();
            host.entry = PreviewEntry.FormationLab;
            host.gameHostPrefab = TestAssets.Load<GameHost>("Assets/Prefabs/Game/GameHost.prefab");
            host.sessionProfile = new SessionProfile();
            host.formationLabSector = TestAssets.Fixture("FormationLabSector");
            root.SetActive(true);

            var lab = host.Playtest;
            yield return LaunchFromHangar(lab);
            var gameRun = host.gameHostPrefab.sessionProfile.run;
            var row = host.formationLabSector.Resolve(gameRun);
            Assert.That(lab.sessionProfile.run.Sectors.Select(Shape), Is.EqualTo(new[] { Shape(row) }));
            Assert.That(lab.ActiveSector.name, Does.StartWith("FormationLabSector"));
            Assert.That(row.faction.id, Is.EqualTo("bastion"));
            Assert.That((row.patrols, row.repairStations, row.modStations, row.armories), Is.EqualTo((0, 0, 0, 0)));
            var director = lab.ActiveSector.GetComponentInChildren<WaveDirector>();
            Assert.IsNull(director.Elite, "the lab summons no elite");

            var ships = lab.GetComponent<UnitService>().ActiveRegistry.ActiveShips;
            yield return new WaitForSeconds(8f);
            Assert.That(ships.Count(IsAI), Is.Zero, "no wave comes on its own");
            Assert.That(Object.FindObjectsByType<Asteroids.Spawning.AsteroidSpawner>(FindObjectsSortMode.None)
                .Sum(spawner => spawner.ActiveCount), Is.Zero, "the field is empty");

            Assert.IsTrue(director.SendWaveNow(), "Send a wave now sends one");
            Assert.That(ships.Count(IsAI), Is.GreaterThan(1),
                "a rival arrives leading minions");
        }

        private static bool IsAI(Ship ship) => ship.Flight as AI.AIFlight;

        private static bool FliesATactic(Ship ship)
        {
            var flight = ship.Flight as AI.AIFlight;
            return flight && flight.Brain as AI.Pilots.Pilot && flight.Brain.CurrentTactic.HasValue;
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator Playtest_CombatFliesItsSectorAndLocalePicks_AndRestartFliesAChangedPick()
        {
            var shipped = TestAssets.Load<GameHost>("Assets/Prefabs/Game/GameHost.prefab");
            var root = new GameObject("Combat picks playtest test");
            root.SetActive(false);
            host = root.AddComponent<PreviewHost>();
            host.entry = PreviewEntry.Combat;
            host.gameHostPrefab = shipped;
            host.sessionProfile = new SessionProfile();
            host.combatSector = 1;
            host.combatLocale = TestAssets.Load<LocaleSky>("Assets/Prefabs/Locales/CoralSunset.prefab");
            root.SetActive(true);

            var picked = host.Playtest;
            yield return LaunchFromHangar(picked);
            var second = shipped.sessionProfile.run.Sectors[1];
            Assert.That(picked.sessionProfile.run.Sectors.Select(row => row.prefab), Is.EqualTo(new[] { second.prefab }),
                "the Sector pick flies alone");
            Assert.That(picked.ActiveSector.name, Does.StartWith(second.prefab.name));
            Assert.That(LocaleInstances.Shown(), Is.EqualTo("CoralSunset"));
            var hunt = picked.ActiveSector.GetComponentInChildren<SectorHunt>();
            Assert.That(second.patrols, Is.Not.EqualTo(shipped.sessionProfile.run.Sectors[0].patrols),
                "test premise: sectors 1 and 2 ask for different patrol counts");
            yield return AsyncAssert.WaitUntil(() => hunt.Spawned.Count > 0, 10f, "the hunt spawns its patrols");
            Assert.That(hunt.Spawned.Count, Is.EqualTo(second.patrols), "a sector flown alone flies its own patrol count");

            host.combatSector = PreviewHost.WholeRun;
            host.combatLocale = TestAssets.Load<LocaleSky>("Assets/Prefabs/Locales/BlueCrescent.prefab");
            host.RestartPlaytest();
            yield return AsyncAssert.WaitUntil(() => host.IsReady && host.Playtest != picked, 30f,
                "Restart Playtest builds the changed pick");
            var whole = host.Playtest;
            yield return LaunchFromHangar(whole);
            Assert.That(whole.sessionProfile.run.Sectors.Select(row => row.prefab),
                Is.EqualTo(shipped.sessionProfile.run.Sectors.Select(row => row.prefab)), "Whole run flies every row");
            Assert.That(LocaleInstances.Shown(), Is.EqualTo("BlueCrescent"));
        }

        [UnityTest]
        public IEnumerator Playtest_PlayerInvulnerable_BlocksEveryHitThroughARestart_AndUntickedHitsLand()
        {
            BuildPreview(playerInvulnerable: true);
            yield return WaitForFlight();
            var first = rig.Player;
            AssertKillBlocked(first);

            var ticked = host.Playtest;
            host.RestartPlaytest();
            yield return AsyncAssert.WaitUntil(() => host.Playtest != ticked, 30f, "Restart Playtest builds a fresh run");
            yield return WaitForFlight();
            Assert.That(rig.Player, Is.Not.SameAs(first));
            AssertKillBlocked(rig.Player);

            host.playerInvulnerable = false;
            var unticked = host.Playtest;
            host.RestartPlaytest();
            yield return AsyncAssert.WaitUntil(() => host.Playtest != unticked, 30f, "Restart Playtest builds a fresh run");
            yield return WaitForFlight();
            var player = rig.Player;
            var amount = player.Damage.Shield.MaxValue + 10f;
            player.Damage.TakeDamage(new DamageInfo(amount, DamageKind.Laser, ShipId.Invalid, 0f, Vector3.zero, Vector3.zero));
            Assert.That(player.Damage.Shield.CurrentValue, Is.EqualTo(0f));
            Assert.That(player.Damage.Health.CurrentValue, Is.LessThan(player.Damage.Health.MaxValue));
        }

        private static void AssertKillBlocked(Ship player)
        {
            var blocks = 0;
            player.Damage.OnBlocked += _ => blocks++;
            TestDamage.Kill(player);
            Assert.That(player.gameObject.activeInHierarchy, Is.True);
            Assert.That(player.Damage.Health.Pct, Is.EqualTo(1f));
            Assert.That(player.Damage.Shield.CurrentValue, Is.EqualTo(player.Damage.Shield.MaxValue));
            Assert.That(blocks, Is.GreaterThan(0));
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
            input.Press(keyboard.tKey);
            yield return null;
            input.Release(keyboard.tKey);
            yield return AsyncAssert.WaitUntil(() => screen.transform.Find("Panels").GetComponent<CanvasGroup>().interactable,
                15f, "the real recap consumes the fresh press");
        }

        private void BuildPreview(PreviewEntry entry = PreviewEntry.Combat, bool jumpFeature = true,
            bool playerInvulnerable = false, RamImpactFeel ramFeel = null)
        {
            template = new GameObject("Preview test templates");
            template.SetActive(false);
            var sectorObject = new GameObject("Playtest selected setup");
            sectorObject.SetActive(false);
            sectorObject.transform.SetParent(template.transform, false);
            var sector = sectorObject.AddComponent<Sector>();
            sector.SetManifest(null, null, System.Array.Empty<SectorModule>());
            // A Random row over a one-locale pool: the playtest draws it and the Replays stand it in.
            var pool = new[] { TestAssets.Load<LocaleSky>("Assets/Prefabs/Locales/IllustratedBlue.prefab") };
            var profile = new SessionProfile
            {
                run = SectorRun.Create(pool, new SectorEntry { prefab = sector, random = true })
            };
            var game = new GameObject("Playtest game host");
            game.transform.SetParent(template.transform, false);
            var gameHost = game.AddComponent<GameHost>();
            gameHost.sessionProfile = profile;
            gameHost.playerRig = RigWithTestCanopy();
            gameHost.observerCamPrefab = TestAssets.Load<ObserverCam>("Assets/Prefabs/Cameras/Main Camera.prefab");
            gameHost.recapFeel = TestAssets.Load<RecapFeelProfile>("Assets/Settings/UI/RecapFeel.asset");
            gameHost.ramImpactFeel = ramFeel ? ramFeel :
                TestAssets.Load<RamImpactFeel>("Assets/Settings/Ships/Keystones/RamImpactFeel.asset");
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
            host.hudQuietSector = TestAssets.HudFixture("HudQuietSector");
            host.hudExtractionSector = TestAssets.HudFixture("HudExtractionSector");
            host.playerInvulnerable = playerInvulnerable;
            root.SetActive(true);
        }

        // The rig's own canopy prefab references a test copy, so live edits never touch the shipped profile.
        private PlayerRig RigWithTestCanopy()
        {
            var rigTemplate = Object.Instantiate(TestAssets.Load<PlayerRig>("Assets/Prefabs/MiscObjects/PlayerRig.prefab"),
                template.transform);
            using var serializedRig = new SerializedObject(rigTemplate);
            var canopyPrefab = serializedRig.FindProperty("uiCamPrefab");
            var projection = Object.Instantiate((CanopyProjection)canopyPrefab.objectReferenceValue, template.transform);
            canopy = Object.Instantiate(projection.Profile);
            using (var serializedProjection = new SerializedObject(projection))
            {
                serializedProjection.FindProperty("profile").objectReferenceValue = canopy;
                serializedProjection.ApplyModifiedPropertiesWithoutUndo();
            }
            canopyPrefab.objectReferenceValue = projection;
            serializedRig.ApplyModifiedPropertiesWithoutUndo();
            return rigTemplate;
        }

        private static (Sector prefab, LocaleSky locale, bool random, Faction faction, EliteProfile elite,
            SectorPhase[] phases, int patrols, AsteroidFieldSettings field) Shape(SectorEntry row) =>
            (row.prefab, row.locale, row.random, row.faction, row.elite, row.phases, row.patrols, row.field);
    }
}
