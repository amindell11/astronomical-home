using System;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Comms
{
    public sealed class CommLine : MonoBehaviour
    {
        private const int FontSize = 12;
        private const float Width = 560f;
        private const float Height = 18f;
        private const float BottomY = 92f;

        private CanvasGroup group;
        private Text text;
        private CommMessage? shown;
        private float shownAt = float.NegativeInfinity;
        private float holdSeconds;
        private float fadeSeconds;
        private float? pausedAt;
        private float pausedSeconds;

        public event Action Shown;

        public float PlaybackTime => (pausedAt ?? Time.unscaledTime) - pausedSeconds;
        public bool Paused => pausedAt.HasValue;
        public bool Speaking => group.alpha > 0f;
        public string Line => shown?.Plain ?? string.Empty;
        public Color SpeakerColor => shown?.SpeakerColor ?? Color.clear;

        public static CommLine Create(Transform parent, Font font, Material textMaterial, float bottom = BottomY)
        {
            var go = new GameObject("Comm line", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            // Own canvas and group: the recap hides and fades the HUD right after a death.
            go.AddComponent<Canvas>();
            var line = go.AddComponent<CommLine>();
            line.group = go.AddComponent<CanvasGroup>();
            line.group.ignoreParentGroups = true;
            line.group.alpha = 0f;

            line.text = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            line.text.gameObject.layer = go.layer;
            line.text.transform.SetParent(go.transform, false);
            line.text.font = font;
            line.text.material = textMaterial;
            line.text.fontSize = FontSize;
            line.text.color = Color.white;
            line.text.alignment = TextAnchor.UpperCenter;
            line.text.horizontalOverflow = HorizontalWrapMode.Wrap;
            line.text.verticalOverflow = VerticalWrapMode.Overflow;
            line.text.raycastTarget = false;
            line.text.supportRichText = true;
            line.text.text = string.Empty;
            var textRect = line.text.rectTransform;
            textRect.anchorMin = textRect.anchorMax = new Vector2(.5f, 0f);
            textRect.pivot = new Vector2(.5f, 0f);
            textRect.anchoredPosition = new Vector2(0f, bottom);
            textRect.sizeDelta = new Vector2(Width, Height);
            return line;
        }

        public void Show(CommMessage message, float holdSeconds, float fadeSeconds)
        {
            shown = message;
            text.text = "<color=#" + ColorUtility.ToHtmlStringRGB(message.SpeakerColor) + ">" + message.Speaker +
                "</color>: " + message.Text;
            this.holdSeconds = holdSeconds;
            this.fadeSeconds = fadeSeconds;
            shownAt = PlaybackTime;
            group.alpha = 1f;
            Shown?.Invoke();
        }

        public void SetPaused(bool paused)
        {
            if (Paused == paused) return;
            if (paused) pausedAt = Time.unscaledTime;
            else
            {
                pausedSeconds += Time.unscaledTime - pausedAt.Value;
                pausedAt = null;
            }
            Update();
        }

        public void Clear()
        {
            shownAt = float.NegativeInfinity;
            shown = null;
            text.text = string.Empty;
            group.alpha = 0f;
        }

        private void Update() => group.alpha = Paused ? 0f :
            1f - Mathf.Clamp01((PlaybackTime - shownAt - holdSeconds) / Mathf.Max(fadeSeconds, Mathf.Epsilon));
    }
}
