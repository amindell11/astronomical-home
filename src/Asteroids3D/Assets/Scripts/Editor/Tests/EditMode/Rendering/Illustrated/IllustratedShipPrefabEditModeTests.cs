using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ships.Loadout;
using Ships.Presentation;
using Ships.Visuals;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Rendering.Illustrated
{
    /// <summary>Drawing rules over every chassis; ShipAnatomyEditModeTests holds the rig and contour rules.</summary>
    [Category("Ships")]
    public sealed class IllustratedShipPrefabEditModeTests
    {
        private static IEnumerable<TestCaseData> RiggedChassis()
        {
            foreach (var chassis in AssetDatabase.LoadAssetAtPath<ItemCatalog>(ItemCatalog.AssetPath).Chassis)
                if (chassis.GetComponentInChildren<ShipVisualRig>(true))
                    yield return new TestCaseData(AssetDatabase.GetAssetPath(chassis)).SetName($"{{m}}({chassis.name})");
        }

        [TestCaseSource(nameof(RiggedChassis))]
        public void Chassis_CanFlashWhenHit(string path)
        {
            var ship = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(ship.GetComponentInChildren<HullVisuals>(true).enabled, Is.True);
        }

        [TestCaseSource(nameof(RiggedChassis))]
        public void ShipColliderBounds_SpanTheDrawnHullLengthInsideItsWidth(string path)
        {
            var ship = AssetDatabase.LoadAssetAtPath<GameObject>(path).transform;
            var collider = VertexBounds(ship, ship.GetComponentsInChildren<MeshCollider>(true)
                .Where(c => c.enabled && !c.isTrigger && c.sharedMesh).Select(c => (c.sharedMesh, c.transform)));
            var hull = VertexBounds(ship, ship.GetComponentInChildren<ShipVisualRig>(true).Silhouette
                .Select(surface => (surface.GetComponent<MeshFilter>().sharedMesh, surface.transform)));
            // Thin spikes and tails may be trimmed from the width; nose and tail must still match.
            var tolerance = .01f * hull.size.y + .002f;
            var context = $"{ship.name}: collider {collider}, drawn hull {hull}.";
            Assert.That(collider.min.x, Is.GreaterThanOrEqualTo(hull.min.x - tolerance), context);
            Assert.That(collider.max.x, Is.LessThanOrEqualTo(hull.max.x + tolerance), context);
            Assert.That(collider.min.y, Is.EqualTo(hull.min.y).Within(tolerance), context);
            Assert.That(collider.max.y, Is.EqualTo(hull.max.y).Within(tolerance), context);
        }

        // The projection is copied by hand from the glass mesh, so a re-export can leave it stale.
        [Test]
        public void EveryCanopy_ProjectsItsReflectionAcrossExactlyItsOwnGlass()
        {
            var checkedGlass = 0;
            foreach (var renderer in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Ships", "Assets/Visuals/Ships" })
                         .Select(AssetDatabase.GUIDToAssetPath)
                         .SelectMany(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MeshRenderer>(true)))
            {
                var materials = renderer.sharedMaterials;
                for (var slot = 0; slot < materials.Length; slot++)
                {
                    if (!materials[slot] || materials[slot].shader.name != "Astronomical/Drawn/Canopy") continue;
                    checkedGlass++;
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    var vertices = mesh.vertices;
                    var triangles = mesh.GetTriangles(slot);
                    var bounds = new Bounds(vertices[triangles[0]], Vector3.zero);
                    foreach (var vertex in triangles) bounds.Encapsulate(vertices[vertex]);
                    var projection = materials[slot].GetVector("_ReflectionBounds");
                    var context = $"{renderer.transform.root.name}/{renderer.name}";
                    Assert.That((bounds.center.x - projection.x) * projection.z, Is.EqualTo(0).Within(.001f), context);
                    Assert.That((bounds.center.y - projection.y) * projection.w, Is.EqualTo(0).Within(.001f), context);
                    // A negative inverse width mirrors the art for meshes exported facing the other way.
                    Assert.That(Mathf.Abs(bounds.size.x * projection.z), Is.EqualTo(1).Within(.001f), context);
                    Assert.That(bounds.size.y * projection.w, Is.EqualTo(1).Within(.001f), context);
                }
            }
            Assert.That(checkedGlass, Is.Positive);
        }

        private static Bounds VertexBounds(Transform ship, IEnumerable<(Mesh mesh, Transform transform)> parts)
        {
            Bounds? bounds = null;
            foreach (var (mesh, transform) in parts)
            {
                using var meshData = MeshUtility.AcquireReadOnlyMeshData(mesh);
                using var vertices = new NativeArray<Vector3>(meshData[0].vertexCount, Allocator.Temp);
                meshData[0].GetVertices(vertices);
                var matrix = ship.worldToLocalMatrix * transform.localToWorldMatrix;
                foreach (var vertex in vertices)
                {
                    var point = matrix.MultiplyPoint3x4(vertex);
                    var grown = bounds ?? new Bounds(point, Vector3.zero);
                    grown.Encapsulate(point);
                    bounds = grown;
                }
            }
            return bounds.Value;
        }
    }
}
