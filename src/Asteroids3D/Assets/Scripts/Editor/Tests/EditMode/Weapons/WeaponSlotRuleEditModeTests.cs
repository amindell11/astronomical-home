using NUnit.Framework;
using Ships.Weapons;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Factions;
using UnityEditor;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Weapons
{
    /// <summary>Every shipped elite profile and faction kit, waves included, carries each item in the slot its kind names.</summary>
    [TestFixture]
    [Category("Weapons")]
    public class WeaponSlotRuleEditModeTests
    {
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
                RequireKinds(faction.Rival, $"{faction.name}'s rival");
                RequireKinds(faction.Minion, $"{faction.name}'s minion");
                foreach (var wave in faction.waves)
                {
                    RequireKinds(faction.Rival.Wielding(wave.rival.kit), $"{faction.name}'s rival in {wave.name}");
                    foreach (var minion in wave.minions)
                        RequireKinds(faction.Minion.Wielding(minion.kit), $"{faction.name}'s minion in {wave.name}");
                }
            }
        }

        private static void RequireKinds(FactionRank rank, string owner)
        {
            var loadout = rank.Loadout;
            Assert.DoesNotThrow(
                () => WeaponsController.RequireKinds(owner, loadout.PrimaryWeapon, loadout.SecondaryWeapon), owner);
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
