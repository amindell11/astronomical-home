using UnityEngine;
using UnityEngine.UI;

namespace UI.Placement
{
    internal static class HudKit
    {
        internal static RectTransform Nest(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        internal static T Nest<T>(Transform parent, string name) where T : Component =>
            Nest(parent, name).gameObject.AddComponent<T>();

        internal static Image Fill(Transform parent, string name, Color color)
        {
            var image = Nest<Image>(parent, name);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static Text Label(Transform parent, string name, Font font, Material material, int size, Color color,
            TextAnchor alignment)
        {
            var text = Nest<Text>(parent, name);
            text.font = font;
            text.material = material;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            return text;
        }

        internal static void Anchor(RectTransform rect, Vector2 at) =>
            rect.anchorMin = rect.anchorMax = rect.pivot = at;

        internal static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
        }
    }
}
