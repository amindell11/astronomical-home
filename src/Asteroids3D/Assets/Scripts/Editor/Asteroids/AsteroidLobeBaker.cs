using System;
using System.Collections.Generic;
using Asteroids.Spawning;
using UnityEngine;

namespace Asteroids
{
    /// <summary>
    /// Bakes a small set of covering spheres ("lobes") along a mesh's principal axis — the asteroid
    /// shape the MPC consumes via <c>SolverBuffers.ConvertObstacles</c>. The runtime reads the result
    /// from <c>MeshInfo.cachedLobes</c> and never bakes. The same mesh always gives the same lobes.
    /// </summary>
    public static class AsteroidLobeBaker
    {
        private const float TwoLobeAspect = 1.3f;
        private const float ThreeLobeAspect = 2.5f;
        private const int LloydIterations = 5;

        /// <summary>Returns 1..3 lobes. <paramref name="aspect"/> is the ratio of the two largest principal extents.</summary>
        public static AsteroidSpawnSettings.MeshInfo.LobeSphere[] Bake(Mesh mesh, out float aspect)
        {
            var verts = mesh.vertices;
            ComputePrincipalExtents(mesh, verts, out Vector3 principalAxis, out float e1, out float e2);
            aspect = e2 > 1e-8f ? e1 / e2 : 1f;

            // Import pivots the mesh on its centroid, so one sphere sits at the origin.
            if (aspect < TwoLobeAspect)
                return new[] { new AsteroidSpawnSettings.MeshInfo.LobeSphere { radius = MeanVertexRadius(mesh) } };
            return KMeansLobes(verts, principalAxis, aspect < ThreeLobeAspect ? 2 : 3);
        }

        /// <summary>Mean vertex distance from the origin. Tighter than the circumscribed radius, so protrusions may clip.</summary>
        public static float MeanVertexRadius(Mesh mesh)
        {
            var vertices = mesh.vertices;
            if (vertices.Length == 0) return mesh.bounds.extents.magnitude;

            var sum = 0f;
            for (var i = 0; i < vertices.Length; i++)
                sum += vertices[i].magnitude;
            return sum / vertices.Length;
        }

        // Principal axes of the area-weighted triangle centroids, ranked by the vertices' reach along them.
        private static void ComputePrincipalExtents(
            Mesh mesh, Vector3[] verts, out Vector3 principalAxis, out float e1, out float e2)
        {
            principalAxis = Vector3.right;
            e1 = e2 = 0f;

            var tris = mesh.triangles;
            double totalArea = 0.0, wcx = 0, wcy = 0, wcz = 0;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = verts[tris[t]], b = verts[tris[t + 1]], c = verts[tris[t + 2]];
                double area = 0.5 * (double)Vector3.Cross(b - a, c - a).magnitude;
                if (area <= 0.0) continue;
                Vector3 tc = (a + b + c) / 3f;
                totalArea += area; wcx += area * tc.x; wcy += area * tc.y; wcz += area * tc.z;
            }
            if (totalArea <= 0.0) return;
            double cx = wcx / totalArea, cy = wcy / totalArea, cz = wcz / totalArea;

            double c00 = 0, c01 = 0, c02 = 0, c11 = 0, c12 = 0, c22 = 0;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                Vector3 a = verts[tris[t]], b = verts[tris[t + 1]], c = verts[tris[t + 2]];
                double area = 0.5 * (double)Vector3.Cross(b - a, c - a).magnitude;
                if (area <= 0.0) continue;
                Vector3 tc = (a + b + c) / 3f;
                double dx = tc.x - cx, dy = tc.y - cy, dz = tc.z - cz;
                c00 += area * dx * dx; c01 += area * dx * dy; c02 += area * dx * dz;
                c11 += area * dy * dy; c12 += area * dy * dz; c22 += area * dz * dz;
            }

            var cov = new double[3, 3]
            {
                { c00, c01, c02 },
                { c01, c11, c12 },
                { c02, c12, c22 },
            };
            var eigVecs = JacobiEigenvectors(cov);

            var axisVecs = new Vector3[3];
            var extents = new float[3];
            for (int kAxis = 0; kAxis < 3; kAxis++)
            {
                var axis = new Vector3(
                    (float)eigVecs[0, kAxis], (float)eigVecs[1, kAxis], (float)eigVecs[2, kAxis]).normalized;
                float min = float.PositiveInfinity, max = float.NegativeInfinity;
                foreach (var v in verts)
                {
                    float p = Vector3.Dot(v, axis);
                    if (p < min) min = p;
                    if (p > max) max = p;
                }
                axisVecs[kAxis] = axis;
                extents[kAxis] = max - min;
            }

            for (int i = 0; i < 3; i++)
                for (int j = i + 1; j < 3; j++)
                    if (extents[j] > extents[i])
                    {
                        (extents[i], extents[j]) = (extents[j], extents[i]);
                        (axisVecs[i], axisVecs[j]) = (axisVecs[j], axisVecs[i]);
                    }

            principalAxis = axisVecs[0];
            e1 = extents[0]; e2 = extents[1];
        }

        // 1-D k-means along the axis. Each radius is its vertices' mean distance, not the max.
        private static AsteroidSpawnSettings.MeshInfo.LobeSphere[] KMeansLobes(
            Vector3[] verts, Vector3 axis, int k)
        {
            int n = verts.Length;
            var coord = new float[n];
            for (int i = 0; i < n; i++) coord[i] = Vector3.Dot(verts[i], axis);

            var sorted = (float[])coord.Clone();
            Array.Sort(sorted);

            var centers = new float[k];
            for (int c = 0; c < k; c++)
            {
                float q = (c + 0.5f) / k;
                int idx = Mathf.Clamp(Mathf.RoundToInt(q * (n - 1)), 0, n - 1);
                centers[c] = sorted[idx];
            }

            var assign = new int[n];
            for (int iter = 0; iter < LloydIterations; iter++)
            {
                for (int i = 0; i < n; i++)
                {
                    int best = 0;
                    float bestD = Mathf.Abs(coord[i] - centers[0]);
                    for (int c = 1; c < k; c++)
                    {
                        float d = Mathf.Abs(coord[i] - centers[c]);
                        if (d < bestD) { bestD = d; best = c; }
                    }
                    assign[i] = best;
                }

                var sum = new float[k];
                var cnt = new int[k];
                for (int i = 0; i < n; i++) { sum[assign[i]] += coord[i]; cnt[assign[i]]++; }
                for (int c = 0; c < k; c++) if (cnt[c] > 0) centers[c] = sum[c] / cnt[c];
            }

            var pos = new Vector3[k];
            var count = new int[k];
            for (int i = 0; i < n; i++) { pos[assign[i]] += verts[i]; count[assign[i]]++; }

            var lobes = new List<AsteroidSpawnSettings.MeshInfo.LobeSphere>(k);
            for (int c = 0; c < k; c++)
            {
                if (count[c] == 0) continue;
                Vector3 center = pos[c] / count[c];
                float rsum = 0f;
                for (int i = 0; i < n; i++) if (assign[i] == c) rsum += (verts[i] - center).magnitude;
                lobes.Add(new AsteroidSpawnSettings.MeshInfo.LobeSphere
                {
                    center = center,
                    radius = rsum / count[c],
                });
            }
            return lobes.ToArray();
        }

        // Cyclic Jacobi on a symmetric 3×3 matrix, which it overwrites. The result's columns are the eigenvectors.
        private static double[,] JacobiEigenvectors(double[,] a)
        {
            var v = new double[3, 3] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };

            const int maxSweeps = 50;
            const double eps = 1e-12;
            for (int sweep = 0; sweep < maxSweeps; sweep++)
            {
                double off = Math.Abs(a[0, 1]) + Math.Abs(a[0, 2]) + Math.Abs(a[1, 2]);
                if (off < eps) break;

                for (int p = 0; p < 2; p++)
                {
                    for (int q = p + 1; q < 3; q++)
                    {
                        double apq = a[p, q];
                        if (Math.Abs(apq) < eps) continue;

                        double app = a[p, p], aqq = a[q, q];
                        double phi = 0.5 * (aqq - app) / apq;
                        double sign = phi >= 0 ? 1.0 : -1.0;
                        double tval = sign / (Math.Abs(phi) + Math.Sqrt(phi * phi + 1.0));
                        double cval = 1.0 / Math.Sqrt(tval * tval + 1.0);
                        double sval = tval * cval;

                        for (int kk = 0; kk < 3; kk++)
                        {
                            double akp = a[kk, p], akq = a[kk, q];
                            a[kk, p] = cval * akp - sval * akq;
                            a[kk, q] = sval * akp + cval * akq;
                        }
                        for (int kk = 0; kk < 3; kk++)
                        {
                            double apk = a[p, kk], aqk = a[q, kk];
                            a[p, kk] = cval * apk - sval * aqk;
                            a[q, kk] = sval * apk + cval * aqk;
                        }
                        for (int kk = 0; kk < 3; kk++)
                        {
                            double vkp = v[kk, p], vkq = v[kk, q];
                            v[kk, p] = cval * vkp - sval * vkq;
                            v[kk, q] = sval * vkp + cval * vkq;
                        }
                    }
                }
            }

            return v;
        }
    }
}
