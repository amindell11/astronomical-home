#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Combat.Weapons;
using NUnit.Framework;
using Ships;
using Ships.Registry;
using Tests.PlayMode.Common;
using UI.PlayerState;
using UI.Projection;
using UI.Weapons;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.PlayerState
{
    [Category("UI")]
    public class WeaponBadgePlayModeTests : PlayModeWorldFixture
    {
        private GameObject root;
        private Camera camera;
        private Canvas canvas;
        private Ship ship;
        private Ship player;
        private ShipRegistry registry;
        private CanopyProjectionProfile profile;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            root = new GameObject("Badge test");
        }

        [TearDown]
        public override void TearDown()
        {
            DestroyTestObject(root);
            ShipTestFactory.DestroyShip(ship);
            ShipTestFactory.DestroyShip(player);
            registry?.Dispose();
            registry = null;
            if (profile) Object.DestroyImmediate(profile);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator FodderMinion_WearsNoBadge_ButAnOrdnanceMinionWearsItsOrdnance()
        {
            Stage();
            ship = Spawn("BulwarkMinion");
            Assert.AreEqual(0f, ship.Damage.Shield.MaxValue, "test premise: a minion hull has no shield");
            var lasers = Weapon("Lasers");
            var grenades = Weapon("Grenades");
            ship.Reequip(lasers, null);
            var badge = WeaponBadge.Create(canvas, camera, ship);
            yield return Settle();

            Assert.AreEqual(0f, badge.Alpha, "A shieldless laser minion wears no badge");

            ship.Reequip(null, grenades);
            yield return Settle();
            Assert.AreEqual(1, badge.Icons.Count, "An ordnance minion shows its one ordnance");
            Assert.AreEqual(WeaponBadge.RestAlpha, badge.Alpha, .001f, "The ordnance badge shows, muted");
        }

        [UnityTest]
        public IEnumerator Rival_WearsItsWeapon_AndAnEliteKitShowsBothIconsSideBySide()
        {
            Stage();
            ship = Spawn("BulwarkRival");
            Assert.Greater(ship.Damage.Shield.MaxValue, 0f, "test premise: a rival hull carries a shield");
            var lasers = Weapon("Lasers");
            var grenades = Weapon("Grenades");
            ship.Reequip(lasers, null);
            var badge = WeaponBadge.Create(canvas, camera, ship);
            yield return Settle();

            Assert.AreEqual(1, badge.Icons.Count, "A rival shows its one weapon");
            Assert.AreEqual(WeaponBadge.RestAlpha, badge.Alpha, .001f, "The rival's badge shows, muted");

            ship.Reequip(lasers, grenades);
            yield return Settle();
            Assert.AreEqual(2, badge.Icons.Count, "An elite kit shows the weapon and the ordnance");
            var left = badge.Icons[0].rectTransform.anchoredPosition.x;
            var right = badge.Icons[1].rectTransform.anchoredPosition.x;
            Assert.Less(left, right, "The weapon icon sits left of the ordnance");
            Assert.That(left + right, Is.EqualTo(0f).Within(.001f), "The icons sit symmetric about the ship's centre");
        }

        [UnityTest, Category("RequiresLfsPng")]
        public IEnumerator BadgeIcons_AreTheMountedWeaponsHudIcons()
        {
            Stage();
            ship = Spawn("BulwarkRival");
            var lasers = Weapon("Lasers");
            var grenades = Weapon("Grenades");
            ship.Reequip(lasers, grenades);
            var badge = WeaponBadge.Create(canvas, camera, ship);
            yield return Settle();

            Assert.AreSame(lasers.HudIcon, badge.Icons[0].sprite, "The weapon icon is the laser");
            Assert.AreSame(grenades.HudIcon, badge.Icons[1].sprite, "The ordnance icon is the grenade");
        }

        [UnityTest]
        public IEnumerator TargetedBadge_Brightens_ThenSettlesBackToRest()
        {
            Stage();
            ship = Spawn("BulwarkRival");
            ship.Reequip(Weapon("Lasers"), null);
            var badge = WeaponBadge.Create(canvas, camera, ship);
            yield return Settle();
            Assert.AreEqual(WeaponBadge.RestAlpha, badge.Alpha, .001f, "test premise: the badge rests muted");

            badge.Present(true);
            var start = Time.time;
            while (badge.Alpha < 1f && Time.time - start < .5f)
                yield return null;
            Assert.AreEqual(1f, badge.Alpha, .001f, "A targeted badge brightens to full within half a second");

            badge.Present(false);
            start = Time.time;
            while (badge.Alpha > WeaponBadge.RestAlpha && Time.time - start < .5f)
                yield return null;
            Assert.AreEqual(WeaponBadge.RestAlpha, badge.Alpha, .001f, "Letting the target go settles the badge back to rest");
        }

        [UnityTest]
        public IEnumerator Badge_HidesWhileConcealed_OrOffScreen()
        {
            Stage();
            ship = Spawn("BulwarkRival");
            ship.Reequip(Weapon("Lasers"), null);
            var badge = WeaponBadge.Create(canvas, camera, ship);
            yield return Settle();
            Assert.Greater(badge.Alpha, 0f, "test premise: the badge is showing");

            ship.Lock.Conceal();
            yield return null;
            Assert.AreEqual(0f, badge.Alpha, "A concealed ship hides its badge");

            ship.Lock.Reveal();
            yield return null;
            Assert.Greater(badge.Alpha, 0f, "Revealing the ship brings the badge back");

            ship.Rigidbody.interpolation = RigidbodyInterpolation.None;
            ship.transform.position = ship.Rigidbody.position = new Vector3(500f, 0f, 0f);
            Physics.SyncTransforms();
            yield return null;
            Assert.AreEqual(0f, badge.Alpha, "A ship off screen hides its badge");
        }

        [UnityTest]
        public IEnumerator PlayersShip_NeverWearsABadge()
        {
            Stage();
            ship = Spawn("BulwarkRival");
            ship.tag = "Player";
            ship.Reequip(null, Weapon("Grenades"));
            var badge = WeaponBadge.Create(canvas, camera, ship);
            yield return Settle();

            Assert.AreEqual(0f, badge.Alpha, "The player's ship wears no badge");
        }

        [UnityTest]
        public IEnumerator Overlay_GivesEachShipABadge_AndOnlyTheEnemyShowsIt()
        {
            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(root.transform);
            camera = cameraObject.AddComponent<Camera>();
            camera.transform.position = new Vector3(0f, 0f, -50f);
            camera.orthographic = true;
            camera.orthographicSize = 17f;
            registry = new ShipRegistry();
            var ships = registry.ActiveShips;
            player = ShipTestFactory.CreateShip(TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab"),
                null, Projectiles, team: 0);
            player.tag = "Player";
            ship = ShipTestFactory.CreateShip(TestAssets.Load<Ship>("Assets/Prefabs/Ships/BulwarkRival.prefab"),
                null, Projectiles, team: 1, position: new Vector3(0f, 8f, 0f));
            ship.Reequip(Weapon("Lasers"), null);
            Assert.Greater(ship.Damage.Shield.MaxValue, 0f, "test premise: a rival hull carries a shield");
            ships.Add(player);
            ships.Add(ship);
            var hud = new GameObject("HUD").AddComponent<Canvas>();
            hud.transform.SetParent(root.transform);
            hud.gameObject.layer = LayerMask.NameToLayer("UIBloom");
            hud.worldCamera = camera;
            var overlay = ShipStatusOverlay.Create(hud, ships, camera,
                TestAssets.Load<LockOnIndicator>("Assets/Prefabs/UI/UILockOnIndicator.prefab"),
                Projection(pickRadius: .1f, hitBarsSeconds: .3f), null, null);
            yield return Settle();

            var badges = (Dictionary<Ship, WeaponBadge>)typeof(ShipStatusOverlay)
                .GetField("badges", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(overlay);
            Assert.IsTrue(badges.ContainsKey(player), "The player's ship gets a badge");
            Assert.IsTrue(badges.ContainsKey(ship), "The enemy gets a badge");
            Assert.AreEqual(0f, badges[player].Alpha, "The player's badge stays hidden");
            Assert.Greater(badges[ship].Alpha, 0f, "The rival's badge shows");
        }

        private void Stage()
        {
            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(root.transform);
            camera = cameraObject.AddComponent<Camera>();
            camera.transform.position = new Vector3(0f, 0f, -50f);
            camera.orthographic = true;
            camera.orthographicSize = 17f;
            var hud = new GameObject("HUD");
            hud.transform.SetParent(root.transform);
            canvas = hud.AddComponent<Canvas>();
            canvas.worldCamera = camera;
        }

        private Ship Spawn(string hull) =>
            ShipTestFactory.CreateShip(TestAssets.Load<Ship>($"Assets/Prefabs/Ships/{hull}.prefab"),
                null, Projectiles, team: 1);

        private static WeaponComponent Weapon(string name) =>
            TestAssets.Load<WeaponComponent>($"Assets/Prefabs/Weapons/{name}.prefab");

        // Tests resume after Update, so two frames let LateUpdate settle the badge.
        private static IEnumerator Settle()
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
            profile.barsFadeInSeconds = 0f;
            profile.barsFadeOutSeconds = .4f;
            using (var serialized = new UnityEditor.SerializedObject(projection))
            {
                serialized.FindProperty("profile").objectReferenceValue = profile;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            return projection;
        }
    }
}
#endif
