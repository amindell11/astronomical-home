using System;
using System.Collections.Generic;
using AI.Scanning;
using UnityEngine;

namespace Substrate.Sectors.Elements.Terrain
{
    /// <summary>
    /// Covers a mesh's cross-section at the play plane with circles. The slice is cut exactly from the triangles;
    /// about its centroid it is binned by angle into N equal wedges, each keeping the greatest radius the slice
    /// reaches inside it. One core circle runs out to the least such radius, and one rim circle per wedge encloses
    /// that wedge's cell out to its greatest radius. Neighbouring cells share their bounding ray, so the union holds
    /// the whole slice with no opening between rim circles; a rim circle pokes past its wedge's radius R by about
    /// 0.42·R·sin(π/N) at most.
    /// </summary>
    internal static class SliceCover
    {
        /// <summary>The slice's segments as endpoint pairs, in plane offsets from the mesh pivot posed by <paramref name="pose"/>.</summary>
        public static List<Vector2> Slice(Vector3[] vertices, int[] triangles, Quaternion pose)
        {
            var height = new float[vertices.Length];
            var plane = new Vector2[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                var offset = pose * vertices[i];
                height[i] = Vector3.Dot(offset, GamePlane.Normal);
                plane[i] = GamePlane.WorldDirToPlane(offset);
            }

            var segments = new List<Vector2>();
            Span<Vector2> cut = stackalloc Vector2[3];
            for (var t = 0; t + 2 < triangles.Length; t += 3)
            {
                var count = 0;
                for (var e = 0; e < 3; e++)
                {
                    var a = triangles[t + e];
                    var b = triangles[t + (e + 1) % 3];
                    if ((height[a] >= 0f) == (height[b] >= 0f)) continue;
                    var along = height[a] / (height[a] - height[b]);
                    cut[count++] = Vector2.Lerp(plane[a], plane[b], along);
                }
                if (count != 2) continue;
                segments.Add(cut[0]);
                segments.Add(cut[1]);
            }
            return segments;
        }

        public static DetectedObstacle.PlaneCircle[] Cover(IReadOnlyList<Vector2> segments, int bins)
        {
            if (segments.Count < 2 || segments.Count % 2 != 0)
                throw new ArgumentException($"A slice is endpoint pairs, and this one has {segments.Count} points.", nameof(segments));
            if (bins < 3) throw new ArgumentOutOfRangeException(nameof(bins), bins, "A cover needs at least three wedges.");

            var centre = Vector2.zero;
            for (var i = 0; i < segments.Count; i++) centre += segments[i];
            centre /= segments.Count;

            var outer = new float[bins];
            var wedge = 2f * Mathf.PI / bins;
            for (var i = 0; i < segments.Count; i += 2)
                NoteSegment(segments[i] - centre, segments[i + 1] - centre, wedge, outer);

            var core = float.PositiveInfinity;
            foreach (var radius in outer)
                if (radius > 0f) core = Mathf.Min(core, radius);

            var circles = new List<DetectedObstacle.PlaneCircle> { new(centre, core) };
            var halfWedge = wedge * 0.5f;
            for (var bin = 0; bin < bins; bin++)
            {
                var radius = outer[bin];
                if (radius <= 0f) continue;
                // This thickness cuts the bulge past the rim from R·sin(π/N) to ~0.42 of it.
                var inner = Mathf.Max(0f, Mathf.Min(core, radius - 2f * radius * Mathf.Sin(halfWedge)));
                var middle = (inner + radius) * 0.5f;
                var outerCorner = new Vector2(radius * Mathf.Cos(halfWedge) - middle, radius * Mathf.Sin(halfWedge));
                var innerCorner = new Vector2(inner * Mathf.Cos(halfWedge) - middle, inner * Mathf.Sin(halfWedge));
                var bisector = (bin + 0.5f) * wedge;
                var direction = new Vector2(Mathf.Cos(bisector), Mathf.Sin(bisector));
                circles.Add(new(centre + direction * middle,
                    Mathf.Max(outerCorner.magnitude, innerCorner.magnitude)));
            }
            return circles.ToArray();
        }

        // On a segment, radius peaks at an end: each wedge peaks at an endpoint or ray.
        private static void NoteSegment(Vector2 a, Vector2 b, float wedge, float[] outer)
        {
            Note(a, wedge, outer);
            Note(b, wedge, outer);
            var from = Angle(a);
            var sweep = Mathf.DeltaAngle(from * Mathf.Rad2Deg, Angle(b) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            var span = b - a;
            var first = Mathf.FloorToInt(Mathf.Min(from, from + sweep) / wedge) + 1;
            var last = Mathf.FloorToInt(Mathf.Max(from, from + sweep) / wedge);
            for (var ray = first; ray <= last; ray++)
            {
                var direction = new Vector2(Mathf.Cos(ray * wedge), Mathf.Sin(ray * wedge));
                var denominator = Cross(direction, span);
                if (Mathf.Abs(denominator) < 1e-9f) continue;
                var along = Mathf.Clamp01(-Cross(direction, a) / denominator);
                var radius = Vector2.Dot(a + span * along, direction);
                // Both wedges meeting at the ray hold the point.
                NoteAt(ray, radius, outer);
                NoteAt(ray - 1, radius, outer);
            }
        }

        private static void Note(Vector2 point, float wedge, float[] outer) =>
            NoteAt(Mathf.FloorToInt(Angle(point) / wedge), point.magnitude, outer);

        private static void NoteAt(int bin, float radius, float[] outer)
        {
            var wrapped = ((bin % outer.Length) + outer.Length) % outer.Length;
            outer[wrapped] = Mathf.Max(outer[wrapped], radius);
        }

        private static float Angle(Vector2 point)
        {
            var angle = Mathf.Atan2(point.y, point.x);
            return angle < 0f ? angle + 2f * Mathf.PI : angle;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
