using System;
using UnityEngine;

namespace Asteroids.Fields.Core
{
    [Serializable]
    public struct FieldShape
    {
        [Tooltip("Label used to find this shape in the sector authoring view.")]
        public string name;
        [Tooltip("Region closes a polygon, Path follows an open polyline, and Clearing is a circle.")]
        public FieldShapeKind kind;
        [Tooltip("Sector-local XY points in units. Regions need three or more vertices, paths need two or more, and clearings use one center.")]
        public Vector2[] points;
        [Min(0f), Tooltip("Radius in sector units. For paths this is the half-width around the centerline. For clearings it is the circle radius.")]
        public float radius;
        [Min(0f), Tooltip("Distance outside the shape in sector units over which density returns to the surrounding field. Zero gives a sharp edge.")]
        public float feather;
        [Range(0f, 1f), Tooltip("Fraction of baseline rocks to keep inside the shape. One keeps every rock. Zero also excludes rocks whose hulls reach into the shape.")]
        public float density;

        internal Geometry Parse()
        {
            var minimumPoints = kind switch
            {
                FieldShapeKind.Region => 3,
                FieldShapeKind.Path => 2,
                FieldShapeKind.Clearing => 1,
                _ => throw new ArgumentException($"Field shape '{name}' has unknown kind {kind}.")
            };
            if (points == null || points.Length < minimumPoints)
                throw new ArgumentException($"Field shape '{name}' needs at least {minimumPoints} points for {kind}.");
            if (kind == FieldShapeKind.Clearing && points.Length != 1)
                throw new ArgumentException($"Field shape '{name}' needs exactly one center point for a clearing.");
            if (!float.IsFinite(density) || density < 0f || density > 1f)
                throw new ArgumentException($"Field shape '{name}' density must be between zero and one.");
            if (!float.IsFinite(radius) || radius < 0f || !float.IsFinite(feather) || feather < 0f)
                throw new ArgumentException($"Field shape '{name}' radius and feather must be finite and nonnegative.");

            var vertices = new Vector2[points.Length];
            for (var i = 0; i < points.Length; i++)
            {
                var point = points[i];
                if (!float.IsFinite(point.x) || !float.IsFinite(point.y))
                    throw new ArgumentException($"Field shape '{name}' point {i + 1} needs finite XY coordinates.");
                vertices[i] = point;
            }
            return new Geometry(kind, vertices, radius, feather, density);
        }

        internal readonly struct Geometry
        {
            private readonly FieldShapeKind kind;
            private readonly Vector2[] points;
            private readonly float radius;
            private readonly float feather;
            private readonly Rect bounds;
            internal readonly float Density;

            internal Geometry(FieldShapeKind kind, Vector2[] points, float radius, float feather, float density)
            {
                this.kind = kind;
                this.points = points;
                this.radius = kind == FieldShapeKind.Region ? 0f : radius;
                this.feather = feather;
                Density = density;

                var min = points[0];
                var max = min;
                foreach (var point in points)
                {
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
                bounds = Rect.MinMaxRect(min.x - this.radius, min.y - this.radius,
                    max.x + this.radius, max.y + this.radius);
            }

            internal float DensityAt(Vector2 point, float hullReach)
            {
                var margin = Density == 0f ? Mathf.Max(feather, hullReach) : feather;
                if (point.x < bounds.xMin - margin || point.x > bounds.xMax + margin ||
                    point.y < bounds.yMin - margin || point.y > bounds.yMax + margin)
                    return 1f;

                var distance = DistanceOutside(point);
                if (distance <= 0f || (Density == 0f && distance <= hullReach)) return Density;
                return feather > 0f ? Mathf.Lerp(Density, 1f, distance / feather) : 1f;
            }

            private float DistanceOutside(Vector2 point)
            {
                if (kind == FieldShapeKind.Clearing) return Vector2.Distance(point, points[0]) - radius;

                var region = kind == FieldShapeKind.Region;
                var inside = false;
                var distanceSquared = float.PositiveInfinity;
                for (var i = region ? 0 : 1; i < points.Length; i++)
                {
                    var start = points[i > 0 ? i - 1 : points.Length - 1];
                    var end = points[i];
                    var edge = end - start;
                    var lengthSquared = edge.sqrMagnitude;
                    var fraction = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(point - start, edge) / lengthSquared) : 0f;
                    distanceSquared = Mathf.Min(distanceSquared, (point - start - fraction * edge).sqrMagnitude);
                    if (region && (start.y > point.y) != (end.y > point.y) &&
                        point.x < start.x + edge.x * (point.y - start.y) / edge.y)
                        inside = !inside;
                }
                return inside ? 0f : Mathf.Sqrt(distanceSquared) - radius;
            }
        }
    }
}
