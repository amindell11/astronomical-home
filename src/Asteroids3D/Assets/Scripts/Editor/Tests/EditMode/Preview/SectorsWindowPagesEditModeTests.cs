using System.Linq;
using Game;
using Game.Preview;
using Game.Preview.Fixtures;
using Game.Preview.Sectors;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Preview
{
    /// <summary>Every Sectors window page over the shipped run and fixtures binds properties that exist, by the names the window looks up, and answers its checks, uses and encounter fields without throwing; an edit rebuilds the pages only at the next pass.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class SectorsWindowPagesEditModeTests
    {
        [Test]
        public void EveryShippedPage_BindsItsPropertiesAndAnswersItsChecksAndUses()
        {
            var pages = SectorPages.Load();
            Assert.IsNotNull(pages, "the game host has a sector run");
            var fixtures = AssetDatabase.LoadAssetAtPath<PreviewFixtures>(PreviewHostBootstrap.FixturesPath);
            Assert.That(pages.List.Count(page => page.Kind == SectorPages.PageKind.RunSector), Is.EqualTo(3));
            Assert.That(pages.List.Count(page => page.Kind == SectorPages.PageKind.Fixture), Is.EqualTo(fixtures.Entries.Count));

            var host = AssetDatabase.LoadAssetAtPath<GameHost>(PreviewHostBootstrap.GameHostPath);
            using (var run = new SerializedObject(host.sessionProfile.run))
                Assert.IsNotNull(run.FindProperty(SectorRun.SectorsField), SectorRun.SectorsField);
            using var fixturesObject = new SerializedObject(fixtures);
            var fixtureList = fixturesObject.FindProperty(PreviewFixtures.FixturesField);
            Assert.IsNotNull(fixtureList, PreviewFixtures.FixturesField);

            foreach (var page in pages.List)
            {
                Assert.That(pages.Checks(page), Is.Empty, $"{page.Name}: the shipped data stages cleanly");
                Assert.DoesNotThrow(() => pages.Uses(page), page.Name);
                if (page.Kind == SectorPages.PageKind.RunSector)
                {
                    var sector = pages.RunSectorOf(page);
                    using (var root = new SerializedObject(sector))
                        foreach (var name in new[] { Sector.FactionField, Sector.LocalesField, Sector.StationDressField })
                            Assert.IsNotNull(root.FindProperty(name), $"{page.Name}.{name}");
                    var encounter = SectorPages.Encounter(sector);
                    Assert.That(encounter, Has.Count.EqualTo(12), $"{page.Name} carries every encounter part");
                    foreach (var field in encounter.Concat(SectorPages.Scenery(sector)))
                    {
                        using var part = new SerializedObject(field.Target);
                        Assert.IsNotNull(part.FindProperty(field.Field), $"{page.Name}: {field.Target.GetType().Name}.{field.Field}");
                        Assert.That(field.AuthoredIn, Is.EqualTo("TrialSector").Or.EqualTo(page.Name), $"{page.Name}.{field.Field}");
                        Assert.That(AssetDatabase.GetAssetPath(field.AuthoredPrefab), Does.EndWith($"/{field.AuthoredIn}.prefab"));
                    }
                    continue;
                }
                var fixture = fixtureList.GetArrayElementAtIndex(page.Index);
                foreach (var field in typeof(PreviewFixture).GetFields())
                    Assert.IsNotNull(fixture.FindPropertyRelative(field.Name), $"{page.Name}.{field.Name}");
                Assert.That(EditorGUI.GetPropertyHeight(fixture, GUIContent.none, true), Is.GreaterThan(0f), page.Name);
            }
        }

        [Test]
        public void EditingTheFaction_RebuildsPagesOnTheNextPass()
        {
            var window = ScriptableObject.CreateInstance<SectorsWindow>();
            Sector sector = null;
            Faction shipped = null;
            try
            {
                window.Refresh();
                var before = window.Pages;
                sector = before.RunSectorOf(window.PageAt(SectorPages.PageKind.RunSector, 0));
                shipped = sector.Faction;
                var other = before.RunSectorOf(window.PageAt(SectorPages.PageKind.RunSector, 1)).Faction;
                Assert.AreNotSame(shipped, other, "test premise: the first two sectors fly different factions");
                var serialized = window.EditorFor(sector);
                serialized.Update();
                serialized.FindProperty(Sector.FactionField).objectReferenceValue = other;

                Assert.DoesNotThrow(() => window.Apply(serialized), "the window applies the faction edit");
                Assert.That(window.Pages, Is.SameAs(before), "the pass that drew the edit keeps its pages");
                Assert.DoesNotThrow(() => window.PageAt(SectorPages.PageKind.RunSector, 1), "the current pass can still draw another page");

                window.Refresh();
                var after = window.Pages;
                Assert.That(after, Is.Not.SameAs(before), "the next pass rebuilds the pages");
                Assert.That(after.Uses(window.PageAt(SectorPages.PageKind.RunSector, 0)).Select(value => value.Target),
                    Has.Member(other), "the rebuilt pages show the faction the edit put in");
            }
            finally
            {
                if (sector)
                {
                    using var restore = new SerializedObject(sector);
                    restore.FindProperty(Sector.FactionField).objectReferenceValue = shipped;
                    restore.ApplyModifiedPropertiesWithoutUndo();
                }
                Object.DestroyImmediate(window);
            }
        }
    }
}
