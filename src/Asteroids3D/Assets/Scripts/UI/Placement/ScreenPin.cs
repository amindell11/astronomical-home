using System.Collections.Generic;
using UnityEngine;

namespace UI.Placement
{
    /// <summary>
    /// Pins a rect to a screen pixel of the screen-space canvas whose rect is its parent.
    /// It works in screen pixels over the canvas's bottom-left corner because Unity re-aligns a
    /// Screen Space - Camera canvas to its moving camera only after LateUpdate: converting through
    /// the canvas transform trails one frame of camera travel.
    /// </summary>
    public static class ScreenPin
    {
        public static void Place(RectTransform rect, Canvas canvas, Vector2 screenPoint)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.anchoredPosition = screenPoint / canvas.scaleFactor;
        }

        /// <summary>A positive gap pins the rect above the hull, a negative one below it.</summary>
        public static void PlaceByHull(RectTransform rect, Canvas canvas, Camera worldCamera,
            IReadOnlyList<Renderer> hull, Vector3 screenPoint, float gap)
        {
            var above = gap > 0f;
            for (var i = 0; i < hull.Count; i++)
            {
                var bounds = hull[i].bounds;
                var edge = worldCamera.WorldToScreenPoint(
                    new Vector3(bounds.center.x, above ? bounds.max.y : bounds.min.y, bounds.center.z)).y;
                screenPoint.y = above ? Mathf.Max(screenPoint.y, edge) : Mathf.Min(screenPoint.y, edge);
            }
            screenPoint.y += gap * canvas.scaleFactor;
            Place(rect, canvas, screenPoint);
            rect.localScale = Vector3.one * Mathf.Clamp(17f / worldCamera.orthographicSize, .8f, 1.15f);
        }
    }
}
