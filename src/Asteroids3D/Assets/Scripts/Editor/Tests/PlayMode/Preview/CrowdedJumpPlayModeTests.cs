using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Asteroids;
using Cameras;
using Combat.Projectiles;
using Game;
using Game.Preview;
using Game.Preview.Fixtures;
using Game.Travel;
using NUnit.Framework;
using Objectives;
using Objectives.Presentation;
using Ships;
using Substrate;
using Substrate.Services.Locales;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.Locales;
using Tests.PlayMode.Common.SimulatedInput;
using UI.Recap;
using UI.Screens;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Preview
{
    [Category("Sectors"), Category("RequiresGraphics")]
    public sealed class CrowdedJumpPlayModeTests : PlayModeWorldFixture
    {
        private PreviewHost host;
        private PlayerRig rig;
        private SectorJumpProfile feel;
        private PlayModeInputTestFixture input;
        private Keyboard keyboard;
        private Mouse mouse;
        private readonly List<GameObject> extras = new();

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
            foreach (var extra in extras)
                if (extra) Object.Destroy(extra);
            extras.Clear();
            if (feel) Object.Destroy(feel);
            yield return null;
            input.TearDown();
        }

        [UnityTest]
        public IEnumerator FreshPressCommitsImmediately_AndIncomingShotAndRockPassThrough()
        {
            BuildPreview(turnSeconds: 3f);
            yield return WaitForFlight();
            var player = rig.Player;
            var zone = host.Playtest.ActiveSector.GetComponentInChildren<ExtractionZone>();
            MovePlayer(zone.transform.position + Vector3.down * 75f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(zone.IsPlayerInZone, Is.False);
            input.Press(keyboard.fKey);
            InputSystem.Update();
            Assert.That(host.Playtest.Jump, Is.Null, "F outside cannot commit");
            MovePlayer(zone.transform.position + Vector3.down * 18f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(zone.IsPlayerInZone, Is.True);
            Assert.That(host.Playtest.Jump, Is.Null, "entering while F is held needs a fresh press");
            Assert.That(host.Playtest.GetComponent<ObjectiveService>().SpineTracker.CurrentPrompt,
                Is.EqualTo(new InteractionPrompt("F", "JUMP")));
            input.Release(keyboard.fKey);
            InputSystem.Update();
            var hull = player.Damage.Health.CurrentValue;
            var shield = player.Damage.Shield.CurrentValue;
            input.Press(keyboard.fKey);
            InputSystem.Update();
            Assert.That(host.Playtest.Jump, Is.Not.Null, "commit is synchronous with the input callback");
            AssertProtected(player);
            input.Release(keyboard.fKey);
            InputSystem.Update();

            var units = host.Playtest.GetComponent<UnitService>();
            var enemy = units.ActiveRegistry.ActiveShips.First(ship => ship != player);
            var crossing = player.Body.position;
            var shot = Object.Instantiate(TestAssets.Load<Laser>("Assets/Prefabs/Weapons/Projectiles/Laser.prefab"),
                crossing - Vector3.right * 8f, GamePlane.Rotation);
            extras.Add(shot.gameObject);
            shot.Initialize(enemy);
            shot.Launch(Vector3.right, crossing);
            shot.rb.linearVelocity = Vector3.right * 800f;
            var hitPlayer = false;
            shot.Hit += (_, target) => hitPlayer |= ReferenceEquals(target, player.Damage);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(shot.transform.position.x, Is.GreaterThan(crossing.x + 3f),
                "the shot crosses the player before any impact farther into the asteroid field");
            Assert.That(hitPlayer, Is.False);
            Object.Destroy(shot.gameObject);

            var missile = Object.Instantiate(TestAssets.Load<Missile>("Assets/Prefabs/Weapons/Projectiles/MissileProjectile.prefab"),
                crossing - Vector3.right * 8f, Quaternion.LookRotation(GamePlane.Normal, Vector3.right));
            extras.Add(missile.gameObject);
            missile.Initialize(enemy);
            missile.SetTarget(player, holdFor: 0f);
            missile.Launch(Vector3.right, crossing);
            var missileHitPlayer = false;
            missile.Hit += (_, target) => missileHitPlayer |= ReferenceEquals(target, player.Damage);
            yield return AsyncAssert.WaitUntil(() => missileHitPlayer || missile.transform.position.x > crossing.x + 3f,
                2f, "the missile crosses the protected ship", useFixedUpdate: true);
            Assert.That(missileHitPlayer, Is.False, "the missile must not detonate against the protected ship");
            Object.Destroy(missile.gameObject);

            var rock = host.Playtest.ActiveSector.GetComponentInChildren<AsteroidController>();
            rock.transform.position = crossing - Vector3.right * 10f;
            rock.Rb.position = rock.transform.position;
            // The collider LOD would switch the hull on beside the player only at the next LateUpdate.
            rock.GetComponent<MeshCollider>().enabled = true;
            rock.UpdateKinematics(Vector3.right * 100f, Vector3.zero);
            Physics.SyncTransforms();
            yield return AsyncAssert.WaitUntil(() => rock.Rb.position.x > crossing.x + 10f,
                2f, "the solid asteroid crosses the protected ship", useFixedUpdate: true);
            Assert.That(player.Damage.Health.CurrentValue, Is.EqualTo(hull));
            Assert.That(player.Damage.Shield.CurrentValue, Is.GreaterThanOrEqualTo(shield));
            Assert.That(Vector3.Distance(player.Body.position, crossing), Is.LessThan(.1f),
                "the passing asteroid cannot shove the turning ship");
        }

        [UnityTest]
        public IEnumerator Replay_PlaysTheGamesJumpStates_ForTheGamesHold()
        {
            BuildPreview();
            yield return WaitForFlight();
            var game = host.Playtest;
            PressJump();
            var flight = game.Jump;
            var played = new List<SectorJumpState>();
            IEnumerator Record()
            {
                while (flight)
                {
                    played.Add(flight.State);
                    yield return null;
                }
            }
            host.StartCoroutine(Record());
            yield return WaitForHold();
            yield return ClickContinue(game.GetComponentInChildren<RunRecapScreen>());
            yield return AsyncAssert.WaitUntil(() => !flight, 30f, "travel finishes after Continue");

            host.Select(PreviewEntry.SectorJump);
            yield return AsyncAssert.WaitUntil(() => host.IsReady, 30f, "jump replay composes");
            host.Transport.Playing = false;
            var subject = (SectorJumpPreviewSubject)host.Subject;
            var holdStarts = subject.Span(0).Seconds;
            // Every held state repeats the hold's travel progress; the last one is the frame before Continue.
            var holding = played.First(state => state.Seconds >= holdStarts).TravelProgress;
            var resume = played.Last(state => state.Seconds >= holdStarts && state.TravelProgress == holding).Seconds;
            host.Transport.HoldSeconds = resume - holdStarts;
            Assert.That(host.Transport.HoldSeconds, Is.GreaterThan(0f), "the game held in hyperspace");
            foreach (var expected in played)
            {
                if (expected.Seconds <= resume) host.Transport.Scrub(0, expected.Seconds);
                else host.Transport.Scrub(1, expected.Seconds - resume);
                yield return null;
                AssertSameTimeline(expected, subject.State);
            }
        }

        [UnityTest]
        public IEnumerator Motion_KeepsDriftingThroughCharge_AndArrivesMovingBeforeControlReturns()
        {
            BuildPreview(turnSeconds: .15f);
            feel.chargeDuration = 1f;
            feel.worldBlendDuration = .5f;
            feel.settleDuration = .6f;
            feel.arrivalSpeedFraction = .5f;
            yield return WaitForFlight();
            var player = rig.Player;
            var incoming = Vector3.down * 6f;
            player.Body.linearVelocity = incoming;
            PressJump();
            var committedVelocity = player.Body.linearVelocity;
            yield return new WaitForSecondsRealtime(.3f);
            var duringCharge = player.Body.position;
            yield return new WaitForSecondsRealtime(.15f);
            var chargeDrift = Vector3.Dot(player.Body.position - duringCharge, incoming.normalized);
            yield return WaitForHold();
            yield return ClickContinue(host.Playtest.GetComponentInChildren<RunRecapScreen>());
            yield return new WaitForSecondsRealtime(.3f);
            var arrivalVelocity = player.Body.linearVelocity.magnitude;
            var protectedArrival = !player.Flight.enabled;
            var lastVelocity = arrivalVelocity;
            while (host.Playtest.Jump)
            {
                lastVelocity = player.Body.linearVelocity.magnitude;
                yield return null;
            }
            var failures = new List<string>();
            if (Vector3.Distance(committedVelocity, incoming) > .1f) failures.Add("commit discarded incoming velocity");
            if (chargeDrift <= .1f) failures.Add("drift stopped before charging finished");
            if (!protectedArrival || arrivalVelocity < 1f) failures.Add("arrival is stationary before control returns");
            if (Mathf.Abs(player.Body.linearVelocity.magnitude - lastVelocity) > .5f)
                failures.Add("control return changed velocity abruptly");
            Assert.That(failures, Is.Empty, string.Join("; ", failures));
        }

        [UnityTest]
        public IEnumerator HyperspaceHoldsUntilRealContinue_ThenArrivesWithSameHullAndMomentum()
        {
            BuildPreview(playerInvulnerable: true);
            yield return WaitForFlight();
            var game = host.Playtest;
            var player = rig.Player;
            var colliderStates = player.Colliders.Select(collider => collider.enabled).ToArray();
            var enemies = game.GetComponent<UnitService>().ActiveRegistry.ActiveShips.Where(ship => ship != player).ToArray();
            player.Damage.Health.SetFraction(.65f);
            var hull = player.Damage.Health.CurrentValue;
            PressJump();
            yield return WaitForHold();
            var flight = game.Jump;
            var distance = flight.State.Distance;
            var direction = GamePlane.PlaneDirToWorld(flight.State.JumpDirection);
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(game.Jump, Is.SameAs(flight));
            Assert.That(flight.Holding, Is.True);
            Assert.That(flight.State.Distance, Is.GreaterThan(distance));
            Assert.That(flight.State.LocaleBlend, Is.EqualTo(1f));
            Assert.That(LocaleInstances.Shown(), Is.EqualTo("CopperTurquoise"));
            AssertProtected(player);

            var recap = game.GetComponentInChildren<RunRecapScreen>();
            yield return ClickContinue(recap);
            yield return AsyncAssert.WaitUntil(() => !game.Jump, 30f, "travel finishes after Continue");
            yield return null;
            Assert.That(rig.Player, Is.SameAs(player));
            Assert.That(player.Damage.Health.CurrentValue, Is.EqualTo(hull).Within(.001f));
            Assert.That(Vector3.Dot(player.Body.linearVelocity, direction), Is.GreaterThan(1f));
            Assert.That(Vector3.Dot(player.transform.up, direction), Is.GreaterThan(.99f));
            Assert.That(player.Flight.enabled && player.Movement.enabled, Is.True);
            Assert.That(player.Colliders.Select(collider => collider.enabled), Is.EqualTo(colliderStates));
            Assert.That(player.Damage.IsInvulnerable, Is.False);
            Assert.That(rig.Overlay.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
            Assert.That(enemies.All(enemy => !enemy), Is.True);
            Assert.That(game.ActiveSector.GetComponent<CrowdedJumpGateModule>(), Is.Null);
            Assert.That(recap == null, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(LocaleInstances.Shown(), Is.EqualTo("CopperTurquoise"));
            yield return AsyncAssert.WaitUntil(() => !LocaleInstances.Loaded("IllustratedBlue"),
                15f, "the outgoing locale is destroyed after arrival");
            TestDamage.Kill(player);
            Assert.That(player.Damage.Health.CurrentValue, Is.EqualTo(hull).Within(.001f),
                "the Player invulnerable pick outlasts the jump");
        }

        [UnityTest]
        public IEnumerator PreloadedDestination_GradesTheWorldOnlyAfterArrival()
        {
            BuildPreview();
            yield return WaitForFlight();
            var game = host.Playtest;
            PressJump();
            var flight = game.Jump;
            var preloaded = false;
            var strays = new HashSet<string>();
            IEnumerator Watch()
            {
                while (flight)
                {
                    var shown = LocaleInstances.Shown();
                    preloaded |= shown == "IllustratedBlue" && LocaleInstances.Loaded("CopperTurquoise");
                    foreach (var locale in LocaleInstances.All())
                        if (!locale.Shown && locale.GetComponentsInChildren<Volume>().Any(volume => volume.enabled))
                            strays.Add($"{locale.name} while {shown} is shown");
                    yield return null;
                }
            }
            host.StartCoroutine(Watch());
            yield return WaitForHold();
            yield return ClickContinue(game.GetComponentInChildren<RunRecapScreen>());
            yield return AsyncAssert.WaitUntil(() => !flight, 30f, "travel finishes after Continue");
            Assert.That(preloaded, Is.True, "test premise: the destination loads before the locale switch");
            Assert.That(strays, Is.Empty, "only the shown locale's volume grades the world");
            Assert.That(LocaleInstances.All().Where(locale => locale.name == "CopperTurquoise")
                    .SelectMany(locale => locale.GetComponentsInChildren<Volume>()).Select(volume => volume.enabled),
                Is.EqualTo(new[] { true }), "the destination's volume grades the world after arrival");
        }

        [UnityTest]
        public IEnumerator Handoff_LoadsTheDestinationDuringTheHold_AndGivesTheCameraBackWithoutAJump()
        {
            BuildPreview();
            yield return WaitForFlight();
            var game = host.Playtest;
            var camera = game.GetComponentInChildren<ObserverCam>().Cam;
            PressJump();
            yield return WaitForHold();
            yield return AsyncAssert.WaitUntil(() => game.Jump.State.LocaleBlend == 1f &&
                !game.ActiveSector.GetComponent<CrowdedJumpGateModule>(), 10f, "the destination is ready before Continue");
            Assert.That(LocaleInstances.All().Where(locale => locale.name == "IllustratedBlue")
                .SelectMany(locale => locale.GetComponentsInChildren<Light>()).Any(light => light.enabled), Is.False,
                "the old sector's lights stay out of the new one");

            yield return ClickContinue(game.GetComponentInChildren<RunRecapScreen>());
            var position = camera.transform.position;
            var size = camera.orthographicSize;
            for (var after = 0; after < 20;)
            {
                yield return null;
                // The camera steps by real time, so a slow frame carries it further.
                var steps = Mathf.Max(1f, Time.unscaledDeltaTime / Time.fixedDeltaTime);
                if (!game.Jump)
                {
                    after++;
                    var shift = GamePlane.WorldDirToPlane(camera.transform.position - position).magnitude;
                    Assert.That(shift, Is.LessThan(.1f * size * steps),
                        "one frame never moves the view by a visible jump");
                    Assert.That(Mathf.Abs(camera.orthographicSize - size), Is.LessThan(.02f * size * steps),
                        "one frame never snaps the zoom");
                }
                position = camera.transform.position;
                size = camera.orthographicSize;
            }
        }

        [UnityTest]
        public IEnumerator RestartDuringDepartureAndHold_ThenShutdownDuringArrival_ReleasesOwnedState()
        {
            BuildPreview();
            yield return WaitForFlight();
            for (var hold = 0; hold < 2; hold++)
            {
                var previous = host.Playtest;
                PressJump();
                if (hold == 1) yield return WaitForHold();
                host.RestartPlaytest();
                yield return AsyncAssert.WaitUntil(() => host.Playtest != previous, 30f, "the interrupted run is replaced");
                yield return WaitForFlight();
                Assert.That(previous == null, Is.True);
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                Assert.That(LocaleInstances.Loaded("CopperTurquoise"), Is.False);
                Assert.That(LocaleInstances.Shown(), Is.EqualTo("IllustratedBlue"));
                Assert.That(InputSystem.ListEnabledActions().Count(action => action.name == "Jump"), Is.EqualTo(1));
                Assert.That(Object.FindObjectsByType<GameHost>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
                Assert.That(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            }

            PressJump();
            yield return WaitForHold();
            yield return ClickContinue(host.Playtest.GetComponentInChildren<RunRecapScreen>());
            yield return AsyncAssert.WaitUntil(() => host.Playtest.Jump && !host.Playtest.Jump.Holding &&
                LocaleInstances.Shown() == "CopperTurquoise", 30f, "arrival has begun");
            AssertProtected(rig.Player);
            yield return host.Shutdown();
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(LocaleInstances.Loaded("CopperTurquoise"), Is.False);
            Assert.That(LocaleInstances.Loaded("IllustratedBlue"), Is.False);
            Assert.That(Object.FindObjectsByType<GameHost>(FindObjectsSortMode.None), Is.Empty);
            Assert.That(Object.FindObjectsByType<ObserverCam>(FindObjectsSortMode.None), Is.Empty);
            Assert.That(Object.FindObjectsByType<SectorJumpFlight>(FindObjectsSortMode.None), Is.Empty);
            Assert.That(InputSystem.ListEnabledActions().Count(action =>
                action.name is "Jump" or "Continue" or "Thrust"), Is.Zero);
        }

        // Headings are left out: the game's come from the gate, Replay's from its fixture.
        private static void AssertSameTimeline(SectorJumpState expected, SectorJumpState shown)
        {
            const float tolerance = 1e-4f;
            var at = $"at {expected.Seconds:F3}s";
            Assert.That(shown.Seconds, Is.EqualTo(expected.Seconds).Within(tolerance), at);
            Assert.That(shown.TravelProgress, Is.EqualTo(expected.TravelProgress).Within(tolerance), at);
            Assert.That(shown.TravelFraction, Is.EqualTo(expected.TravelFraction).Within(tolerance), at);
            Assert.That(shown.Speed, Is.EqualTo(expected.Speed).Within(tolerance), at);
            Assert.That(shown.Distance, Is.EqualTo(expected.Distance).Within(tolerance), at);
            Assert.That(shown.LocaleBlend, Is.EqualTo(expected.LocaleBlend).Within(tolerance), at);
            Assert.That(shown.Charge, Is.EqualTo(expected.Charge).Within(tolerance), at);
            Assert.That(shown.HudAlpha, Is.EqualTo(expected.HudAlpha).Within(tolerance), at);
            Assert.That(shown.ShipBlurStrength, Is.EqualTo(expected.ShipBlurStrength).Within(tolerance), at);
            Assert.That(shown.ShipBlurLength, Is.EqualTo(expected.ShipBlurLength).Within(tolerance), at);
        }

        private static void AssertProtected(Ship player)
        {
            Assert.That(player.Flight.enabled || player.Movement.enabled, Is.False);
            Assert.That(player.Colliders.Any(collider => collider.enabled), Is.False);
            Assert.That(player.Damage.IsInvulnerable, Is.True);
        }

        private void MovePlayer(Vector3 position)
        {
            rig.Player.transform.position = position;
            rig.Player.Body.position = position;
            rig.Player.Body.linearVelocity = Vector3.zero;
            rig.Player.Body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private void PressJump()
        {
            input.Press(keyboard.fKey);
            InputSystem.Update();
            Assert.That(host.Playtest.Jump, Is.Not.Null);
            input.Release(keyboard.fKey);
            InputSystem.Update();
        }

        private IEnumerator WaitForFlight() => AsyncAssert.WaitUntil(() =>
        {
            if (!host.Playtest) return false;
            rig = host.Playtest.GetComponentInChildren<PlayerRig>();
            return rig && rig.Player && rig.Tally.SecondsSurvived > 0f &&
                   host.Playtest.ActiveSector.GetComponentInChildren<ExtractionZone>().IsPlayerInZone;
        }, 45f, "the crowded departure is ready for a fresh jump press");

        private IEnumerator WaitForHold() => AsyncAssert.WaitUntil(() => host.Playtest.Jump &&
            host.Playtest.Jump.Holding && host.Playtest.GetComponentInChildren<RunRecapScreen>(),
            30f, "the extraction recap holds in hyperspace");

        private IEnumerator ClickContinue(RunRecapScreen screen)
        {
            var button = screen.GetComponentInChildren<Button>();
            yield return AsyncAssert.WaitUntil(button.IsInteractable, 10f, "the card is ready for Continue");
            var rect = (RectTransform)button.transform;
            Canvas.ForceUpdateCanvases();
            input.Set(mouse.position, RectTransformUtility.WorldToScreenPoint(rect.GetComponentInParent<Canvas>().rootCanvas.worldCamera,
                rect.TransformPoint(rect.rect.center)));
            yield return null;
            input.Press(mouse.leftButton);
            yield return null;
            input.Release(mouse.leftButton);
            yield return null;
        }

        private void BuildPreview(float turnSeconds = .35f, bool playerInvulnerable = false)
        {
            feel = Object.Instantiate(TestAssets.Load<SectorJumpProfile>("Assets/Settings/Game/SectorJumpTuning.asset"));
            feel.turnDuration = turnSeconds;
            feel.chargeDuration = .1f;
            feel.travelDuration = .8f;
            feel.settleDuration = .25f;
            feel.worldBlendDuration = .1f;
            feel.hudFadeOut = .1f;
            feel.hudFadeIn = .2f;
            var profile = new SessionProfile { run = TestAssets.TrialRun() };
            var template = new GameObject("Crowded jump game host template");
            template.SetActive(false);
            extras.Add(template);
            var game = new GameObject("Crowded jump game host");
            game.transform.SetParent(template.transform, false);
            var gameHost = game.AddComponent<GameHost>();
            TestAssets.AddScreenAudio(game);
            gameHost.sessionProfile = profile;
            gameHost.playerRig = TestAssets.Load<PlayerRig>("Assets/Prefabs/MiscObjects/PlayerRig.prefab");
            gameHost.observerCamPrefab = TestAssets.Load<ObserverCam>("Assets/Prefabs/Cameras/Main Camera.prefab");
            gameHost.recapFeel = TestAssets.Load<RecapFeelProfile>("Assets/Settings/UI/RecapFeel.asset");
            gameHost.jumpFeel = feel;
            gameHost.jumpFeature = TestAssets.Load<SectorJumpFeature>("Assets/Settings/Rendering/SectorJumpFeature.asset");
            var root = new GameObject("Crowded jump test");
            root.SetActive(false);
            host = root.AddComponent<PreviewHost>();
            host.entry = PreviewEntry.CrowdedJumpGate;
            host.gameHostPrefab = gameHost;
            host.sessionProfile = profile;
            host.crowdedJumpSectors = new[]
            {
                TestAssets.Fixture("CrowdedJumpDeparture"), TestAssets.Fixture("CrowdedJumpArrival"),
            };
            host.hudQuietSector = TestAssets.Fixture("HudQuietSector");
            host.hudExtractionSector = TestAssets.Fixture("HudExtractionSector");
            host.jumpDestination = TestAssets.Load<LocaleSky>("Assets/Prefabs/Locales/CopperTurquoise.prefab");
            host.playerInvulnerable = playerInvulnerable;
            root.SetActive(true);
        }
    }
}
