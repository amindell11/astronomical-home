using UnityEngine;
using UnityEngine.UI;

namespace UI.Comms
{
    internal sealed class InPersonCommView : ICommView
    {
        private readonly Image portrait;
        private readonly Text line;

        internal InPersonCommView(Transform root, Font font, Material textMaterial)
        {
            portrait = Nest(root, "Portrait", new Vector2(-22f, -20f), new Vector2(92.5f, 167.5f), Vector2.zero)
                .gameObject.AddComponent<Image>();
            portrait.raycastTarget = false;
            portrait.preserveAspect = true;
            portrait.enabled = false;

            var rect = Nest(root, "Text", new Vector2(85f, 6f), new Vector2(700f, 16f), Vector2.zero);
            line = rect.gameObject.AddComponent<Text>();
            line.font = font;
            line.material = textMaterial;
            line.fontSize = 12;
            line.alignment = TextAnchor.LowerLeft;
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
            line.verticalOverflow = VerticalWrapMode.Overflow;
            line.supportRichText = true;
            line.color = Color.white;
            line.raycastTarget = false;
            var shadow = line.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, .6f);
            shadow.effectDistance = new Vector2(1f, -1f);
        }

        internal Sprite Portrait => portrait.enabled ? portrait.sprite : null;
        internal string Text => line.text;

        public void Show(CommMessage message)
        {
            portrait.sprite = message.Portrait;
            portrait.enabled = message.Portrait != null;
            line.text = "<color=#" + ColorUtility.ToHtmlStringRGB(message.SpeakerColor) + ">" + message.Speaker +
                ":</color> " + message.Text;
        }

        public void Tick(float playbackTime, float elapsed) { }

        public void Clear()
        {
            line.text = string.Empty;
            portrait.sprite = null;
            portrait.enabled = false;
        }

        private static RectTransform Nest(Transform parent, string name, Vector2 position, Vector2 size, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
