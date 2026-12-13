using System.Linq;
using Asteroids;
using Asteroids.Visual;
using Game.Preview.Sectors;
using NUnit.Framework;
using Substrate;
using Substrate.Sectors;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Preview
{
    [TestFixture]
    [Category("Sectors")]
    public sealed class TerrainAuthoringEditModeTests
    {
        [Test]
        public void OneStrokeCreatesSelectableRocksInSectorSpaceAndUndoesOnlyThatStroke()
        {
            const string formation = "Authoring Test Formation";
            var run = AssetDatabase.LoadAssetAtPath<SectorRun>("Assets/Settings/Game/SurvivalTrialRun.asset");
            var asset = run.Sectors.First(sector => sector.Faction.id == "veil");
            var root = Object.Instantiate(asset.gameObject);
            root.transform.SetLocalPositionAndRotation(new Vector3(31f, -17f, 0f), Quaternion.Euler(0f, 0f, 30f));

            try
            {
                var sector = root.GetComponent<Sector>();
                var selectedPoint = new Vector2(6f, 11f);
                var selected = TerrainAuthoring.Place(sector, formation, 0, selectedPoint, 2f, 12f, RockMotion.Stationary);
                var parent = selected.transform.parent;
                Assert.That(parent.name, Is.EqualTo(formation));
                Assert.That(parent.parent.name, Is.EqualTo("Terrain"));
                Assert.That(parent.parent.parent, Is.EqualTo(sector.transform));
                Assert.That(Vector3.Distance(selected.transform.position, root.transform.TransformPoint(selectedPoint)),
                    Is.LessThan(0.001f));
                Assert.That(Quaternion.Angle(selected.transform.rotation, root.transform.rotation * Quaternion.Euler(0, 0, 12)),
                    Is.LessThan(0.01f));
                Assert.That(Vector3.Distance(selected.transform.localScale, Vector3.one * 2f), Is.LessThan(0.001f));
                Assert.That(selected.GetComponent<PlacedRock>().motion, Is.EqualTo(RockMotion.Stationary));
                Assert.That(selected.GetComponent<Rigidbody>(), Is.Null);
                Assert.That(selected.GetComponentInChildren<MeshRenderer>(), Is.Not.Null);

                var settings = TerrainAuthoring.Rocks(sector);
                var prefab = settings.asteroidPrefab.GetComponent<DrawnAsteroidAppearance>();
                using var serialized = new SerializedObject(prefab);
                var shape = serialized.FindProperty("shapes").GetArrayElementAtIndex(0);
                Assert.That(selected.GetComponent<MeshRenderer>().sharedMaterial,
                    Is.EqualTo(shape.FindPropertyRelative("paint").objectReferenceValue));
                Assert.That(selected.GetComponentsInChildren<MeshFilter>().Select(filter => filter.sharedMesh),
                    Does.Contain(shape.FindPropertyRelative("drawing").objectReferenceValue));
                Assert.That(selected.GetComponentsInChildren<MeshFilter>().Select(filter => filter.sharedMesh),
                    Does.Contain(shape.FindPropertyRelative("contour").objectReferenceValue));

                Undo.IncrementCurrentGroup();
                var stroke = Undo.GetCurrentGroup();
                var fixedRock = TerrainAuthoring.Place(sector, formation, 0, new Vector2(20f, -2f), 1f, 0f, RockMotion.Fixed);
                var looseRock = TerrainAuthoring.Place(sector, formation, 0, new Vector2(-20f, -3f), 1f, 0f, RockMotion.Loose);
                Undo.CollapseUndoOperations(stroke);

                Assert.That(fixedRock.layer, Is.EqualTo(LayerIds.Asteroid));
                Assert.That(fixedRock.GetComponent<FixedCover>(), Is.Not.Null);
                Assert.That(fixedRock.GetComponent<Rigidbody>().isKinematic, Is.True);
                var collider = fixedRock.GetComponent<MeshCollider>();
                Assert.That(collider.isTrigger, Is.False);
                Assert.That(collider.convex, Is.True);
                Assert.That(collider.sharedMesh, Is.EqualTo(settings.meshInfos[0].colliderMesh));
                Assert.That(looseRock.GetComponent<PlacedRock>().motion, Is.EqualTo(RockMotion.Loose));

                Undo.PerformUndo();
                Assert.That(parent.childCount, Is.EqualTo(1));
                Assert.That(parent.GetChild(0).gameObject, Is.EqualTo(selected));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
