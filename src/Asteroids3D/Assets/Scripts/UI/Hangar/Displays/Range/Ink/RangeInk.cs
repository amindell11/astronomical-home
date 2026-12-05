using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Displays.Range
{
    /// <summary>
    /// Immediate-mode mesh for one range glass. Callers pass design pixels with a top-left origin;
    /// the mesh writes them in the rect's own space.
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

        public void Clear()
        {
            marks.Clear();
            SetVerticesDirty();
        }

        public void FillPolygon(IReadOnlyList<Vector2> points, Color color)
        {
            if (points.Count < 3) return;
            var tint = (Color32)color;
            for (var i = 1; i < points.Count - 1; i++)
                AddTri(points[0], points[i], points[i + 1], tint);
            SetVerticesDirty();
        }

        public void FillRect(float x, float y, float width, float height, Color color)
        {
            FillQuad(new Vector2(x, y), new Vector2(x + width, y), new Vector2(x + width, y + height),
                new Vector2(x, y + height), color);
            SetVerticesDirty();
        }

        public void Stroke(Vector2 a, Vector2 b, float width, Color color)
        {
            var delta = b - a;
            var length = delta.magnitude;
            if (length <= 1e-4f || width <= 0f) return;
            var dir = delta / length;
            var normal = new Vector2(-dir.y, dir.x) * (width * .5f);
            var cap = dir * (width * .5f);
            var start = a - cap;
            var end = b + cap;
            FillQuad(start - normal, start + normal, end + normal, end - normal, color);
            SetVerticesDirty();
        }

        public void StrokePolyline(IReadOnlyList<Vector2> points, float width, Color color, bool closed)
        {
            var count = points.Count;
            if (count < 2 || width <= 0f) return;
            var half = width * .5f;
            var work = new Vector2[count];
            for (var i = 0; i < count; i++) work[i] = points[i];
            if (!closed)
            {
                var startDir = work[1] - work[0];
                var startLen = startDir.magnitude;
                if (startLen > 1e-4f) work[0] -= startDir / startLen * half;
                var endDir = work[count - 1] - work[count - 2];
                var endLen = endDir.magnitude;
                if (endLen > 1e-4f) work[count - 1] += endDir / endLen * half;
            }

            var left = new Vector2[count];
            var right = new Vector2[count];
            for (var i = 0; i < count; i++)
            {
                Vector2 prev;
                Vector2 next;
                if (closed)
                {
                    prev = work[(i + count - 1) % count];
                    next = work[(i + 1) % count];
                }
                else if (i == 0)
                {
                    prev = work[0] - (work[1] - work[0]);
                    next = work[1];
                }
                else if (i == count - 1)
                {
                    prev = work[count - 2];
                    next = work[count - 1] + (work[count - 1] - work[count - 2]);
                }
                else
                {
                    prev = work[i - 1];
                    next = work[i + 1];
                }

                Offset(prev, work[i], next, half, out left[i], out right[i]);
            }

            var edges = closed ? count : count - 1;
            for (var i = 0; i < edges; i++)
            {
                var j = (i + 1) % count;
                FillQuad(left[i], left[j], right[j], right[i], color);
            }

            SetVerticesDirty();
        }

        public void Ring(Vector2 center, float radius, float width, Color color)
        {
            if (radius <= 0f || width <= 0f) return;
            const int segments = 48;
            var outer = radius + width * .5f;
            var inner = Mathf.Max(0f, radius - width * .5f);
            for (var i = 0; i < segments; i++)
            {
                var a0 = i * Mathf.PI * 2f / segments;
                var a1 = (i + 1) * Mathf.PI * 2f / segments;
                var c0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                var c1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                FillQuad(center + c0 * inner, center + c0 * outer, center + c1 * outer, center + c1 * inner, color);
            }

            SetVerticesDirty();
        }

        public void Disc(Vector2 center, float radius, Color color)
        {
            if (radius <= 0f) return;
            const int segments = 24;
            var tint = (Color32)color;
            var prev = center + new Vector2(radius, 0f);
            for (var i = 1; i <= segments; i++)
            {
                var angle = i * Mathf.PI * 2f / segments;
                var next = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                AddTri(center, prev, next, tint);
                prev = next;
            }

            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            var count = marks.Count;
            for (var i = 0; i < count; i++)
            {
                var mark = marks[i];
                mesh.AddVert(new Vector3(rect.xMin + mark.Point.x, rect.yMax - mark.Point.y, 0f), mark.Color,
                    Vector2.zero);
            }

            for (var i = 0; i + 2 < count; i += 3)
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

        private static void Offset(Vector2 prev, Vector2 point, Vector2 next, float half, out Vector2 left,
            out Vector2 right)
        {
            var inward = point - prev;
            var outward = next - point;
            var inLen = inward.magnitude;
            var outLen = outward.magnitude;
            if (inLen < 1e-5f || outLen < 1e-5f)
            {
                var dir = inLen >= outLen ? inward / Mathf.Max(inLen, 1e-5f) : outward / Mathf.Max(outLen, 1e-5f);
                var normal = new Vector2(-dir.y, dir.x);
                left = point + normal * half;
                right = point - normal * half;
                return;
            }

            inward /= inLen;
            outward /= outLen;
            var n0 = new Vector2(-inward.y, inward.x);
            var n1 = new Vector2(-outward.y, outward.x);
            var miter = n0 + n1;
            var miterLen = miter.magnitude;
            if (miterLen < 1e-4f)
            {
                left = point + n0 * half;
                right = point - n0 * half;
                return;
            }

            miter /= miterLen;
            var denom = Vector2.Dot(miter, n0);
            var scale = Mathf.Abs(denom) < 1e-4f ? half : half / denom;
            const float limit = 10f;
            if (Mathf.Abs(scale) > half * limit)
                scale = Mathf.Sign(scale) * half * limit;
            left = point + miter * scale;
            right = point - miter * scale;
        }
    }
}
