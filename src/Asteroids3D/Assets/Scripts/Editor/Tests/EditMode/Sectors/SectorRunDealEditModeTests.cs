using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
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
        public void Deal_GivesEachPositionASkyFromItsOwnRunSector_AndBothSkiesOfEachTurnUp()
        {
            var seen = Shipped.Sectors.ToDictionary(sector => sector.name, _ => new HashSet<LocaleSky>());
            for (var seed = 0; seed < Seeds; seed++)
                foreach (var dealt in Shipped.Deal(new Random(seed)))
                {
                    var source = Shipped.Sectors.Single(sector => sector.name == dealt.Name);
                    Assert.That(source.Skies, Has.Member(dealt.Sky), $"{dealt.Name} shows a sky of its own");
                    seen[dealt.Name].Add(dealt.Sky);
                }
            foreach (var sector in Shipped.Sectors)
                Assert.That(seen[sector.name], Is.EquivalentTo(sector.Skies), $"every sky of {sector.name} turns up");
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
                    Assert.That(dealt.Pacing, Is.Not.SameAs(authored), "a dealt sector holds a copy");
                    Assert.AreSame(authored.elite, dealt.Pacing.elite);
                    Assert.AreSame(authored.field, dealt.Pacing.field);
                    Assert.AreEqual(authored.phases, dealt.Pacing.phases);
                    Assert.AreEqual(authored.rivalCap, dealt.Pacing.rivalCap);
                    Assert.AreEqual(authored.minionCap, dealt.Pacing.minionCap);
                    Assert.AreEqual(authored.patrols, dealt.Pacing.patrols);
                    Assert.AreEqual(authored.searchSeconds, dealt.Pacing.searchSeconds);
                    Assert.AreEqual(authored.repairStations, dealt.Pacing.repairStations);
                    Assert.AreEqual(authored.modStations, dealt.Pacing.modStations);
                    Assert.AreEqual(authored.armories, dealt.Pacing.armories);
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
        public void InOrder_IsTheWrittenOrder_EachWithItsFirstSky()
        {
            var dealt = Shipped.InOrder();
            Assert.That(dealt.Select(sector => sector.Name), Is.EqualTo(Shipped.Sectors.Select(sector => sector.name)));
            for (var i = 0; i < dealt.Count; i++)
            {
                Assert.AreEqual(i, dealt[i].Position);
                Assert.AreSame(Shipped.Sectors[i].Skies[0], dealt[i].Sky);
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
        public void Check_RefusesTwoRunSectorsSharingASky()
        {
            var shoal = Shipped.Sectors[0];
            var copy = ScratchDeals.RunSector(trash, "CopySector");
            var ex = Assert.Throws<InvalidOperationException>(() => Run(shoal, copy).Check());
            StringAssert.Contains(shoal.Skies[0].name, ex.Message);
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
            var sectors = Shipped.Sectors.Append(ScratchDeals.RunSector(trash, "FourthSector", skies: new LocaleSky[0]))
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
            sector.Set(sector.Layout, sector.Faction, sector.Skies.ToArray(), pacings[0], pacings[1], pacings[2]);
            var ex = Assert.Throws<InvalidOperationException>(() => Run(sector).Check());
            StringAssert.Contains("GapSector", ex.Message);
            StringAssert.Contains($"no pacing for position {position + 1}", ex.Message);
        }

        [Test]
        public void Check_RefusesARunSectorWithNoSkies()
        {
            var sector = ScratchDeals.RunSector(trash, "SkylessSector", skies: new LocaleSky[0]);
            var ex = Assert.Throws<InvalidOperationException>(() => Run(sector).Check());
            StringAssert.Contains("SkylessSector", ex.Message);
            StringAssert.Contains("no skies", ex.Message);
        }

        [Test]
        public void Check_PassesTheShippedRun() => Assert.DoesNotThrow(() => Shipped.Check());

        private SectorRun Run(params RunSector[] sectors)
        {
            var run = SectorRun.Create(sectors);
            run.name = "TestRun";
            trash.Add(run);
            return run;
        }
    }
}
