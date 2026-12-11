using System;
using System.Collections.Generic;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
    internal readonly struct IdleDrift
    {
        public IdleDrift(float x, float y, float angle)
        {
            X = x;
            Y = y;
            Angle = angle;
        }

        public float X { get; }
        public float Y { get; }
        public float Angle { get; }
    }

    internal static class RangeShapes
    {
        private static readonly Vector2[] KitePoints =
        {
            new(0f, 0f),
            new(-.62f, .32f),
            new(-1f, 0f),
            new(-.62f, -.32f),
        };

        private static readonly Vector2 KiteMount = new(-1f, 0f);
        // Inside the kite, where its outline is cut apart.
        private const float KiteCore = -.55f;

        internal static Vector2 KiteShoulder => KitePoints[1];
        private static readonly Vector2[] Hull = new Vector2[4];
        private static readonly Vector2[] JetPoints = new Vector2[3];
        private static readonly Vector2[] Triangle = new Vector2[3];
        private static readonly Vector2[] Spark = new Vector2[4];
        private static readonly List<Vector2> Shape = new();
        private static readonly List<Vector2> ClipMid = new();
        private static readonly List<Vector2> Clipped = new();
        private static readonly List<Vector2> World = new();

        public static void Kite(RangeInk ink, Vector2 nose, float length, float face, Color color, float plume,
            float jetGap, float tau, Color jetColor)
        {
            if (plume > 0f)
            {
                var flicker = .84f + .1f * Mathf.Sin(tau * 43f + length) + .06f * Mathf.Sin(tau * 71f);
                var origin = new Vector2(nose.x + face * length * KiteMount.x - face * jetGap,
                    nose.y + length * KiteMount.y);
                Jet(ink, origin, face, plume * 2.1f * flicker, length * .13f, jetColor);
            }

            for (var i = 0; i < KitePoints.Length; i++)
            {
                var point = KitePoints[i];
                Hull[i] = new Vector2(nose.x + face * length * point.x, nose.y + length * point.y);
            }

            ink.FillPolygon(Hull, color);
        }

        public static void Jet(RangeInk ink, Vector2 origin, float face, float length, float halfWidth, Color color)
        {
            JetPoints[0] = new Vector2(origin.x, origin.y - halfWidth);
            JetPoints[1] = new Vector2(origin.x - face * length, origin.y);
            JetPoints[2] = new Vector2(origin.x, origin.y + halfWidth);
            ink.FillPolygon(JetPoints, color);
        }

        public static void Needle(RangeInk ink, Vector2 tail, Vector2 head, float from, float to, float weight,
            Color color)
        {
            var length = (head - tail).magnitude;
            if (length <= 1e-4f) return;
            var headLength = Mathf.Min(length * .3f, 2.6f * weight);
            var headHalf = .72f * weight;
            var tailHalf = .1f * weight;
            Shape.Clear();
            Shape.Add(new Vector2(length, 0f));
            Shape.Add(new Vector2(length - headLength, headHalf));
            Shape.Add(new Vector2(0f, tailHalf));
            Shape.Add(new Vector2(0f, -tailHalf));
            Shape.Add(new Vector2(length - headLength, -headHalf));
            DrawClipped(ink, tail, head, from, to, color);
        }

        public static void Slug(RangeInk ink, Vector2 tail, Vector2 head, float from, float to, float weight,
            Color color)
        {
            var length = (head - tail).magnitude;
            if (length <= 1e-4f) return;
            var body = Mathf.Min(length * .45f, 2.2f * weight);
            var nose = .6f * weight;
            var bodyHalf = .72f * weight;
            var tracerHalf = .2f * weight;
            var gap = .7f * weight;
            Shape.Clear();
            Shape.Add(new Vector2(length, 0f));
            Shape.Add(new Vector2(length - nose, bodyHalf));
            Shape.Add(new Vector2(length - body, bodyHalf));
            Shape.Add(new Vector2(length - body, -bodyHalf));
            Shape.Add(new Vector2(length - nose, -bodyHalf));
            DrawClipped(ink, tail, head, from, to, color);
            var tracer = Mathf.Max(0f, length - body - gap);
            if (tracer <= 0f) return;
            Shape.Clear();
            Shape.Add(new Vector2(0f, -tracerHalf));
            Shape.Add(new Vector2(tracer, -tracerHalf));
            Shape.Add(new Vector2(tracer, tracerHalf));
            Shape.Add(new Vector2(0f, tracerHalf));
            DrawClipped(ink, tail, head, from, to, color);
        }

        public static void HeavySlug(RangeInk ink, Vector2 tail, Vector2 head, float from, float to, float weight,
            Color color)
        {
            var length = (head - tail).magnitude;
            if (length <= 1e-4f) return;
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
            DrawClipped(ink, tail, head, from, to, color);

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
                DrawClipped(ink, tail, head, from, to, color);
            }

            var wake = back - .45f * weight;
            for (var i = 0; i < 2; i++)
            {
                var x = wake - stroke * .5f - i * .75f * weight;
                if (x - stroke * .5f < 0f) return;
                var tall = half * (.78f - .3f * i);
                Shape.Clear();
                Shape.Add(new Vector2(x - stroke * .5f, -tall));
                Shape.Add(new Vector2(x + stroke * .5f, -tall));
                Shape.Add(new Vector2(x + stroke * .5f, tall));
                Shape.Add(new Vector2(x - stroke * .5f, tall));
                DrawClipped(ink, tail, head, from, to, color);
            }
        }

        public static void CautionTriangle(RangeInk ink, Vector2 origin, Color color)
        {
            Triangle[0] = origin + new Vector2(12f, 2f);
            Triangle[1] = origin + new Vector2(23f, 21f);
            Triangle[2] = origin + new Vector2(1f, 21f);
            ink.StrokePolyline(Triangle, 3f, color, true);
        }

        public static void Pellet(RangeInk ink, Vector2 tail, Vector2 head, float from, float to, float weight,
            Color color)
        {
            var length = (head - tail).magnitude;
            if (length <= 1e-4f) return;
            var radius = .72f * weight;
            var center = length - radius;
            const int segments = 16;
            Shape.Clear();
            for (var i = 0; i < segments; i++)
            {
                var angle = i * Mathf.PI * 2f / segments;
                Shape.Add(new Vector2(center + Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius));
            }

            DrawClipped(ink, tail, head, from, to, color);
            var span = length - 2f * radius;
            if (span <= 0f) return;
            var half = .2f * weight;
            Shape.Clear();
            Shape.Add(new Vector2(0f, -half));
            Shape.Add(new Vector2(span, -half));
            Shape.Add(new Vector2(span, half));
            Shape.Add(new Vector2(0f, half));
            DrawClipped(ink, tail, head, from, to, color);
        }

        public static void Enemy(RangeInk ink, Vector2 nose, float length, float face, Color color, bool hit,
            float hitHalo, float frameWeight, Color halo, float idleSeed, float idleSway, float idleYaw,
            float shownLength, float tau, float yaw = 0f, float idleScale = 1f, float plume = 0f,
            float jetGap = 0f, Color jetColor = default)
        {
            var drift = Idle(idleSeed, idleSway, idleYaw, shownLength, tau);
            nose.x += drift.X * idleScale;
            nose.y += drift.Y * idleScale;
            var angle = yaw + face * drift.Angle * idleScale;
            if (plume > 0f)
                Jets(ink, nose, length, face, angle, plume, jetGap, tau, jetColor);
            Place(nose, length, face, 1f, angle, Hull);
            ink.FillPolygon(Hull, color);
            if (!hit || length <= 0f) return;
            Place(nose, length, face, 1f + 2f * hitHalo / length, angle, Hull);
            ink.StrokePolyline(Hull, frameWeight + .5f, halo, true);
        }

        public static void Brackets(RangeInk ink, Vector2 center, float half, float arm, float width, Color color)
        {
            if (half <= 0f || arm <= 0f || width <= 0f) return;
            Span(ink, center, -1f, -1f, half, arm, width, color);
            Span(ink, center, 1f, -1f, half, arm, width, color);
            Span(ink, center, 1f, 1f, half, arm, width, color);
            Span(ink, center, -1f, 1f, half, arm, width, color);
        }

        public static void Dart(RangeInk ink, Vector2 tip, Vector2 heading, float length, float halfWidth, Color color)
        {
            var span = heading.magnitude;
            if (span <= 1e-4f || length <= 0f) return;
            var dir = heading / span;
            var side = new Vector2(dir.y, -dir.x);
            var back = tip - dir * length;
            Triangle[0] = tip;
            Triangle[1] = back - side * halfWidth;
            Triangle[2] = back + side * halfWidth;
            ink.FillPolygon(Triangle, color);
        }

        public static void Sparks(RangeInk ink, Vector2 nose, float length, float tau, Color color)
        {
            if (length <= 0f) return;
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
                ink.StrokePolyline(Spark, 2.5f, color, false);
            }
        }

        public static void Rock(RangeInk ink, Vector2 center, float radius, bool hit, float seed, float turn,
            Color color, float hitHalo, float frameWeight, Color halo)
        {
            if (radius <= 0f) return;
            var count = radius < 9f ? 6 : 9;
            Lump(center, radius, 1f, seed, turn, count);
            ink.FillPolygon(Shape, color);
            if (!hit) return;
            Lump(center, radius, 1f + hitHalo / radius, seed, turn, count);
            ink.StrokePolyline(Shape, frameWeight + .5f, halo, true);
        }

        public static void Shatter(RangeInk ink, Vector2 nose, float length, float face, Color color, float progress)
        {
            var flown = 1f - (1f - progress) * (1f - progress);
            var shrink = 1f - progress * progress;
            var coreX = nose.x + face * length * KiteCore;
            for (var i = 0; i < KitePoints.Length; i++)
            {
                var point = KitePoints[i];
                Hull[i] = new Vector2(nose.x + face * length * point.x, nose.y + length * point.y);
            }

            for (var i = 0; i < Hull.Length; i++)
            {
                var a = Hull[i];
                var b = Hull[(i + 1) % Hull.Length];
                var mid = new Vector2((a.x + b.x + coreX) / 3f, (a.y + b.y + nose.y) / 3f);
                var fromCore = new Vector2(mid.x - coreX, mid.y - nose.y);
                var span = fromCore.magnitude;
                if (span < 1e-6f) span = 1f;
                var thrown = length * flown * (.55f + .5f * Hash(i * 3 + 1));
                var origin = new Vector2(mid.x + (fromCore.x / span + .8f) * thrown, mid.y + fromCore.y / span * thrown);
                var rot = (Hash(i + 9) - .5f) * 3f * flown;
                var cos = Mathf.Cos(rot) * shrink;
                var sin = Mathf.Sin(rot) * shrink;
                Triangle[0] = Turn(a, mid, origin, cos, sin);
                Triangle[1] = Turn(b, mid, origin, cos, sin);
                Triangle[2] = Turn(new Vector2(coreX, nose.y), mid, origin, cos, sin);
                ink.FillPolygon(Triangle, color);
            }
        }

        public static IdleDrift Idle(float seed, float sway, float yawDegrees, float shownLength, float tau)
        {
            if (sway <= 0f) return default;
            var cycles = Mathf.Max(1, Mathf.RoundToInt(shownLength / 2.4f));
            var theta = 2f * Mathf.PI * cycles * tau / shownLength + seed * 2.4f;
            return new IdleDrift(
                .35f * sway * Mathf.Sin(2f * theta),
                sway * Mathf.Sin(theta),
                yawDegrees * Mathf.Deg2Rad * Mathf.Cos(theta));
        }

        // The page's rocks and breaks use this hash, so the shapes match it.
        public static float Hash(double index)
        {
            var x = Math.Sin(index * 127.1 + 311.7) * 43758.5453;
            return (float)(x - Math.Floor(x));
        }

        private static void Jets(RangeInk ink, Vector2 nose, float length, float face, float angle, float plume,
            float jetGap, float tau, Color color)
        {
            var flicker = .84f + .1f * Mathf.Sin(tau * 43f + length) + .06f * Mathf.Sin(tau * 71f);
            var pivot = new Vector2(nose.x - face * length * .5f, nose.y);
            var origin = new Vector2(nose.x + face * length * KiteMount.x - face * jetGap,
                nose.y + length * KiteMount.y);
            var jetLength = plume * 2.1f * flicker;
            var halfWidth = length * .13f;
            var a = new Vector2(origin.x, origin.y - halfWidth);
            var b = new Vector2(origin.x - face * jetLength, origin.y);
            var c = new Vector2(origin.x, origin.y + halfWidth);
            if (angle != 0f)
            {
                a = Rotate(a, pivot, angle);
                b = Rotate(b, pivot, angle);
                c = Rotate(c, pivot, angle);
            }

            JetPoints[0] = a;
            JetPoints[1] = b;
            JetPoints[2] = c;
            ink.FillPolygon(JetPoints, color);
        }

        private static void Span(RangeInk ink, Vector2 center, float sx, float sy, float half, float arm,
            float width, Color color)
        {
            var corner = center + new Vector2(sx * half, sy * half);
            ink.Stroke(center + new Vector2(sx * half, sy * (half - arm)), corner, width, color);
            ink.Stroke(corner, center + new Vector2(sx * (half - arm), sy * half), width, color);
        }

        private static void Place(Vector2 nose, float length, float face, float scale, float angle, Vector2[] dest)
        {
            var pivot = new Vector2(nose.x - face * length * .5f, nose.y);
            for (var i = 0; i < KitePoints.Length; i++)
            {
                var point = KitePoints[i];
                var placed = new Vector2(
                    nose.x + face * length * (-.5f + scale * (point.x + .5f)),
                    nose.y + length * scale * point.y);
                dest[i] = angle == 0f ? placed : Rotate(placed, pivot, angle);
            }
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

        private static Vector2 Rotate(Vector2 point, Vector2 pivot, float radians)
        {
            var from = point - pivot;
            var cos = Mathf.Cos(radians);
            var sin = Mathf.Sin(radians);
            return pivot + new Vector2(from.x * cos - from.y * sin, from.x * sin + from.y * cos);
        }

        private static Vector2 Turn(Vector2 vertex, Vector2 mid, Vector2 origin, float cos, float sin)
        {
            var rel = vertex - mid;
            return origin + new Vector2(rel.x * cos - rel.y * sin, rel.x * sin + rel.y * cos);
        }

        private static void DrawClipped(RangeInk ink, Vector2 tail, Vector2 head, float from, float to, Color color)
        {
            var axis = head - tail;
            var length = axis.magnitude;
            if (length <= 1e-4f || Shape.Count < 3) return;
            if (from < 0f) from = 0f;
            if (to > length) to = length;
            if (to <= from) return;
            ClipSpan(Shape, from, to, Clipped);
            if (Clipped.Count < 3) return;
            var cos = axis.x / length;
            var sin = axis.y / length;
            World.Clear();
            for (var i = 0; i < Clipped.Count; i++)
            {
                var point = Clipped[i];
                World.Add(tail + new Vector2(point.x * cos - point.y * sin, point.x * sin + point.y * cos));
            }

            ink.FillPolygon(World, color);
        }

        private static void ClipSpan(List<Vector2> source, float from, float to, List<Vector2> dest)
        {
            ClipHalf(source, from, true, ClipMid);
            ClipHalf(ClipMid, to, false, dest);
        }

        private static void ClipHalf(List<Vector2> source, float edge, bool keepGreater, List<Vector2> dest)
        {
            dest.Clear();
            var count = source.Count;
            if (count == 0) return;
            var prev = source[count - 1];
            var prevIn = keepGreater ? prev.x >= edge : prev.x <= edge;
            for (var i = 0; i < count; i++)
            {
                var cur = source[i];
                var curIn = keepGreater ? cur.x >= edge : cur.x <= edge;
                if (curIn != prevIn)
                {
                    var dx = cur.x - prev.x;
                    var t = dx == 0f ? 0f : (edge - prev.x) / dx;
                    dest.Add(new Vector2(edge, prev.y + (cur.y - prev.y) * t));
                }

                if (curIn) dest.Add(cur);
                prev = cur;
                prevIn = curIn;
            }
        }
    }
}
