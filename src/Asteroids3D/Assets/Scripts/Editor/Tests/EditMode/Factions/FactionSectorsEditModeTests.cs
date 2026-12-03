using System;
using System.Collections.Generic;
using System.Linq;
using Combat.Weapons;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Loadout;
using Ships.Presentation;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Factions
{
    /// <summary>The shipped run's three rows, read as assets: each names its own faction in run order, its waves fly each rank's chassis on the rival's and minion's kits, and each phase that sends waves draws its minions from an ordered range. Rival and minion resolve their own chassis with that rank's kit, pilot, scale and hull, and each throws naming the faction when its kit or pilot is missing. Each shipped livery is empty or paints every hull slot of its chassis. Each faction's locale palettes name a set every rank holds and that paints every region its chassis wears; Shoal paints Blue Crescent in rust and Coral Sunset in shoal, and a palette a rank lacks, or a set missing a region, throws naming faction, locale, palette and ship.</summary>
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

        [Test]
        public void RivalAndMinion_ResolveTheirChassis_WithEachRanksKitPilotScaleAndHull()
        {
            var ship = Hull("Valis");
            var rivalKit = Kit();
            var minionKit = Kit();
            var rivalPilot = Pilot("RivalPilot");
            var minionPilot = Pilot("MinionPilot");
            var scale = new ShipScale(0.75f, 1f, 1f, 1f, 0.7f);
            var rivalHull = new Material[1];
            var minionHull = new Material[1];
            var faction = FactionOf(ship, rivalKit, rivalPilot, minionKit, minionPilot, scale, rivalHull, minionHull);

            var rival = faction.Rival;
            Assert.AreSame(ship, rival.ship);
            Assert.AreSame(rivalKit, rival.kit);
            Assert.AreSame(rivalPilot, rival.pilot);
            Assert.AreSame(ShipScale.One, rival.scale);
            Assert.AreSame(rivalHull, rival.hull);

            var minion = faction.Minion;
            Assert.AreSame(ship, minion.ship);
            Assert.AreSame(minionKit, minion.kit);
            Assert.AreSame(minionPilot, minion.pilot);
            Assert.AreSame(scale, minion.scale);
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
            var scale = new ShipScale(0.75f, 1f, 1f, 1f, 0.7f);
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            faction.name = "Veil";
            faction.signature = new FactionShip { ship = ship };
            faction.minion = new FactionMinion { ship = ship, pilot = Pilot("MinionPilot"), scale = scale };

            var missingKit = Assert.Throws<InvalidOperationException>(() => _ = faction.Minion);
            StringAssert.Contains("Veil", missingKit.Message);
            StringAssert.Contains("minion kit", missingKit.Message);

            faction.minion = new FactionMinion { ship = ship, kit = Kit(), scale = scale };
            var missingPilot = Assert.Throws<InvalidOperationException>(() => _ = faction.Minion);
            StringAssert.Contains("Veil", missingPilot.Message);
            StringAssert.Contains("minion pilot", missingPilot.Message);
        }

        [Test]
        public void EachRunSector_NamesADifferentFaction_InRunOrder()
        {
            var ids = TrialDeal().Select(dealt => FactionOf(dealt).id).ToArray();

            CollectionAssert.AreEqual(new[] { "shoal", "veil", "bastion" }, ids);
        }

        [Test]
        public void EachTrialFaction_NamesItsElite()
        {
            foreach (var dealt in TrialDeal())
                Assert.IsNotEmpty(FactionOf(dealt).EliteName, FactionOf(dealt).name);
        }

        [Test]
        public void EachTrialRoster_FliesEachRanksChassis_OnTheRivalsAndMinionsKits()
        {
            foreach (var (dealt, i) in TrialDeal().Select((dealt, i) => (dealt, i)))
            {
                var faction = FactionOf(dealt);
                var threat = dealt.Layout.Module<PhaseSpineModule>().Threat(dealt);

                CollectionAssert.AreEquivalent(
                    new[] { faction.Rival.ship, faction.Minion.ship, faction.EliteShip }.Distinct().ToArray(),
                    threat.Ships, $"position {i}");
                CollectionAssert.AreEquivalent(new[] { faction.Rival.kit, faction.Minion.kit }.Distinct(),
                    threat.Weapons, $"position {i}");
            }
        }

        [Test]
        public void EachTrialPosition_SendsWaves_OnAnOrderedMinionRange()
        {
            foreach (var (dealt, i) in TrialDeal().Select((dealt, i) => (dealt, i)))
            {
                var sending = dealt.Pacing.Phases.Where(phase => phase.sendsWaves).ToArray();
                Assert.IsNotEmpty(sending, $"position {i} sends waves");
                foreach (var phase in sending)
                    Assert.That(phase.fewestMinions, Is.InRange(0, phase.mostMinions), $"position {i}");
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
            WeaponComponent minionKit, Flight minionPilot, ShipScale scale, Material[] rivalHull,
            Material[] minionHull)
        {
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            faction.signature = new FactionShip { ship = ship, kit = rivalKit, pilot = rivalPilot, hull = rivalHull };
            faction.minion = new FactionMinion
            {
                ship = ship, kit = minionKit, pilot = minionPilot, scale = scale, hull = minionHull,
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
