using System;
using System.Collections.Generic;
using System.Linq;
using Combat.Weapons;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Factions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Factions
{
    [TestFixture]
    [Category("Sectors")]
    public class FactionSectorsEditModeTests
    {
        private readonly List<Object> trash = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in trash)
                if (item) Object.DestroyImmediate(item);
            trash.Clear();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void InvalidWaveRecipeFails(int invalid)
        {
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            var kit = Kit();
            var recipe = new WaveRecipe("Mixed", new WaveEntry(kit, ArrivalRole.FrontScreen),
                new[] { new WaveEntry(kit, ArrivalRole.Flank) });
            switch (invalid)
            {
                case 0: recipe.name = " "; break;
                case 1: recipe.rival.kit = null; break;
                case 2: recipe.minions = null; break;
                case 3: recipe.minions = Array.Empty<WaveEntry>(); break;
                case 4: recipe.minions[0].kit = null; break;
                case 5: recipe.minions[0].role = ArrivalRole.AmbushAhead; break;
            }
            faction.waves = new[] { recipe };
            Assert.Throws<InvalidOperationException>(faction.CheckWaves);
        }

        [Test]
        public void ValidRecipeTrimsAndFillsWithBaseline()
        {
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            var kit = Kit();
            var baseline = Kit();
            var recipe = new WaveRecipe("Mixed", new WaveEntry(kit, ArrivalRole.FrontScreen),
                new[] { new WaveEntry(kit, ArrivalRole.Flank), new WaveEntry(kit, ArrivalRole.Backline) });
            faction.waves = new[] { recipe };
            Assert.DoesNotThrow(faction.CheckWaves);
            CollectionAssert.AreEqual(recipe.minions.Take(1), WaveDirector.Roster(recipe, 1, baseline));
            CollectionAssert.AreEqual(new[] { recipe.minions[0], recipe.minions[1],
                new WaveEntry(baseline, ArrivalRole.FrontScreen) }, WaveDirector.Roster(recipe, 3, baseline));
        }

        [TestCase(false, ArrivalRole.FrontScreen)]
        [TestCase(true, ArrivalRole.AmbushAhead)]
        public void DefaultWaveUsesSignatureKit(bool ambushes, ArrivalRole role)
        {
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            var kit = Kit();
            faction.signature = new FactionShip { ship = Hull("Rival"), kit = kit, pilot = Pilot("Pilot") };
            var recipe = faction.Waves(ambushes).Single();
            Assert.AreSame(kit, recipe.rival.kit);
            Assert.AreEqual(role, recipe.rival.role);
            Assert.IsEmpty(recipe.minions);
        }

        [TestCase(ArrivalRole.AmbushAhead, false, ArrivalRole.Backline)]
        [TestCase(ArrivalRole.AmbushAhead, true, ArrivalRole.AmbushAhead)]
        [TestCase(ArrivalRole.Flank, false, ArrivalRole.Flank)]
        [TestCase(ArrivalRole.FrontScreen, false, ArrivalRole.FrontScreen)]
        [TestCase(ArrivalRole.Backline, false, ArrivalRole.Backline)]
        public void RivalRoleResolvesBlockedAmbush(ArrivalRole role, bool clear, ArrivalRole expected) =>
            Assert.AreEqual(expected, WaveDirector.RivalArrival(role, clear));

        [Test]
        public void ARankMissingItsKitOrPilot_ThrowsNamingTheFactionAndTheGap([Values] bool rival, [Values] bool noKit)
        {
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            faction.name = "Shoal";
            var ship = Hull("Valis");
            var kit = noKit ? null : Kit();
            var pilot = noKit ? Pilot("Pilot") : null;
            faction.signature = new FactionShip { ship = ship, kit = kit, pilot = pilot };
            faction.minion = new FactionMinion { ship = ship, kit = kit, pilot = pilot };

            var thrown = Assert.Throws<InvalidOperationException>(() => _ = rival ? faction.Rival : faction.Minion);
            StringAssert.Contains($"'Shoal' sets no {(rival ? "rival" : "minion")} {(noKit ? "kit" : "pilot")}", thrown.Message);
        }

        [TestCase("unknown", "has no set")]
        [TestCase("bare", "wears region")]
        public void CheckPalettes_ThrowsNamingTheGap_WhenARankCannotWearALocalesPalette(string palette, string gap)
        {
            var shipped = AssetDatabase.LoadAssetAtPath<Faction>("Assets/Settings/Factions/Shoal.asset");
            var faction = Track(Object.Instantiate(shipped));
            faction.signature.palettes = Track(Object.Instantiate(shipped.signature.palettes));
            using (var palettes = new SerializedObject(faction.signature.palettes))
            {
                var sets = palettes.FindProperty("palettes");
                sets.arraySize++;
                var bare = sets.GetArrayElementAtIndex(sets.arraySize - 1);
                bare.FindPropertyRelative("name").stringValue = "bare";
                bare.FindPropertyRelative("regions").arraySize = 0;
                palettes.ApplyModifiedPropertiesWithoutUndo();
            }
            faction.localePalettes[0].palette = palette;

            var thrown = Assert.Throws<InvalidOperationException>(faction.CheckPalettes);
            foreach (var named in new[] { "Shoal", faction.localePalettes[0].locale.name, palette, faction.signature.ship.name, gap })
                StringAssert.Contains(named, thrown.Message);
        }

        private WeaponComponent Kit()
        {
            var host = Track(new GameObject("Kit"));
            host.SetActive(false);
            return host.AddComponent<StubWeapon>();
        }

        private Ship Hull(string hullName)
        {
            var host = Track(new GameObject(hullName));
            host.SetActive(false);
            return host.AddComponent<Ship>();
        }

        private Flight Pilot(string pilotName)
        {
            var host = Track(new GameObject(pilotName));
            host.SetActive(false);
            return host.AddComponent<StubFlight>();
        }

        private T Track<T>(T item) where T : Object
        {
            trash.Add(item);
            return item;
        }

        private sealed class StubFlight : Flight
        {
            public override void Initialize(in ShipControl control) { }
        }

        private sealed class StubWeapon : WeaponComponent
        {
            public override Combat.Projectiles.ProjectileBase Fire(UnityEngine.Vector3 targetPoint,
                Substrate.Services.Projectiles.IProjectileService projectiles) => null;
        }
    }
}
