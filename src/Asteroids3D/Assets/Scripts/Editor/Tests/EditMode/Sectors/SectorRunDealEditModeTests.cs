using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class SectorRunDealEditModeTests
    {
        private const int Seeds = 200;
        private const string EveryOrder = "012,021,102,120,201,210";

        private readonly List<Object> trash = new();

        private static SectorRun Shipped => ScratchDeals.ShippedRun();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in trash)
                if (item) Object.DestroyImmediate(item);
            trash.Clear();
        }

        [TestCase(false, null, null, "012")]
        [TestCase(true, null, null, EveryOrder)]
        [TestCase(true, false, null, "012")]
        [TestCase(false, true, null, EveryOrder)]
        [TestCase(false, null, 1, "102")]
        [TestCase(true, null, 1, "102,120")]
        public void Deal_FliesTheWrittenOrder_UnlessShuffled_WithAPinnedFactionFirst(
            bool runShuffles, bool? shuffleOverride, int? pinned, string orders)
        {
            var run = Run(Listed("First"), Listed("Second"), Listed("Third"));
            using (var serialized = new SerializedObject(run))
            {
                serialized.FindProperty("shuffleOrder").boolValue = runShuffles;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            var written = run.Sectors.ToList();
            var firstFaction = pinned is { } index ? written[index].Faction.id.ToUpperInvariant() : null;
            var flown = new HashSet<string>();
            for (var seed = 0; seed < Seeds; seed++)
            {
                var dealt = run.Deal(new System.Random(seed), firstFaction, shuffleOverride);
                Assert.That(dealt.Select(sector => sector.Position), Is.EqualTo(new[] { 0, 1, 2 }), $"seed {seed}");
                flown.Add(string.Concat(dealt.Select(sector => written.IndexOf(sector.Layout))));
            }
            Assert.That(flown, Is.EquivalentTo(orders.Split(',')));
            Assert.AreEqual(runShuffles, run.ShuffleOrder, "A deal leaves the run's own setting alone.");

            var headless = run.InOrder();
            Assert.That(headless.Select(sector => sector.Layout), Is.EqualTo(written), "A headless run never shuffles.");
            Assert.That(headless.Select(sector => sector.Locale), Is.EqualTo(written.Select(sector => sector.Locales[0])));
        }

        [Test]
        public void Deal_GivesEachSectorALocaleFromItsOwnList_AndEveryLocaleTurnsUp()
        {
            var seen = Shipped.Sectors.ToDictionary(sector => sector.name, _ => new HashSet<LocaleSky>());
            for (var seed = 0; seed < Seeds; seed++)
                foreach (var dealt in Shipped.Deal(new System.Random(seed)))
                {
                    Assert.That(dealt.Layout.Locales, Has.Member(dealt.Locale), $"{dealt.Name} shows a locale of its own");
                    seen[dealt.Name].Add(dealt.Locale);
                }
            foreach (var sector in Shipped.Sectors)
                Assert.That(seen[sector.name], Is.EquivalentTo(sector.Locales), $"every locale of {sector.name} turns up");
        }

        [Test]
        public void Deal_NeverAdvancesUnityRandom()
        {
            UnityEngine.Random.InitState(1234);
            var before = UnityEngine.Random.state;
            Shipped.Deal(new System.Random(7));
            Assert.That(UnityEngine.Random.state, Is.EqualTo(before), "the sim reads UnityEngine.Random; the deal must not");
        }

        [Test]
        public void EveryDeal_RefusesARunItCannotFly_NamingTheFault()
        {
            var first = Listed("First");
            var echoed = Locale("Echoed");
            var factionless = Listed("Factionless");
            factionless.SetIdentity(null, default, factionless.Locales.ToArray());

            Refuses("'First' and 'Sharer'", first, Listed("Sharer", first.Locales[0]));
            Refuses("'First' twice", first, first);
            Refuses("empty entry at 2", first, null);
            Refuses($"a run holds at most {SectorRun.MostSectors}",
                Enumerable.Range(0, SectorRun.MostSectors + 1).Select(i => Listed($"Sector{i}")).ToArray());
            Refuses("'Factionless', which has no faction", factionless);
            Refuses("'Skyless', which lists no locales", Listed("Skyless", Array.Empty<LocaleSky>()));
            Refuses("'Hole', which has an empty locale entry", Listed("Hole", Locale("Whole"), null));
            Refuses("'Echo', which lists locale", Listed("Echo", echoed, echoed));
            Refuses("'BrokenElite' at position 2", first, SectorWithAMalformedElite());

            var unknown = Assert.Throws<ArgumentException>(() => Run(first).Deal(new System.Random(1), "rust"));
            StringAssert.Contains(first.Faction.id, unknown.Message, "A mistyped faction lists the ones this run has.");
        }

        [Test]
        public void Check_PassesTheShippedRun() => Assert.DoesNotThrow(() => Shipped.Check());

        private void Refuses(string fault, params Sector[] sectors)
        {
            var run = Run(sectors);
            foreach (var entry in new TestDelegate[] { run.Check, () => run.InOrder(), () => run.Deal(new System.Random(1)) })
                StringAssert.Contains(fault, Assert.Throws<InvalidOperationException>(entry, fault).Message);
        }

        private Sector SectorWithAMalformedElite()
        {
            var sector = ScratchDeals.RunSector(trash, "BrokenElite", locales: new[] { Locale("Broken") });
            using var director = new SerializedObject(sector.Spawners.OfType<WaveDirector>().Single());
            director.FindProperty("eliteProfile").objectReferenceValue = Track(ScriptableObject.CreateInstance<EliteProfile>());
            director.ApplyModifiedPropertiesWithoutUndo();
            return sector;
        }

        private Sector Listed(string name) => Listed(name, Locale(name + "Dawn"), Locale(name + "Dusk"));

        private Sector Listed(string name, params LocaleSky[] locales)
        {
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            faction.id = name;
            var sector = ScratchDeals.BareLayout(trash, name);
            sector.SetIdentity(faction, default, locales);
            return sector;
        }

        private LocaleSky Locale(string name)
        {
            var root = Track(new GameObject(name + "Locale"));
            root.SetActive(false);
            return root.AddComponent<LocaleSky>();
        }

        private SectorRun Run(params Sector[] sectors)
        {
            var run = Track(SectorRun.Create(sectors));
            run.name = "TestRun";
            return run;
        }

        private T Track<T>(T item) where T : Object
        {
            trash.Add(item);
            return item;
        }
    }
}
