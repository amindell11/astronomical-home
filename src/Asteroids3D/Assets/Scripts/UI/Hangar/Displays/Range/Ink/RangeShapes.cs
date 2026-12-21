using System;
using System.Collections.Generic;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    /// <summary>
    /// The marks every range scene draws from. A shot is shaped along x from its tail, then clipped to
    /// the <c>from</c>–<c>to</c> stretch that is past the muzzle and short of what stops it.
    /// </summary>
    internal static class RangeShapes
    {
        internal const float JetScale = 2.1f;
        // Inside the kite, where its outline is cut apart.
        private const float KiteCore = -.55f;

        private static readonly Vector2[] KitePoints =
        {
            new(0f, 0f),
            new(-.62f, .32f),
            new(-1f, 0f),
            new(-.62f, -.32f),
        };

        private static readonly Vector2[] Hull = new Vector2[4];
        private static readonly Vector2[] Triangle = new Vector2[3];
        private static readonly Vector2[] Spark = new Vector2[4];
        private static readonly List<Vector2> Shape = new();
        private static readonly List<Vector2> ClipMid = new();
        private static readonly List<Vector2> Clipped = new();

        internal static Vector2 KiteShoulder => KitePoints[1];

        public static void Kite(RangeInk ink, RangeLook look, Vector2 nose, float tau, bool burning = true)
        {
            Jet(ink, look, nose, look.ShipLength, 1f, 0f, burning ? look.Plume : 0f, tau);
            Outline(nose, look.ShipLength, 1f);
            ink.FillPolygon(Hull, look.Blue);
        }

        public static void Enemy(RangeInk ink, RangeLook look, Vector2 nose, float face, Color color, bool hit,
            float idleSeed, float shownLength, float tau, float yaw = 0f, float idleScale = 1f, float plume = 0f)
        {
            var length = look.EnemyLength;
            var (sway, lean) = Idle(look, idleSeed, shownLength, tau);
            nose += sway * idleScale;
            var angle = yaw + face * lean * idleScale;
            Jet(ink, look, nose, length, face, angle, plume, tau);
            Place(nose, length, face, 1f, angle);
            ink.FillPolygon(Hull, color);
            if (!hit) return;
            Place(nose, length, face, 1f + 2f * look.HitHalo / length, angle);
            ink.StrokePolyline(Hull, look.FrameWeight + .5f, look.Ink, true);
        }

        public static void Shatter(RangeInk ink, RangeLook look, Vector2 nose, float progress)
        {
            var length = look.EnemyLength;
            var flown = 1f - (1f - progress) * (1f - progress);
            var shrink = 1f - progress * progress;
            var core = new Vector2(nose.x - length * KiteCore, nose.y);
            Outline(nose, length, -1f);
            for (var i = 0; i < Hull.Length; i++)
            {
                var a = Hull[i];
                var b = Hull[(i + 1) % Hull.Length];
                var mid = (a + b + core) / 3f;
                var fromCore = mid - core;
                var span = fromCore.magnitude;
                var thrown = length * flown * (.55f + .5f * Hash(i * 3 + 1));
                var origin = mid + new Vector2(fromCore.x / span + .8f, fromCore.y / span) * thrown;
                var rot = (Hash(i + 9) - .5f) * 3f * flown;
                var cos = Mathf.Cos(rot) * shrink;
                var sin = Mathf.Sin(rot) * shrink;
                Triangle[0] = Turn(a, mid, origin, cos, sin);
                Triangle[1] = Turn(b, mid, origin, cos, sin);
                Triangle[2] = Turn(core, mid, origin, cos, sin);
                ink.FillPolygon(Triangle, look.Enemy);
            }
        }

        public static void Rock(RangeInk ink, RangeLook look, Vector2 center, float radius, float seed,
            float turn = 0f, bool hit = false)
        {
            var count = radius < 9f ? 6 : 9;
            Lump(center, radius, 1f, seed, turn, count);
            ink.FillPolygon(Shape, look.Leader);
            if (!hit) return;
            Lump(center, radius, 1f + look.HitHalo / radius, seed, turn, count);
            ink.StrokePolyline(Shape, look.FrameWeight + .5f, look.Ink, true);
        }

        public static void Needle(RangeInk ink, RangeLook look, Vector2 tail, Vector2 head, float from, float to)
        {
            var weight = look.InkWeight;
            var length = (head - tail).magnitude;
            var headLength = Mathf.Min(length * .3f, 2.6f * weight);
            var headHalf = .72f * weight;
            var tailHalf = .1f * weight;
            Shape.Clear();
            Shape.Add(new Vector2(length, 0f));
            Shape.Add(new Vector2(length - headLength, headHalf));
            Shape.Add(new Vector2(0f, tailHalf));
            Shape.Add(new Vector2(0f, -tailHalf));
            Shape.Add(new Vector2(length - headLength, -headHalf));
            DrawClipped(ink, look, tail, head, from, to);
        }

        public static void Slug(RangeInk ink, RangeLook look, Vector2 tail, Vector2 head, float from, float to)
        {
            var weight = look.InkWeight;
            var length = (head - tail).magnitude;
            var body = Mathf.Min(length * .45f, 2.2f * weight);
            var nose = .6f * weight;
            var bodyHalf = .72f * weight;
            Shape.Clear();
            Shape.Add(new Vector2(length, 0f));
            Shape.Add(new Vector2(length - nose, bodyHalf));
            Shape.Add(new Vector2(length - body, bodyHalf));
            Shape.Add(new Vector2(length - body, -bodyHalf));
            Shape.Add(new Vector2(length - nose, -bodyHalf));
            DrawClipped(ink, look, tail, head, from, to);
            DrawBar(ink, look, tail, head, from, to, 0f, length - body - .7f * weight, .2f * weight);
        }

        public static void HeavySlug(RangeInk ink, RangeLook look, Vector2 tail, Vector2 head, float from, float to)
        {
            var weight = look.InkWeight;
            var length = (head - tail).magnitude;
            var half = 1.3f * weight;
            var stroke = .32f * weight;
            var shock = Mathf.Min(length * .22f, 1.1f * weight);
            var body = Mathf.Min(length * .36f, 2.4f * weight);
            var taper = Mathf.Min(body * .4f, .7f * weight);
            var front = length - shock;
            var back = front - body;
            Shape.Clear();
            Shape.Add(new Vector2(front, .45f * half));
            Shape.Add(new Vector2(front - taper, half));
            Shape.Add(new Vector2(back, half));
            Shape.Add(new Vector2(back, -half));
            Shape.Add(new Vector2(front - taper, -half));
            Shape.Add(new Vector2(front, -.45f * half));
            DrawClipped(ink, look, tail, head, from, to);

            const int segments = 6;
            var span = 1.35f * half;
            var sweep = .9f * weight;
            var apex = length - stroke * .5f;
            for (var i = 0; i < segments; i++)
            {
                var a = Mathf.Lerp(-1f, 1f, i / (float)segments);
                var b = Mathf.Lerp(-1f, 1f, (i + 1) / (float)segments);
                var ax = apex - sweep * a * a;
                var bx = apex - sweep * b * b;
                Shape.Clear();
                Shape.Add(new Vector2(ax - stroke * .5f, a * span));
                Shape.Add(new Vector2(ax + stroke * .5f, a * span));
                Shape.Add(new Vector2(bx + stroke * .5f, b * span));
                Shape.Add(new Vector2(bx - stroke * .5f, b * span));
                DrawClipped(ink, look, tail, head, from, to);
            }

            var wake = back - .45f * weight;
            for (var i = 0; i < 2; i++)
            {
                var x = wake - stroke * .5f - i * .75f * weight;
                if (x - stroke * .5f < 0f) return;
                DrawBar(ink, look, tail, head, from, to, x - stroke * .5f, x + stroke * .5f, half * (.78f - .3f * i));
            }
        }

        public static void Pellet(RangeInk ink, RangeLook look, Vector2 tail, Vector2 head, float from, float to)
        {
            var weight = look.InkWeight;
            var length = (head - tail).magnitude;
            var radius = .72f * weight;
            var center = length - radius;
            const int segments = 16;
            Shape.Clear();
            for (var i = 0; i < segments; i++)
            {
                var angle = i * Mathf.PI * 2f / segments;
                Shape.Add(new Vector2(center + Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius));
            }

            DrawClipped(ink, look, tail, head, from, to);
            DrawBar(ink, look, tail, head, from, to, 0f, length - 2f * radius, .2f * weight);
        }

        public static void Dart(RangeInk ink, Vector2 tip, Vector2 heading, float length, float halfWidth, Color color)
        {
            var dir = heading / heading.magnitude;
            var side = new Vector2(dir.y, -dir.x);
            var back = tip - dir * length;
            Triangle[0] = tip;
            Triangle[1] = back - side * halfWidth;
            Triangle[2] = back + side * halfWidth;
            ink.FillPolygon(Triangle, color);
        }

        public static void Brackets(RangeInk ink, Vector2 center, float half, float arm, float width, Color color)
        {
            for (var i = 0; i < 4; i++)
            {
                var sx = i == 1 || i == 2 ? 1f : -1f;
                var sy = i < 2 ? -1f : 1f;
                var corner = center + new Vector2(sx * half, sy * half);
                ink.Stroke(center + new Vector2(sx * half, sy * (half - arm)), corner, width, color);
                ink.Stroke(corner, center + new Vector2(sx * (half - arm), sy * half), width, color);
            }
        }

        public static void Sparks(RangeInk ink, RangeLook look, Vector2 nose, float tau)
        {
            var length = look.EnemyLength;
            var center = nose.x - length * .5f;
            for (var i = 0; i < 2; i++)
            {
                var n = Mathf.FloorToInt(tau * 12f) + i * 5;
                var angle = Hash(n) * 6.28f;
                var x = center + Mathf.Cos(angle) * length * .7f;
                var y = nose.y + Mathf.Sin(angle) * length * .55f;
                Spark[0] = new Vector2(x - 6f, y + 3f);
                Spark[1] = new Vector2(x - 1f, y - 5f);
                Spark[2] = new Vector2(x + 1f, y + 3f);
                Spark[3] = new Vector2(x + 6f, y - 4f);
                ink.StrokePolyline(Spark, 2.5f, look.Ink, false);
            }
        }

        public static void CautionTriangle(RangeInk ink, Vector2 origin, Color color)
        {
            Triangle[0] = origin + new Vector2(12f, 2f);
            Triangle[1] = origin + new Vector2(23f, 21f);
            Triangle[2] = origin + new Vector2(1f, 21f);
            ink.StrokePolyline(Triangle, 3f, color, true);
        }

        public static (Vector2 sway, float lean) Idle(RangeLook look, float seed, float shownLength, float tau)
        {
            var sway = look.IdleSway;
            if (sway <= 0f) return default;
            var cycles = Mathf.Max(1, Mathf.RoundToInt(shownLength / 2.4f));
            var theta = 2f * Mathf.PI * cycles * tau / shownLength + seed * 2.4f;
            return (new Vector2(.35f * sway * Mathf.Sin(2f * theta), sway * Mathf.Sin(theta)),
                look.IdleYaw * Mathf.Deg2Rad * Mathf.Cos(theta));
        }

        // The page's rocks and breaks use this hash, so the shapes match it.
        public static float Hash(double index)
        {
            var x = Math.Sin(index * 127.1 + 311.7) * 43758.5453;
            return (float)(x - Math.Floor(x));
        }

        private static void Jet(RangeInk ink, RangeLook look, Vector2 nose, float length, float face, float angle,
            float plume, float tau)
        {
            if (plume <= 0f) return;
            var flicker = .84f + .1f * Mathf.Sin(tau * 43f + length) + .06f * Mathf.Sin(tau * 71f);
            var root = nose.x - face * length - face * look.JetGap;
            var halfWidth = length * .13f;
            Triangle[0] = new Vector2(root, nose.y - halfWidth);
            Triangle[1] = new Vector2(root - face * (plume * JetScale * flicker), nose.y);
            Triangle[2] = new Vector2(root, nose.y + halfWidth);
            Rotate(Triangle, nose, length, face, angle);
            ink.FillPolygon(Triangle, look.Ink);
        }

        private static void Outline(Vector2 nose, float length, float face)
        {
            for (var i = 0; i < Hull.Length; i++)
                Hull[i] = new Vector2(nose.x + face * length * KitePoints[i].x, nose.y + length * KitePoints[i].y);
        }

        private static void Place(Vector2 nose, float length, float face, float scale, float angle)
        {
            for (var i = 0; i < Hull.Length; i++)
                Hull[i] = new Vector2(
                    nose.x + face * length * (-.5f + scale * (KitePoints[i].x + .5f)),
                    nose.y + length * scale * KitePoints[i].y);
            Rotate(Hull, nose, length, face, angle);
        }

        // About the middle of the ship whose nose and length these are.
        private static void Rotate(Vector2[] points, Vector2 nose, float length, float face, float angle)
        {
            if (angle == 0f) return;
            var pivot = new Vector2(nose.x - face * length * .5f, nose.y);
            for (var i = 0; i < points.Length; i++)
                points[i] = Turn(points[i], pivot, pivot, Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private static Vector2 Turn(Vector2 point, Vector2 from, Vector2 to, float cos, float sin)
        {
            var rel = point - from;
            return to + new Vector2(rel.x * cos - rel.y * sin, rel.x * sin + rel.y * cos);
        }

        private static void Lump(Vector2 center, float radius, float scale, float seed, float turn, int count)
        {
            Shape.Clear();
            for (var i = 0; i < count; i++)
            {
                var angle = i / (float)count * Mathf.PI * 2f + turn;
                var reach = radius * scale * (.72f + .28f * Hash(i + seed));
                Shape.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach);
            }
        }

        private static void DrawBar(RangeInk ink, RangeLook look, Vector2 tail, Vector2 head, float from, float to,
            float start, float end, float half)
        {
            if (end <= start) return;
            Shape.Clear();
            Shape.Add(new Vector2(start, -half));
            Shape.Add(new Vector2(end, -half));
            Shape.Add(new Vector2(end, half));
            Shape.Add(new Vector2(start, half));
            DrawClipped(ink, look, tail, head, from, to);
        }

        private static void DrawClipped(RangeInk ink, RangeLook look, Vector2 tail, Vector2 head, float from, float to)
        {
            Clip(Shape, from, 1f, ClipMid);
            Clip(ClipMid, to, -1f, Clipped);
            var axis = head - tail;
            var dir = axis / axis.magnitude;
            for (var i = 0; i < Clipped.Count; i++)
                Clipped[i] = Turn(Clipped[i], Vector2.zero, tail, dir.x, dir.y);
            ink.FillPolygon(Clipped, look.Ink);
        }

        // Keeps the side of the edge that the sign points to.
        private static void Clip(List<Vector2> source, float edge, float sign, List<Vector2> dest)
        {
            dest.Clear();
            for (var i = 0; i < source.Count; i++)
            {
                var prev = source[(i + source.Count - 1) % source.Count];
                var point = source[i];
                var inside = (point.x - edge) * sign >= 0f;
                if (inside != (prev.x - edge) * sign >= 0f)
                    dest.Add(new Vector2(edge,
                        prev.y + (point.y - prev.y) * ((edge - prev.x) / (point.x - prev.x))));
                if (inside) dest.Add(point);
            }
        }
    }
}
