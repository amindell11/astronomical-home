using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Substrate.Sectors;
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
        private const string Kinds = "Assets/Settings/SectorKinds";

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

        private SectorKind Kind(string name, Faction faction, params LocaleSky[] locales)
        {
            var kind = SectorKind.For(faction, locales);
            created.Add(kind);
            kind.name = name;
            return kind;
        }

        private Faction Faction(string name)
        {
            var faction = ScriptableObject.CreateInstance<Faction>();
            created.Add(faction);
            faction.name = name;
            faction.id = name;
            return faction;
        }

        private static SectorEntry Row(SectorKind kind, LocaleSky locale = null) =>
            new() { kind = kind, locale = locale };

        [Test]
        public void AuthoredKinds_ListTheirLocalePair_AndKeepTheirFactionsWorldLook()
        {
            AssertPair("Shoal", "shoal", "CoralSunset", "CopperTurquoise");
            AssertPair("Veil", "veil", "VerdantGiant", "CyanAurora");
            AssertPair("Bastion", "bastion", "IllustratedBlue", "BlueCrescent");
            var veil = AssetDatabase.LoadAssetAtPath<SectorKind>($"{Kinds}/Veil.asset");
            var shoal = AssetDatabase.LoadAssetAtPath<SectorKind>($"{Kinds}/Shoal.asset");
            var bastion = AssetDatabase.LoadAssetAtPath<SectorKind>($"{Kinds}/Bastion.asset");
            Assert.That(veil.rocks, Is.Not.Null);
            Assert.That(shoal.rocks, Is.Null);
            Assert.That(bastion.rocks, Is.Null);
            Assert.That(shoal.scenery, Is.Not.Null);
            Assert.That(shoal.fixedJumpGate, Is.Not.Null);
            Assert.That(veil.stationDress.palettes, Is.Not.Empty);
            Assert.That(bastion.stationDress.palettes, Is.Not.Empty);
        }

        [Test]
        public void DealtKind_DrawsOneOfItsOwnLocales_AndTheRunRepeatsNone()
        {
            var shoal = Kind("Shoal", Faction("shoal"), coral, copper);
            var veil = Kind("Veil", Faction("veil"), verdant, cyan);
            var bastion = Kind("Bastion", Faction("bastion"), illustrated, crescent);
            run = SectorRun.Create(Row(shoal), Row(veil), Row(bastion));
            var seen = new Dictionary<SectorKind, HashSet<LocaleSky>>
            {
                [shoal] = new(), [veil] = new(), [bastion] = new()
            };
            for (var seed = 0; seed < Seeds; seed++)
            {
                var dealt = run.Deal(new System.Random(seed));
                Assert.That(dealt.Select(row => row.locale), Is.Unique, "no sky repeats within a run");
                foreach (var row in dealt)
                {
                    Assert.That(row.kind.locales, Does.Contain(row.locale));
                    Assert.That(row.kind.rocks, Is.SameAs(row.kind == veil ? veil.rocks : null));
                    seen[row.kind].Add(row.locale);
                }
            }

            Assert.That(seen[shoal], Is.EquivalentTo(new[] { coral, copper }));
            Assert.That(seen[veil], Is.EquivalentTo(new[] { verdant, cyan }));
            Assert.That(seen[bastion], Is.EquivalentTo(new[] { illustrated, crescent }));
        }

        [Test]
        public void VeilRocks_FollowTheDealtVeilKind()
        {
            var rocks = ScriptableObject.CreateInstance<Asteroids.Spawning.AsteroidSpawnSettings>();
            created.Add(rocks);
            var veil = Kind("Veil", Faction("veil"), verdant, cyan);
            veil.rocks = rocks;
            var shoal = Kind("Shoal", Faction("shoal"), coral, copper);
            run = SectorRun.Create(Row(shoal), Row(veil), Row(shoal));
            for (var seed = 0; seed < Seeds; seed++)
            {
                foreach (var row in run.Deal(new System.Random(seed)))
                    Assert.That(row.kind.rocks, row.kind == veil ? Is.SameAs(rocks) : Is.Null);
            }
        }

        [Test]
        public void TheSameSeed_DealsTheSameKindsAndLocales()
        {
            var shoal = Kind("Shoal", Faction("shoal"), coral, copper);
            var veil = Kind("Veil", Faction("veil"), verdant, cyan);
            run = SectorRun.Create(Row(shoal), Row(veil), Row(shoal));
            var first = run.Deal(new System.Random(42));
            var second = run.Deal(new System.Random(42));
            Assert.That(second.Select(row => row.kind), Is.EqualTo(first.Select(row => row.kind)));
            Assert.That(second.Select(row => row.locale), Is.EqualTo(first.Select(row => row.locale)));
        }

        [Test]
        public void ANamedLocale_Stays_AndIsLeftOutOfTheDraw()
        {
            var shoal = Kind("Shoal", Faction("shoal"), coral, copper);
            run = SectorRun.Create(Row(shoal), Row(shoal, coral));
            for (var seed = 0; seed < Seeds; seed++)
            {
                var dealt = run.Deal(new System.Random(seed));
                Assert.That(dealt[1].locale, Is.SameAs(coral));
                Assert.That(dealt.Select(row => row.locale), Is.Unique);
            }
        }

        [Test]
        public void TheDeal_GivesEachKindOnce_InEveryOrderAcrossRuns()
        {
            var kinds = new[] { "Shoal", "Veil", "Bastion" }
                .Select(name => AssetDatabase.LoadAssetAtPath<SectorKind>($"{Kinds}/{name}.asset"))
                .ToArray();
            run = SectorRun.Create(kinds.Select(kind => new SectorEntry { kind = kind, locale = kind.locales[0] }).ToArray());
            var orders = new HashSet<string>();
            for (var seed = 0; seed < Seeds; seed++)
            {
                var dealt = run.Deal(new System.Random(seed));
                Assert.That(dealt.Select(row => row.kind), Is.EquivalentTo(kinds));
                orders.Add(string.Join(",", dealt.Select(row => row.kind.faction.id)));
            }
            Assert.That(orders, Has.Count.EqualTo(6), "every order of three sector kinds turns up");
        }

        [Test]
        public void FirstFaction_LandsItsSectorKindInTheFirstSlot()
        {
            var shoal = Kind("Shoal", Faction("shoal"), coral);
            var veil = Kind("Veil", Faction("veil"), verdant);
            var bastion = Kind("Bastion", Faction("bastion"), crescent);
            run = SectorRun.Create(Row(shoal), Row(veil), Row(bastion));
            for (var seed = 0; seed < Seeds; seed++)
            {
                var dealt = run.Deal(new System.Random(seed), "veil");
                Assert.That(dealt[0].kind, Is.SameAs(veil));
                Assert.That(dealt[0].locale, Is.SameAs(verdant));
            }
        }

        [Test]
        public void AnEmptyLocaleList_ThrowsAndNamesTheSectorKind()
        {
            run = SectorRun.Create(Row(Kind("Hollow", Faction("hollow"))));
            var ex = Assert.Throws<System.InvalidOperationException>(() => run.Deal(new System.Random(0)));
            Assert.That(ex.Message, Does.Contain("Hollow").And.Contain("no locales"));
        }

        [Test]
        public void ALocaleMissingFromTheFactionsPalettes_ThrowsAndNamesTheSectorKind()
        {
            var faction = Faction("painted");
            faction.localePalettes = new[] { new LocalePalette { locale = coral, palette = "shoal" } };
            run = SectorRun.Create(Row(Kind("Unpainted", faction, copper)));
            var ex = Assert.Throws<System.InvalidOperationException>(() => run.Deal(new System.Random(0)));
            Assert.That(ex.Message, Does.Contain("Unpainted").And.Contain("CopperTurquoise"));
        }

        [Test]
        public void TheDeal_NeverAdvancesUnityRandom()
        {
            run = SectorRun.Create(Row(Kind("Shoal", Faction("shoal"), coral, copper)));
            UnityEngine.Random.InitState(1234);
            var before = UnityEngine.Random.state;
            run.Deal(new System.Random(7));
            Assert.That(UnityEngine.Random.state, Is.EqualTo(before));
        }

        private static void AssertPair(string kind, string factionId, params string[] locales)
        {
            var asset = AssetDatabase.LoadAssetAtPath<SectorKind>($"{Kinds}/{kind}.asset");
            Assert.That(asset.faction.id, Is.EqualTo(factionId), kind);
            Assert.That(asset.locales.Select(locale => locale.name), Is.EqualTo(locales), kind);
        }
    }
}
