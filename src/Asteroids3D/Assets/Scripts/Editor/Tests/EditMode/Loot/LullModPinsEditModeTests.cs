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
        }

        [Test]
        public void Offer_SkipsAnIneligibleAlways()
        {
            var always = Mod("always");
            var normal = Mod("normal");
            var pins = new LullModPins();
            pins.Set(always, LullModPin.Always);

            var offer = pins.Offer(new LullMod[] { always, normal }, mod => mod.name != "always", 3, _ => 0);

            CollectionAssert.AreEqual(new[] { "normal" }, Names(offer));
        }

        [Test]
        public void Offer_DrawsThreeAlways_FromTheInjectedRolls()
        {
            var pins = new LullModPins();
            var pool = new List<LullMod>();
            foreach (var name in new[] { "a", "b", "c", "d" })
            {
                var mod = Mod(name);
                pins.Set(mod, LullModPin.Always);
                pool.Add(mod);
            }
            pool.Add(Mod("e"));
            var rolls = new Queue<int>(new[] { 3, 1, 0 });

            var offer = pins.Offer(pool, _ => true, 3, n =>
            {
                var index = rolls.Dequeue();
                Assert.Less(index, n);
                return index;
            });

            CollectionAssert.AreEqual(new[] { "d", "b", "a" }, Names(offer));
            Assert.IsEmpty(rolls);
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
