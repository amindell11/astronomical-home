using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Combat.Targeting;
using Damage;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Damage;
using Ships.Presentation;
using Ships.Registry;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UI.PlayerState;
using UI.PlayerState.Alerts;
using UI.Popups;
using UI.Projection;
using UI.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Utils;

namespace Tests.PlayMode.PlayerState
{
    [Category("UI")]
    public class ShipStatusOverlayPlayModeTests : PlayModeWorldFixture
    {
        private GameObject root;
        private Ship ship;
        private Ship player;
        private Ship abeam;
        private Ship ahead;
        private ShipRegistry registry;
        private CanopyProjectionProfile profile;
        private PlayModeInputTestFixture input;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            root = new GameObject("Status test");
        }

        [TearDown]
        public override void TearDown()
        {
            DestroyTestObject(root);
            ShipTestFactory.DestroyShip(ship);
            ShipTestFactory.DestroyShip(player);
            ShipTestFactory.DestroyShip(abeam);
            ShipTestFactory.DestroyShip(ahead);
            registry?.Dispose();
            registry = null;
            if (profile) Object.DestroyImmediate(profile);
            input?.TearDown();
            input = null;
            base.TearDown();
        }

        [Test]
        public void ResourceChanges_UpdateFillAndSegments()
        {
            var resource = new Resource(150f);
            resource.ApplyDamage(75f);
            var bar = StatusBarUI.Create(root.transform, resource, Color.cyan, Vector2.zero, new Vector2(80f, 8f));
            using (var mesh = new VertexHelper())
            {
                typeof(StatusBarUI).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                        null, new[] { typeof(VertexHelper) }, null)
                    .Invoke(bar, new object[] { mesh });
                Assert.AreEqual(40, mesh.currentVertCount, "Backing, six 25-point track segments and three filled ones");
                var vertex = new UIVertex();
                mesh.PopulateUIVertex(ref vertex, 6);
                var firstRight = vertex.position.x;
                Assert.AreEqual(-40f + 80f / 6f - 1f, firstRight, .001f, "The first segment stops half a gap before 25");
                mesh.PopulateUIVertex(ref vertex, 8);
                Assert.AreEqual(2f, vertex.position.x - firstRight, .001f, "A 2-unit gap at 25");
                mesh.PopulateUIVertex(ref vertex, 18);
                var beforeHundred = vertex.position.x;
                mesh.PopulateUIVertex(ref vertex, 20);
                Assert.AreEqual(4f, vertex.position.x - beforeHundred, .001f, "The gap at 100 is twice as wide");
                mesh.PopulateUIVertex(ref vertex, mesh.currentVertCount - 2);
                Assert.AreEqual(-1f, vertex.position.x, .001f, "The fill stops at the gap before the 75 mark");
            }
            Assert.IsEmpty(bar.GetComponentsInChildren<Text>(true), "Bars carry no numbers");

            var wide = StatusBarUI.Create(root.transform, resource, Color.cyan, Vector2.zero, new Vector2(160f, 16f));
            using (var mesh = new VertexHelper())
            {
                typeof(StatusBarUI).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                        null, new[] { typeof(VertexHelper) }, null)
                    .Invoke(wide, new object[] { mesh });
                var vertex = new UIVertex();
                mesh.PopulateUIVertex(ref vertex, 6);
                var firstRight = vertex.position.x;
                mesh.PopulateUIVertex(ref vertex, 8);
                Assert.AreEqual(4f, vertex.position.x - firstRight, .001f, "Gaps scale with the bar's height");
            }
        }

        [UnityTest]
        public IEnumerator LowHull_PulsesOnlyTheHealthFill_AndResetRestoresIt()
        {
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.orthographic = true;
            var canvas = new GameObject("HUD").AddComponent<Canvas>();
            canvas.transform.SetParent(root.transform);
            ship = ShipTestFactory.CreateShip(TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab"),
                null, Projectiles, team: 1);
            var bars = ShipStatusIndicator.Create(canvas, camera, ship).GetComponentsInChildren<StatusBarUI>();
            var shieldColor = FillEdge(bars[0]).color;
            var healthColor = FillEdge(bars[1]).color;

            ship.Damage.Health.SetFraction(.2f);
            yield return null;
            var first = FillEdge(bars[1]).color;
            Assert.Greater(first.r, first.g, "Low hull turns the health fill red");
            yield return new WaitForSeconds(.6f);
            var later = FillEdge(bars[1]);
            Assert.Greater(later.color.r, first.r + 25, "The fill pulses brighter");
            Assert.AreEqual(-80f + 160f * .2f, later.position.x, .001f, "The pulse never changes the quantity");
            Assert.AreEqual(shieldColor, FillEdge(bars[0]).color, "Shields never pulse");

            ship.ResetShip();
            yield return null;
            Assert.AreEqual(healthColor, FillEdge(bars[1]).color);
        }

        [UnityTest, Category("RequiresLfsPng")]
        public IEnumerator Indicators_FollowZoomConcealmentResetFadeAndRegistryRemoval()
        {
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.transform.position = new Vector3(0f, 0f, -50f);
            camera.orthographic = true;
            camera.orthographicSize = 17f;
            var ships = new SubscribedSet<Ship>();
            ship = ShipTestFactory.CreateShip(TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab"),
                null, Projectiles, team: 1);
            ship.Rigidbody.interpolation = RigidbodyInterpolation.None;
            ships.Add(ship);
            var hud = new GameObject("HUD").AddComponent<Canvas>();
            hud.transform.SetParent(root.transform);
            hud.gameObject.layer = LayerMask.NameToLayer("UIBloom");
            hud.worldCamera = camera;
            hud.gameObject.SetActive(false);
            var mainHud = hud.gameObject.AddComponent<global::UI.Overlay>();
            typeof(global::UI.Overlay).GetField("portraitMaterial", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(mainHud, TestAssets.Load<Material>("Assets/Visuals/Ui/Comms/CommPortraitIce.mat"));
            hud.gameObject.SetActive(true);
            var crosshair = Object.Instantiate(TestAssets.Load<AimCrosshair>(
                "Assets/Prefabs/UI/Crosshair/AimCrosshair.prefab"), hud.transform);
            crosshair.Initialize(ship, camera, null);
            var weaponHud = Object.Instantiate(TestAssets.Load<WeaponResourceHud>(
                "Assets/Prefabs/UI/Crosshair/WeaponKeystoneHud.prefab"), hud.transform);
            weaponHud.Initialize(null, ship.Keystone.Icon);
            typeof(global::UI.Overlay).GetField("crosshair", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(mainHud, crosshair);
            typeof(global::UI.Overlay).GetField("weaponResources", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(mainHud, weaponHud);
            typeof(global::UI.Overlay).GetField("lockReticle", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(mainHud, TestAssets.Load<LockOnIndicator>("Assets/Prefabs/UI/UILockOnIndicator.prefab"));
            // A pick radius of two screen heights targets the ship wherever the cursor is.
            mainHud.ConfigureCameras(camera, camera, Projection(pickRadius: 2f, hitBarsSeconds: 3f));
            mainHud.BindShips(ships, camera);
            var overlay = root.GetComponentInChildren<ShipStatusOverlay>();
            yield return null;

            var worldVisibility = (CanvasGroup)typeof(ShipStatusOverlay)
                .GetField("worldVisibility", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(overlay);
            var reticle = worldVisibility.GetComponentInChildren<LockOnIndicator>();
            var lockVisibility = reticle.GetComponent<CanvasGroup>();
            Assert.IsNull(worldVisibility.transform.parent, "World reticles must not inherit canvas scale");
            Assert.AreEqual(Vector3.one, worldVisibility.transform.lossyScale);
            Assert.AreEqual(Vector2.one * 5f, ((RectTransform)reticle.transform).sizeDelta);
            Assert.AreEqual(Color.red, reticle.GetComponent<Image>().color);
            ship.Lock.RaiseProgress(.5f);
            yield return null;
            Assert.AreEqual(1f, lockVisibility.alpha);
            Assert.That(Vector3.Distance(ship.VisualRig.transform.position + Substrate.GamePlane.Normal * -5f,
                reticle.transform.position), Is.LessThan(.001f));
            var indicator = overlay.GetComponentInChildren<ShipStatusIndicator>();
            var bars = indicator.GetComponentsInChildren<StatusBarUI>();
            Assert.AreSame(bars[0].GetComponentInParent<InstrumentAppear>(), bars[1].GetComponentInParent<InstrumentAppear>());
            var visibility = indicator.GetComponent<CanvasGroup>();
            Assert.IsFalse(indicator.transform.IsChildOf(ship.transform));
            Assert.AreEqual(hud.gameObject.layer, indicator.gameObject.layer);
            Assert.AreEqual(1f, indicator.transform.localScale.x, .001f);
            var before = RectTransformUtility.WorldToScreenPoint(camera, indicator.transform.position);
            ship.transform.position = ship.Rigidbody.position = Vector3.right * 3f;
            Physics.SyncTransforms();
            yield return null;
            var after = RectTransformUtility.WorldToScreenPoint(camera, indicator.transform.position);
            Assert.Greater(after.x, before.x);
            Assert.AreEqual(camera.WorldToScreenPoint(ship.transform.position).x, after.x, 1f);
            camera.transform.position += Vector3.right * 5f;
            yield return null;
            var panned = RectTransformUtility.WorldToScreenPoint(camera, indicator.transform.position);
            Assert.AreEqual(camera.WorldToScreenPoint(ship.transform.position).x, panned.x, 1f,
                "A moving camera does not drag the bar off its ship");
            camera.orthographicSize = 34f;
            yield return null;
            Assert.AreEqual(.8f, indicator.transform.localScale.x, .001f);
            camera.orthographicSize = 8.5f;
            yield return null;
            Assert.AreEqual(1.15f, indicator.transform.localScale.x, .001f);

            ship.Lock.Conceal();
            yield return null;
            Assert.AreEqual(0f, visibility.alpha);
            ship.Lock.Reveal();
            var enemyTag = ship.tag;
            ship.tag = "Player";
            yield return Pick();
            Assert.AreEqual(0f, visibility.alpha, "The player's own ship shows no floating bars");
            ship.tag = enemyTag;
            yield return Pick();
            Assert.AreEqual(1f, visibility.alpha);
            mainHud.SetOpacity(.35f);
            Assert.AreEqual(.35f, overlay.GetComponent<CanvasGroup>().alpha, .001f,
                "Travel fades and restores every HUD canvas through the same call");
            mainHud.SetOpacity(1f);
            Assert.AreEqual(1f, overlay.GetComponent<CanvasGroup>().alpha);
            Assert.IsTrue(crosshair.gameObject.activeSelf);
            Assert.IsTrue(weaponHud.gameObject.activeSelf);
            mainHud.SetVisible(false);
            Assert.AreEqual(0f, worldVisibility.alpha, "Ordinary HUD hiding also hides world reticles");
            mainHud.SetOpacity(0f, 1f);
            Assert.IsFalse(crosshair.gameObject.activeSelf);
            Assert.IsFalse(weaponHud.gameObject.activeSelf);
            Assert.IsTrue(overlay.GetComponent<Canvas>().enabled);
            Assert.AreEqual(1f, overlay.GetComponent<CanvasGroup>().alpha);
            mainHud.SetOpacity(0f, .35f);
            Assert.AreEqual(.35f, worldVisibility.alpha, "Recap alpha composes above reticle visibility");
            yield return null;
            Assert.That(reticle.GetComponent<CanvasRenderer>().GetInheritedAlpha(), Is.EqualTo(.35f).Within(.001f));
            Assert.AreEqual(.35f, overlay.GetComponent<CanvasGroup>().alpha, .001f);
            mainHud.SetOpacity(0f, 1f);

            for (var cycle = 0; cycle < 3; cycle++)
            {
                TestDamage.Kill(ship);
                yield return null;
                Assert.AreEqual(0f, visibility.alpha);
                Assert.AreEqual(0f, lockVisibility.alpha);
                ship.ResetShip();
                yield return Pick();
                Assert.AreEqual(1f, visibility.alpha);
                ship.Lock.RaiseProgress(.5f);
                yield return null;
                Assert.AreEqual(1f, lockVisibility.alpha, "HUD reticles remain subscribed across ship reset");
                ship.Lock.RaiseReleased();
                Assert.AreEqual(0f, lockVisibility.alpha);
            }
            Assert.IsEmpty(indicator.GetComponentsInChildren<Text>(true), "No bar shows numbers");
            ships.Remove(ship);
            yield return null;
            Assert.IsFalse(indicator);
            Assert.IsFalse(reticle, "Registry removal destroys the HUD-owned reticle");
            ships.Add(ship);
            yield return null;
            Assert.AreEqual(1, overlay.GetComponentsInChildren<ShipStatusIndicator>().Length);
            ships.Remove(ship);
            ShipTestFactory.DestroyShip(ship);
            ship = ShipTestFactory.CreateShip(TestAssets.Load<Ship>("Assets/Prefabs/Ships/Cargo Ships/Junker_1.prefab"),
                null, Projectiles, team: 1);
            Assert.IsFalse(ship.VisualRig, "Exercise legacy ships without a visual rig");
            ships.Add(ship);
            yield return Pick();
            var cargoIndicator = overlay.GetComponentInChildren<ShipStatusIndicator>();
            Assert.AreEqual(1f, cargoIndicator.GetComponent<CanvasGroup>().alpha);
            Assert.IsEmpty(cargoIndicator.GetComponentsInChildren<Text>(true));
        }

        [UnityTest]
        public IEnumerator EnemyBars_ShowOnTheTargetAndAfterPlayerHits_ThenFade()
        {
            input = new PlayModeInputTestFixture();
            input.Setup();
            var mouse = InputSystem.AddDevice<Mouse>();
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.transform.position = new Vector3(0f, 0f, -50f);
            camera.orthographic = true;
            camera.orthographicSize = 17f;
            registry = new ShipRegistry();
            var ships = registry.ActiveShips;
            var vanguard = TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab");
            player = ShipTestFactory.CreateShip(vanguard, null, Projectiles, team: 0);
            player.tag = "Player";
            abeam = ShipTestFactory.CreateShip(vanguard, null, Projectiles, team: 1, position: new Vector3(-8f, 0f, 0f));
            ahead = ShipTestFactory.CreateShip(vanguard, null, Projectiles, team: 1, position: new Vector3(0f, 8f, 0f));
            abeam.Rigidbody.interpolation = ahead.Rigidbody.interpolation = RigidbodyInterpolation.None;
            ships.Add(player);
            ships.Add(abeam);
            ships.Add(ahead);
            var hud = new GameObject("HUD").AddComponent<Canvas>();
            hud.transform.SetParent(root.transform);
            hud.gameObject.layer = LayerMask.NameToLayer("UIBloom");
            hud.worldCamera = camera;
            var overlay = ShipStatusOverlay.Create(hud, ships, camera,
                TestAssets.Load<LockOnIndicator>("Assets/Prefabs/UI/UILockOnIndicator.prefab"),
                Projection(pickRadius: .1f, hitBarsSeconds: .3f), null, null);
            var indicators = (Dictionary<Ship, ShipStatusIndicator>)typeof(ShipStatusOverlay)
                .GetField("indicators", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(overlay);
            float Alpha(Ship target) => indicators[target].GetComponent<CanvasGroup>().alpha;
            Vector2 OnScreen(Ship target) => camera.WorldToScreenPoint(target.transform.position);

            input.Set(mouse.position, OnScreen(abeam));
            yield return Pick();
            Assert.AreEqual(1f, Alpha(abeam), "The enemy under the cursor shows its bars");
            Assert.AreEqual(0f, Alpha(ahead), "Enemies away from the cursor stay hidden");
            Assert.AreEqual(0f, Alpha(player), "The player's own ship shows no floating bars");

            input.Set(mouse.position, OnScreen(ahead));
            yield return Pick();
            Assert.AreEqual(1f, Alpha(ahead));
            Assert.That(Alpha(abeam), Is.GreaterThan(0f).And.LessThan(1f), "Bars fade rather than cut");
            yield return AsyncAssert.WaitUntil(() => Alpha(abeam) == 0f, 2f, "The old target's bars fade out");

            input.Set(mouse.position, new Vector2(5f, 5f));
            yield return AsyncAssert.WaitUntil(() => Alpha(ahead) == 0f, 2f, "Nothing under the cursor, no enemy bars");
            Assert.AreEqual(0f, Alpha(player), "The player's own ship shows no floating bars");

            abeam.Damage.SetInvulnerability(0f);
            abeam.Damage.TakeDamage(new DamageInfo(5f, DamageKind.Laser, player.Id, 0f, Vector3.zero, Vector3.zero));
            ahead.Damage.SetInvulnerability(0f);
            ahead.Damage.TakeDamage(new DamageInfo(5f, DamageKind.Laser, ShipId.Invalid, 0f, Vector3.zero, Vector3.zero));
            yield return Pick();
            Assert.AreEqual(1f, Alpha(abeam), "An enemy the player hits shows its bars");
            Assert.AreEqual(0f, Alpha(ahead), "Hits from anything but the player show nothing");
            yield return AsyncAssert.WaitUntil(() => Alpha(abeam) == 0f, 2f, "A hit's bars fade out");

            input.Set(mouse.position, OnScreen(abeam));
            abeam.Lock.Conceal();
            yield return Pick();
            Assert.AreEqual(0f, Alpha(abeam), "A concealed enemy stays hidden under the cursor");
            abeam.Lock.Reveal();

            input.Set(mouse.position, new Vector2(5f, 5f));
            profile.barsFadeInSeconds = .5f;
            profile.barsFadeOutSeconds = 1f;
            yield return AsyncAssert.WaitUntil(() => Alpha(abeam) == 0f, 2f, "test premise: no enemy bars show");
            input.Set(mouse.position, OnScreen(abeam));
            var start = Time.time;
            while (Alpha(abeam) < 1f && Time.time - start < 3f) yield return null;
            Assert.That(Time.time - start, Is.InRange(.48f, .85f), "The bars fade in over their fade-in time");
            input.Set(mouse.position, new Vector2(5f, 5f));
            start = Time.time;
            while (Alpha(abeam) > 0f && Time.time - start < 3f) yield return null;
            Assert.That(Time.time - start, Is.InRange(.98f, 1.35f), "The bars fade out over their fade-out time");
            profile.barsFadeInSeconds = 0f;

            player.Targeting.SetRegistry(registry);
            for (var i = 0; i < 30 && player.Targeting.State != LockState.Locking; i++)
                yield return new WaitForFixedUpdate();
            Assert.AreEqual(LockState.Locking, player.Targeting.State, "test premise: the player locks the enemy ahead");
            yield return Pick();
            Assert.AreEqual(1f, Alpha(ahead), "The missile lock's target shows its bars");
        }

        [UnityTest]
        public IEnumerator Words_ShowOnlyWhenRaisedOnThePlayersShip_AndHullGainIsOne()
        {
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.transform.position = new Vector3(0f, 0f, -50f);
            camera.orthographic = true;
            registry = new ShipRegistry();
            var vanguard = TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab");
            player = ShipTestFactory.CreateShip(vanguard, null, Projectiles, team: 0);
            player.tag = "Player";
            abeam = ShipTestFactory.CreateShip(vanguard, null, Projectiles, team: 1, position: new Vector3(-8f, 0f, 0f));
            registry.ActiveShips.Add(player);
            registry.ActiveShips.Add(abeam);
            var hud = new GameObject("HUD").AddComponent<Canvas>();
            hud.transform.SetParent(root.transform);
            hud.worldCamera = camera;
            var overlay = ShipStatusOverlay.Create(hud, registry.ActiveShips, camera,
                TestAssets.Load<LockOnIndicator>("Assets/Prefabs/UI/UILockOnIndicator.prefab"),
                Projection(pickRadius: .1f, hitBarsSeconds: .3f), Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), null);
            List<string> Shown()
            {
                var shown = new List<string>();
                foreach (var popup in overlay.GetComponentsInChildren<WordPopup>()) shown.Add(popup.GetComponent<Text>().text);
                return shown;
            }

            abeam.Words.Raise(new Word("STUNNED", Color.yellow), abeam.transform.position);
            player.Words.Raise(new Word("BACKSTAB", Color.red), abeam.transform.position);
            overlay.ShowHullGain(10f, abeam.transform.position);
            yield return null;

            Assert.That(Shown(), Is.EquivalentTo(new[] { "BACKSTAB", "+10 HULL" }),
                "Only the player's own words show, beside its hull gain");
        }

        [UnityTest]
        public IEnumerator PlayerReticle_IsTheThreatReticle_AndOffScreenTrackersDrawEdgeArcs()
        {
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.transform.position = new Vector3(0f, 0f, -50f);
            camera.orthographic = true;
            camera.orthographicSize = 17f;
            registry = new ShipRegistry();
            var ships = registry.ActiveShips;
            var vanguard = TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab");
            player = ShipTestFactory.CreateShip(vanguard, null, Projectiles, team: 0);
            player.tag = "Player";
            ahead = ShipTestFactory.CreateShip(vanguard, null, Projectiles, team: 1, position: new Vector3(0f, 8f, 0f));
            ships.Add(player);
            ships.Add(ahead);
            var hud = new GameObject("HUD").AddComponent<Canvas>();
            hud.transform.SetParent(root.transform);
            hud.gameObject.layer = LayerMask.NameToLayer("UIBloom");
            hud.worldCamera = camera;
            var overlay = ShipStatusOverlay.Create(hud, ships, camera,
                TestAssets.Load<LockOnIndicator>("Assets/Prefabs/UI/UILockOnIndicator.prefab"),
                Projection(pickRadius: .1f, hitBarsSeconds: .3f), Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), null);
            var reticles = (Dictionary<Ship, (InstrumentAppear appearance, LockOnIndicator reticle)>)typeof(ShipStatusOverlay)
                .GetField("reticles", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(overlay);
            var own = reticles[player].reticle;
            var enemy = reticles[ahead].reticle;
            yield return Pick();

            Assert.IsTrue(own.IsThreat, "The player's own reticle is the threat reticle");
            Assert.IsFalse(enemy.IsThreat, "Reticles on enemies keep the targeting look");
            Assert.IsFalse(own.GetComponent<Animator>().enabled, "The threat look replaces the reticle's animator");
            Assert.IsTrue(enemy.GetComponent<Animator>().enabled);
            player.Lock.RaiseProgress(.5f);
            ahead.Lock.RaiseProgress(.5f);
            yield return null;
            var tint = own.Tint;
            Assert.AreEqual(LockOnIndicator.ThreatTint.g, tint.g, .001f, "The threat reticle is in the alert ink");
            Assert.That(tint.a, Is.InRange(.35f, .7f));
            Assert.AreEqual(Color.red, enemy.GetComponent<Image>().color, "The targeting reticle keeps its colour");

            player.Lock.RaiseAcquired();
            yield return null;
            Assert.Greater(own.Tint.g, .8f, "A completed lock flashes white");
            Assert.Greater(own.transform.localScale.x, 1f, "The flash pops the reticle open");
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(LockOnIndicator.ThreatTint.g, own.Tint.g, .001f, "The flash settles to the alert ink");
            player.Lock.RaiseReleased();

            var arcs = overlay.GetComponentInChildren<ThreatEdgeArcs>();
            var offScreen = new GameObject("Off-screen missile").AddComponent<FakeTracker>();
            offScreen.At = new Vector2(80f, 0f);
            var onScreen = new GameObject("On-screen missile").AddComponent<FakeTracker>();
            onScreen.At = new Vector2(2f, 2f);
            offScreen.transform.SetParent(root.transform);
            onScreen.transform.SetParent(root.transform);
            player.Lock.AddTracker(offScreen);
            player.Lock.AddTracker(onScreen);
            yield return null;
            Assert.AreEqual(1, arcs.Placed.Count, "Only the off-screen missile draws an edge arc");
            Assert.AreEqual(0f, arcs.Placed[0].degrees, .5f, "The arc points right, toward the missile");
            Assert.Greater(arcs.Placed[0].point.x, 0f);
            var ink = arcs.GetComponentInChildren<AlertInk>();
            using (var mesh = new VertexHelper())
            {
                typeof(AlertInk).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                        null, new[] { typeof(VertexHelper) }, null)
                    .Invoke(ink, new object[] { mesh });
                Assert.AreEqual(12 * 4, mesh.currentVertCount, "Ten arc strokes and a two-stroke chevron");
            }

            Object.Destroy(offScreen.gameObject);
            yield return Pick();
            Assert.AreEqual(0, arcs.Placed.Count, "A destroyed missile drops out");

            player.tag = "Untagged";
            ahead.tag = "Player";
            yield return Pick();
            Assert.IsTrue(enemy.IsThreat, "A new player ship gets the threat reticle");
            Assert.IsFalse(own.IsThreat, "The old player ship's reticle goes back to the targeting look");
            Assert.IsTrue(own.GetComponent<Animator>().enabled);
        }

        private sealed class FakeTracker : MonoBehaviour, ITrackingMissile
        {
            public Vector2 At;
            public Kinematics Kinematics => new(At, Vector2.zero, 0f, 0f, 0f);
        }

        // Tests resume after Update, so the overlay's pick sees a change one frame later.
        private static IEnumerator Pick()
        {
            yield return null;
            yield return null;
        }

        private CanopyProjection Projection(float pickRadius, float hitBarsSeconds)
        {
            var projection = Object.Instantiate(TestAssets.Load<GameObject>("Assets/Prefabs/Cameras/UI Cam.prefab"),
                root.transform).GetComponent<CanopyProjection>();
            projection.PersonalityEnabled = false;
            profile = Object.Instantiate(projection.Profile);
            profile.targetPickRadius = pickRadius;
            profile.hitBarsSeconds = hitBarsSeconds;
            // An instant fade-in lets each step check full alpha one pick later.
            profile.barsFadeInSeconds = 0f;
            profile.barsFadeOutSeconds = .4f;
            using (var serialized = new UnityEditor.SerializedObject(projection))
            {
                serialized.FindProperty("profile").objectReferenceValue = profile;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            return projection;
        }

        private static UIVertex FillEdge(StatusBarUI bar)
        {
            using var mesh = new VertexHelper();
            typeof(StatusBarUI).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { typeof(VertexHelper) }, null)
                .Invoke(bar, new object[] { mesh });
            var vertex = new UIVertex();
            // The fill draws last, so the last quad's top-right corner is where it ends.
            mesh.PopulateUIVertex(ref vertex, mesh.currentVertCount - 2);
            return vertex;
        }
    }
}

