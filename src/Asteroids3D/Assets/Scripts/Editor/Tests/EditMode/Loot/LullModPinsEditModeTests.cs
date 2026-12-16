using System.Collections.Generic;
using Combat.Weapons.Mods;
using Loot;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode.Loot
{
    [TestFixture]
    [Category("Ships")]
    public class LullModPinsEditModeTests
    {
        private readonly List<WeaponMod> made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var mod in made) Object.DestroyImmediate(mod);
            made.Clear();
        }

        private WeaponMod Mod(string name)
        {
            var mod = ScriptableObject.CreateInstance<WeaponMod>();
            mod.name = name;
            made.Add(mod);
            return mod;
        }

        private static List<string> Names(List<LullMod> offer) => offer.ConvertAll(mod => mod.name);

        [Test]
        public void Offer_LeadsWithAlways_FillsFromNormal_AndDropsNever()
        {
            var never = Mod("never");
            var normalA = Mod("normal-a");
            var always = Mod("always");
            var normalB = Mod("normal-b");
            var pins = new LullModPins();
            Assert.AreEqual(LullModPin.Normal, pins.Get(normalA));
            pins.Set(always, LullModPin.Always);
            pins.Set(never, LullModPin.Never);

            var offer = pins.Offer(new LullMod[] { never, normalA, always, normalB, null }, _ => true, 3, _ => 0);

            CollectionAssert.AreEqual(new[] { "always", "normal-a", "normal-b" }, Names(offer));

            CollectionAssert.AreEqual(new[] { "normal-a" },
                Names(pins.Offer(new LullMod[] { normalA, always }, mod => mod != always, 3, _ => 0)), "an always that does not fit");

            foreach (var mod in new[] { normalA, normalB, never }) pins.Set(mod, LullModPin.Always);
            CollectionAssert.AreEqual(new[] { "never", "normal-b", "always" },
                Names(pins.Offer(new LullMod[] { normalA, always, normalB, never }, _ => true, 3, left => left - 1)),
                "more always than slots are drawn");
        }

        [Test]
        public void Tags_NamesNonNormalPins_InAssetOrder()
        {
            var pins = new LullModPins();
            pins.Set(Mod("zeta"), LullModPin.Never);
            pins.Set(Mod("alpha"), LullModPin.Always);
            var mid = Mod("mid");
            pins.Set(mid, LullModPin.Always);
            pins.Set(mid, LullModPin.Normal);

            CollectionAssert.AreEqual(new[] { "mod:alpha=always", "mod:zeta=never" }, pins.Tags());
        }
    }
}
