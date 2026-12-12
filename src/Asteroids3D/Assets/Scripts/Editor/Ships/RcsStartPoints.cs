using System.Collections.Generic;
using System.Linq;
using Ships.Visuals;
using UnityEditor;
using UnityEngine;

namespace Ships
{
    /// <summary>
    /// Bakes where each roll jet starts: the depth down its axis at which it leaves the ship's
    /// visible hull, measured against the hull slot's render meshes in the prefab's authored pose.
    /// Runtime never reads meshes; a hull change is caught by the staleness test and fixed by
    /// rerunning the menu item.
    /// </summary>
    public static class RcsStartPoints
    {
        public const string MenuPath = "Tools/Ships/Rebake RCS start points";
        public const float Tolerance = 1e-3f;
        private const float Probe = 3f;

        [MenuItem(MenuPath)]
        public static void RebakeAll()
        {
            var baked = 0;
            foreach (var path in PrefabPaths())
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var changed = false;
                    foreach (var thrusters in root.GetComponentsInChildren<ThrusterVisuals>(true))
                        changed |= Bake(thrusters);
                    if (!changed) continue;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    baked++;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            Debug.Log($"Rebaked RCS start points on {baked} prefab(s).");
        }

        // Ship prefabs only, so a scene prefab nesting a ship never re-measures it in its own frame.
        // Bases before their variants, so a variant overrides only what differs from its base.
        public static IEnumerable<string> PrefabPaths() =>
            AssetDatabase.FindAssets("t:Prefab")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path =>
                {
                    var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    return root.GetComponent<Ship>() && root.GetComponentInChildren<ThrusterVisuals>(true);
                })
                .OrderBy(path => AssetDatabase.GetDependencies(path, true).Count(d => d.EndsWith(".prefab")))
                .ThenBy(path => path);

        /// <summary>Each socket's baked start depth beside the depth its hull gives now.</summary>
        public static IEnumerable<(string socket, float baked, float hull)> Compare(ThrusterVisuals thrusters)
        {
            using var serialized = new SerializedObject(thrusters);
            var sockets = serialized.FindProperty("rcsSockets");
            var fits = serialized.FindProperty("rcsFits");
            for (var i = 0; i < sockets.arraySize; i++)
            {
                var socket = (Transform)sockets.GetArrayElementAtIndex(i).objectReferenceValue;
                var baked = i < fits.arraySize ? fits.GetArrayElementAtIndex(i).FindPropertyRelative("startDepth").floatValue : float.NaN;
                yield return (socket.name, baked, StartDepth(thrusters, socket));
            }
        }

        private static bool Bake(ThrusterVisuals thrusters)
        {
            using var serialized = new SerializedObject(thrusters);
            var sockets = serialized.FindProperty("rcsSockets");
            var fits = serialized.FindProperty("rcsFits");
            if (fits.arraySize != sockets.arraySize) fits.arraySize = sockets.arraySize;
            for (var i = 0; i < sockets.arraySize; i++)
            {
                var depth = fits.GetArrayElementAtIndex(i).FindPropertyRelative("startDepth");
                var fresh = StartDepth(thrusters, (Transform)sockets.GetArrayElementAtIndex(i).objectReferenceValue);
                if (Mathf.Abs(depth.floatValue - fresh) > Tolerance) depth.floatValue = fresh;
            }
            return serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // The farthest point within the probe where the socket's jet axis crosses a hull render triangle.
        private static float StartDepth(ThrusterVisuals thrusters, Transform socket)
        {
            var root = thrusters.transform.root;
            if (!ThrusterVisuals.FiresAcrossThePlane(root.InverseTransformDirection(socket.up).normalized)) return 0f;
            // The thruster rig's sibling hull slot carries the painted geometry.
            var hull = thrusters.transform.parent.Find("Hull");
            var origin = socket.position;
            var axis = -socket.up.normalized;
            var depth = 0f;
            foreach (var filter in hull.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!renderer || !renderer.enabled || !filter.sharedMesh) continue;
                var mesh = filter.sharedMesh;
                var vertices = mesh.vertices;
                var triangles = mesh.triangles;
                var toWorld = filter.transform.localToWorldMatrix;
                for (var t = 0; t < triangles.Length; t += 3)
                {
                    var hit = Cross(origin, axis,
                        toWorld.MultiplyPoint3x4(vertices[triangles[t]]),
                        toWorld.MultiplyPoint3x4(vertices[triangles[t + 1]]),
                        toWorld.MultiplyPoint3x4(vertices[triangles[t + 2]]));
                    if (hit > 0f && hit <= Probe) depth = Mathf.Max(depth, hit);
                }
            }
            return depth;
        }

        // Möller–Trumbore, two-sided; distance along the ray, or NaN for a miss.
        private static float Cross(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c)
        {
            var ab = b - a;
            var ac = c - a;
            var p = Vector3.Cross(direction, ac);
            var det = Vector3.Dot(ab, p);
            if (Mathf.Abs(det) < 1e-12f) return float.NaN;
            var inverse = 1f / det;
            var s = origin - a;
            var u = Vector3.Dot(s, p) * inverse;
            if (u < 0f || u > 1f) return float.NaN;
            var q = Vector3.Cross(s, ab);
            var v = Vector3.Dot(direction, q) * inverse;
            if (v < 0f || u + v > 1f) return float.NaN;
            return Vector3.Dot(ac, q) * inverse;
        }
    }
}
