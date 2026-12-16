using Ships.Mods;
using Ships.Status;
using System.Collections;
using System.Collections.Generic;
using Combat.Weapons;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using Loot;
using NUnit.Framework;
using Ships.Command;
using Ships.Weapons;
using Tests.PlayMode.Common;
using UI.Weapons;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tests.PlayMode.Crosshairs
{
    [Category("Weapons")]
    public sealed class WeaponResourceHudPlayModeTests : PlayModeWorldFixture
    {
        // The PNG icons load as missing in hosted CI, and the HUD refuses a missing one.
        private sealed class WithBlankIcons : IWeaponReadouts
        {
            private readonly IWeaponReadouts source;
            private readonly Sprite icon;

            public WithBlankIcons(IWeaponReadouts source, Sprite icon)
            {
                this.source = source;
                this.icon = icon;
            }

            public IReadOnlyList<WeaponSlot> Slots => source.Slots;
            public string DisplayName(WeaponSlot slot) => source.DisplayName(slot);
            public Sprite Icon(WeaponSlot slot) => icon;
            public IReadOnlyList<IWeaponReadout> Readouts(WeaponSlot slot) => source.Readouts(slot);
        }

        private GameObject root;
        private WeaponResourceHud hud;
        private Sprite icon;
        private WeaponReadoutBuilder builder;

        [SetUp]
        public void CreateHud()
        {
            root = new GameObject("Weapon HUD test", typeof(RectTransform), typeof(Canvas));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            hud = Object.Instantiate(LoadPrefab<WeaponResourceHud>("UI/Crosshair/WeaponKeystoneHud"), root.transform);
            icon = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), Vector2.zero);
            builder = root.AddComponent<WeaponReadoutBuilder>();
            var authoredBuilder = LoadPrefab<WeaponReadoutBuilder>("UI/UIOverlay");
            builder.panelPrefab = authoredBuilder.panelPrefab;
            builder.lockWidgetPrefab = authoredBuilder.lockWidgetPrefab;
        }

        [TearDown]
        public override void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(icon);
            base.TearDown();
        }

        private static T LoadPrefab<T>(string path) where T : Component
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/" + path + ".prefab");
            Assert.IsNotNull(prefab);
            return prefab.GetComponentInChildren<T>(true);
#else
            Assert.Ignore("Requires authored weapon and HUD prefabs.");
            return null;
#endif
        }

        // The other slot carries a partner of the other kind that draws no corner panel.
        private WeaponsController Bind(string weaponName)
        {
            var weapon = LoadPrefab<WeaponComponent>("Weapons/" + weaponName);
            var partner = LoadPrefab<WeaponComponent>(weapon.IsOrdnance ? "Weapons/Lasers" : "Weapons/Grenades");
            var mounts = new GameObject("Mounts");
            mounts.transform.SetParent(root.transform);
            mounts.SetActive(false);
            var controller = mounts.AddComponent<WeaponsController>();
            controller.centreSocket = controller.leftSocket = controller.rightSocket = mounts.transform;
            controller.primaryMount = weapon.IsOrdnance ? partner : weapon;
            controller.secondaryMount = weapon.IsOrdnance ? weapon : partner;
            mounts.SetActive(true);
            controller.Initialize(() => default, new StatusEffects(), new Turret());
            Rebind(controller);
            return controller;
        }

        private void Rebind(WeaponsController controller)
        {
            hud.Initialize(new WithBlankIcons(controller.ReadoutContext, icon), icon);
            hud.gameObject.SetActive(true);
            builder.Build(controller.ReadoutContext);
            Draw();
        }

        private void Draw() => hud.SendMessage("LateUpdate");
        private Image ImageAt(string path) => hud.transform.Find(path).GetComponent<Image>();

        private bool Lit(string slot) => ImageAt(slot + "ReadyFlash/Arc").enabled;

        [Test]
        public void HeatLockout_ChangesTheArcsColour_UntilTheGunIsBack()
        {
            var heat = Bind("Lasers").Primary.GetComponent<Heat>();
            heat.enabled = false;
            heat.Configure(100f, 100f, 20f, 0f, 0f);
            var fill = ImageAt("PrimaryResources/Fill");
            var normal = fill.color;
            heat.ProcessFire();
            heat.Tick(1f);
            Draw();
            Assert.That(heat.Overheated, Is.True);
            Assert.That(fill.fillAmount, Is.EqualTo(ImageAt("PrimaryResources/Track").fillAmount * heat.HeatPct).Within(.001f));
            Assert.That(fill.color, Is.Not.EqualTo(normal), "the locked gun's arc changes colour");
            Assert.That(ImageAt("SecondaryResources/Fill").color, Is.EqualTo(normal), "the other weapon's does not");

            heat.Tick(5f);
            Draw();
            Assert.That(heat.Overheated, Is.False);
            Assert.That(fill.fillAmount, Is.Zero);
            Assert.That(fill.color, Is.EqualTo(normal));
        }

        [UnityTest]
        public IEnumerator ARecoveredWeapon_FlashesItsOwnArc_ThenFades([Values("Lasers", "Missiles", "Railgun")] string weaponName)
        {
            var controller = Bind(weaponName);
            var slot = weaponName == "Missiles" ? "Secondary" : "Primary";
            System.Action recover = null;
            switch (weaponName)
            {
                case "Lasers":
                    var heat = controller.Primary.GetComponent<Heat>();
                    heat.enabled = false;
                    heat.Configure(100f, 100f, 20f, 0f, 0f);
                    heat.ProcessFire();
                    recover = () => heat.Tick(6f);
                    break;
                case "Missiles":
                    var rounds = controller.Secondary.GetComponent<Rounds>();
                    rounds.enabled = false;
                    rounds.ProcessFire();
                    recover = () => rounds.Tick(rounds.ReloadTime);
                    break;
                case "Railgun":
                    var cooldown = controller.Primary.GetComponent<Cooldown>();
                    cooldown.Configure(1f);
                    cooldown.ProcessFire();
                    recover = () => cooldown.Tick(1f);
                    break;
            }
            Draw();
            Assert.IsFalse(Lit(slot), "a spent weapon is not ready");

            recover();
            Draw();
            // The cooldown reports its end from its own Update.
            for (var frame = 0; frame < 5 && !Lit(slot); frame++)
                yield return null;
            Assert.IsTrue(Lit(slot), "it flashes as it comes back");
            Assert.IsFalse(Lit(slot == "Primary" ? "Secondary" : "Primary"), "only the recovered weapon flashes");

            // The flash runs on the unscaled clock.
            var until = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < until && Lit(slot))
                yield return null;
            Assert.IsFalse(Lit(slot), "the flash fades");
        }

        [TestCase("Railgun")]
        public void HeldCharge_FillsTheWeaponArc_AndFiringClearsIt(string weaponName)
        {
            var controller = Bind(weaponName);
            var charge = controller.Primary.GetComponent<ChargeTime>();
            var fill = ImageAt("PrimaryResources/Fill");
            var track = ImageAt("PrimaryResources/Track");
            var other = ImageAt("SecondaryResources/Fill").fillAmount;
            Assert.That(fill.fillAmount, Is.Zero);
            charge.HandleTrigger(true, charge.FullChargeTime * .5f);
            Draw();
            Assert.That(fill.fillAmount, Is.EqualTo(track.fillAmount * .5f).Within(.001f));
            Assert.That(ImageAt("SecondaryResources/Fill").fillAmount, Is.EqualTo(other), "the charge fills only its own arc");
            charge.HandleTrigger(true, charge.FullChargeTime * .5f);
            Draw();
            Assert.That(fill.fillAmount, Is.EqualTo(track.fillAmount).Within(.001f));
            charge.ProcessFire();
            Draw();
            Assert.That(fill.fillAmount, Is.Zero);
            Assert.IsTrue(track.isActiveAndEnabled);
            Assert.IsEmpty(builder.Panels);
            Assert.AreSame(charge, builder.FirstReadout<IChargeReadout>());
        }

        [UnityTest]
        public IEnumerator AnExtraMissilePick_AddsALoadedRoundAndAMark_AndKeepsTheReload()
        {
            var controller = Bind("Missiles");
            var rounds = controller.Secondary.GetComponent<Rounds>();
            rounds.enabled = false;
            rounds.ProcessFire();
            rounds.Tick(rounds.ReloadTime * .5f);
            var capacity = rounds.MaxAmmo;
            var loaded = rounds.AmmoCount;
            Assert.IsNull(hud.transform.Find("SecondaryResources/Threshold" + capacity));
            var mod = ScriptableObject.CreateInstance<WeaponMod>();
            try
            {
                mod.Configure("Extra missile", WeaponModField.Magazine, 1f);
                var stack = new LullModStack();
                stack.Add(mod);
                controller.SetMods(stack);
                Draw();
                yield return null;
                Assert.That(rounds.MaxAmmo, Is.EqualTo(capacity + 1));
                Assert.That(rounds.AmmoCount, Is.EqualTo(loaded + 1), "the extra round arrives loaded");
                Assert.That(rounds.ReloadProgress, Is.EqualTo(.5f).Within(.001f), "the reload under way carries on");
                Assert.IsNotNull(hud.transform.Find("SecondaryResources/Threshold" + capacity), "the arc gains a mark");
                Assert.That(ImageAt("SecondaryResources/Fill").fillAmount,
                    Is.EqualTo(ImageAt("SecondaryResources/Track").fillAmount * (loaded + 1.5f) / (capacity + 1)).Within(.001f));
            }
            finally { Object.DestroyImmediate(mod); }
        }

        [Test]
        public void RipperMagazine_ReloadFillsItsAmmoArcThroughCompletion()
        {
            var controller = Bind("Rippers");
            var rounds = controller.Primary.GetComponent<Rounds>();
            var fill = ImageAt("PrimaryResources/Fill");
            var span = ImageAt("PrimaryResources/Track").fillAmount;
            rounds.ProcessFire();
            Draw();
            Assert.That(fill.fillAmount, Is.EqualTo(span * (rounds.MaxAmmo - 1f) / rounds.MaxAmmo).Within(.001f));
            while (rounds.AmmoCount > 0) rounds.ProcessFire();
            Draw();
            Assert.That(fill.fillAmount, Is.Zero);
            rounds.Tick(rounds.ReloadTime * .5f);
            Draw();
            Assert.That(fill.fillAmount, Is.EqualTo(span * .5f).Within(.001f));
            rounds.Tick(rounds.ReloadTime * .5f);
            Draw();
            Assert.That(fill.fillAmount, Is.EqualTo(span).Within(.001f));
            Assert.IsNull(hud.transform.Find("PrimaryResources/ReloadFill"));
        }

        [UnityTest]
        public IEnumerator WeaponSwap_ReplacesAmmoWithCharge_AndClearsTheEmptyPosition()
        {
            var controller = Bind("Rippers");
            var oldResources = hud.transform.Find("PrimaryResources").gameObject;
            var oldIcon = ImageAt("PrimaryIcon").gameObject;
            var oldFlash = hud.transform.Find("PrimaryReadyFlash").gameObject;
            controller.Reequip(LoadPrefab<WeaponComponent>("Weapons/Railgun"), null);
            Rebind(controller);
            Assert.IsFalse(oldResources.activeSelf);
            Assert.IsFalse(oldIcon.activeSelf);
            Assert.IsFalse(oldFlash.activeSelf);
            yield return null;
            Assert.IsNull(hud.transform.Find("SecondaryResources"));
            Assert.IsNull(hud.transform.Find("SecondaryIcon"));
            Assert.IsNull(hud.transform.Find("PrimaryResources/Round0"));
            var charge = controller.Primary.GetComponent<ChargeTime>();
            charge.HandleTrigger(true, charge.FullChargeTime * .5f);
            Draw();
            Assert.That(ImageAt("PrimaryResources/Fill").fillAmount,
                Is.EqualTo(ImageAt("PrimaryResources/Track").fillAmount * .5f).Within(.001f));
            Assert.IsEmpty(builder.Panels);

            hud.Initialize(null, icon);
            yield return null;
            Assert.IsNull(hud.transform.Find("PrimaryResources"), "a HUD with no ship shows no weapon");
        }
    }
}
