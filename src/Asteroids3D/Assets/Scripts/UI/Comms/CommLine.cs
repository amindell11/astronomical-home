using System;
using UnityEngine;

namespace UI.Comms
{
    public sealed class CommLine : MonoBehaviour
    {
        private CanvasGroup group;
        private ICommView view;
        private CommMessage? shown;
        private float shownAt = float.NegativeInfinity;
        private float holdSeconds;
        private float fadeSeconds;
        private float? pausedAt;
        private float pausedSeconds;

        public event Action Shown;
        public event Action Cleared;

        public float PlaybackTime => (pausedAt ?? Time.unscaledTime) - pausedSeconds;
        public bool Paused => pausedAt.HasValue;
        public bool Speaking => group.alpha > 0f;
        public string Line => shown?.Plain ?? string.Empty;
        public Color SpeakerColor => shown?.SpeakerColor ?? Color.clear;
        internal ICommView View => view;

        public static CommLine CreateRadio(Transform parent, Font font, Material textMaterial,
            Material portraitMaterial)
        {
            if (!portraitMaterial) throw new ArgumentNullException(nameof(portraitMaterial));
            return Build(parent, root => new RadioCommView(root, font, textMaterial, portraitMaterial));
        }

        public static CommLine CreateInPerson(Transform parent, Font font, Material textMaterial) =>
            Build(parent, root => new InPersonCommView(root, font, textMaterial));

        private static CommLine Build(Transform parent, Func<Transform, ICommView> createView)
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
            line.view = createView(go.transform);
            return line;
        }

        public void Show(CommMessage message, float holdSeconds, float fadeSeconds)
        {
            shown = message;
            this.holdSeconds = holdSeconds;
            this.fadeSeconds = fadeSeconds;
            shownAt = PlaybackTime;
            group.alpha = 1f;
            view.Show(message);
            view.Tick(shownAt, 0f);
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
            view.Clear();
            group.alpha = 0f;
            Cleared?.Invoke();
        }

        private void Update()
        {
            var playbackTime = PlaybackTime;
            var elapsed = playbackTime - shownAt;
            group.alpha = Paused ? 0f :
                1f - Mathf.Clamp01((elapsed - holdSeconds) / Mathf.Max(fadeSeconds, Mathf.Epsilon));
            if (group.alpha > 0f) view.Tick(playbackTime, elapsed);
        }
    }
}
