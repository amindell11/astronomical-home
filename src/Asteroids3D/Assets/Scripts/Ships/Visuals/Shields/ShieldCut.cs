using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ships.Visuals.Shields
{
    /// <summary>
    /// One hull's shield, cut round its top-down outline by a fixed set of planes, each let out toward an oval
    /// round the hull so the shield stands off the ship instead of tracing it: the rim polygon, the facet plates
    /// over it, and spare quads the shader throws as chips, splinters and hit marks. Pure geometry in shield
    /// units (x right, y to the nose, z to the camera), so one cut serves every ship of that model.
    /// </summary>
    public sealed class ShieldCut
    {
        public const float UnitsPerPixel = 30f / 1080f;
        public const int MaxSegments = 28;
        public const int Hits = 6;
        public const int Splinters = 5;

        private const int TargetSegments = 22;
        private static readonly float[] CutDegrees = { 24f, 60f, 90f, 126f, 180f, 234f, 270f, 300f, 336f };

        private enum Kind { Skirt, Rim, Upper, Table, Burst, Chip, Splinter }

        private sealed class Plate
        {
            public Vector3[] Corners;
            public Vector4 Arc;
            public Vector4 Edge = new(0f, 0f, 0f, 1f);
            public Kind Kind;
            public int Column;
            public int Order;
            public int Shard = -1;
            public float Seed;
            public Vector4 Mask = Vector4.one;
        }

        private readonly System.Random random = new(7);
        private readonly List<Plate> plates = new();

        public Vector2[] Rim { get; private set; }
        public float[] ArcAt { get; private set; }
        public float Perimeter => ArcAt[Rim.Length];
        public float Size { get; }
        public float Skirt { get; }
        public float Radius { get; private set; }
        public Vector2 LengthRange { get; private set; }

        public List<Vector3> Positions { get; } = new();
        public List<Vector3> Normals { get; } = new();
        public List<Vector4>[] Channels { get; } = Enumerable.Range(0, 6).Select(_ => new List<Vector4>()).ToArray();
        public List<int> Triangles { get; } = new();

        public ShieldCut(Vector3[] hull, float looseness, float room)
        {
            if (hull.Length == 0) throw new ArgumentException("The shield needs a nonempty hull to cut around.");
            var directions = CutDegrees.Select(degrees =>
                new Vector2(Mathf.Sin(degrees * Mathf.Deg2Rad), Mathf.Cos(degrees * Mathf.Deg2Rad))).ToArray();
            var reach = Reach(hull, directions, out var low, out var high);
            Size = Mathf.Max(high.y - low.y, high.x - low.x);
            Skirt = 10f + 0.30f * Size;

            // The oval touches the hull's box on all four sides, so it only adds room where the hull is hollow.
            var middle = (low.y + high.y) * 0.5f;
            var half = new Vector2(Mathf.Max(-low.x, high.x), (high.y - low.y) * 0.5f);
            for (var d = 0; d < reach.Length; d++)
            {
                var oval = directions[d].y * middle + Vector2.Scale(half, directions[d]).magnitude;
                reach[d] = Mathf.Max(reach[d], Mathf.Lerp(reach[d], oval, looseness));
            }

            Subdivide(Outline(directions, reach, 4f + room * Size));
            BuildPlates(low.z, high.z);
            GroupShards();
            Emit();
        }

        // Hulls run to 100,000 vertices and are cut as the ship appears, so this stays one plain loop.
        private static float[] Reach(Vector3[] hull, Vector2[] directions, out Vector3 low, out Vector3 high)
        {
            float lowX = hull[0].x, lowY = hull[0].y, lowZ = hull[0].z, highX = lowX, highY = lowY, highZ = lowZ;
            // Both sides take the wider one, so the cut stays mirrored and left-hand planes copy their twins.
            var planes = directions.Select(d => new Vector2(Mathf.Abs(d.x), d.y)).ToArray();
            var right = Enumerable.Range(0, planes.Length).Where(d => directions[d].x >= -1e-4f).ToArray();
            var across = right.Select(d => planes[d].x).ToArray();
            var ahead = right.Select(d => planes[d].y).ToArray();
            var far = right.Select(_ => float.NegativeInfinity).ToArray();
            for (var i = 0; i < hull.Length; i++)
            {
                float x = hull[i].x, y = hull[i].y, z = hull[i].z;
                if (x < lowX) lowX = x; else if (x > highX) highX = x;
                if (y < lowY) lowY = y; else if (y > highY) highY = y;
                if (z < lowZ) lowZ = z; else if (z > highZ) highZ = z;
                if (x < 0f) x = -x;
                for (var d = 0; d < far.Length; d++)
                {
                    var along = x * across[d] + y * ahead[d];
                    if (along > far[d]) far[d] = along;
                }
            }
            low = new Vector3(lowX, lowY, lowZ);
            high = new Vector3(highX, highY, highZ);
            return planes.Select(plane => far[Array.FindIndex(right, d => (planes[d] - plane).sqrMagnitude < 1e-6f)]).ToArray();
        }

        private static Vector2[] Outline(Vector2[] directions, float[] reach, float margin)
        {
            var polygon = new List<Vector2> { new(-1e4f, 1e4f), new(1e4f, 1e4f), new(1e4f, -1e4f), new(-1e4f, -1e4f) };
            for (var d = 0; d < directions.Length; d++)
                polygon = Clip(polygon, directions[d], reach[d] + margin);

            for (var i = polygon.Count - 1; i >= 0; i--)
                if ((polygon[i] - polygon[(i + 1) % polygon.Count]).magnitude < 0.5f) polygon.RemoveAt(i);

            var nose = 0;
            for (var i = 1; i < polygon.Count; i++)
                if (polygon[i].y > polygon[nose].y + 1e-3f) nose = i;
            return Enumerable.Range(0, polygon.Count).Select(i => polygon[(nose + i) % polygon.Count]).ToArray();
        }

        private static List<Vector2> Clip(List<Vector2> polygon, Vector2 normal, float reach)
        {
            var kept = new List<Vector2>();
            for (var i = 0; i < polygon.Count; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Count];
                var da = Vector2.Dot(a, normal) - reach;
                var db = Vector2.Dot(b, normal) - reach;
                if (da <= 0f) kept.Add(a);
                if (da <= 0f != db <= 0f) kept.Add(a + (b - a) * (da / (da - db)));
            }
            return kept;
        }

        private void Subdivide(Vector2[] corners)
        {
            var perimeter = 0f;
            for (var i = 0; i < corners.Length; i++)
                perimeter += (corners[(i + 1) % corners.Length] - corners[i]).magnitude;

            var rim = new List<Vector2>();
            for (var i = 0; i < corners.Length; i++)
            {
                var a = corners[i];
                var b = corners[(i + 1) % corners.Length];
                var pieces = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / (perimeter / TargetSegments)));
                for (var piece = 0; piece < pieces; piece++) rim.Add(Vector2.Lerp(a, b, piece / (float)pieces));
            }
            if (rim.Count > MaxSegments)
                throw new InvalidOperationException($"The rim has {rim.Count} segments; the shader reads {MaxSegments}.");

            Rim = rim.ToArray();
            ArcAt = new float[Rim.Length + 1];
            var range = new Vector2(Rim[0].y, Rim[0].y);
            for (var i = 0; i < Rim.Length; i++)
            {
                ArcAt[i + 1] = ArcAt[i] + (Rim[Next(i)] - Rim[i]).magnitude;
                range = new Vector2(Mathf.Min(range.x, Rim[i].y), Mathf.Max(range.y, Rim[i].y));
                Radius = Mathf.Max(Radius, Rim[i].magnitude + Skirt);
            }
            LengthRange = range;
        }

        private int Next(int i) => (i + 1) % Rim.Length;
        private int Previous(int i) => (i + Rim.Length - 1) % Rim.Length;
        private float Roll(float from, float to) => from + (to - from) * (float)random.NextDouble();

        public Vector2 Middle(int segment) => (Rim[segment] + Rim[Next(segment)]) * 0.5f;

        /// <summary>How far round the rim a segment's middle is from an arc position: 0 there, 1 on the far side.</summary>
        public float Round(int segment, float arc)
        {
            var apart = Mathf.Abs((ArcAt[segment] + ArcAt[segment + 1]) * 0.5f - arc);
            return Mathf.Min(apart, Perimeter - apart) / (Perimeter * 0.5f);
        }

        public Vector2 Outward(int segment)
        {
            var along = (Rim[Next(segment)] - Rim[segment]).normalized;
            return new Vector2(-along.y, along.x);
        }

        private Vector3 Skirted(Vector3 corner, int i)
        {
            var middle = (Outward(Previous(i)) + Outward(i)).normalized;
            return corner + (Vector3)(middle * (Skirt / Mathf.Max(Vector2.Dot(middle, Outward(i)), 0.3f)));
        }

        private int[] Mirrors()
        {
            var mirrors = new int[Rim.Length];
            for (var i = 0; i < Rim.Length; i++)
            {
                var target = new Vector2(-Rim[i].x, Rim[i].y);
                for (var j = 1; j < Rim.Length; j++)
                    if ((Rim[j] - target).sqrMagnitude < (Rim[mirrors[i]] - target).sqrMagnitude) mirrors[i] = j;
            }
            return mirrors;
        }

        private Vector3[] Ring(Vector2 centre, float scale, float z, float jitter, int[] mirrors)
        {
            var slide = new float[Rim.Length];
            for (var i = 0; i < Rim.Length; i++)
                slide[i] = Roll(-jitter, jitter) * (ArcAt[i + 1] - ArcAt[i]) * scale;
            for (var i = 0; i < Rim.Length; i++)
            {
                if (mirrors[i] > i) slide[mirrors[i]] = -slide[i];
                else if (mirrors[i] == i) slide[i] = 0f;
            }
            return Enumerable.Range(0, Rim.Length).Select(i =>
            {
                var along = (Rim[Next(i)] - Rim[Previous(i)]).normalized;
                var point = centre + (Rim[i] - centre) * scale + along * slide[i];
                return new Vector3(point.x, point.y, z);
            }).ToArray();
        }

        private Plate Add(Kind kind, int column, params Vector3[] corners)
        {
            var plate = new Plate { Kind = kind, Column = column, Corners = corners, Seed = (float)random.NextDouble() };
            plates.Add(plate);
            return plate;
        }

        private void BuildPlates(float low, float high)
        {
            var waist = 0.15f * (low + high);
            var crown = high - waist + 0.06f * Size;
            var centre = new Vector2(0f, (LengthRange.x + LengthRange.y) * 0.5f - 0.03f * Size);
            var mirrors = Mirrors();
            var foot = Ring(centre, 1f, waist, 0f, mirrors);
            var shoulder = Ring(centre, 0.80f, waist + 0.60f * crown, 0.30f, mirrors);
            var top = Ring(centre, 0.52f, waist + crown, 0.18f, mirrors);
            var flat = new Vector3(0f, 0f, waist);

            for (var i = 0; i < Rim.Length; i++)
            {
                var j = Next(i);
                var from = ArcAt[i];
                var to = ArcAt[i + 1];
                var edge = new Vector4(Rim[i].x, Rim[i].y, Rim[j].x, Rim[j].y);
                var skirt = Add(Kind.Skirt, i, foot[i], Skirted(foot[i], i), Skirted(foot[j], j), foot[j]);
                skirt.Arc = new Vector4(from, from, to, to);
                var rim = Add(Kind.Rim, i, foot[i], foot[j], shoulder[j], shoulder[i]);
                rim.Arc = new Vector4(from, to, to, from);
                Add(Kind.Upper, i, shoulder[i], shoulder[j], top[j], top[i]);
                skirt.Edge = rim.Edge = Add(Kind.Chip, i, flat, flat, flat, flat).Edge = edge;
            }

            // The table is strips across the spine, nose to stern, split on the centre line.
            var chain = Enumerable.Range(0, Rim.Length)
                .Where(i => Rim[i].x > 1e-3f || Mathf.Abs(Rim[i].x) <= 1e-3f)
                .OrderByDescending(i => Rim[i].y).ThenByDescending(i => Rim[i].x).ToArray();
            for (var at = 0; at < chain.Length - 1; at += 2)
            {
                var near = chain[at];
                var far = chain[Mathf.Min(at + 2, chain.Length - 1)];
                var nearSpine = new Vector3(0f, top[near].y, top[near].z);
                var farSpine = new Vector3(0f, top[far].y, top[far].z);
                Add(Kind.Table, 0, nearSpine, top[near], top[far], farSpine);
                Add(Kind.Table, 1, top[mirrors[near]], nearSpine, farSpine, top[mirrors[far]]);
            }

            for (var i = 0; i < Hits; i++)
            {
                Add(Kind.Burst, i, flat, flat, flat, flat);
                for (var splinter = 0; splinter < Splinters; splinter++)
                    Add(Kind.Splinter, i, flat, flat, flat, flat).Order = splinter;
            }
        }

        // Plates leave in a dozen-odd rigid groups, so a break throws big angular pieces.
        private void GroupShards()
        {
            var rim = plates.Where(p => p.Kind == Kind.Rim).ToArray();
            var upper = plates.Where(p => p.Kind == Kind.Upper).ToArray();
            var shard = 0;
            for (var i = 0; i < rim.Length;)
            {
                var whole = random.NextDouble() < 0.6;
                for (var left = random.Next(2, 5); left > 0 && i < rim.Length; left--, i++)
                {
                    rim[i].Shard = shard;
                    upper[i].Shard = whole ? shard : shard + 1;
                }
                shard += 2;
            }
            for (var i = 0; i < rim.Length; i++)
            {
                var split = Cut(rim[i], upper[i]);
                rim[i].Mask = new Vector4(1f, Cut(rim[i], rim[Next(i)]), split, Cut(rim[i], rim[Previous(i)]));
                upper[i].Mask = new Vector4(split, Cut(upper[i], upper[Next(i)]), 1f, Cut(upper[i], upper[Previous(i)]));
            }

            for (var side = 0; side < 2; side++)
            {
                var strip = plates.Where(p => p.Kind == Kind.Table && p.Column == side).ToArray();
                for (var i = 0; i < strip.Length; shard++)
                    for (var left = random.Next(2, 4); left > 0 && i < strip.Length; left--)
                        strip[i++].Shard = shard;
                for (var i = 0; i < strip.Length; i++)
                    strip[i].Mask = new Vector4(i == 0 ? 1f : Cut(strip[i], strip[i - 1]), 1f,
                        i == strip.Length - 1 ? 1f : Cut(strip[i], strip[i + 1]), 1f);
            }
        }

        private static float Cut(Plate a, Plate b) => a.Shard == b.Shard ? 0f : 1f;

        private void Emit()
        {
            var shards = plates.Where(p => p.Shard >= 0).GroupBy(p => p.Shard).ToDictionary(g => g.Key, g =>
            {
                var centre = g.Aggregate(Vector3.zero, (sum, p) => sum + Centre(p)) / g.Count();
                return new Vector4(centre.x, centre.y, centre.z, (float)random.NextDouble());
            });
            var uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            foreach (var plate in plates)
            {
                var first = Positions.Count;
                var centre = Centre(plate);
                var normal = Vector3.Cross(plate.Corners[2] - plate.Corners[0], plate.Corners[3] - plate.Corners[1]).normalized;
                var rimmed = plate.Kind is Kind.Skirt or Kind.Rim or Kind.Upper;
                var neighbours = rimmed ? new Vector2(Previous(plate.Column), Next(plate.Column)) : new Vector2(plate.Order, 0f);
                var shard = plate.Shard >= 0 ? shards[plate.Shard] : new Vector4(centre.x, centre.y, centre.z, plate.Seed);
                for (var corner = 0; corner < 4; corner++)
                {
                    Positions.Add(plate.Corners[corner]);
                    Normals.Add(normal);
                    Channels[0].Add(new Vector4(centre.x, centre.y, centre.z, plate.Arc[corner]));
                    Channels[1].Add(plate.Edge);
                    Channels[2].Add(new Vector4(plate.Seed, plate.Column, neighbours.x, neighbours.y));
                    Channels[3].Add(new Vector4(uv[corner].x, uv[corner].y, (float)plate.Kind, 0f));
                    Channels[4].Add(shard);
                    Channels[5].Add(plate.Mask);
                }
                Triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
        }

        private static Vector3 Centre(Plate plate) =>
            (plate.Corners[0] + plate.Corners[1] + plate.Corners[2] + plate.Corners[3]) * 0.25f;

        /// <summary>The rim point a shot crossed to reach <paramref name="point"/>; with no travel, the nearest one.</summary>
        public RimPoint Entry(Vector2 point, Vector2 travel)
        {
            if (travel.sqrMagnitude > 1e-6f && Contains(point))
            {
                for (var i = 0; i < Rim.Length; i++)
                {
                    var along = Rim[Next(i)] - Rim[i];
                    var closing = along.x * travel.y - along.y * travel.x;
                    if (Mathf.Abs(closing) < 1e-5f) continue;
                    var gap = point - Rim[i];
                    var t = (gap.x * travel.y - gap.y * travel.x) / closing;
                    var forward = (gap.x * along.y - gap.y * along.x) / closing;
                    if (t is >= 0f and <= 1f && forward < 0f) return At(i, t);
                }
            }
            return Nearest(point, _ => true);
        }

        public RimPoint Nearest(Vector2 point, Func<int, bool> allowed)
        {
            var best = default(RimPoint);
            var distance = float.PositiveInfinity;
            for (var i = 0; i < Rim.Length; i++)
            {
                if (!allowed(i)) continue;
                var along = Rim[Next(i)] - Rim[i];
                var candidate = At(i, Mathf.Clamp01(Vector2.Dot(point - Rim[i], along) / along.sqrMagnitude));
                var away = (candidate.Position - point).sqrMagnitude;
                if (away >= distance) continue;
                distance = away;
                best = candidate;
            }
            return best;
        }

        private RimPoint At(int segment, float t) => new(segment,
            Vector2.Lerp(Rim[segment], Rim[Next(segment)], t), Mathf.Lerp(ArcAt[segment], ArcAt[segment + 1], t), Outward(segment));

        private bool Contains(Vector2 point)
        {
            for (var i = 0; i < Rim.Length; i++)
                if (Vector2.Dot(point - Rim[i], Outward(i)) > 0f) return false;
            return true;
        }
    }

    public readonly struct RimPoint
    {
        public readonly int Segment;
        public readonly Vector2 Position;
        public readonly float Arc;
        public readonly Vector2 Outward;

        public RimPoint(int segment, Vector2 position, float arc, Vector2 outward)
        {
            Segment = segment;
            Position = position;
            Arc = arc;
            Outward = outward;
        }
    }
}
