using System;
using System.Collections.Generic;
using System.Linq;
using Combat.Weapons;
using NUnit.Framework;
using Ships;
using Ships.Loadout;
using Ships.Command;
using Ships.Presentation;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Factions
{
    [TestFixture]
    [Category("Sectors")]
    public class FactionSectorsEditModeTests
    {
        private const string RunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";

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
        public void RivalAndMinion_ResolveTheirChassis_WithEachRanksKitPilotAndHull()
        {
            var ship = Hull("Valis");
            var rivalKit = Kit();
            var minionKit = Kit();
            var rivalPilot = Pilot("RivalPilot");
            var minionPilot = Pilot("MinionPilot");
            var rivalHull = new Material[1];
            var minionHull = new Material[1];
            var faction = FactionOf(ship, rivalKit, rivalPilot, minionKit, minionPilot, rivalHull, minionHull);

            var rival = faction.Rival;
            Assert.AreSame(ship, rival.ship);
            Assert.AreSame(rivalKit, rival.kit);
            Assert.AreSame(rivalPilot, rival.pilot);
            Assert.AreSame(rivalHull, rival.hull);

            var minion = faction.Minion;
            Assert.AreSame(ship, minion.ship);
            Assert.AreSame(minionKit, minion.kit);
            Assert.AreSame(minionPilot, minion.pilot);
            Assert.AreSame(minionHull, minion.hull);
        }

        [Test]
        public void Rival_ThrowsNamingTheFaction_WhenItsKitOrPilotIsMissing()
        {
            var ship = Hull("Valis");
            var pilot = Pilot("RivalPilot");
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            faction.name = "Shoal";
            faction.signature = new FactionShip { ship = ship, pilot = pilot };

            var missingKit = Assert.Throws<InvalidOperationException>(() => _ = faction.Rival);
            StringAssert.Contains("Shoal", missingKit.Message);
            StringAssert.Contains("rival kit", missingKit.Message);

            faction.signature = new FactionShip { ship = ship, kit = Kit() };
            var missingPilot = Assert.Throws<InvalidOperationException>(() => _ = faction.Rival);
            StringAssert.Contains("Shoal", missingPilot.Message);
            StringAssert.Contains("rival pilot", missingPilot.Message);
        }

        [Test]
        public void Minion_ThrowsNamingTheFaction_WhenItsKitOrPilotIsMissing()
        {
            var ship = Hull("Valis");
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            faction.name = "Veil";
            faction.signature = new FactionShip { ship = ship };
            faction.minion = new FactionMinion { ship = ship, pilot = Pilot("MinionPilot") };

            var missingKit = Assert.Throws<InvalidOperationException>(() => _ = faction.Minion);
            StringAssert.Contains("Veil", missingKit.Message);
            StringAssert.Contains("minion kit", missingKit.Message);

            faction.minion = new FactionMinion { ship = ship, kit = Kit() };
            var missingPilot = Assert.Throws<InvalidOperationException>(() => _ = faction.Minion);
            StringAssert.Contains("Veil", missingPilot.Message);
            StringAssert.Contains("minion pilot", missingPilot.Message);
        }

        [Test]
        public void EachRunSector_NamesADifferentFaction_InRunOrder()
        {
            var ids = TrialDeal().Select(dealt => FactionOf(dealt).id).ToArray();

            CollectionAssert.AreEqual(new[] { "shoal", "bastion", "veil" }, ids);
        }

        [Test]
        public void EachTrialFaction_NamesItsElite()
        {
            foreach (var dealt in TrialDeal())
                Assert.IsNotEmpty(FactionOf(dealt).EliteName, FactionOf(dealt).name);
        }

        [Test]
        public void EachTrialRoster_FliesEachRanksChassis_OnTheBaselineAndRecipeKits()
        {
            foreach (var (dealt, i) in TrialDeal().Select((dealt, i) => (dealt, i)))
            {
                var faction = FactionOf(dealt);
                var threat = dealt.Layout.Module<PhaseSpineModule>().Threat(dealt);

                CollectionAssert.AreEquivalent(
                    new[] { faction.Rival.ship, faction.Minion.ship, faction.EliteShip }.Distinct().ToArray(),
                    threat.Ships, $"position {i}");
                var recipeKits = faction.waves.SelectMany(recipe => recipe.minions.Select(entry => entry.kit).Prepend(recipe.rival.kit));
                CollectionAssert.AreEquivalent(new[] { faction.Rival.kit, faction.Minion.kit }.Concat(recipeKits).Distinct(),
                    threat.Weapons, $"position {i}");
            }
        }

        [Test]
        public void EachTrialSector_SendsWaves_OnAnOrderedMinionRange()
        {
            foreach (var (dealt, i) in TrialDeal().Select((dealt, i) => (dealt, i)))
            {
                using var director = new SerializedObject(dealt.Layout.Spawners.OfType<WaveDirector>().Single());
                var phases = director.FindProperty("phases");
                var sending = Enumerable.Range(0, phases.arraySize).Select(phases.GetArrayElementAtIndex)
                    .Where(phase => phase.FindPropertyRelative(nameof(SectorPhase.sendsWaves)).boolValue)
                    .Select(phase => (fewest: phase.FindPropertyRelative(nameof(SectorPhase.fewestMinions)).intValue,
                        most: phase.FindPropertyRelative(nameof(SectorPhase.mostMinions)).intValue))
                    .ToArray();
                Assert.IsNotEmpty(sending, $"position {i} sends waves");
                foreach (var (fewest, most) in sending)
                    Assert.That(fewest, Is.InRange(0, most), $"position {i}");
            }
        }

        [Test]
        public void EachFaction_UnlocksAShipThePlayerLoadoutOffers_AndShoalUnlocksValis()
        {
            const string offerPath = "Assets/Settings/Ships/PlayerLoadout.asset";
            var offer = AssetDatabase.LoadAssetAtPath<ItemSubset>(offerPath);
            Assert.IsNotNull(offer, $"player loadout missing at {offerPath}");
            var valis = AssetDatabase.LoadAssetAtPath<Ship>("Assets/Prefabs/Ships/Valis.prefab");
            Assert.IsNotNull(valis, "Valis prefab loads");

            foreach (var name in new[] { "Shoal", "Bastion", "Veil" })
            {
                var path = $"Assets/Settings/Factions/{name}.asset";
                var faction = AssetDatabase.LoadAssetAtPath<Faction>(path);
                Assert.IsNotNull(faction, $"faction missing at {path}");
                var unlocked = faction.Unlocks;
                CollectionAssert.Contains(offer.ships, unlocked, $"{name} unlocks an offered ship");
                if (name == "Shoal")
                    Assert.AreSame(valis, unlocked);
            }
        }

        [Test]
        public void EachFactionLivery_IsEmpty_OrPaintsEverySlotOfItsChassis()
        {
            foreach (var name in new[] { "Shoal", "Bastion", "Veil" })
            {
                var faction = AssetDatabase.LoadAssetAtPath<Faction>($"Assets/Settings/Factions/{name}.asset");
                AssertPaints(faction.signature.ship, faction.signature.hull, $"{name} rival");
                AssertPaints(faction.minion.ship, faction.minion.hull, $"{name} minion");
                AssertPaints(faction.elite.ship, faction.elite.hull, $"{name} elite");
            }
        }

        [Test]
        public void EachFactionsLocalePalettes_NameASetEveryRankHolds_PaintingEveryRegion()
        {
            foreach (var name in new[] { "Shoal", "Bastion", "Veil" })
                Assert.DoesNotThrow(() => LoadFaction(name).CheckPalettes(), name);
        }

        [Test]
        public void Shoal_PaintsCoralSunsetInShoal_AndCopperTurquoiseInRust()
        {
            var palettes = LoadFaction("Shoal").localePalettes.ToDictionary(entry => entry.locale, entry => entry.palette);

            Assert.AreEqual(2, palettes.Count);
            Assert.AreEqual("shoal", palettes[LoadLocale("CoralSunset")]);
            Assert.AreEqual("shoal-rust", palettes[LoadLocale("CopperTurquoise")]);
        }

        [Test]
        public void CheckPalettes_ThrowsNamingFactionLocalePaletteAndShip_WhenARankHasNoSetForIt()
        {
            var faction = Track(Object.Instantiate(LoadFaction("Shoal")));
            faction.localePalettes = new[] { new LocalePalette { locale = LoadLocale("BlueCrescent"), palette = "veil" } };

            var thrown = Assert.Throws<InvalidOperationException>(faction.CheckPalettes);
            foreach (var named in new[] { "Shoal", "BlueCrescent", "'veil'", "ValisRival" })
                StringAssert.Contains(named, thrown.Message);
        }

        [Test]
        public void CheckPalettes_ThrowsNamingTheRegion_WhenASetMissesOneTheShipWears()
        {
            var faction = Track(Object.Instantiate(LoadFaction("Shoal")));
            var rust = faction.signature.palettes.Regions("shoal-rust").ToArray();
            faction.signature.palettes = Palettes(("shoal-rust", rust), ("thin", rust.Where(region => region.name != "Canopy").ToArray()));
            faction.localePalettes = new[] { new LocalePalette { locale = LoadLocale("CoralSunset"), palette = "thin" } };

            var thrown = Assert.Throws<InvalidOperationException>(faction.CheckPalettes);
            foreach (var named in new[] { "Shoal", "CoralSunset", "'thin'", "ValisRival", "'Canopy'" })
                StringAssert.Contains(named, thrown.Message);
        }

        private ShipPalettes Palettes(params (string name, Material[] regions)[] sets)
        {
            var palettes = Track(ScriptableObject.CreateInstance<ShipPalettes>());
            using var serialized = new SerializedObject(palettes);
            var list = serialized.FindProperty("palettes");
            list.arraySize = sets.Length;
            for (var i = 0; i < sets.Length; i++)
            {
                var set = list.GetArrayElementAtIndex(i);
                set.FindPropertyRelative("name").stringValue = sets[i].name;
                var regions = set.FindPropertyRelative("regions");
                regions.arraySize = sets[i].regions.Length;
                for (var r = 0; r < sets[i].regions.Length; r++)
                    regions.GetArrayElementAtIndex(r).objectReferenceValue = sets[i].regions[r];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return palettes;
        }

        private static Faction LoadFaction(string name)
        {
            var faction = AssetDatabase.LoadAssetAtPath<Faction>($"Assets/Settings/Factions/{name}.asset");
            Assert.IsNotNull(faction, $"{name} faction loads");
            return faction;
        }

        private static LocaleSky LoadLocale(string name)
        {
            var locale = AssetDatabase.LoadAssetAtPath<LocaleSky>($"Assets/Prefabs/Locales/{name}.prefab");
            Assert.IsNotNull(locale, $"{name} locale loads");
            return locale;
        }

        private static void AssertPaints(Ship chassis, Material[] hull, string rank)
        {
            if (hull == null || hull.Length == 0) return;
            var slots = chassis.VisualRig.Silhouette.Sum(surface => surface.sharedMaterials.Length);
            Assert.AreEqual(slots, hull.Length, $"{rank}: '{chassis.name}' has {slots} hull material slots");
        }

        // The shipped run dealt in written order, as a headless run flies it.
        private static DealtSector[] TrialDeal()
        {
            var run = AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath);
            Assert.IsNotNull(run, $"Sector run missing at {RunPath}");
            return run.InOrder().ToArray();
        }

        private Faction FactionOf(Ship ship, WeaponComponent rivalKit, Flight rivalPilot,
            WeaponComponent minionKit, Flight minionPilot, Material[] rivalHull,
            Material[] minionHull)
        {
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            faction.signature = new FactionShip { ship = ship, kit = rivalKit, pilot = rivalPilot, hull = rivalHull };
            faction.minion = new FactionMinion
            {
                ship = ship, kit = minionKit, pilot = minionPilot, hull = minionHull,
            };
            faction.elite = new FactionElite { ship = ship };
            return faction;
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

        private static Faction FactionOf(DealtSector dealt)
        {
            Assert.IsNotNull(dealt.Layout.Module<SectorFaction>(), $"{dealt.Layout.name} carries no SectorFaction module.");
            return dealt.Faction;
        }
    }
}
