using System.Linq;
using Game;
using Game.Preview;
using Game.Preview.Fixtures;
using Game.Preview.Sectors;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Preview
{
    /// <summary>Every Sectors window page over the shipped run, pacing and fixtures binds properties that exist, by the names the window looks up, and answers its checks and uses without throwing; an edit rebuilds the pages only at the next pass.</summary>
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
            Assert.That(pages.List.Count(page => page.Kind == SectorPages.PageKind.Pacing), Is.EqualTo(3));
            Assert.That(pages.List.Count(page => page.Kind == SectorPages.PageKind.Fixture), Is.EqualTo(fixtures.Entries.Count));

            var host = AssetDatabase.LoadAssetAtPath<GameHost>(PreviewHostBootstrap.GameHostPath);
            using (var run = new SerializedObject(host.sessionProfile.run))
                Assert.IsNotNull(run.FindProperty(SectorRun.SectorsField), SectorRun.SectorsField);
            using var fixturesObject = new SerializedObject(fixtures);
            var fixtureList = fixturesObject.FindProperty(PreviewFixtures.FixturesField);
            Assert.IsNotNull(fixtureList, PreviewFixtures.FixturesField);

            foreach (var page in pages.List)
            {
                Assert.That(pages.Checks(page), Is.Empty, $"{page.Name}: the shipped data deals cleanly");
                Assert.DoesNotThrow(() => pages.Uses(page), page.Name);
                switch (page.Kind)
                {
                    case SectorPages.PageKind.RunSector:
                        using (var sector = new SerializedObject(pages.RunSectorOf(page)))
                            foreach (var name in RunSector.PacingFields.Append(RunSector.LocalesField))
                                Assert.IsNotNull(sector.FindProperty(name), $"{page.Name}.{name}");
                        using (var root = new SerializedObject(pages.RunSectorOf(page).Layout))
                            foreach (var name in new[] { Sector.FactionField, Sector.StationDressField })
                                Assert.IsNotNull(root.FindProperty(name), $"{page.Name}.{name}");
                        break;
                    case SectorPages.PageKind.Pacing:
                        StringAssert.StartsWith("Used by ", pages.PacingUsers(page));
                        using (var pacing = new SerializedObject(pages.PacingOf(page)))
                        {
                            var block = pacing.FindProperty(nameof(SectorPacing.block));
                            Assert.IsNotNull(block, page.Name);
                            foreach (var field in typeof(PacingBlock).GetFields())
                                Assert.IsNotNull(block.FindPropertyRelative(field.Name), $"{page.Name}.{field.Name}");
                        }
                        break;
                    default:
                        var fixture = fixtureList.GetArrayElementAtIndex(page.Index);
                        foreach (var field in typeof(PreviewFixture).GetFields())
                            Assert.IsNotNull(fixture.FindPropertyRelative(field.Name), $"{page.Name}.{field.Name}");
                        Assert.That(EditorGUI.GetPropertyHeight(fixture, GUIContent.none, true), Is.GreaterThan(0f),
                            $"{page.Name} draws through its fixture drawer");
                        break;
                }
            }
        }

        [Test]
        public void EditingATopStripField_RebuildsThePagesAtTheNextPass_NotMidDraw()
        {
            var window = ScriptableObject.CreateInstance<SectorsWindow>();
            RunSector sector = null;
            SectorPacing shipped = null;
            try
            {
                window.Refresh();
                var before = window.Pages;
                sector = before.RunSectorOf(window.PageAt(SectorPages.PageKind.RunSector, 0));
                shipped = sector.PacingAt(0);
                var third = sector.PacingAt(2);
                Assert.That(FirstPacing(before), Is.SameAs(shipped), "test premise: the first pacing page is position 1's");
                var serialized = window.EditorFor(sector);
                serialized.Update();
                serialized.FindProperty(RunSector.PacingFields[0]).objectReferenceValue = third;

                Assert.DoesNotThrow(() => window.Apply(serialized), "the strip applies its column's edit");
                Assert.That(window.Pages, Is.SameAs(before), "the pass that drew the edit keeps its pages");
                Assert.DoesNotThrow(() => window.PageAt(SectorPages.PageKind.RunSector, 1), "the next column still draws");

                window.Refresh();
                var after = window.Pages;
                Assert.That(after, Is.Not.SameAs(before), "the next pass rebuilds the pages");
                Assert.That(FirstPacing(after), Is.SameAs(third), "the rebuilt pages lead with the pacing the edit put in");
            }
            finally
            {
                if (sector)
                {
                    using var restore = new SerializedObject(sector);
                    restore.FindProperty(RunSector.PacingFields[0]).objectReferenceValue = shipped;
                    restore.ApplyModifiedPropertiesWithoutUndo();
                }
                Object.DestroyImmediate(window);
            }
        }

        private static SectorPacing FirstPacing(SectorPages pages) =>
            pages.PacingOf(pages.List.First(page => page.Kind == SectorPages.PageKind.Pacing));
    }
}
