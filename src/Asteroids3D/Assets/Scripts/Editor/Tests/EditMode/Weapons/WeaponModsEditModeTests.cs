using System.Collections.Generic;
using Combat.Weapons.Mods;
using Loot;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode.Weapons
{
    /// <summary>The lull offer draw and the mod card's effect line, with no ship.</summary>
    [TestFixture]
    [Category("Weapons")]
    public class WeaponModsEditModeTests
    {
        private readonly List<WeaponMod> made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var mod in made) Object.DestroyImmediate(mod);
            made.Clear();
        }

        private WeaponMod Mod(string name, WeaponModField field, float amount)
        {
            var mod = ScriptableObject.CreateInstance<WeaponMod>();
            mod.name = name;
            mod.Configure(name, field, amount);
            made.Add(mod);
            return mod;
        }

        [Test]
        public void Effect_ReadsOffTheFieldAndAmount()
        {
            Assert.AreEqual("+25% fire rate", Mod("Rapid fire", WeaponModField.FireRate, 0.25f).Effect);
            Assert.AreEqual("+1 round", Mod("Extra missile", WeaponModField.Magazine, 1f).Effect);
            Assert.AreEqual("+6 rounds", Mod("Deep magazine", WeaponModField.Magazine, 6f).Effect);
            Assert.AreEqual("+25% blast radius", Mod("Wide blast", WeaponModField.BlastRadius, 0.25f).Effect);
        }

        [Test]
        public void Draw_OffersOnlyFittingMods_DistinctUpToTheCount()
        {
            var pool = new List<WeaponMod>();
            foreach (var name in new[] { "a", "b", "c", "d", "e" })
                pool.Add(Mod(name, WeaponModField.Damage, 0.25f));

            var offer = LootOffers.Draw(pool, mod => mod.name != "c", 3, _ => 0);
            CollectionAssert.AreEqual(new[] { "a", "b", "d" }, offer.ConvertAll(mod => mod.name),
                "the unfitting mod is skipped and each draw removes its pick");

            var two = LootOffers.Draw(pool, mod => mod.name is "b" or "e", 3, n => n - 1);
            CollectionAssert.AreEquivalent(new[] { "b", "e" }, two.ConvertAll(mod => mod.name),
                "fewer fitting mods than the count offers what fits");

            Assert.IsEmpty(LootOffers.Draw(pool, _ => false, 3, _ => 0), "nothing fits, nothing offered");
        }
    }
}
