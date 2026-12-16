using System.IO;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Game;
using NUnit.Framework;
using Ships.Loadout;
using UI.Hangar.Displays;
using UI.Hangar.Displays.Range;
using UI.Recap;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Hangar
{
    /// <summary>
    /// Everything the hangar offers is finished content. Both rules read the game host's own offer,
    /// so a new ship or weapon is checked the day it is added.
    /// </summary>
    [Category("UI")]
    public sealed class HangarOfferEditModeTests
    {
        private const float GlassWidth = 786f;

        private ItemSubset offer;
        private GameObject host;

        [SetUp]
        public void SetUp() => offer = Load<GameHost>("Assets/Prefabs/Game/GameHost.prefab").hangarOffer;

        [TearDown]
        public void TearDown()
        {
            if (host) Object.DestroyImmediate(host);
        }

        [Test]
        public void EveryOfferedWeapon_HasCopyAnIconADamageReadoutAndAWholeDemo()
        {
            var look = Load<RangeLook>("Assets/Settings/UI/HangarRangeLook.asset");
            var recap = RecapWeaponIcons.Load();
            host = new GameObject("range ink", typeof(RangeInk));
            Assert.IsNotEmpty(offer.weapons);
            foreach (var weapon in offer.weapons)
            {
                Assert.IsTrue(weapon, "the offer has an empty weapon entry");
                Assert.IsFalse(string.IsNullOrWhiteSpace(weapon.HangarDescription), $"{weapon.name} has no description");
                Assert.That(weapon.HangarTags.Count, Is.InRange(1, 3), $"{weapon.name} tags");

                var icon = ReferenceId(weapon.HudIcon);
                Assert.AreNotEqual(0, icon, $"{weapon.name} has no HUD icon");
                Assert.AreEqual(icon, ReferenceId(recap.Find(weapon.name)), $"{weapon.name} on the run's scoreboard");

                var (number, caption) = HangarDescriptions.Damage(weapon);
                Assert.IsNotEmpty(caption, $"{weapon.name} damage caption");
                // A harpoon deals no damage of its own.
                if (!(weapon as Harpoons)) Assert.AreNotEqual("0", number, $"{weapon.name} reads as harmless");

                DrawWholeLoop(weapon, look);
            }
        }

        [Test]
        public void EveryOfferedShip_HasCopyAndASilhouette_AndTheStarterIsOffered()
        {
            CollectionAssert.Contains(offer.ships, offer.starter);
            foreach (var ship in offer.ships)
            {
                Assert.IsTrue(ship, "the offer has an empty ship entry");
                Assert.IsFalse(string.IsNullOrWhiteSpace(ship.HangarDescription), $"{ship.name} has no description");
                Assert.IsFalse(string.IsNullOrWhiteSpace(ship.HangarKeystoneDescription),
                    $"{ship.name} has no keystone description");
                // The file, not the texture: hosted runs leave this art as an LFS pointer.
                Assert.IsTrue(File.Exists($"Assets/Resources/{HangarMainDisplayView.SilhouetteFolder}/{ship.name}.png"),
                    $"{ship.name} has no hangar silhouette");
            }
        }

        private void DrawWholeLoop(WeaponComponent weapon, RangeLook look)
        {
            var ink = host.GetComponent<RangeInk>();
            var readouts = new RangeReadouts(ink, look, GlassWidth);
            var scene = RangeScenes.For(weapon, offer.starter, look, new RangeLane(look, GlassWidth));
            var shown = scene.ShownLength(scene.Compress);
            Assert.That(shown, Is.GreaterThan(0f), $"{weapon.name}'s demo has no length");
            for (var tau = 0f; tau < shown; tau += 1f / 20f)
            {
                var t = scene.ToSim(tau, scene.Compress);
                ink.Clear();
                readouts.ClearLabel();
                scene.DrawLane(ink, t, tau);
                scene.DrawReadout(readouts, t);
                Assert.IsNotEmpty(readouts.Name, $"{weapon.name}'s demo has no readout at {t:F2} s");
            }
        }

        // Hosted runs leave this art as an LFS pointer: the reference reads as missing but keeps its id.
        private static int ReferenceId(Object reference) =>
            ReferenceEquals(reference, null) ? 0 : reference.GetInstanceID();

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsTrue(asset, path);
            return asset;
        }
    }
}
