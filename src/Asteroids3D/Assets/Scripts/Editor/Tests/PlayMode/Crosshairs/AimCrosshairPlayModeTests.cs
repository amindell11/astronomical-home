using System.Collections;
using System.Collections.Generic;
using Combat.Weapons;
using Combat.Weapons.Conditions;
using NUnit.Framework;
using Ships.Command;
using Tests.Common;
using UI.PlayerState;
using UI.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tests.PlayMode.Crosshairs
{
    [Category("Weapons")]
    public sealed class AimCrosshairPlayModeTests : InputTestFixture
    {
        private sealed class StubWeapon : WeaponComponent
        {
            public override Combat.Projectiles.ProjectileBase Fire(Vector3 targetPoint,
                Substrate.Services.Projectiles.IProjectileService projectiles) => null;
        }

        private sealed class WeaponSources : IWeaponReadouts
        {
            private readonly Sprite icon;
            private readonly IWeaponReadout[] readouts;

            public WeaponSources(IWeaponReadout readout, Sprite icon)
            {
                readouts = new[] { readout };
                this.icon = icon;
            }

            public IReadOnlyList<WeaponSlot> Slots { get; } = new[] { WeaponSlot.Secondary };
            public string DisplayName(WeaponSlot slot) => slot.ToString();
            public Sprite Icon(WeaponSlot slot) => icon;
            public IReadOnlyList<IWeaponReadout> Readouts(WeaponSlot slot) => readouts;
        }

        private GameObject root;
        private GameObject shipRoot;
        private Camera gameplayCamera;
        private StubShipStatus ship;
        private AimCrosshair crosshair;
        private WeaponResourceHud weaponHud;
        private Sprite keystoneIcon;
        private Mouse mouse;
        private bool cursorWasVisible;

        public override void Setup()
        {
            base.Setup();
            cursorWasVisible = Cursor.visible;
            Cursor.visible = true;
            mouse = InputSystem.AddDevice<Mouse>();
            root = new GameObject("Crosshair test", typeof(RectTransform), typeof(Canvas));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            gameplayCamera = new GameObject("Gameplay camera", typeof(Camera)).GetComponent<Camera>();
            gameplayCamera.enabled = false;
            gameplayCamera.orthographic = true;
            gameplayCamera.orthographicSize = 10f;
            gameplayCamera.transform.position = new Vector3(0f, 0f, -10f);
            shipRoot = new GameObject("Player ship");
            shipRoot.transform.position = new Vector3(2f, -1f, 0f);
            ship = new StubShipStatus { transform = shipRoot.transform };
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<AimCrosshair>("Assets/Prefabs/UI/Crosshair/AimCrosshair.prefab");
            crosshair = Object.Instantiate(prefab, root.transform);
            crosshair.Initialize(ship, gameplayCamera, null);
            crosshair.gameObject.SetActive(true);
            weaponHud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<WeaponResourceHud>(
                "Assets/Prefabs/UI/Crosshair/WeaponKeystoneHud.prefab"), root.transform);
            keystoneIcon = BlankIcon();
            weaponHud.Initialize(null, keystoneIcon);
            weaponHud.GetComponentInChildren<BoostGaugeUI>(true).Initialize(ship);
            weaponHud.gameObject.SetActive(true);
#else
            Assert.Ignore("Requires the authored crosshair prefab.");
#endif
        }

        public override void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(shipRoot);
            Object.DestroyImmediate(keystoneIcon);
            if (gameplayCamera) Object.DestroyImmediate(gameplayCamera.gameObject);
            Cursor.visible = cursorWasVisible;
            base.TearDown();
        }

        private static Sprite BlankIcon() => Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), Vector2.zero);

        private void Draw()
        {
            crosshair.SendMessage("LateUpdate");
            weaponHud.SendMessage("LateUpdate");
            Canvas.ForceUpdateCanvases();
        }

        private Image ImageAt(string path) => (path.StartsWith("Secondary")
            ? weaponHud.transform : crosshair.transform).Find(path).GetComponent<Image>();
        private static Vector2 ScreenCentre => new(Screen.width * .5f, Screen.height * .5f);
        private void Focus(bool focused) => crosshair.SendMessage("OnApplicationFocus", focused);

        private void AssertPointerOverGame(bool over)
        {
            Assert.That(Cursor.visible, Is.EqualTo(!over));
            Assert.That(ImageAt("Circle").enabled, Is.EqualTo(over));
            Assert.That(ImageAt("Pointer").enabled, Is.EqualTo(over));
        }

        [Test]
        public void OsCursorReturns_AndCrosshairHides_WhilePointerIsOutsideTheGameOrFocusIsLost()
        {
            Focus(true);
            Set(mouse.position, ScreenCentre);
            Draw();
            AssertPointerOverGame(true);
            foreach (var outside in new[]
                     {
                         new Vector2(-5f, ScreenCentre.y), new Vector2(Screen.width + 5f, ScreenCentre.y),
                         new Vector2(ScreenCentre.x, -5f), new Vector2(ScreenCentre.x, Screen.height + 5f)
                     })
            {
                Set(mouse.position, outside);
                Draw();
                AssertPointerOverGame(false);
            }
            Set(mouse.position, ScreenCentre);
            Draw();
            AssertPointerOverGame(true);
            Focus(false);
            Draw();
            AssertPointerOverGame(false);
            Focus(true);
            Draw();
            AssertPointerOverGame(true);
            crosshair.gameObject.SetActive(false);
            Assert.IsTrue(Cursor.visible, "Hiding the crosshair gives the mouse cursor back");
        }

        [UnityTest]
        public IEnumerator MissileMeter_NeverFallsWhileReloading_AndAShotKeepsThePartialReload()
        {
            var rounds = shipRoot.AddComponent<Rounds>();
            rounds.Configure(2, 10f, Rounds.RefillMode.Sequential);
            rounds.enabled = false;
            shipRoot.AddComponent<StubWeapon>();
            weaponHud.Initialize(new WeaponSources(rounds, keystoneIcon), keystoneIcon);
            yield return null;
            var fill = ImageAt("SecondaryResources/Fill");
            var track = ImageAt("SecondaryResources/Track");

            rounds.ProcessFire();
            rounds.ProcessFire();
            Draw();
            Assert.That(fill.fillAmount, Is.Zero);
            Assert.IsTrue(track.isActiveAndEnabled, "An empty launcher still shows its track");

            for (var second = 1; second <= 20; second++)
            {
                var before = fill.fillAmount;
                rounds.Tick(1f);
                Draw();
                Assert.That(fill.fillAmount, Is.GreaterThan(before), $"The meter climbs through second {second}");
            }
            Assert.That(fill.fillAmount, Is.EqualTo(track.fillAmount).Within(.001f), "Both missiles back fill the arc");

            rounds.ProcessFire();
            rounds.Tick(5f);
            Draw();
            var partial = fill.fillAmount;
            rounds.ProcessFire();
            Draw();
            Assert.That(fill.fillAmount, Is.EqualTo(partial - track.fillAmount * .5f).Within(.001f), "A shot costs one missile, not the reload");
            Assert.That(fill.fillAmount, Is.Positive);
        }

        [Test]
        public void Chevron_FollowsShipToAimDirection_WhileItsPivotStaysOnAim()
        {
            var aim = (Vector2)gameplayCamera.WorldToScreenPoint(shipRoot.transform.position) + new Vector2(100f, 30f);
            Set(mouse.position, aim);
            Draw();
            AssertCursorChevron(aim);
            shipRoot.transform.position += Vector3.up * 3f;
            gameplayCamera.transform.SetPositionAndRotation(new Vector3(1f, 3f, -10f), Quaternion.Euler(0f, 0f, 25f));
            Draw();
            AssertCursorChevron(aim);
        }

        [Test]
        public void Pointer_RidesTheNoseLine_AndRotatesWithNose_WhileTheChevronStaysOnTheCursor()
        {
            var shipPoint = (Vector2)gameplayCamera.WorldToScreenPoint(shipRoot.transform.position);
            var offset = new Vector2(100f, 30f);
            var aim = shipPoint + offset;
            Set(mouse.position, aim);
            var insideTheTrim = (Vector2)(Quaternion.Euler(0f, 0f, AimTrim.MaxDegrees * .5f) * offset.normalized);
            foreach (var heading in new[] { offset.normalized, insideTheTrim, Vector2.up, Vector2.left, new Vector2(1f, -1f).normalized })
            {
                shipRoot.transform.rotation = Quaternion.LookRotation(Vector3.forward, heading);
                Draw();
                AssertCursorChevron(aim);
                var trim = AimTrim.SignedTrimDegrees(heading, offset);
                var expectedDir = (Vector2)(Quaternion.Euler(0f, 0f, trim) * heading);
                var pointer = ImageAt("Pointer").rectTransform;
                var centre = RectTransformUtility.WorldToScreenPoint(null, pointer.TransformPoint(Vector3.zero));
                Assert.That(Vector2.Distance(centre, shipPoint + expectedDir * offset.magnitude), Is.LessThan(.1f));
                Assert.That(Vector2.Dot(pointer.up, expectedDir), Is.GreaterThan(.999f));
                if (heading == insideTheTrim)
                    Assert.That(Vector2.Distance(centre, aim), Is.LessThan(.1f), "A nose nearly on the cursor seats the dart on it");
            }
        }

        [UnityTest]
        public IEnumerator Crosshair_StaysOnThePointer_WhileTheCanvasCameraMoves()
        {
            var canvas = root.GetComponent<Canvas>();
            gameplayCamera.enabled = true;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = gameplayCamera;
            canvas.planeDistance = 5f;
            Focus(true);
            var aim = ScreenCentre + new Vector2(100f, 30f);
            Set(mouse.position, aim);
            yield return null;
            for (var frame = 0; frame < 3; frame++)
            {
                gameplayCamera.transform.position += Vector3.right * 2f;
                yield return null;
                var circle = ImageAt("Circle").rectTransform;
                var centre = RectTransformUtility.WorldToScreenPoint(gameplayCamera, circle.TransformPoint(Vector3.zero));
                Assert.That(Vector2.Distance(centre, aim), Is.LessThan(1f), "A moving canvas camera does not drag the crosshair off the pointer");
            }
        }

        [UnityTest]
        public IEnumerator KeystoneRing_FillsAsItsCooldownExpires_AndFollowsTheNewShipAndKeystone()
        {
            var gauge = weaponHud.GetComponentInChildren<BoostGaugeUI>();
            var fill = gauge.GetComponent<Image>();
            Assert.That(fill.fillAmount, Is.EqualTo(1f));
            ship.BoostAvailable = false;
            foreach (var left in new[] { .75f, .25f })
            {
                ship.BoostCooldownPct = left;
                yield return null;
                Assert.That(fill.fillAmount, Is.EqualTo(1f - left));
            }
            gauge.Initialize(new StubShipStatus());
            Assert.That(fill.fillAmount, Is.EqualTo(1f), "A new ship starts with its keystone ready");

            var next = BlankIcon();
            weaponHud.Initialize(null, next);
            Assert.That(weaponHud.transform.Find("KeystonePlaceholder").GetComponent<Image>().sprite, Is.SameAs(next));
            Object.DestroyImmediate(next);
        }

        private void AssertCursorChevron(Vector2 aim)
        {
            var circle = ImageAt("Circle").rectTransform;
            var centre = RectTransformUtility.WorldToScreenPoint(null, circle.TransformPoint(Vector3.zero));
            var expected = (aim - (Vector2)gameplayCamera.WorldToScreenPoint(shipRoot.transform.position)).normalized;
            Assert.That(Vector2.Distance(centre, aim), Is.LessThan(.1f));
            Assert.That(Vector2.Dot(circle.up, expected), Is.GreaterThan(.999f));
        }

        [Test]
        public void AimPoint_StaysAccurate_WhenTheArtworkScalesWithTheHud()
        {
            shipRoot.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector2.down);
            var canvas = root.GetComponent<Canvas>();
            var aim = new Vector2(Screen.width * .4f, Screen.height * .6f);
            Set(mouse.position, aim);
            Draw();
            var circle = ImageAt("Circle").rectTransform;
            var before = RectTransformUtility.WorldToScreenPoint(null, circle.TransformPoint(Vector3.right * 10f)) - aim;
            canvas.scaleFactor = 2f;
            Draw();
            var after = RectTransformUtility.WorldToScreenPoint(null, circle.TransformPoint(Vector3.right * 10f)) - aim;
            Assert.That(after.magnitude, Is.EqualTo(before.magnitude * 2f).Within(.1f));
            AssertCursorChevron(aim);
        }
    }
}
