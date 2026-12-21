using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Displays.Range
{
    /// <summary>
    /// Immediate-mode mesh for one range glass. Callers pass design pixels with a top-left origin;
    /// the mesh writes them in the rect's own space. Each picture starts with <see cref="Clear"/>.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RangeInk : MaskableGraphic
    {
        private struct InkVert
        {
            public Vector2 Point;
            public Color32 Color;
        }

        private readonly List<InkVert> marks = new();
        private readonly List<Vector2> line = new();

        public void Clear()
        {
            marks.Clear();
            SetVerticesDirty();
        }

        public void FillPolygon(IReadOnlyList<Vector2> points, Color color)
        {
            var tint = (Color32)color;
            for (var i = 1; i < points.Count - 1; i++)
                AddTri(points[0], points[i], points[i + 1], tint);
        }

        public void FillRect(float x, float y, float width, float height, Color color) =>
            FillQuad(new Vector2(x, y), new Vector2(x + width, y), new Vector2(x + width, y + height),
                new Vector2(x, y + height), color);

        public void Stroke(Vector2 a, Vector2 b, float width, Color color)
        {
            var delta = b - a;
            var length = delta.magnitude;
            if (length <= 1e-4f || width <= 0f) return;
            var dir = delta / length;
            var normal = Vector2.Perpendicular(dir) * (width * .5f);
            var cap = dir * (width * .5f);
            var start = a - cap;
            var end = b + cap;
            FillQuad(start - normal, start + normal, end + normal, end - normal, color);
        }

        public void StrokePolyline(IReadOnlyList<Vector2> points, float width, Color color, bool closed)
        {
            var count = points.Count;
            if (count < 2 || width <= 0f) return;
            var half = width * .5f;
            line.Clear();
            for (var i = 0; i < count; i++) line.Add(points[i]);
            if (!closed)
            {
                line[0] -= (line[1] - line[0]).normalized * half;
                line[count - 1] += (line[count - 1] - line[count - 2]).normalized * half;
            }

            Vector2 firstLeft = default, firstRight = default, lastLeft = default, lastRight = default;
            for (var i = 0; i < count; i++)
            {
                var point = line[i];
                var prev = i > 0 ? line[i - 1] : closed ? line[count - 1] : point - (line[1] - point);
                var next = i < count - 1 ? line[i + 1] : closed ? line[0] : point + (point - line[i - 1]);
                var miter = Miter(prev, point, next, half);
                var left = point + miter;
                var right = point - miter;
                if (i == 0) (firstLeft, firstRight) = (left, right);
                else FillQuad(lastLeft, left, right, lastRight, color);
                (lastLeft, lastRight) = (left, right);
            }

            if (closed) FillQuad(lastLeft, firstLeft, firstRight, lastRight, color);
        }

        public void Ring(Vector2 center, float radius, float width, Color color)
        {
            if (radius <= 0f || width <= 0f) return;
            const int segments = 48;
            var outer = radius + width * .5f;
            var inner = Mathf.Max(0f, radius - width * .5f);
            var from = Spoke(0, segments);
            for (var i = 1; i <= segments; i++)
            {
                var to = Spoke(i, segments);
                FillQuad(center + from * inner, center + from * outer, center + to * outer, center + to * inner, color);
                from = to;
            }
        }

        public void Disc(Vector2 center, float radius, Color color)
        {
            const int segments = 24;
            var tint = (Color32)color;
            for (var i = 0; i < segments; i++)
                AddTri(center, center + Spoke(i, segments) * radius, center + Spoke(i + 1, segments) * radius, tint);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            foreach (var mark in marks)
                mesh.AddVert(new Vector3(rect.xMin + mark.Point.x, rect.yMax - mark.Point.y, 0f), mark.Color,
                    Vector2.zero);
            for (var i = 0; i < marks.Count; i += 3)
                mesh.AddTriangle(i, i + 1, i + 2);
        }

        private void FillQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            var tint = (Color32)color;
            AddTri(a, b, c, tint);
            AddTri(a, c, d, tint);
        }

        private void AddTri(Vector2 a, Vector2 b, Vector2 c, Color32 color)
        {
            marks.Add(new InkVert { Point = a, Color = color });
            marks.Add(new InkVert { Point = b, Color = color });
            marks.Add(new InkVert { Point = c, Color = color });
        }

        private static Vector2 Spoke(int index, int count)
        {
            var angle = index * Mathf.PI * 2f / count;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        // From a corner to the stroke's left edge, capped so a sharp turn grows no spike.
        private static Vector2 Miter(Vector2 prev, Vector2 point, Vector2 next, float half)
        {
            const float limit = 10f;
            var inward = point - prev;
            var outward = next - point;
            var inLen = inward.magnitude;
            var outLen = outward.magnitude;
            if (inLen < 1e-5f || outLen < 1e-5f)
                return Vector2.Perpendicular(inLen >= outLen ? inward.normalized : outward.normalized) * half;

            var normal = Vector2.Perpendicular(inward / inLen);
            var miter = normal + Vector2.Perpendicular(outward / outLen);
            var miterLen = miter.magnitude;
            if (miterLen < 1e-4f) return normal * half;
            miter /= miterLen;
            return miter * Mathf.Min(half / Vector2.Dot(miter, normal), half * limit);
        }
    }
}
