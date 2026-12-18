using UI.Placement;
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
            portrait = HudKit.Fill(root, "Portrait", Color.white);
            Place(portrait.rectTransform, new Vector2(-22f, -20f), new Vector2(92.5f, 167.5f));
            portrait.preserveAspect = true;
            portrait.enabled = false;

            line = HudKit.Label(root, "Text", font, textMaterial, 12, Color.white, TextAnchor.LowerLeft);
            Place(line.rectTransform, new Vector2(85f, 6f), new Vector2(700f, 16f));
            line.verticalOverflow = VerticalWrapMode.Overflow;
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

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            HudKit.Anchor(rect, Vector2.zero);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
