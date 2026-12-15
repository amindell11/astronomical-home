using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Combat.Targeting;
using Combat.Weapons;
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
        public void AResourceChange_RedrawsItsBarAtTheNewShare()
        {
            var resource = new Resource(150f);
            var bar = StatusBarUI.Create(root.transform, resource, Color.cyan, Vector2.zero, new Vector2(80f, 8f));
            var redrawn = false;
            bar.RegisterDirtyVerticesCallback(() => redrawn = true);

            resource.ApplyDamage(60f);

            Assert.IsTrue(redrawn, "The bar redraws as its resource changes");
            Assert.AreEqual(.6f, bar.FillFraction, .001f);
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

        [UnityTest]
        public IEnumerator AnEnemyThatCloaksOrDies_LosesItsBarsBadgeAndReticle_UntilItReturns()
        {
            // A pick radius of two screen heights targets the enemy wherever the cursor is.
            var overlay = Stage(out _, pickRadius: 2f);
            ahead = AddEnemy("BulwarkRival", new Vector3(0f, 8f, 0f));
            ahead.Reequip(TestAssets.Load<WeaponComponent>("Assets/Prefabs/Weapons/Lasers.prefab"), null);
            var bars = overlay.GetComponentsInChildren<ShipStatusIndicator>()
                .Select(indicator => indicator.GetComponent<CanvasGroup>()).ToArray();
            var badges = overlay.GetComponentsInChildren<WeaponBadge>();
            var reticles = Reticles();
            string Marks() => $"bars {bars.Count(group => group.alpha > 0f)}, badge {badges.Count(badge => badge.Alpha > 0f)}, " +
                $"reticle {reticles.Count(reticle => reticle.Visible)}";
            const string all = "bars 1, badge 1, reticle 1";
            const string none = "bars 0, badge 0, reticle 0";
            player.Targeting.SetRegistry(registry);
            yield return AsyncAssert.WaitUntil(() => Marks() == all, 5f, "The enemy the player locks wears every mark");

            ahead.Lock.Conceal();
            yield return Pick();
            Assert.AreEqual(none, Marks(), "A cloaked enemy shows nothing");
            ahead.Lock.Reveal();
            yield return AsyncAssert.WaitUntil(() => Marks() == all, 5f, "Every mark returns with the enemy");

            TestDamage.Kill(ahead);
            yield return Pick();
            Assert.AreEqual(none, Marks(), "A dead enemy shows nothing");
            ahead.ResetShip();
            yield return AsyncAssert.WaitUntil(() => Marks() == all, 5f, "Every mark returns with the respawn");
        }

        [UnityTest]
        public IEnumerator AShipThatLeavesPlay_TakesItsMarksWithIt()
        {
            var overlay = Stage(out var camera, pickRadius: 2f);
            string Marks() => $"{overlay.GetComponentsInChildren<ShipStatusIndicator>().Length} bars, " +
                $"{overlay.GetComponentsInChildren<WeaponBadge>().Length} badges, {Reticles().Length} reticles";
            ahead = AddEnemy("Cargo Ships/Junker_1", new Vector3(0f, 8f, 0f));
            Assert.IsFalse(ahead.VisualRig, "test premise: hulls without a visual rig are marked too");
            yield return Pick();
            Assert.AreEqual("2 bars, 2 badges, 2 reticles", Marks());
            var pinned = (RectTransform)overlay.GetComponentsInChildren<ShipStatusIndicator>()
                .Single(indicator => indicator.GetComponent<CanvasGroup>().alpha > 0f).transform;
            camera.transform.position += Vector3.right * 5f;
            yield return null;
            Assert.AreEqual(camera.WorldToScreenPoint(ahead.transform.position).x,
                pinned.anchoredPosition.x * overlay.GetComponent<Canvas>().scaleFactor, 1f,
                "A moving camera does not drag the bars off their ship");

            registry.ActiveShips.Remove(ahead);
            yield return null;
            Assert.AreEqual("1 bars, 1 badges, 1 reticles", Marks(), "Only the player's own marks are left");

            registry.ActiveShips.Add(ahead);
            yield return null;
            Assert.AreEqual("2 bars, 2 badges, 2 reticles", Marks(), "A ship that returns is marked once");
        }

        [UnityTest]
        public IEnumerator EnemyBars_ShowOnTheTargetAndAfterPlayerHits_ThenFade()
        {
            input = new PlayModeInputTestFixture();
            input.Setup();
            var mouse = InputSystem.AddDevice<Mouse>();
            var overlay = Stage(out var camera, pickRadius: .1f);
            abeam = AddEnemy("Vanguard", new Vector3(-8f, 0f, 0f));
            ahead = AddEnemy("Vanguard", new Vector3(0f, 8f, 0f));
            abeam.Rigidbody.interpolation = ahead.Rigidbody.interpolation = RigidbodyInterpolation.None;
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
            var overlay = Stage(out _, pickRadius: .1f);
            abeam = AddEnemy("Vanguard", new Vector3(-8f, 0f, 0f));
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
        public IEnumerator PlayersReticle_WarnsOfTheThreat_AndFollowsThePlayerToANewShip()
        {
            Stage(out _, pickRadius: .1f);
            ahead = AddEnemy("Vanguard", new Vector3(0f, 8f, 0f));
            LockOnIndicator Lit() => Reticles().Single(reticle => reticle.Visible);
            yield return Pick();

            player.Lock.RaiseProgress(.5f);
            Assert.IsTrue(Lit().IsThreat, "A lock on the player draws the threat reticle");
            player.Lock.RaiseReleased();
            ahead.Lock.RaiseProgress(.5f);
            Assert.IsFalse(Lit().IsThreat, "A lock on an enemy keeps the targeting look");

            player.tag = "Untagged";
            ahead.tag = "Player";
            yield return Pick();
            ahead.Lock.RaiseProgress(.5f);
            Assert.IsTrue(Lit().IsThreat, "A new player ship gets the threat reticle");
            ahead.Lock.RaiseReleased();
            player.Lock.RaiseProgress(.5f);
            Assert.IsFalse(Lit().IsThreat, "The old player ship goes back to the targeting look");
        }

        [UnityTest]
        public IEnumerator EachOffScreenThreatToALivingPlayer_HasOneEdgeArc()
        {
            var arcs = Stage(out _, pickRadius: .1f).GetComponentInChildren<ThreatEdgeArcs>();
            var offScreen = AddTracker(new Vector2(80f, 0f));
            AddTracker(new Vector2(2f, 2f));
            yield return Pick();
            Assert.AreEqual(1, arcs.Placed.Count, "Only the off-screen missile draws an edge arc");
            Assert.AreEqual(0f, arcs.Placed[0].degrees, .5f, "The arc points right, toward the missile");

            ahead = AddEnemy("Vanguard", new Vector3(0f, -30f, 0f));
            ahead.Targeting.SetRegistry(registry);
            yield return AsyncAssert.WaitUntil(() => arcs.Placed.Count == 2, 5f, "An off-screen enemy locking on draws its own arc");
            Assert.AreEqual(-90f, arcs.Placed[1].degrees, .5f, "The arc points down, toward the enemy");

            Object.Destroy(offScreen.gameObject);
            yield return Pick();
            Assert.IsFalse(arcs.Placed.Any(arc => Mathf.Abs(arc.degrees) < 1f), "A destroyed missile drops out");

            AddTracker(new Vector2(-80f, 0f));
            TestDamage.Kill(player);
            yield return Pick();
            Assert.AreEqual(0, arcs.Placed.Count, "Nothing threatens a dead player");
        }

        private ShipStatusOverlay Stage(out Camera camera, float pickRadius)
        {
            camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.transform.position = new Vector3(0f, 0f, -50f);
            camera.orthographic = true;
            camera.orthographicSize = 17f;
            registry = new ShipRegistry();
            player = ShipTestFactory.CreateShip(TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab"),
                null, Projectiles, team: 0);
            player.tag = "Player";
            registry.ActiveShips.Add(player);
            var hud = new GameObject("HUD").AddComponent<Canvas>();
            hud.transform.SetParent(root.transform);
            hud.worldCamera = camera;
            return ShipStatusOverlay.Create(hud, registry.ActiveShips, camera,
                TestAssets.Load<LockOnIndicator>("Assets/Prefabs/UI/UILockOnIndicator.prefab"),
                Projection(pickRadius), Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), null);
        }

        private Ship AddEnemy(string hull, Vector3 position)
        {
            var enemy = ShipTestFactory.CreateShip(TestAssets.Load<Ship>($"Assets/Prefabs/Ships/{hull}.prefab"),
                null, Projectiles, team: 1, position: position);
            registry.ActiveShips.Add(enemy);
            return enemy;
        }

        private FakeTracker AddTracker(Vector2 at)
        {
            var tracker = new GameObject("Missile").AddComponent<FakeTracker>();
            tracker.transform.SetParent(root.transform);
            tracker.At = at;
            player.Lock.AddTracker(tracker);
            return tracker;
        }

        private static LockOnIndicator[] Reticles() =>
            Object.FindObjectsByType<LockOnIndicator>(FindObjectsSortMode.None);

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

        private CanopyProjection Projection(float pickRadius)
        {
            var projection = Object.Instantiate(TestAssets.Load<GameObject>("Assets/Prefabs/Cameras/UI Cam.prefab"),
                root.transform).GetComponent<CanopyProjection>();
            projection.PersonalityEnabled = false;
            profile = Object.Instantiate(projection.Profile);
            profile.targetPickRadius = pickRadius;
            profile.hitBarsSeconds = .3f;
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

