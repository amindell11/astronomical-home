using System;
using System.Collections.Generic;
using System.Linq;
using Game.Preview.Sectors;
using Game.Preview.Fixtures;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sessions;
using Tests.EditMode.Sectors;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Preview
{
    [TestFixture]
    [Category("Sectors")]
    public class SectorPagesEditModeTests
    {
        private readonly List<Object> trash = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in trash)
                if (item) Object.DestroyImmediate(item);
            trash.Clear();
        }

        [Test]
        public void UsedBy_NamesTheSectorsAndFixturesThatReferenceAValue()
        {
            var run = ScratchDeals.ShippedRun();
            var shoal = run.Sectors[0];
            var boss = Layout("Boss");
            boss.SetIdentity(shoal.Faction);
            var arena = Layout("Arena");
            arena.SetIdentity(run.Sectors[1].Faction);
            var fixtures = new[]
            {
                new PreviewFixture { layout = boss, locale = shoal.Locales[0] },
                new PreviewFixture { layout = arena, locale = shoal.Locales[0] },
            };
            var pages = new SectorPages(run, fixtures, Array.Empty<Sector>());

            var faction = pages.Uses(pages.List[0]).Single(value => value.Target == shoal.Faction);
            Assert.AreEqual("ShoalSector, Boss", faction.UsedBy);
        }

        [Test]
        public void Checks_ShowABadPartOnItsSectorsPage_AndABadRunOnEveryPage()
        {
            var sector = ScratchDeals.RunSector(trash, "BadSector");
            using (var director = new SerializedObject(sector.Spawners.OfType<WaveDirector>().Single()))
            {
                var phase = director.FindProperty("phases").GetArrayElementAtIndex(0);
                phase.FindPropertyRelative(nameof(SectorPhase.fewestMinions)).intValue = 2;
                phase.FindPropertyRelative(nameof(SectorPhase.mostMinions)).intValue = 0;
                director.ApplyModifiedPropertiesWithoutUndo();
            }
            var run = Track(SectorRun.Create(sector));
            var thrown = Assert.Throws<InvalidOperationException>(() => SectorRun.Stage(sector, 0, sector.Locales[0]));
            StringAssert.Contains(thrown.Message, Assert.Throws<InvalidOperationException>(() => run.InOrder()).Message,
                "the headless deal refuses the run with the same reason");
            var pages = new SectorPages(run, Array.Empty<PreviewFixture>(), Array.Empty<Sector>());

            Assert.That(pages.Checks(pages.List.Single(page => page.Name == "BadSector")),
                Is.EqualTo(new[] { $"At position 1: {thrown.Message}" }));

            var twice = Track(SectorRun.Create(sector, sector));
            var failure = Assert.Throws<InvalidOperationException>(() => twice.Check()).Message;
            pages = new SectorPages(twice, Array.Empty<PreviewFixture>(), Array.Empty<Sector>());
            foreach (var page in pages.List)
                Assert.That(pages.Checks(page), Is.EqualTo(new[] { failure }), page.Name);
        }

        [Test]
        public void Encounter_NamesTheVariantThatOverridesAValue_ElseItsBase()
        {
            var folder = AssetDatabase.GUIDToAssetPath(
                AssetDatabase.CreateFolder("Assets", "SectorPagesTest-" + Guid.NewGuid().ToString("N")));
            try
            {
                var scratch = Layout("Scratch");
                scratch.SetManifest(Array.Empty<AdoptedShip>(),
                    new SectorSpawner[] { scratch.gameObject.AddComponent<SectorHunt>() }, Array.Empty<SectorModule>());
                var original = PrefabUtility.SaveAsPrefabAsset(scratch.gameObject, $"{folder}/Original.prefab");
                var instance = Track((GameObject)PrefabUtility.InstantiatePrefab(original));
                using (var hunt = new SerializedObject(instance.GetComponent<SectorHunt>()))
                {
                    hunt.FindProperty("searchSeconds").floatValue += 1f;
                    hunt.ApplyModifiedPropertiesWithoutUndo();
                }
                var variant = PrefabUtility.SaveAsPrefabAsset(instance, $"{folder}/Variant.prefab");

                var authoredIn = SectorPages.Encounter(variant.GetComponent<Sector>())
                    .ToDictionary(field => field.Field, field => field.AuthoredIn);

                Assert.AreEqual("Variant", authoredIn["searchSeconds"], "the variant overrides this value");
                Assert.AreEqual("Original", authoredIn["patrols"], "the variant leaves this value to its base");
            }
            finally
            {
                AssetDatabase.DeleteAsset(folder);
            }
        }

        private Sector Layout(string name)
        {
            var root = Track(new GameObject(name));
            root.SetActive(false);
            return root.AddComponent<Sector>();
        }

        private T Track<T>(T item) where T : Object
        {
            trash.Add(item);
            return item;
        }
    }
}
