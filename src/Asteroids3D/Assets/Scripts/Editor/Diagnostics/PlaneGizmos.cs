using Substrate;
using UnityEditor;
using UnityEngine;

namespace Diagnostics
{
    /// <summary>Plane-space shapes for the gizmo drawers.</summary>
    internal static class PlaneGizmos
    {
        private static readonly GUIStyle LabelStyle = new();

        public static void Line(Vector2 a, Vector2 b, Color color)
        {
            Gizmos.color = color;
            Gizmos.DrawLine(GamePlane.PlanePointToWorld(a), GamePlane.PlanePointToWorld(b));
        }

        public static void Ring(Vector2 center, float radius, Color color, float thickness = 0f)
        {
            Handles.color = color;
            Handles.DrawWireDisc(GamePlane.PlanePointToWorld(center), GamePlane.Normal, radius, thickness);
        }

        public static void Box(Vector2 center, Vector2 half, Color color)
        {
            var bl = center - half;
            var tr = center + half;
            var br = new Vector2(tr.x, bl.y);
            var tl = new Vector2(bl.x, tr.y);
            Line(bl, br, color);
            Line(br, tr, color);
            Line(tr, tl, color);
            Line(tl, bl, color);
        }

        public static void Fill(Vector2 min, Vector2 max, Color fill, Color outline = default) =>
            Handles.DrawSolidRectangleWithOutline(new[]
            {
                GamePlane.PlanePointToWorld(min),
                GamePlane.PlanePointToWorld(new Vector2(max.x, min.y)),
                GamePlane.PlanePointToWorld(max),
                GamePlane.PlanePointToWorld(new Vector2(min.x, max.y)),
            }, fill, outline);

        public static void DottedLine(Vector2 a, Vector2 b, Color color)
        {
            const float screenSize = 4f;
            Handles.color = color;
            Handles.DrawDottedLine(GamePlane.PlanePointToWorld(a), GamePlane.PlanePointToWorld(b), screenSize);
        }

        public static void Text(Vector2 pos, string text, Color color, int fontSize)
        {
            LabelStyle.normal.textColor = color;
            LabelStyle.fontSize = fontSize;
            Handles.Label(GamePlane.PlanePointToWorld(pos), text, LabelStyle);
        }
    }
}
