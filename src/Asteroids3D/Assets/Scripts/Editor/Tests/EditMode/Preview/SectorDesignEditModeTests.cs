using Asteroids.Fields.Core;
using Game.Preview.Sectors;
using NUnit.Framework;
using Substrate.Sectors.Elements;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Preview
{
    [TestFixture]
    [Category("Sectors")]
    public sealed class SectorDesignEditModeTests
    {
        [Test]
        public void DuplicatingEditablePathPreservesItsShapeAndUndoRemovesOnlyTheCopy()
        {
            var owner = new GameObject(nameof(SectorDesignEditModeTests));
            try
            {
                var spawner = owner.AddComponent<AsteroidFieldSpawner>();
                using var serialized = new SerializedObject(spawner);
                var shapes = serialized.FindProperty(AsteroidFieldSpawner.GeographyField);
                var start = new Vector2(10f, -5f);
                var originalIndex = SectorDesignShapes.Add(shapes, FieldShapeKind.Path, start);
                var original = shapes.GetArrayElementAtIndex(originalIndex);
                SectorDesignShapes.AddVertex(original, start + Vector2.up * 30f);
                SectorDesignShapes.Radius(original).floatValue = 9f;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Undo.IncrementCurrentGroup();
                var duplicateIndex = SectorDesignShapes.Duplicate(shapes, originalIndex);
                serialized.ApplyModifiedProperties();
                Undo.FlushUndoRecordObjects();
                serialized.Update();

                var copy = shapes.GetArrayElementAtIndex(duplicateIndex);
                Assert.That(SectorDesignShapes.Name(copy).stringValue, Is.EqualTo("Path copy"));
                Assert.That(SectorDesignShapes.Kind(copy), Is.EqualTo(FieldShapeKind.Path));
                Assert.That(SectorDesignShapes.Radius(copy).floatValue, Is.EqualTo(9f));
                Assert.That(SectorDesignShapes.Points(copy).arraySize, Is.EqualTo(3));
                Assert.That(SectorDesignShapes.Points(copy).GetArrayElementAtIndex(2).vector2Value,
                    Is.EqualTo(start + Vector2.up * 30f + new Vector2(4f, 4f)));

                Undo.PerformUndo();
                serialized.Update();
                Assert.That(shapes.arraySize, Is.EqualTo(1));
                var points = SectorDesignShapes.Points(shapes.GetArrayElementAtIndex(originalIndex));
                Assert.That(points.GetArrayElementAtIndex(0).vector2Value, Is.EqualTo(start));
                Assert.That(points.GetArrayElementAtIndex(2).vector2Value, Is.EqualTo(start + Vector2.up * 30f));
            }
            finally
            {
                Object.DestroyImmediate(owner);
            }
        }

        [Test]
        public void PreviewWindowCapsLargeRequestsWithoutMovingItsCenter()
        {
            var requested = new RectInt(-72, 23, 128, 18);
            var actual = SectorDesignRockPreview.BoundCells(requested);
            Assert.That(actual, Is.EqualTo(new RectInt(-56, 23, 96, 18)));
            Assert.That(actual.center, Is.EqualTo(requested.center));
        }
    }
}
