using System;
using System.Collections.Generic;
using UnityEngine;

namespace Asteroids.Fields.Core
{
    /// <summary>
    /// One static solid's outline on the plane, as convex polygons. Generation culls any asteroid
    /// whose hull reach touches it, so the gaps between solids stay open.
    /// </summary>
    public readonly struct ExclusionFootprint
    {
        public readonly Rect Bounds;
        public readonly Vector2[][] Polygons;

        public ExclusionFootprint(Vector2[][] polygons)
        {
            Polygons = polygons;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (var polygon in polygons)
            foreach (var corner in polygon)
            {
                min = Vector2.Min(min, corner);
                max = Vector2.Max(max, corner);
            }
            Bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>Monotone-chain hull, counter-clockwise.</summary>
        public static Vector2[] ConvexHull(List<Vector2> points)
        {
            points.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var hull = new Vector2[points.Count * 2];
            var k = 0;
            for (var pass = 0; pass < 2; pass++)
            {
                var start = k;
                for (var n = 0; n < points.Count; n++)
                {
                    var point = points[pass == 0 ? n : points.Count - 1 - n];
                    while (k >= start + 2 && Cross(hull[k - 2], hull[k - 1], point) <= 0f) k--;
                    hull[k++] = point;
                }
                k--;
            }
            Array.Resize(ref hull, Mathf.Max(k, 1));
            return hull;
        }

        private static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        public ExclusionFootprint Offset(Vector2 by)
        {
            var moved = new Vector2[Polygons.Length][];
            for (var i = 0; i < moved.Length; i++)
            {
                moved[i] = new Vector2[Polygons[i].Length];
                for (var j = 0; j < moved[i].Length; j++) moved[i][j] = Polygons[i][j] + by;
            }
            return new ExclusionFootprint(moved);
        }

        public bool Within(Vector2 point, float reach)
        {
            if (point.x < Bounds.xMin - reach || point.x > Bounds.xMax + reach ||
                point.y < Bounds.yMin - reach || point.y > Bounds.yMax + reach) return false;
            foreach (var polygon in Polygons)
                if (Within(polygon, point, reach)) return true;
            return false;
        }

        private static bool Within(Vector2[] polygon, Vector2 point, float reach)
        {
            var reachSq = reach * reach;
            var inside = true;
            var sign = 0f;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                var a = polygon[j];
                var edge = polygon[i] - a;
                var cross = edge.x * (point.y - a.y) - edge.y * (point.x - a.x);
                if (cross != 0f)
                {
                    if (sign != 0f && Mathf.Sign(cross) != sign) inside = false;
                    sign = Mathf.Sign(cross);
                }
                var t = edge.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, edge) / edge.sqrMagnitude) : 0f;
                if ((a + edge * t - point).sqrMagnitude <= reachSq) return true;
            }
            return inside && sign != 0f;
        }
    }
}
