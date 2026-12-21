using System;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Screens
{
    internal static class ScreenKit
    {
        internal static readonly Color Ink = new(.93f, .94f, .93f);
        internal static readonly Color Muted = new(.70f, .74f, .81f);
        internal static readonly Color Line = new(.84f, .87f, .93f, .25f);
        internal static readonly Color Paint = new(.91f, .91f, .85f);
        internal static readonly Color Backing = new(.047f, .078f, .153f, .9f);
        internal static readonly Color Hover = new(1f, 1f, 1f, .08f);

        private static readonly Color DimColor = new(.047f, .078f, .153f, .55f);

        internal static Canvas Canvas(GameObject go,
            CanvasScaler.ScreenMatchMode match = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight)
        {
            var canvas = ScaledCanvas(go, match);
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        internal static Canvas ScaledCanvas(GameObject go, CanvasScaler.ScreenMatchMode match)
        {
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = match;
            scaler.matchWidthOrHeight = .5f;
            return canvas;
        }

        internal static RectTransform Centered(Transform parent, string name, float width, float height, float y) =>
            Place(parent, name, new Vector2(.5f, .5f), new Vector2(0f, y), width, height);

        internal static RectTransform Box(Transform parent, string name, float x, float y, float width, float height) =>
            Place(parent, name, new Vector2(0, 1), new Vector2(x, -y), width, height);

        private static RectTransform Place(Transform parent, string name, Vector2 pin, Vector2 at, float width,
            float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.anchorMin = rect.anchorMax = rect.pivot = pin;
            rect.anchoredPosition = at;
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        internal static Image Fill(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static Text Label(RectTransform rect, string value, int size, Color color, Font font,
            TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            // Truncate drops a whole line taller than its box.
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        internal static void Frame(RectTransform rect)
        {
            var width = rect.sizeDelta.x;
            var height = rect.sizeDelta.y;
            Fill(Box(rect, "Top", 0, 0, width, 1), Line);
            Fill(Box(rect, "Bottom", 0, height - 1, width, 1), Line);
            Fill(Box(rect, "Left", 0, 0, 1, height), Line);
            Fill(Box(rect, "Right", width - 1, 0, 1, height), Line);
        }

        internal static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>Covers the whole parent and stops clicks reaching what is behind it.</summary>
        internal static Image Cover(Transform parent, string name, Color color)
        {
            var rect = Box(parent, name, 0f, 0f, 0f, 0f);
            Stretch(rect);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        internal static void Dim(Transform parent) => Cover(parent, "Dim", DimColor);

        /// <summary>One line of a plain menu: a backed, framed button with its caption and its key.</summary>
        internal static void Option(Transform parent, string name, string caption, string key, float y, Font font,
            Action press)
        {
            var box = Centered(parent, name, 216f, 38f, y);
            Fill(box, Backing);
            Button(box, press);
            Frame(box);
            Label(Box(box, "Option", 14, 0, 140, 38), caption, 11, Ink, font);
            Label(Box(box, "Key", 140, 0, 62, 38), key, 11, Muted, font, TextAnchor.MiddleRight);
        }

        internal static UnityEngine.UI.Button Button(RectTransform rect, Action onClick, Color? hover = null)
        {
            var overlay = Box(rect, "Hover", 0, 0, rect.sizeDelta.x, rect.sizeDelta.y);
            var image = overlay.gameObject.AddComponent<Image>();
            image.color = hover ?? Hover;

            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = Color.clear;
            colors.selectedColor = Color.clear;
            colors.highlightedColor = Color.white;
            colors.pressedColor = Color.white;
            colors.fadeDuration = 0f;
            button.colors = colors;
            button.onClick.AddListener(() => onClick());
            return button;
        }
    }
}
