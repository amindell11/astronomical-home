using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Substrate.Sectors.Elements.Phases;
using Substrate.Services.Locales;
using Substrate.Sessions;
using UnityEditor;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class SectorRunDealEditModeTests
    {
        private const int Seeds = 200;

        private readonly List<Object> trash = new();

        private static SectorRun Shipped => ScratchDeals.ShippedRun();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in trash)
                if (item) Object.DestroyImmediate(item);
            trash.Clear();
        }

        [Test]
        public void Deal_GivesEachPositionALocaleFromItsOwnRunSector_AndBothLocalesOfEachTurnUp()
        {
            var seen = Shipped.Sectors.ToDictionary(sector => sector.name, _ => new HashSet<LocaleSky>());
            for (var seed = 0; seed < Seeds; seed++)
                foreach (var dealt in Shipped.Deal(new Random(seed)))
                {
                    var source = Shipped.Sectors.Single(sector => sector.name == dealt.Name);
                    Assert.That(source.Locales, Has.Member(dealt.Locale), $"{dealt.Name} shows a locale of its own");
                    seen[dealt.Name].Add(dealt.Locale);
                }
            foreach (var sector in Shipped.Sectors)
                Assert.That(seen[sector.name], Is.EquivalentTo(sector.Locales), $"every locale of {sector.name} turns up");
        }

        [Test]
        public void Deal_GivesEachRunSectorOnce_InEveryOrderAcrossRuns()
        {
            var orders = new HashSet<string>();
            for (var seed = 0; seed < Seeds; seed++)
            {
                var dealt = Shipped.Deal(new Random(seed));
                Assert.That(dealt.Select(sector => sector.Name), Is.EquivalentTo(Shipped.Sectors.Select(sector => sector.name)));
                Assert.That(dealt.Select(sector => sector.Position), Is.EqualTo(new[] { 0, 1, 2 }));
                orders.Add(string.Join(",", dealt.Select(sector => sector.Name)));
            }
            Assert.That(orders, Has.Count.EqualTo(6), "every order of three run sectors turns up");
        }

        [Test]
        public void Deal_EachPositionFliesACopyOfThatPositionsPacing()
        {
            for (var seed = 0; seed < 12; seed++)
                foreach (var dealt in Shipped.Deal(new Random(seed)))
                {
                    var authored = Shipped.Sectors.Single(sector => sector.name == dealt.Name).PacingAt(dealt.Position).block;
                    Assert.That(dealt.Pacing.Phases, Is.Not.SameAs(authored.phases), "a dealt sector holds a copy");
                    Assert.AreSame(authored.elite, dealt.Pacing.Elite);
                    Assert.AreSame(authored.field, dealt.Pacing.Field);
                    Assert.AreEqual(authored.phases, dealt.Pacing.Phases);
                    Assert.AreEqual(authored.rivalCap, dealt.Pacing.RivalCap);
                    Assert.AreEqual(authored.minionCap, dealt.Pacing.MinionCap);
                    Assert.AreEqual(authored.patrols, dealt.Pacing.Patrols);
                    Assert.AreEqual(authored.searchSeconds, dealt.Pacing.SearchSeconds);
                    Assert.AreEqual(authored.repairStations, dealt.Pacing.RepairStations);
                    Assert.AreEqual(authored.modStations, dealt.Pacing.ModStations);
                    Assert.AreEqual(authored.armories, dealt.Pacing.Armories);
                }
        }

        [TestCase("shoal")]
        [TestCase("VEIL")]
        [TestCase("bastion")]
        public void Deal_FirstFactionId_PutsThatRunSectorFirst(string id)
        {
            for (var seed = 0; seed < 24; seed++)
            {
                var dealt = Shipped.Deal(new Random(seed), id);
                Assert.That(dealt[0].Faction.id, Is.EqualTo(id).IgnoreCase);
                Assert.That(dealt.Select(sector => sector.Name).Distinct().Count(), Is.EqualTo(3));
            }
        }

        [Test]
        public void Deal_AnUnknownFactionId_ThrowsListingTheRunsFactionIds()
        {
            var ex = Assert.Throws<ArgumentException>(() => Shipped.Deal(new Random(1), "rust"));
            StringAssert.Contains("rust", ex.Message);
            foreach (var sector in Shipped.Sectors)
                StringAssert.Contains(sector.Faction.id, ex.Message);
        }

        [Test]
        public void InOrder_IsTheWrittenOrder_EachWithItsFirstLocale()
        {
            var dealt = Shipped.InOrder();
            Assert.That(dealt.Select(sector => sector.Name), Is.EqualTo(Shipped.Sectors.Select(sector => sector.name)));
            for (var i = 0; i < dealt.Count; i++)
            {
                Assert.AreEqual(i, dealt[i].Position);
                Assert.AreSame(Shipped.Sectors[i].Locales[0], dealt[i].Locale);
                Assert.AreSame(Shipped.Sectors[i].Faction, dealt[i].Faction);
            }
        }

        [Test]
        public void Deal_NeverAdvancesUnityRandom()
        {
            UnityEngine.Random.InitState(1234);
            var before = UnityEngine.Random.state;
            Shipped.Deal(new Random(7));
            Assert.That(UnityEngine.Random.state, Is.EqualTo(before), "the sim reads UnityEngine.Random; the deal must not");
        }

        [Test]
        public void Check_RefusesTwoRunSectorsSharingALocale()
        {
            var shoal = Shipped.Sectors[0];
            var copy = ScratchDeals.RunSector(trash, "CopySector");
            var ex = Assert.Throws<InvalidOperationException>(() => Run(shoal, copy).Check());
            StringAssert.Contains(shoal.Locales[0].name, ex.Message);
            StringAssert.Contains(shoal.name, ex.Message);
            StringAssert.Contains("CopySector", ex.Message);
        }

        [Test]
        public void Check_RefusesARunSectorListedTwice()
        {
            var shoal = Shipped.Sectors[0];
            var ex = Assert.Throws<InvalidOperationException>(() => Run(shoal, shoal).Check());
            StringAssert.Contains($"'{shoal.name}' twice", ex.Message);
        }

        [Test]
        public void Check_RefusesMoreThanThreeRunSectors()
        {
            var sectors = Shipped.Sectors.Append(ScratchDeals.RunSector(trash, "FourthSector", locales: new LocaleSky[0]))
                .ToArray();
            var ex = Assert.Throws<InvalidOperationException>(() => Run(sectors).Check());
            StringAssert.Contains("4 run sectors", ex.Message);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void Check_RefusesAnEmptyPacingSlot(int position)
        {
            var sector = ScratchDeals.RunSector(trash, "GapSector");
            var pacings = new[] { sector.PacingAt(0), sector.PacingAt(1), sector.PacingAt(2) };
            pacings[position] = null;
            sector.Set(sector.Layout, sector.Faction, sector.Locales.ToArray(), pacings[0], pacings[1], pacings[2]);
            var ex = Assert.Throws<InvalidOperationException>(() => Run(sector).Check());
            StringAssert.Contains("GapSector", ex.Message);
            StringAssert.Contains($"no pacing for position {position + 1}", ex.Message);
        }

        [Test]
        public void Check_RefusesARunSectorWithNoLocales()
        {
            var sector = ScratchDeals.RunSector(trash, "SkylessSector", locales: new LocaleSky[0]);
            var ex = Assert.Throws<InvalidOperationException>(() => Run(sector).Check());
            StringAssert.Contains("SkylessSector", ex.Message);
            StringAssert.Contains("no locales", ex.Message);
        }

        [Test]
        public void Check_RefusesARunSectorDealingAnotherObjectsLayout()
        {
            var sector = ScratchDeals.RunSector(trash, "CrossSector", true);
            var other = ScratchDeals.BareLayout(trash, "OtherLayout");
            sector.Set(other, sector.Faction, sector.Locales.ToArray(), sector.PacingAt(0), sector.PacingAt(1),
                sector.PacingAt(2));
            var ex = Assert.Throws<InvalidOperationException>(() => Run(sector).Check());
            StringAssert.Contains("CrossSector", ex.Message);
            StringAssert.Contains("OtherLayout", ex.Message);
        }

        [Test]
        public void DealAndInOrder_CheckTheRunThemselves()
        {
            var shoal = Shipped.Sectors[0];
            var twice = Run(shoal, shoal);
            StringAssert.Contains($"'{shoal.name}' twice",
                Assert.Throws<InvalidOperationException>(() => twice.Deal(new Random(1))).Message);
            StringAssert.Contains($"'{shoal.name}' twice",
                Assert.Throws<InvalidOperationException>(() => twice.InOrder()).Message);

            var skyless = Run(ScratchDeals.RunSector(trash, "SkylessSector", locales: new LocaleSky[0]));
            StringAssert.Contains("SkylessSector", Assert.Throws<InvalidOperationException>(() => skyless.Deal(new Random(1))).Message);
            StringAssert.Contains("SkylessSector", Assert.Throws<InvalidOperationException>(() => skyless.InOrder()).Message);
        }

        [Test]
        public void Check_RefusesAMalformedEliteAtAnyReachablePosition()
        {
            var broken = Object.Instantiate(Shipped.Sectors[0].PacingAt(2));
            broken.name = "BrokenPacing";
            trash.Add(broken);
            broken.block.elite = UnityEngine.ScriptableObject.CreateInstance<Substrate.Sectors.Elements.Elites.EliteProfile>();
            broken.block.elite.name = "BrokenElite";
            trash.Add(broken.block.elite);
            var sector = ScratchDeals.RunSector(trash, "BrokenEliteSector", third: broken);
            var run = Run(new[] { sector }.Concat(Shipped.Sectors.Skip(1)).ToArray());

            var ex = Assert.Throws<InvalidOperationException>(() => run.Check());
            StringAssert.Contains("BrokenEliteSector", ex.Message);
            StringAssert.Contains("position 3", ex.Message);
            StringAssert.Contains("BrokenElite'", ex.Message);
        }

        [Test]
        public void Deal_EachDealtSectorFliesItsOwnSourcesTier()
        {
            var sectors = new[] { "Alpha", "Beta", "Gamma" }.Select((name, sector) =>
            {
                var tiers = Enumerable.Range(0, 3)
                    .Select(tier => ScratchDeals.Pacing(trash, new PacingBlock { patrols = Patrols(sector, tier) },
                        $"{name}Pacing{tier + 1}"))
                    .ToArray();
                return ScratchDeals.RunSector(trash, name, true, locales: new[] { Locale(name) },
                    first: tiers[0], second: tiers[1], third: tiers[2]);
            }).ToArray();
            var run = Run(sectors);

            var orders = new HashSet<string>();
            for (var seed = 0; seed < 24; seed++)
            {
                var deal = run.Deal(new Random(seed));
                orders.Add(string.Join(",", deal.Select(dealt => dealt.Name)));
                foreach (var dealt in deal)
                    Assert.AreEqual(Patrols(Array.FindIndex(sectors, sector => sector.name == dealt.Name), dealt.Position),
                        dealt.Pacing.Patrols, $"{dealt.Name} at position {dealt.Position + 1}");
            }
            Assert.That(orders, Has.Count.GreaterThan(1), "the seeds deal more than one order");
        }

        [Test]
        public void ADealtSectorsPhasesAndPalettes_CannotReachTheShippedAssets()
        {
            var source = Shipped.Sectors[0];
            var pacing = source.PacingAt(0).block;
            var seconds = pacing.phases[0].seconds;
            var palette = source.StationDress.palettes[0].name;
            var dealt = Shipped.InOrder()[0];

            Assert.That(dealt.Pacing.Phases, Is.Not.InstanceOf<SectorPhase[]>(), "no cast back to the copy's array");
            Assert.Throws<NotSupportedException>(() =>
                ((IList<SectorPhase>)dealt.Pacing.Phases)[0] = new SectorPhase { seconds = seconds + 1f });
            dealt.Pacing.ToBlock().phases[0].seconds = seconds + 1f;
            dealt.StationDress.palettes[0].name = "Repainted";

            Assert.AreEqual(seconds, pacing.phases[0].seconds, "the pacing asset's phase");
            Assert.AreEqual(seconds, dealt.Pacing.Phases[0].seconds, "the dealt copy's phase");
            Assert.AreEqual(palette, source.StationDress.palettes[0].name, "the run sector's palette");
            Assert.AreEqual(palette, dealt.StationDress.palettes[0].name, "the dealt copy's palette");
        }

        [Test]
        public void Check_PassesTheShippedRun() => Assert.DoesNotThrow(() => Shipped.Check());

        private static int Patrols(int sector, int tier) => 10 * (sector + 1) + tier;

        private LocaleSky Locale(string name)
        {
            var root = new UnityEngine.GameObject(name + "Locale");
            trash.Add(root);
            root.SetActive(false);
            return root.AddComponent<LocaleSky>();
        }

        private SectorRun Run(params RunSector[] sectors)
        {
            var run = SectorRun.Create(sectors);
            run.name = "TestRun";
            trash.Add(run);
            return run;
        }
    }
}
