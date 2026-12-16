using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Asteroids
{
    /// <summary>
    /// Recentres each asteroid model on its volume centroid at import, so the visual mesh, the physics
    /// centre of mass and the AI obstacle circle agree as the rock tumbles. The source FBXs carry
    /// origins up to ~20% of their radius off centre.
    /// </summary>
    public class AsteroidPivotPostprocessor : AssetPostprocessor
    {
        private const string ModelsFolder = "Assets/Visuals/Environment/Asteroids/Shapes/Models/";

        private void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(ModelsFolder)) return;

            var meshes = root.GetComponentsInChildren<MeshFilter>(true).Select(filter => filter.sharedMesh)
                .Concat(root.GetComponentsInChildren<MeshCollider>(true).Select(collider => collider.sharedMesh))
                .Where(mesh => mesh).Distinct().ToList();
            if (meshes.Count == 0) return;

            // LOD0 anchors the whole model, so its LODs and colliders stay registered to one another.
            var primary = meshes.OrderByDescending(mesh => mesh.vertexCount).First();

            if (!AsteroidMeshVolume.TryCompute(primary, out _, out Vector3 centroid))
            {
                Debug.LogWarning(
                    $"[AsteroidPivot] {root.name}: primary mesh '{primary.name}' has degenerate " +
                    $"volume (|sumVol| < {AsteroidMeshVolume.MinVolume}); left un-recentred.");
                return;
            }

            if (centroid == Vector3.zero) return;

            foreach (var mesh in meshes)
            {
                var verts = mesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                    verts[i] -= centroid;
                mesh.vertices = verts;
                mesh.RecalculateBounds();
            }

            Debug.Log($"[AsteroidPivot] {root.name}: recentered by {centroid.ToString("F5")} " +
                      $"(primary '{primary.name}', {meshes.Count} mesh(es))");
        }
    }
}
