using System;
using System.Collections;
using System.Collections.Generic;
using Combat.Weapons;
using Combat.Weapons.Conditions;
using NUnit.Framework;
using Ships.Command;
using Ships.Keystones;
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
    [Category("Weapons"), Category("RequiresLfsPng")]
    public sealed class AimCrosshairPlayModeTests : InputTestFixture
    {
        private sealed class StubWeapon : WeaponComponent
        {
            public override Combat.Projectiles.ProjectileBase Fire(Vector3 targetPoint,
                Substrate.Services.Projectiles.IProjectileService projectiles) => null;
        }

        private sealed class Ammo : IAmmoReadout
        {
            public int AmmoCount { get; set; } = 1;
            public int MaxAmmo => 2;
            public Rounds.RefillMode Refill => Rounds.RefillMode.Sequential;
            public bool IsReloading { get; set; }
            public float ReloadProgress => IsReloading ? .5f : 0f;
            public float RoundProgress(int index) => index < AmmoCount ? 1f : IsReloading ? ReloadProgress : 0f;
            public event Action<int> OnAmmoCountChanged { add { } remove { } }
            public event Action OnReloadStarted { add { } remove { } }
            public event Action OnReloadCompleted { add { } remove { } }
        }

        private sealed class WeaponSources : IWeaponReadouts
        {
            private readonly IWeaponReadout[] ammo;
            public WeaponSources(IAmmoReadout value) => ammo = new IWeaponReadout[] { value };
            public IReadOnlyList<WeaponSlot> Slots { get; } = new[] { WeaponSlot.Primary, WeaponSlot.Secondary };
            public string DisplayName(WeaponSlot slot) => slot.ToString();
            public Sprite Icon(WeaponSlot slot)
            {
#if UNITY_EDITOR
                return AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Visuals/Ui/Crosshair/Generated/pointer.png");
#else
                return null;
#endif
            }
            public IReadOnlyList<IWeaponReadout> Readouts(WeaponSlot slot) => ammo;
        }

        private GameObject root;
        private GameObject shipRoot;
        private Camera gameplayCamera;
        private StubShipStatus ship;
        private AimCrosshair crosshair;
        private WeaponResourceHud weaponHud;
        private Sprite keystoneIcon;
        private Mouse mouse;
        private Ammo ammo;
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
            ammo = new Ammo();
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<AimCrosshair>("Assets/Prefabs/UI/Crosshair/AimCrosshair.prefab");
            crosshair = Object.Instantiate(prefab, root.transform);
            crosshair.Initialize(ship, gameplayCamera, null);
            crosshair.gameObject.SetActive(true);
            weaponHud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<WeaponResourceHud>(
                "Assets/Prefabs/UI/Crosshair/WeaponKeystoneHud.prefab"), root.transform);
            keystoneIcon = AssetDatabase.LoadAssetAtPath<Keystone>("Assets/Prefabs/Keystones/Vanguard_Dash.prefab").Icon;
            weaponHud.Initialize(new WeaponSources(ammo), keystoneIcon);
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
            if (gameplayCamera) Object.DestroyImmediate(gameplayCamera.gameObject);
            Cursor.visible = cursorWasVisible;
            base.TearDown();
        }

        private void Draw()
        {
            crosshair.SendMessage("LateUpdate");
            weaponHud.SendMessage("LateUpdate");
            Canvas.ForceUpdateCanvases();
        }

        private Image ImageAt(string path) => (path.StartsWith("Primary") || path.StartsWith("Secondary")
            ? weaponHud.transform : crosshair.transform).Find(path).GetComponent<Image>();
        private bool Visible(string name) => weaponHud.transform.Find(name).gameObject.activeSelf;
        private static Vector2 ScreenCentre => new(Screen.width * .5f, Screen.height * .5f);
        private void Focus(bool focused) => crosshair.SendMessage("OnApplicationFocus", focused);

        private void AssertPointerOverGame(bool over)
        {
            Assert.That(Cursor.visible, Is.EqualTo(!over));
            Assert.That(ImageAt("Circle").enabled, Is.EqualTo(over));
            Assert.That(ImageAt("Pointer").enabled, Is.EqualTo(over));
        }

        [Test]
        public void Readouts_StayVisibleWithoutTriggers_AndRebindClearsTheirSources()
        {
            Draw();
            Assert.IsTrue(Visible("PrimaryResources"));
            Assert.IsTrue(Visible("SecondaryResources"));
            Press(mouse.leftButton);
            Draw();
            Assert.IsTrue(Visible("PrimaryResources"));
            Assert.IsTrue(Visible("SecondaryResources"));
            Press(mouse.rightButton);
            Draw();
            Assert.IsTrue(Visible("SecondaryResources"));
            weaponHud.Initialize(null, keystoneIcon);
            Draw();
            Assert.IsFalse(Visible("PrimaryResources"));
            Assert.IsFalse(Visible("SecondaryResources"));
        }

        [UnityTest]
        public IEnumerator Release_KeepsReadoutsVisible_AndHudHideRestoresCursor()
        {
            Focus(true);
            Set(mouse.position, ScreenCentre);
            Draw();
            Assert.IsFalse(Cursor.visible);
            Press(mouse.rightButton);
            yield return null;
            Draw();
            Assert.IsTrue(Visible("SecondaryResources"));
            Release(mouse.rightButton);
            yield return null;
            Draw();
            Assert.IsTrue(Visible("SecondaryResources"));
            yield return new WaitForSecondsRealtime(.45f);
            Draw();
            Assert.IsTrue(Visible("SecondaryResources"));
            crosshair.gameObject.SetActive(false);
            weaponHud.gameObject.SetActive(false);
            Assert.IsTrue(Cursor.visible);
            Assert.IsFalse(ImageAt("SecondaryResources/Fill").isActiveAndEnabled);
            crosshair.gameObject.SetActive(true);
            weaponHud.gameObject.SetActive(true);
            Draw();
            Assert.IsTrue(Visible("SecondaryResources"));
            Assert.IsTrue(ImageAt("SecondaryResources/Fill").isActiveAndEnabled);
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
        }

        [Test]
        public void ReloadProgress_ExtendsTheAmmoFill_AndEmptyAmmoKeepsItsTrackVisible()
        {
            Draw();
            var fill = ImageAt("SecondaryResources/Fill");
            var track = ImageAt("SecondaryResources/Track");
            Assert.That(fill.fillAmount, Is.EqualTo(track.fillAmount * .5f));
            ammo.AmmoCount = 0;
            Draw();
            Assert.That(fill.fillAmount, Is.Zero);
            Assert.IsTrue(track.isActiveAndEnabled);
            ammo.IsReloading = true;
            Draw();
            Assert.That(fill.fillAmount, Is.EqualTo(track.fillAmount * .25f).Within(.001f));
            Assert.IsNull(weaponHud.transform.Find("SecondaryResources/ReloadFill"));
        }

        [UnityTest]
        public IEnumerator MissileMeter_CrossesThresholdsWithoutJumping_AndFiringPreservesPartialProgress()
        {
            var rounds = shipRoot.AddComponent<Rounds>();
            rounds.Configure(2, 10f, Rounds.RefillMode.Sequential);
            rounds.enabled = false;
            shipRoot.AddComponent<StubWeapon>();
            weaponHud.Initialize(new WeaponSources(rounds), keystoneIcon);
            yield return null;
            rounds.ProcessFire();
            rounds.Tick(5f);
            Draw();
            var fill = ImageAt("SecondaryResources/Fill");
            var span = ImageAt("SecondaryResources/Track").fillAmount;
            Assert.That(fill.fillAmount, Is.EqualTo(span * .75f).Within(.001f));
            rounds.ProcessFire();
            Draw();
            Assert.That(fill.fillAmount, Is.EqualTo(span * .25f).Within(.001f));
            Assert.IsNull(weaponHud.transform.Find("SecondaryResources/Round0"));
            var threshold = ImageAt("SecondaryResources/Threshold1");
            Assert.That(threshold.fillAmount * 360f, Is.EqualTo(2f).Within(.001f));
            Assert.That(Quaternion.Angle(fill.transform.localRotation, threshold.transform.localRotation),
                Is.EqualTo(59f).Within(.001f));
            rounds.Tick(4.9f);
            Draw();
            Assert.That(rounds.AmmoCount, Is.Zero);
            Assert.That(fill.fillAmount, Is.EqualTo(span * .495f).Within(.001f));
            rounds.Tick(.1f);
            Draw();
            Assert.That(rounds.AmmoCount, Is.EqualTo(1));
            Assert.That(fill.fillAmount, Is.EqualTo(span * .5f).Within(.001f));
            rounds.Tick(10f);
            Draw();
            Assert.That(rounds.AmmoCount, Is.EqualTo(2));
            Assert.That(fill.fillAmount, Is.EqualTo(span).Within(.001f));
        }

        [Test]
        public void Chevron_FollowsShipToAimDirection_WhileItsPivotStaysOnAim()
        {
            var aim = (Vector2)gameplayCamera.WorldToScreenPoint(shipRoot.transform.position) + new Vector2(100f, 30f);
            Set(mouse.position, aim);
            Draw();
            AssertCursorChevron(aim);
            var fixedPosition = weaponHud.transform.position;
            shipRoot.transform.position += Vector3.up * 3f;
            gameplayCamera.transform.SetPositionAndRotation(new Vector3(1f, 3f, -10f), Quaternion.Euler(0f, 0f, 25f));
            Draw();
            AssertCursorChevron(aim);
            Assert.That(weaponHud.transform.position, Is.EqualTo(fixedPosition));
            Assert.That(weaponHud.transform.localRotation, Is.EqualTo(Quaternion.identity));
            Assert.That(((RectTransform)weaponHud.transform).anchorMin, Is.EqualTo(new Vector2(.5f, 0f)));
            Assert.That(((RectTransform)weaponHud.transform).anchorMax, Is.EqualTo(new Vector2(.5f, 0f)));
        }

        [Test]
        public void Pointer_RidesTheNoseLine_AndRotatesWithNose_WhileTheChevronStaysOnTheCursor()
        {
            var shipPoint = (Vector2)gameplayCamera.WorldToScreenPoint(shipRoot.transform.position);
            var offset = new Vector2(100f, 30f);
            var aim = shipPoint + offset;
            Set(mouse.position, aim);
            foreach (var heading in new[] { (Vector2)offset.normalized, Vector2.up, Vector2.left, new Vector2(1f, -1f).normalized })
            {
                shipRoot.transform.rotation = Quaternion.LookRotation(Vector3.forward, heading);
                Draw();
                AssertCursorChevron(aim);
                var trim = Combat.Weapons.AimTrim.SignedTrimDegrees(heading, offset);
                var expectedDir = (Vector2)(Quaternion.Euler(0f, 0f, trim) * heading);
                var pointer = ImageAt("Pointer").rectTransform;
                var centre = RectTransformUtility.WorldToScreenPoint(null, pointer.TransformPoint(Vector3.zero));
                Assert.That(Vector2.Distance(centre, shipPoint + expectedDir * offset.magnitude), Is.LessThan(.1f));
                Assert.That(Vector2.Dot(pointer.up, expectedDir), Is.GreaterThan(.999f));
            }
        }

        [Test]
        public void Pointer_SeatsExactlyOnCursor_InsideAimTrimCone()
        {
            var shipPoint = (Vector2)gameplayCamera.WorldToScreenPoint(shipRoot.transform.position);
            var aim = shipPoint + Vector2.up * 100f;
            Set(mouse.position, aim);
            shipRoot.transform.rotation = Quaternion.Euler(0f, 0f, 1f);
            Draw();
            var pointer = ImageAt("Pointer").rectTransform;
            var circle = ImageAt("Circle").rectTransform;
            Assert.That(pointer.anchoredPosition.magnitude, Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(pointer.localRotation, circle.localRotation), Is.LessThan(0.01f));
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

        [Test]
        public void KeystoneRing_FillsAsCooldownExpires_AndRebindsToTheNewShip()
        {
            var gauge = weaponHud.GetComponentInChildren<BoostGaugeUI>();
            var fill = gauge.GetComponent<Image>();
            Assert.That(fill.fillMethod, Is.EqualTo(Image.FillMethod.Radial360));
            Assert.That(fill.fillAmount, Is.EqualTo(1f));
            ship.BoostAvailable = false;
            ship.BoostCooldownPct = .75f;
            gauge.SendMessage("Update");
            Assert.That(fill.fillAmount, Is.EqualTo(.25f));
            ship.BoostCooldownPct = .25f;
            gauge.SendMessage("Update");
            Assert.That(fill.fillAmount, Is.EqualTo(.75f));
            gauge.Initialize(new StubShipStatus());
            Assert.That(fill.fillAmount, Is.EqualTo(1f));
            Assert.That(((RectTransform)weaponHud.transform).sizeDelta, Is.EqualTo(new Vector2(92f, 92f)));
            Assert.That(((RectTransform)weaponHud.transform).anchoredPosition, Is.EqualTo(new Vector2(0f, 58.5f)));
        }

        [Test]
        public void KeystoneGlyph_SwapsWithTheBoundKit_WithoutChangingTheRing()
        {
#if !UNITY_EDITOR
            Assert.Ignore("Requires the authored keystone prefabs.");
#else
            var gauge = weaponHud.GetComponentInChildren<BoostGaugeUI>();
            var fill = gauge.GetComponent<Image>();
            var glyph = weaponHud.transform.Find("KeystonePlaceholder").GetComponent<Image>();
            var ring = fill.sprite;
            Assert.That(glyph, Is.Not.SameAs(fill));
            Assert.That(glyph.rectTransform.anchorMin, Is.EqualTo(new Vector2(.5f, .5f)));
            Assert.That(glyph.rectTransform.anchorMax, Is.EqualTo(new Vector2(.5f, .5f)));
            Assert.That(glyph.rectTransform.sizeDelta, Is.EqualTo(new Vector2(48f, 48f)));

            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(BoostGaugeUI).GetField("coolingColor", flags).SetValue(gauge, new Color(.25f, .45f, .6f, .6f));
            typeof(BoostGaugeUI).GetField("readyColor", flags).SetValue(gauge, new Color(.1f, .9f, 1f, .9f));
            ship.BoostAvailable = false;
            ship.BoostCooldownPct = .75f;
            gauge.SendMessage("Update");
            var fillAmount = fill.fillAmount;
            var fillColor = fill.color;
            Assert.That(fillAmount, Is.EqualTo(.25f));

            var dash = AssetDatabase.LoadAssetAtPath<Keystone>("Assets/Prefabs/Keystones/Vanguard_Dash.prefab");
            var ram = AssetDatabase.LoadAssetAtPath<Keystone>("Assets/Prefabs/Keystones/Bulwark_Dash.prefab");
            weaponHud.Initialize(new WeaponSources(ammo), dash.Icon);
            Assert.That(glyph.sprite, Is.SameAs(dash.Icon));
            Assert.That(fill.sprite, Is.SameAs(ring));
            Assert.That(fill.fillAmount, Is.EqualTo(fillAmount));
            Assert.That(fill.color, Is.EqualTo(fillColor));

            weaponHud.Initialize(new WeaponSources(ammo), ram.Icon);
            Assert.That(glyph.sprite, Is.SameAs(ram.Icon));
            Assert.That(fill.sprite, Is.SameAs(ring));
            Assert.That(fill.fillAmount, Is.EqualTo(fillAmount));
            Assert.That(fill.color, Is.EqualTo(fillColor));

            ship.BoostAvailable = true;
            ship.BoostCooldownPct = 0f;
            gauge.SendMessage("Update");
            Assert.That(fill.fillAmount, Is.EqualTo(1f));
            Assert.That(fill.color, Is.Not.EqualTo(fillColor));
            Assert.That(fill.sprite, Is.SameAs(ring));
            Assert.That(glyph.sprite, Is.SameAs(ram.Icon));
#endif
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

        [UnityTest]
        public IEnumerator LockPulse_TriggersInsideEngageAngle_HoldsHysteresis_AndRearmsPastReleaseAngle()
        {
            var shipPoint = (Vector2)gameplayCamera.WorldToScreenPoint(shipRoot.transform.position);
            var aim = shipPoint + Vector2.up * 100f;
            Set(mouse.position, aim);
            var circle = ImageAt("Circle").rectTransform;
            var pointer = ImageAt("Pointer").rectTransform;

            shipRoot.transform.rotation = Quaternion.Euler(0f, 0f, 20f);
            yield return null;
            Draw();
            Assert.That(circle.localScale.x, Is.EqualTo(1f).Within(0.001f));
            Assert.That(pointer.localScale.x, Is.EqualTo(1f).Within(0.001f));

            shipRoot.transform.rotation = Quaternion.Euler(0f, 0f, 1f);
            var deadline = Time.realtimeSinceStartup + 0.2f;
            var peaked = false;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (circle.localScale.x > 1.05f && pointer.localScale.x > 1.05f)
                {
                    peaked = true;
                    break;
                }
                yield return null;
            }
            Assert.IsTrue(peaked);

            yield return new WaitForSecondsRealtime(0.25f);
            Draw();
            Assert.That(circle.localScale.x, Is.EqualTo(1f).Within(0.001f));
            Assert.That(pointer.localScale.x, Is.EqualTo(1f).Within(0.001f));

            shipRoot.transform.rotation = Quaternion.Euler(0f, 0f, 2.5f);
            Draw();
            shipRoot.transform.rotation = Quaternion.Euler(0f, 0f, 1f);
            yield return new WaitForSecondsRealtime(0.08f);
            Draw();
            Assert.That(circle.localScale.x, Is.EqualTo(1f).Within(0.001f));
            Assert.That(pointer.localScale.x, Is.EqualTo(1f).Within(0.001f));

            shipRoot.transform.rotation = Quaternion.Euler(0f, 0f, 5f);
            Draw();
            shipRoot.transform.rotation = Quaternion.Euler(0f, 0f, 1f);
            deadline = Time.realtimeSinceStartup + 0.2f;
            peaked = false;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (circle.localScale.x > 1.05f && pointer.localScale.x > 1.05f)
                {
                    peaked = true;
                    break;
                }
                yield return null;
            }
            Assert.IsTrue(peaked);
        }

        [Test]
        public void ImportedSprites_KeepTheArtboardPivot_AndSourceSilhouettes()
        {
            var circle = ImageAt("Circle").sprite;
            var pointer = ImageAt("Pointer").sprite;
            Assert.That(circle.rect.size, Is.EqualTo(new Vector2(256f, 256f)));
            Assert.That(pointer.pivot, Is.EqualTo(new Vector2(128f, 128f)));
#if UNITY_EDITOR
            var decoded = new Texture2D(2, 2);
            try
            {
                decoded.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(circle)));
                Assert.That(decoded.GetPixel(128, 128).a, Is.EqualTo(0f));
                Assert.That(decoded.GetPixel(128, 166).a, Is.GreaterThan(.9f));
                Assert.That(decoded.GetPixel(128, 84).a, Is.EqualTo(0f));
                decoded.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(pointer)));
                Assert.That(decoded.GetPixel(128, 128).a, Is.EqualTo(0f));
                Assert.That(decoded.GetPixel(128, 142).a, Is.GreaterThan(.9f));
                var resourceRing = weaponHud.transform.Find("ResourceTemplate").GetComponent<Image>().sprite;
                decoded.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(resourceRing)));
                Assert.That(decoded.GetPixel(227, 128).a, Is.GreaterThan(.9f));
                Assert.That(decoded.GetPixel(231, 128).a, Is.GreaterThan(.9f));
                Assert.That(decoded.GetPixel(225, 128).a, Is.EqualTo(0f));
                Assert.That(decoded.GetPixel(233, 128).a, Is.EqualTo(0f));
            }
            finally { Object.DestroyImmediate(decoded); }
#endif
        }
    }
}
