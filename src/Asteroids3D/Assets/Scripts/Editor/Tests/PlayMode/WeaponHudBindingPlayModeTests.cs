using Ships.Mods;
using Ships.Status;
using System.Collections.Generic;
using Combat.Targeting;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
using NUnit.Framework;
using Ships.Command;
using Ships.Weapons;
using Tests.PlayMode.Common;
using UI;
using UI.Weapons;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tests.PlayMode
{
    /// <summary>
    /// Checks loadout bindings across weapon resources, corner widgets and HUD audio.
    /// </summary>
    [Category("Weapons")]
    public class WeaponHudBindingPlayModeTests : PlayModeWorldFixture
    {
        private const string LasersPrefabPath = "Assets/Prefabs/Weapons/Lasers.prefab";
        private const string MissilesPrefabPath = "Assets/Prefabs/Weapons/Missiles.prefab";
        private const string RippersPrefabPath = "Assets/Prefabs/Weapons/Rippers.prefab";
        private const string OverlayPrefabPath = "Assets/Prefabs/UI/UIOverlay.prefab";

        private readonly List<GameObject> spawned = new();

        [TearDown]
        public override void TearDown()
        {
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();

            base.TearDown();
        }

        private static T LoadWeaponPrefab<T>(string path) where T : WeaponComponent
        {
#if UNITY_EDITOR
            var weapon = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(weapon, $"Failed to load weapon prefab at {path}");
            return weapon;
#else
            Assert.Ignore("WeaponHudBindingPlayModeTests requires Unity Editor assets.");
            return null;
#endif
        }

        /// <summary>Builds an armed controller; Awake instantiates the mounts, Initialize builds the context.</summary>
        private WeaponsController CreateController(WeaponComponent primary, WeaponComponent secondary)
        {
            var go = new GameObject("WeaponsControllerTest");
            spawned.Add(go);
            go.SetActive(false);
            var controller = go.AddComponent<WeaponsController>();
            controller.centreSocket = controller.leftSocket = controller.rightSocket = go.transform;
            controller.primaryMount = primary;
            controller.secondaryMount = secondary;
            go.SetActive(true);
            controller.Initialize(() => default, new StatusEffects(), new Turret());
            return controller;
        }

        /// <summary>A builder holding the prefabs the shipped overlay's own builder holds.</summary>
        private WeaponReadoutBuilder CreateBuilder()
        {
            var authored = TestAssets.Load<GameObject>(OverlayPrefabPath).GetComponentInChildren<WeaponReadoutBuilder>(true);
            var root = new GameObject("HUDPanelTest");
            spawned.Add(root);

            var builder = root.AddComponent<WeaponReadoutBuilder>();
            builder.panelPrefab = authored.panelPrefab;
            builder.lockWidgetPrefab = authored.lockWidgetPrefab;
            return builder;
        }

        [TestCase(LasersPrefabPath, true, TestName = "LasersAndMissiles_ShowOneLockPanel_AndHeatAmmoAndLockAreFound")]
        [TestCase(RippersPrefabPath, false, TestName = "RippersAndMissiles_ShowOneLockPanel_AndTheRippersAmmoIsFoundFirst")]
        public void MissileLoadout_ShowsOneLockPanel_AndEverySourceIsFound(string primaryPath, bool heats)
        {
            var controller = CreateController(
                LoadWeaponPrefab<WeaponComponent>(primaryPath),
                LoadWeaponPrefab<Missiles>(MissilesPrefabPath));
            var builder = CreateBuilder();

            builder.Build(controller.ReadoutContext);

            Assert.AreEqual(1, builder.Panels.Count, "Only the missile lock needs a corner panel.");
            Assert.IsNotNull(builder.Panels[0].GetComponentInChildren<LockReadoutUI>(true));
            Assert.IsNotNull(builder.FirstReadout<ILockStateSource>());
            Assert.AreEqual(heats, builder.FirstReadout<IHeatReadout>() != null);
            Assert.AreSame((heats ? controller.Secondary : controller.Primary).GetComponent<Rounds>(),
                builder.FirstReadout<IAmmoReadout>(), "Each weapon reads its own magazine.");
        }

        [Test]
        public void ConcussionLoadout_DoesNotLeaveAnEmptyCornerPanel()
        {
            var controller = CreateController(
                null, LoadWeaponPrefab<Grenades>("Assets/Prefabs/Weapons/Grenades.prefab"));
            var builder = CreateBuilder();

            builder.Build(controller.ReadoutContext);

            Assert.IsEmpty(builder.Panels);
            Assert.IsNotNull(builder.FirstReadout<IAmmoReadout>());
        }

        [Test]
        public void DisplayName_FallsBackToPrefabName()
        {
            var controller = CreateController(
                LoadWeaponPrefab<Lasers>(LasersPrefabPath),
                LoadWeaponPrefab<Missiles>(MissilesPrefabPath));

            Assert.AreEqual("Lasers", controller.ReadoutContext.DisplayName(WeaponSlot.Primary),
                "DisplayName strips the (Clone) suffix from the instantiated mount.");
        }

        [Test]
        public void Rebuild_ReplacesPreviousPanels()
        {
            var controller = CreateController(
                LoadWeaponPrefab<Lasers>(LasersPrefabPath),
                LoadWeaponPrefab<Missiles>(MissilesPrefabPath));
            var builder = CreateBuilder();

            builder.Build(controller.ReadoutContext);
            var firstPanels = new List<WeaponReadoutPanel>(builder.Panels);

            builder.Build(controller.ReadoutContext);

            Assert.AreEqual(1, builder.Panels.Count, "Rebuild must not accumulate panels.");
            foreach (var panel in builder.Panels)
                Assert.IsFalse(firstPanels.Contains(panel), "Rebuild replaces prior panel instances.");
        }

        [Test]
        public void NullOrUnarmedContext_BuildsNothing()
        {
            var builder = CreateBuilder();

            builder.Build(null);
            Assert.AreEqual(0, builder.Panels.Count);
            Assert.AreEqual(0, builder.Built.Count);

            var unarmed = CreateController(null, null);
            builder.Build(unarmed.ReadoutContext);
            Assert.AreEqual(0, builder.Panels.Count);
        }
    }
}
