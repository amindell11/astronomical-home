using System.Linq;
using Asteroids.Spawning;
using Asteroids.Visual;
using NUnit.Framework;
using Tests.EditMode.Rendering.Locales;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Utils;

namespace Tests.EditMode.Rendering.Illustrated
{
    [Category("Presentation")]
    public sealed class IllustratedSceneWiringEditModeTests
    {
        // Contours write no depth, so only their queue keeps a sky layer from painting over them.
        [Test]
        public void EveryContour_DrawsAfterEveryLocaleLayer_AndBeforeExplosions()
        {
            var lastSkyLayer = LocaleSkyWiringEditModeTests.LocalePrefabPaths()
                .SelectMany(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Renderer>(true))
                .Max(layer => layer.sharedMaterial.renderQueue);
            var contours = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Visuals/Contours" })
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();
            Assert.That(contours, Is.Not.Empty);
            foreach (var path in contours)
            {
                var contour = AssetDatabase.LoadAssetAtPath<Material>(path);
                Assert.That(contour.renderQueue, Is.GreaterThan(lastSkyLayer), $"A locale layer paints over {path}.");
                // Breakup ink outlines the pieces inside their own explosion.
                if (!path.Contains("/Breakup/"))
                    Assert.That(contour.renderQueue, Is.LessThan((int)RenderQueue.Transparent), $"{path} draws over explosions.");
            }
        }

        private static string[] RockSettings() =>
            AssetDatabase.FindAssets("t:AsteroidSpawnSettings").Select(AssetDatabase.GUIDToAssetPath).ToArray();

        [TestCaseSource(nameof(RockSettings))]
        public void EveryRock_CarriesAnExplosion(string path)
        {
            var rock = AssetDatabase.GetAssetPath(AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(path).asteroidPrefab);
            Assert.That(AssetDatabase.GetDependencies(rock, false).Any(part => AssetDatabase.LoadAssetAtPath<PooledVFX>(part)),
                Is.True, $"{rock} vanishes without an explosion.");
        }

        [TestCaseSource(nameof(RockSettings))]
        public void SavedDrawnSurfaces_PreserveEachSpawnShapeSilhouette(string path)
        {
            var settings = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(path);
            var shapes = new SerializedObject(settings.asteroidPrefab.GetComponent<DrawnAsteroidAppearance>())
                .FindProperty("shapes");
            Assert.That(shapes.arraySize, Is.EqualTo(settings.meshInfos.Length));
            for (var i = 0; i < settings.meshInfos.Length; i++)
            {
                var surface = (Mesh)shapes.GetArrayElementAtIndex(i).FindPropertyRelative("surface").objectReferenceValue;
                var solid = settings.meshInfos[i].colliderMesh;
                var drawnPoints = Points(surface);
                var solidPoints = Points(solid);
                var allowed = solid.bounds.size.magnitude * .09f;
                for (var x = -1; x <= 1; x++)
                for (var y = -1; y <= 1; y++)
                for (var z = -1; z <= 1; z++)
                {
                    var direction = new Vector3(x, y, z).normalized;
                    Assert.That(Reach(drawnPoints, direction), Is.EqualTo(Reach(solidPoints, direction)).Within(allowed),
                        $"Shape {i + 1} draws {surface.name} but is hit as {solid.name}; they differ toward {direction}.");
                }
            }
        }

        private static float Reach(Vector3[] points, Vector3 direction) => points.Max(point => Vector3.Dot(point, direction));

        private static Vector3[] Points(Mesh mesh)
        {
            using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var vertices = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
            data[0].GetVertices(vertices);
            return vertices.ToArray();
        }
    }
}
