using System.Collections.Generic;
using UnityEngine;

namespace UI.Hangar.Displays.Range
{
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
        private static readonly Vector2[] Hull = new Vector2[4];
        private static readonly Vector2[] JetPoints = new Vector2[3];
        private static readonly Vector2[] Triangle = new Vector2[3];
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

        public static void CautionTriangle(RangeInk ink, Vector2 origin, Color color)
        {
            Triangle[0] = origin + new Vector2(12f, 2f);
            Triangle[1] = origin + new Vector2(23f, 21f);
            Triangle[2] = origin + new Vector2(1f, 21f);
            ink.StrokePolyline(Triangle, 3f, color, true);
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
