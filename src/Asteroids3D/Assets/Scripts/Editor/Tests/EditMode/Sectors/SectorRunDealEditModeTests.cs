using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Stations;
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
        private const string VeilPath = "Assets/Prefabs/Sectors/Run/VeilSector.prefab";

        private static readonly string[] StoryOrder = { "ShoalSector", "BastionSector", "VeilSector" };

        private static readonly (Type part, string[] fields)[] EncounterFields =
        {
            (typeof(WaveDirector), new[] { "phases", "rivalCap", "minionCap", "eliteProfile" }),
            (typeof(SectorHunt), new[] { "patrols", "searchSeconds" }),
            (typeof(RepairStation), new[] { "repairStations" }),
            (typeof(ModStation), new[] { "modStations" }),
            (typeof(Armory), new[] { "armories" }),
            (typeof(AsteroidFieldSpawner), new[] { "preset" }),
        };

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
        public void Deal_WhenShuffleOrderIsOff_FliesWrittenOrder_ForEverySeed()
        {
            var run = Run(Shipped.Sectors.ToArray());
            for (var seed = 0; seed < Seeds; seed++)
            {
                var dealt = run.Deal(new System.Random(seed));
                Assert.That(dealt.Select(sector => sector.Name), Is.EqualTo(StoryOrder), $"seed {seed}");
                Assert.That(dealt.Select(sector => sector.Position), Is.EqualTo(new[] { 0, 1, 2 }), $"seed {seed}");
            }
        }

        [Test]
        public void Deal_WhenShuffleOrderIsOn_DealsEverySectorFirst_ForShippedRun()
        {
            Assert.That(Shipped.Sectors.Select(sector => sector.name), Is.EqualTo(StoryOrder), "the run's written order");
            Assert.IsTrue(Shipped.ShuffleOrder);
            var firsts = new HashSet<string>();
            var orders = new HashSet<string>();
            for (var seed = 0; seed < Seeds; seed++)
            {
                var dealt = Shipped.Deal(new System.Random(seed));
                var names = dealt.Select(sector => sector.Name).ToArray();
                Assert.That(names, Is.EquivalentTo(StoryOrder), $"seed {seed}");
                Assert.That(dealt.Select(sector => sector.Position), Is.EqualTo(new[] { 0, 1, 2 }), $"seed {seed}");
                firsts.Add(names[0]);
                orders.Add(string.Join(",", names));
            }
            Assert.That(firsts, Is.EquivalentTo(StoryOrder));
            Assert.AreEqual(6, orders.Count);
        }

        [Test]
        public void Deal_ShuffleOverrideFalse_OnTheShippedRun_FliesStoryOrder_AndLeavesTheRunAlone()
        {
            Assert.IsTrue(Shipped.ShuffleOrder, "test premise: the shipped run shuffles");
            for (var seed = 0; seed < Seeds; seed++)
            {
                var dealt = Shipped.Deal(new System.Random(seed), shuffleOrder: false);
                Assert.That(dealt.Select(sector => sector.Name), Is.EqualTo(StoryOrder), $"seed {seed}");
                Assert.That(dealt.Select(sector => sector.Position), Is.EqualTo(new[] { 0, 1, 2 }), $"seed {seed}");
            }

            Assert.IsTrue(Shipped.ShuffleOrder);
        }

        [Test]
        public void Deal_ShuffleOverrideTrue_OnAnUnshuffledRun_DealsEveryOrder_AndLeavesTheRunAlone()
        {
            var run = Run(Shipped.Sectors.ToArray());
            Assert.IsFalse(run.ShuffleOrder, "test premise: a scratch run does not shuffle");
            var orders = new HashSet<string>();
            for (var seed = 0; seed < Seeds; seed++)
            {
                var names = run.Deal(new System.Random(seed), shuffleOrder: true).Select(sector => sector.Name).ToArray();
                Assert.That(names, Is.EquivalentTo(StoryOrder), $"seed {seed}");
                orders.Add(string.Join(",", names));
            }

            Assert.AreEqual(6, orders.Count);
            Assert.IsFalse(run.ShuffleOrder);
        }

        [Test]
        public void Deal_GivesEachSectorALocaleFromItsOwnList_AndBothLocalesOfEachTurnUp()
        {
            var seen = Shipped.Sectors.ToDictionary(sector => sector.name, _ => new HashSet<LocaleSky>());
            for (var seed = 0; seed < Seeds; seed++)
                foreach (var dealt in Shipped.Deal(new System.Random(seed)))
                {
                    Assert.That(dealt.Layout.Locales, Has.Member(dealt.Locale), $"{dealt.Name} shows a locale of its own");
                    seen[dealt.Name].Add(dealt.Locale);
                }
            foreach (var sector in Shipped.Sectors)
            {
                Assert.That(sector.Locales.Count, Is.EqualTo(2), $"test premise: {sector.name} lists two locales");
                Assert.That(seen[sector.name], Is.EquivalentTo(sector.Locales), $"every locale of {sector.name} turns up");
            }
        }

        [TestCase("shoal", new[] { "ShoalSector", "BastionSector", "VeilSector" })]
        [TestCase("BASTION", new[] { "BastionSector", "ShoalSector", "VeilSector" })]
        [TestCase("veil", new[] { "VeilSector", "ShoalSector", "BastionSector" })]
        public void Deal_FirstFactionId_MovesThatSectorFirst_AndKeepsTheRestInWrittenOrder(string id, string[] order)
        {
            var run = Run(Shipped.Sectors.ToArray());
            for (var seed = 0; seed < 24; seed++)
            {
                var dealt = run.Deal(new System.Random(seed), id);
                Assert.That(dealt.Select(sector => sector.Name), Is.EqualTo(order));
                Assert.That(dealt.Select(sector => sector.Position), Is.EqualTo(new[] { 0, 1, 2 }));
            }
        }

        [TestCase("shoal", "ShoalSector")]
        [TestCase("BASTION", "BastionSector")]
        [TestCase("veil", "VeilSector")]
        public void Deal_FirstFactionId_WithShuffleOrderOn_PinsFirstSectorAndShufflesRest(string id, string pinned)
        {
            var tails = new HashSet<string>();
            for (var seed = 0; seed < Seeds; seed++)
            {
                var names = Shipped.Deal(new System.Random(seed), id).Select(sector => sector.Name).ToArray();
                Assert.AreEqual(pinned, names[0], $"seed {seed}");
                Assert.That(names, Is.EquivalentTo(StoryOrder), $"seed {seed}");
                tails.Add(names[1] + "," + names[2]);
            }
            Assert.AreEqual(2, tails.Count, id);
        }

        [Test]
        public void Deal_AnUnknownFactionId_ThrowsListingTheRunsFactionIds()
        {
            var ex = Assert.Throws<ArgumentException>(() => Shipped.Deal(new System.Random(1), "rust"));
            StringAssert.Contains("rust", ex.Message);
            foreach (var sector in Shipped.Sectors)
                StringAssert.Contains(sector.Faction.id, ex.Message);
        }

        [Test]
        public void InOrder_IsTheWrittenOrder_EachWithItsFirstLocale()
        {
            var dealt = Shipped.InOrder();
            Assert.That(dealt.Select(sector => sector.Name), Is.EqualTo(StoryOrder));
            for (var i = 0; i < dealt.Count; i++)
            {
                Assert.AreEqual(i, dealt[i].Position);
                Assert.AreSame(Shipped.Sectors[i], dealt[i].Layout);
                Assert.AreSame(Shipped.Sectors[i].Locales[0], dealt[i].Locale);
                Assert.AreSame(Shipped.Sectors[i].Faction, dealt[i].Faction);
            }
        }

        [Test]
        public void Deal_NeverAdvancesUnityRandom()
        {
            UnityEngine.Random.InitState(1234);
            var before = UnityEngine.Random.state;
            Shipped.Deal(new System.Random(7));
            Assert.That(UnityEngine.Random.state, Is.EqualTo(before), "the sim reads UnityEngine.Random; the deal must not");
        }

        [TestCase(0)]
        [TestCase(2)]
        public void Stage_VeilAnywhere_FliesVeilsOwnEncounterSettings(int position)
        {
            var veil = Shipped.Sectors.Single(sector => sector.name == "VeilSector");
            var dealt = SectorRun.Stage(veil, position, veil.Locales[0]);
            Assert.AreEqual(position, dealt.Position);

            var holder = Track(new GameObject("Load"));
            holder.SetActive(false);
            var loaded = Object.Instantiate(dealt.Layout, holder.transform);
            var authored = AssetDatabase.LoadAssetAtPath<Sector>(VeilPath);
            var shoal = Shipped.Sectors[0];
            var differs = false;
            foreach (var (part, fields) in EncounterFields)
            foreach (var field in fields)
            {
                var flown = Value(loaded, part, field);
                Assert.AreEqual(Value(authored, part, field), flown, $"{part.Name}.{field} at position {position + 1}");
                differs |= flown != Value(shoal, part, field);
            }
            Assert.IsTrue(differs, "test premise: Veil's settings differ from the first sector's");
        }

        [Test]
        public void Check_RefusesTwoSectorsSharingALocale()
        {
            var shoal = Shipped.Sectors[0];
            var copy = ScratchDeals.RunSector(trash, "CopySector");
            var ex = Assert.Throws<InvalidOperationException>(() => Run(shoal, copy).Check());
            StringAssert.Contains(shoal.Locales[0].name, ex.Message);
            StringAssert.Contains(shoal.name, ex.Message);
            StringAssert.Contains("CopySector", ex.Message);
        }

        [Test]
        public void Check_RefusesASectorListedTwice()
        {
            var shoal = Shipped.Sectors[0];
            var ex = Assert.Throws<InvalidOperationException>(() => Run(shoal, shoal).Check());
            StringAssert.Contains($"'{shoal.name}' twice", ex.Message);
        }

        [Test]
        public void Check_RefusesAnEmptyEntry()
        {
            var ex = Assert.Throws<InvalidOperationException>(() => Run(Shipped.Sectors[0], null).Check());
            StringAssert.Contains("empty entry at 2", ex.Message);
        }

        [Test]
        public void Check_RefusesMoreThanThreeSectors()
        {
            var sectors = Shipped.Sectors.Append(ScratchDeals.RunSector(trash, "FourthSector", locales: new[] { Locale("Fourth") }))
                .ToArray();
            var ex = Assert.Throws<InvalidOperationException>(() => Run(sectors).Check());
            StringAssert.Contains("4 sectors", ex.Message);
        }

        [Test]
        public void Check_RefusesASectorWithNoFaction()
        {
            var sector = ScratchDeals.RunSector(trash, "FactionlessSector", true);
            sector.SetIdentity(null, sector.StationDress);
            var ex = Assert.Throws<InvalidOperationException>(() => Run(sector).Check());
            StringAssert.Contains("'FactionlessSector'", ex.Message);
            StringAssert.Contains("no faction", ex.Message);
        }

        [Test]
        public void Check_RefusesASectorWithNoLocales()
        {
            var sector = ScratchDeals.RunSector(trash, "SkylessSector", locales: new LocaleSky[0]);
            var ex = Assert.Throws<InvalidOperationException>(() => Run(sector).Check());
            StringAssert.Contains("'SkylessSector'", ex.Message);
            StringAssert.Contains("no locales", ex.Message);
        }

        [Test]
        public void Check_RefusesAnEmptyLocaleEntry()
        {
            var sector = ScratchDeals.RunSector(trash, "HoleSector", locales: new[] { Locale("Hole"), null });
            var ex = Assert.Throws<InvalidOperationException>(() => Run(sector).Check());
            StringAssert.Contains("'HoleSector'", ex.Message);
            StringAssert.Contains("empty locale entry", ex.Message);
        }

        [Test]
        public void Check_RefusesALocaleListedTwiceBySector()
        {
            var locale = Locale("Twice");
            var sector = ScratchDeals.RunSector(trash, "EchoSector", locales: new[] { locale, locale });
            var ex = Assert.Throws<InvalidOperationException>(() => Run(sector).Check());
            StringAssert.Contains("'EchoSector'", ex.Message);
            StringAssert.Contains($"'{locale.name}' twice", ex.Message);
        }

        [Test]
        public void DealAndInOrder_CheckTheRunThemselves()
        {
            var shoal = Shipped.Sectors[0];
            var twice = Run(shoal, shoal);
            StringAssert.Contains($"'{shoal.name}' twice",
                Assert.Throws<InvalidOperationException>(() => twice.Deal(new System.Random(1))).Message);
            StringAssert.Contains($"'{shoal.name}' twice",
                Assert.Throws<InvalidOperationException>(() => twice.InOrder()).Message);

            var skyless = Run(ScratchDeals.RunSector(trash, "SkylessSector", locales: new LocaleSky[0]));
            StringAssert.Contains("SkylessSector", Assert.Throws<InvalidOperationException>(() => skyless.Deal(new System.Random(1))).Message);
            StringAssert.Contains("SkylessSector", Assert.Throws<InvalidOperationException>(() => skyless.InOrder()).Message);
        }

        [Test]
        public void Check_RefusesAMalformedElite_NamingTheSectorAndItsPosition()
        {
            var broken = Track(ScriptableObject.CreateInstance<EliteProfile>());
            broken.name = "BrokenElite";
            var sector = ScratchDeals.RunSector(trash, "BrokenEliteSector", locales: new[] { Locale("Broken") });
            using (var director = new SerializedObject(sector.Spawners.OfType<WaveDirector>().Single()))
            {
                director.FindProperty("eliteProfile").objectReferenceValue = broken;
                director.ApplyModifiedPropertiesWithoutUndo();
            }
            var run = Run(Shipped.Sectors[1], sector);

            var ex = Assert.Throws<InvalidOperationException>(() => run.Check());
            StringAssert.Contains("BrokenEliteSector", ex.Message);
            StringAssert.Contains("position 2", ex.Message);
            StringAssert.Contains("BrokenElite'", ex.Message);
        }

        [Test]
        public void Check_PassesTheShippedRun() => Assert.DoesNotThrow(() => Shipped.Check());

        // One line per serialized leaf, so two parts compare by value and object identity.
        private static string Value(Sector layout, Type part, string field)
        {
            var component = layout.Spawners.Cast<Component>().Concat(layout.Modules)
                .Single(candidate => candidate && part.IsInstanceOfType(candidate));
            using var serialized = new SerializedObject(component);
            var property = serialized.FindProperty(field);
            Assert.IsNotNull(property, $"{part.Name}.{field}");
            var lines = new List<string>();
            var end = property.GetEndProperty();
            var copy = property.Copy();
            var enter = true;
            do
            {
                lines.Add(copy.propertyType switch
                {
                    SerializedPropertyType.ObjectReference => $"{copy.propertyPath}={copy.objectReferenceValue}",
                    SerializedPropertyType.Float => $"{copy.propertyPath}={copy.doubleValue:R}",
                    SerializedPropertyType.Integer or SerializedPropertyType.ArraySize => $"{copy.propertyPath}={copy.longValue}",
                    SerializedPropertyType.Boolean => $"{copy.propertyPath}={copy.boolValue}",
                    _ => copy.propertyPath,
                });
            } while (copy.Next(enter) && !SerializedProperty.EqualContents(copy, end));
            return string.Join("\n", lines);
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
