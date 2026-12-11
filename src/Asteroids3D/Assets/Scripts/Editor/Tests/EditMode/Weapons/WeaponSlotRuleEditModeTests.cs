using Combat.Weapons;
using NUnit.Framework;
using Ships.Command;
using Ships.Loadout;
using Ships.Weapons;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Factions;
using UnityEditor;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Weapons
{
    /// <summary>The slot rule on shipped assets: each catalog item's kind names its slot, a faction rank mounts its kit in that slot, every elite profile and faction rank fits the rule, the trial elites fly their ruled kits, and every shipped weapon carries a HUD icon for its badge.</summary>
    [TestFixture]
    [Category("Weapons")]
    public class WeaponSlotRuleEditModeTests
    {
        [TestCase("Lasers", WeaponSlot.Primary)]
        [TestCase("TurboLasers", WeaponSlot.Primary)]
        [TestCase("Rippers", WeaponSlot.Primary)]
        [TestCase("Railgun", WeaponSlot.Primary)]
        [TestCase("Missiles", WeaponSlot.Secondary)]
        [TestCase("Grenades", WeaponSlot.Secondary)]
        [TestCase("Harpoons", WeaponSlot.Secondary)]
        public void EachCatalogItem_FillsTheSlotItsKindNames(string item, WeaponSlot slot) =>
            Assert.AreEqual(slot, WeaponsController.SlotFor(Weapon(item)));

        [Test]
        public void EveryShippedEliteProfileAndFactionKit_FitsTheSlotRule()
        {
            var profiles = Assets<EliteProfile>();
            Assert.That(profiles.Length, Is.GreaterThanOrEqualTo(3), "test premise: the three trial elites");
            foreach (var profile in profiles)
                Assert.DoesNotThrow(profile.Validate, profile.name);

            var factions = Assets<Faction>();
            Assert.That(factions.Length, Is.GreaterThanOrEqualTo(3), "test premise: the three trial factions");
            foreach (var faction in factions)
            {
                Assert.DoesNotThrow(() => RequireKinds(faction.name, faction.Rival.Loadout), $"{faction.name}'s rival");
                Assert.DoesNotThrow(() => RequireKinds(faction.name, faction.Minion.Loadout), $"{faction.name}'s minion");
            }
        }

        [TestCase("Lasers", WeaponSlot.Primary)]
        [TestCase("IonMines", WeaponSlot.Secondary)]
        [TestCase("Grenades", WeaponSlot.Secondary)]
        [TestCase("Missiles", WeaponSlot.Secondary)]
        public void AFactionRank_MountsItsKitInTheSlotItsKindNames_LeavingTheOtherEmpty(string item, WeaponSlot slot)
        {
            var kit = Weapon(item);
            var loadout = new FactionRank(null, kit, null, null).Loadout;

            Assert.AreSame(slot == WeaponSlot.Primary ? kit : null, loadout.PrimaryWeapon, "weapon slot");
            Assert.AreSame(slot == WeaponSlot.Secondary ? kit : null, loadout.SecondaryWeapon, "ordnance slot");
            Assert.DoesNotThrow(() => RequireKinds(item, loadout));
        }

        [TestCase("ShoalElite", "Enemies/Shoal/ShoalAceRippers", "Enemies/Shoal/ShoalHarpoonTrawl")]
        [TestCase("VeilElite", "Enemies/Veil/VeilBossRailgun", "Enemies/Veil/VeilIonMines")]
        [TestCase("BastionBoss", "Enemies/Bastion/BastionBossCannon", "Enemies/Bastion/BastionConcussion")]
        public void EachTrialElite_FliesItsRuledKit(string profile, string weapon, string ordnance)
        {
            var elite = AssetDatabase.LoadAssetAtPath<EliteProfile>($"Assets/Settings/Ships/Elites/{profile}.asset");
            Assert.IsNotNull(elite, profile);

            Assert.AreSame(Weapon(weapon), elite.Primary, $"{profile}'s weapon");
            Assert.AreSame(Weapon(ordnance), elite.Secondary, $"{profile}'s ordnance");
        }

        [Test, Category("RequiresLfsPng")]
        public void EveryShippedWeapon_HasAHudIconForItsBadge()
        {
            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Weapons" });
            var shipped = 0;
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var folder = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
                if (folder != "Assets/Prefabs/Weapons") continue;

                var weapon = AssetDatabase.LoadAssetAtPath<WeaponComponent>(path);
                if (!weapon) continue;

                shipped++;
                Assert.IsNotNull(weapon.HudIcon, $"{weapon.name} has no HUD icon for its badge");
            }

            Assert.That(shipped, Is.GreaterThan(0), "test premise: weapons ship directly under Assets/Prefabs/Weapons");
        }

        private static void RequireKinds(string owner, ShipLoadout loadout) =>
            WeaponsController.RequireKinds(owner, loadout.PrimaryWeapon, loadout.SecondaryWeapon);

        private static WeaponComponent Weapon(string name)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponComponent>($"Assets/Prefabs/Weapons/{name}.prefab");
            Assert.IsNotNull(weapon, name);
            return weapon;
        }

        private static T[] Assets<T>() where T : Object
        {
            var guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { "Assets" });
            var assets = new T[guids.Length];
            for (var i = 0; i < guids.Length; i++)
                assets[i] = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[i]));
            return assets;
        }
    }
}
