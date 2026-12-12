using UnityEngine;
using UnityEngine.UI;

namespace UI.Prompts
{
    public sealed class KeyPrompt : MonoBehaviour
    {
        private const int WordSize = 12;
        private const int KeySize = 10;
        private const float Height = 18f;
        private const float Gap = 5f;
        private const float CapPadding = 4f;
        private const float CapHeight = 15f;
        private const float Edge = 1f;
        private const float CalloutPadding = 12f;
        private const float CalloutHeight = 38f;
        private const float CalloutLineHeight = 24f;
        internal static readonly Color32 CalloutBackground = new(13, 19, 25, 245);
        private static readonly Color32 KeyInk = new(13, 19, 25, 255);

        private Text press;
        private Text key;
        private Text action;
        private RectTransform cap;
        private Image icon;
        private bool callout;

        public string Key => key.text;
        public string Action { get; private set; }

        public static KeyPrompt Create(Transform parent, Font keyFont, Font wordFont, Material textMaterial,
            string key, string action, string verb = "PRESS", Sprite icon = null, Color? keyFill = null)
        {
            var go = new GameObject("KeyPrompt", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var prompt = go.AddComponent<KeyPrompt>();
            prompt.callout = keyFill.HasValue;
            if (prompt.callout)
            {
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .37f);
                rect.pivot = new Vector2(.5f, .5f);
                rect.anchoredPosition = Vector2.zero;
                Fill(go, CalloutBackground);
            }

            var wordSize = prompt.callout ? 16 : WordSize;
            prompt.press = CreateText(go.transform, "Press", wordFont, textMaterial, wordSize);
            prompt.press.text = verb;

            prompt.cap = (RectTransform)new GameObject("Key cap", typeof(RectTransform)).transform;
            prompt.cap.gameObject.layer = go.layer;
            prompt.cap.SetParent(go.transform, false);
            if (keyFill.HasValue)
                Fill(prompt.cap.gameObject, keyFill.Value);
            else
            {
                CreateEdge(prompt.cap, "Top", new Vector2(0f, 1f), Vector2.one);
                CreateEdge(prompt.cap, "Bottom", Vector2.zero, new Vector2(1f, 0f));
                CreateEdge(prompt.cap, "Left", Vector2.zero, new Vector2(0f, 1f));
                CreateEdge(prompt.cap, "Right", new Vector2(1f, 0f), Vector2.one);
            }
            prompt.key = CreateText(prompt.cap, "Key", keyFont, textMaterial, prompt.callout ? 14 : KeySize);
            if (prompt.callout) prompt.key.color = KeyInk;
            prompt.key.rectTransform.anchorMin = Vector2.zero;
            prompt.key.rectTransform.anchorMax = Vector2.one;
            prompt.key.rectTransform.sizeDelta = Vector2.zero;

            prompt.action = CreateText(go.transform, "Action", wordFont, textMaterial, wordSize);
            prompt.icon = new GameObject("Icon", typeof(RectTransform)).AddComponent<Image>();
            prompt.icon.gameObject.layer = go.layer;
            prompt.icon.transform.SetParent(go.transform, false);
            prompt.icon.rectTransform.sizeDelta = Vector2.one * Height;
            prompt.icon.preserveAspect = true;
            prompt.icon.raycastTarget = false;
            prompt.icon.enabled = false;
            prompt.Set(key, action, icon);
            return prompt;
        }

        public void Set(string key, string action, Sprite icon = null)
        {
            if (key == Key && action == Action && icon == this.icon.sprite) return;
            this.icon.sprite = icon;
            this.icon.enabled = icon != null;
            this.key.text = key;
            Action = action;
            this.action.text = $"TO {action}";

            var pressWidth = press.preferredWidth;
            var capWidth = this.key.preferredWidth + 2f * (callout ? 7f : CapPadding);
            var actionWidth = this.action.preferredWidth;
            var width = pressWidth + capWidth + actionWidth + 2f * Gap + (icon ? Height + Gap : 0f);
            ((RectTransform)transform).sizeDelta = callout
                ? new Vector2(width + 2f * CalloutPadding, CalloutHeight)
                : new Vector2(width, Height);
            var x = -width / 2f;
            if (icon) Place(this.icon.rectTransform, ref x, Height, Height);
            var lineHeight = callout ? CalloutLineHeight : Height;
            Place(press.rectTransform, ref x, pressWidth, lineHeight);
            Place(cap, ref x, capWidth, callout ? CalloutLineHeight : CapHeight);
            Place(this.action.rectTransform, ref x, actionWidth, lineHeight);
        }

        private static void Fill(GameObject go, Color color)
        {
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        private static void Place(RectTransform piece, ref float x, float width, float height)
        {
            piece.anchorMin = piece.anchorMax = new Vector2(.5f, .5f);
            piece.pivot = new Vector2(0f, .5f);
            piece.anchoredPosition = new Vector2(x, 0f);
            piece.sizeDelta = new Vector2(width, height);
            x += width + Gap;
        }

        private static Text CreateText(Transform parent, string name, Font font, Material material, int size)
        {
            var text = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            text.gameObject.layer = parent.gameObject.layer;
            text.transform.SetParent(parent, false);
            text.font = font;
            text.material = material;
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        // Side edges stop short of the top and bottom so faded corners never double-blend.
        private static void CreateEdge(RectTransform cap, string name, Vector2 anchorMin, Vector2 anchorMax)
        {
            var edge = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            edge.gameObject.layer = cap.gameObject.layer;
            edge.transform.SetParent(cap, false);
            var vertical = anchorMin.x == anchorMax.x;
            edge.rectTransform.anchorMin = anchorMin;
            edge.rectTransform.anchorMax = anchorMax;
            edge.rectTransform.pivot = (anchorMin + anchorMax) / 2f;
            edge.rectTransform.anchoredPosition = Vector2.zero;
            edge.rectTransform.sizeDelta = vertical ? new Vector2(Edge, -2f * Edge) : new Vector2(0f, Edge);
            edge.color = Color.white;
            edge.raycastTarget = false;
        }
    }
}
