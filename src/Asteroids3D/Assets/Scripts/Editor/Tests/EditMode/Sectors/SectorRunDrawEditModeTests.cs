using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class SectorRunDrawEditModeTests
    {
        private const int Seeds = 200;

        private readonly List<Object> created = new();
        private LocaleSky coral;
        private LocaleSky copper;
        private LocaleSky verdant;
        private LocaleSky cyan;
        private LocaleSky illustrated;
        private LocaleSky crescent;
        private SectorRun run;

        [SetUp]
        public void SetUp()
        {
            coral = Load("CoralSunset");
            copper = Load("CopperTurquoise");
            verdant = Load("VerdantGiant");
            cyan = Load("CyanAurora");
            illustrated = Load("IllustratedBlue");
            crescent = Load("BlueCrescent");
        }

        [TearDown]
        public void TearDown()
        {
            if (run) Object.DestroyImmediate(run);
            foreach (var obj in created)
                if (obj) Object.DestroyImmediate(obj);
            created.Clear();
        }

        private static LocaleSky Load(string name) =>
            AssetDatabase.LoadAssetAtPath<LocaleSky>($"Assets/Prefabs/Locales/{name}.prefab");

        private Faction Faction(string name, params LocaleSky[] locales)
        {
            var faction = ScriptableObject.CreateInstance<Faction>();
            created.Add(faction);
            faction.name = name;
            faction.id = name;
            faction.locales = locales;
            return faction;
        }

        private static SectorEntry RandomRow(Faction faction) => new() { random = true, faction = faction };

        private static SectorEntry NamedRow(LocaleSky locale, Faction faction = null) =>
            new() { locale = locale, faction = faction };

        [Test]
        public void AuthoredFactions_ListTheirLocalePair()
        {
            AssertPair("Shoal", "CoralSunset", "CopperTurquoise");
            AssertPair("Veil", "VerdantGiant", "CyanAurora");
            AssertPair("Bastion", "IllustratedBlue", "BlueCrescent");
        }

        [Test]
        public void DealtFaction_DrawsOneOfItsOwnLocales_AndTheRunRepeatsNone()
        {
            var shoal = Faction("shoal", coral, copper);
            var veil = Faction("veil", verdant, cyan);
            var bastion = Faction("bastion", illustrated, crescent);
            run = SectorRun.Create(RandomRow(shoal), RandomRow(veil), RandomRow(bastion));
            var seen = new Dictionary<Faction, HashSet<LocaleSky>>
            {
                [shoal] = new(), [veil] = new(), [bastion] = new()
            };
            for (var seed = 0; seed < Seeds; seed++)
            {
                var dealt = run.Deal(new System.Random(seed));
                Assert.That(dealt.Select(row => row.locale), Is.Unique, "no sky repeats within a run");
                foreach (var row in dealt)
                {
                    Assert.That(row.faction.locales, Does.Contain(row.locale),
                        $"{row.faction.id} drew a sky from outside its own pair");
                    seen[row.faction].Add(row.locale);
                }
            }

            Assert.That(seen[shoal], Is.EquivalentTo(new[] { coral, copper }));
            Assert.That(seen[veil], Is.EquivalentTo(new[] { verdant, cyan }));
            Assert.That(seen[bastion], Is.EquivalentTo(new[] { illustrated, crescent }));
        }

        [Test]
        public void TheSameSeed_DealsTheSameFactionsAndLocales()
        {
            var shoal = Faction("shoal", coral, copper);
            var veil = Faction("veil", verdant, cyan);
            run = SectorRun.Create(RandomRow(shoal), RandomRow(veil), RandomRow(shoal));
            var first = run.Deal(new System.Random(42));
            var second = run.Deal(new System.Random(42));
            Assert.That(second.Select(row => row.faction), Is.EqualTo(first.Select(row => row.faction)));
            Assert.That(second.Select(row => row.locale), Is.EqualTo(first.Select(row => row.locale)));
        }

        [Test]
        public void ANamedLocale_Stays_AndIsLeftOutOfThatFactionsDraw()
        {
            var shoal = Faction("shoal", coral, copper);
            run = SectorRun.Create(RandomRow(shoal), NamedRow(coral, shoal));
            for (var seed = 0; seed < Seeds; seed++)
            {
                var dealt = run.Deal(new System.Random(seed));
                Assert.That(dealt[0].faction, Is.SameAs(shoal));
                Assert.That(dealt[0].locale, Is.SameAs(copper), "the named sky is already used");
                Assert.That(dealt[1].locale, Is.SameAs(coral));
            }
        }

        [Test]
        public void ADuplicatedLocale_IsDrawnOnce()
        {
            var faction = Faction("twin", copper, copper, coral);
            run = SectorRun.Create(RandomRow(faction), RandomRow(faction));
            for (var seed = 0; seed < Seeds; seed++)
                Assert.That(run.Deal(new System.Random(seed)).Select(row => row.locale),
                    Is.EquivalentTo(new[] { copper, coral }));
        }

        [Test]
        public void TheDeal_GivesEachRowsFactionOnce_InEveryOrderAcrossRuns()
        {
            var factions = new[] { "Shoal", "Veil", "Bastion" }
                .Select(name => AssetDatabase.LoadAssetAtPath<Faction>($"Assets/Settings/Factions/{name}.asset"))
                .ToArray();
            run = SectorRun.Create(factions.Select(faction => new SectorEntry { faction = faction }).ToArray());
            var orders = new HashSet<string>();
            for (var seed = 0; seed < Seeds; seed++)
            {
                var dealt = run.Deal(new System.Random(seed));
                Assert.That(dealt.Select(row => row.faction), Is.EquivalentTo(factions));
                orders.Add(string.Join(",", dealt.Select(row => row.faction.id)));
            }
            Assert.That(orders, Has.Count.EqualTo(6), "every order of three factions turns up");
        }

        [Test]
        public void FirstFaction_LandsInTheFirstSlot_WithASkyFromItsOwnList()
        {
            var shoal = Faction("shoal", coral);
            var veil = Faction("veil", verdant);
            var bastion = Faction("bastion", crescent);
            run = SectorRun.Create(RandomRow(shoal), RandomRow(veil), RandomRow(bastion));
            for (var seed = 0; seed < Seeds; seed++)
            {
                var dealt = run.Deal(new System.Random(seed), "veil");
                Assert.That(dealt[0].faction, Is.SameAs(veil));
                Assert.That(dealt[0].locale, Is.SameAs(verdant));
                Assert.That(dealt.Select(row => row.locale), Is.Unique);
                foreach (var row in dealt)
                    Assert.That(row.locale, Is.SameAs(row.faction.locales[0]));
            }
        }

        [Test]
        public void AnEmptyLocaleList_ThrowsAndNamesTheFaction()
        {
            run = SectorRun.Create(RandomRow(Faction("Hollow")));
            var ex = Assert.Throws<System.InvalidOperationException>(() => run.Deal(new System.Random(0)));
            Assert.That(ex.Message, Does.Contain("Hollow").And.Contain("no locale"));
        }

        [Test]
        public void TheDeal_NeverAdvancesUnityRandom()
        {
            run = SectorRun.Create(RandomRow(Faction("shoal", coral, copper)), RandomRow(Faction("veil", verdant)));
            UnityEngine.Random.InitState(1234);
            var before = UnityEngine.Random.state;
            run.Deal(new System.Random(7));
            Assert.That(UnityEngine.Random.state, Is.EqualTo(before),
                "the sim reads UnityEngine.Random; the deal must not");
        }

        private static void AssertPair(string faction, params string[] locales)
        {
            var asset = AssetDatabase.LoadAssetAtPath<Faction>($"Assets/Settings/Factions/{faction}.asset");
            Assert.That(asset.locales.Select(locale => locale.name), Is.EqualTo(locales), faction);
        }
    }
}
