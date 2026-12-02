using System;
using System.Text;
using Substrate.Services.Objectives;
using UI.Projection;
using UnityEngine;
using UnityEngine.UI;

namespace UI.PlayerState
{
    /// <summary>Lists the timed boosts in force under the phase display, each with its whole seconds left.</summary>
    public sealed class BoostReadout : MonoBehaviour
    {
        private static readonly Color Colour = new(.72f, .48f, 1f, 1f);

        private readonly StringBuilder lines = new();
        private ShownBoost[] shown = Array.Empty<ShownBoost>();
        private int shownCount;
        private Text text;
        private IObjectiveService objectives;

        private struct ShownBoost
        {
            public string Label;
            public int Seconds;
        }

        public static BoostReadout Create(Transform parent, Font font, Material material, CanopyProjection projection = null,
            Func<bool> isVisible = null)
        {
            var go = new GameObject("BoostReadout", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = text.rectTransform.pivot = new Vector2(.5f, 1f);
            text.rectTransform.anchoredPosition = new Vector2(0f, -150f);
            text.rectTransform.sizeDelta = new Vector2(420f, 60f);
            text.font = font;
            text.material = material;
            text.fontSize = 9;
            text.color = Colour;
            text.alignment = TextAnchor.UpperCenter;
            text.raycastTarget = false;
            text.enabled = false;
            var readout = go.AddComponent<BoostReadout>();
            readout.text = text;
            readout.enabled = false;
            InstrumentAppear.Attach(go, projection, () => text.enabled && (isVisible?.Invoke() ?? true));
            return readout;
        }

        public void Initialize(IObjectiveService source)
        {
            objectives = source ?? throw new ArgumentNullException(nameof(source));
            enabled = true;
        }

        private void LateUpdate()
        {
            var boosts = objectives.Boosts;
            var count = boosts.Count;
            text.enabled = count > 0;
            if (count == 0) return;

            var changed = count != shownCount;
            if (!changed)
            {
                for (var i = 0; i < count; i++)
                {
                    var boost = boosts[i];
                    var seconds = WholeSecondsLeft(boost.EndsAt);
                    if (shown[i].Label != boost.Label || shown[i].Seconds != seconds)
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (!changed) return;

            if (shown.Length < count) shown = new ShownBoost[count];
            lines.Clear();
            for (var i = 0; i < count; i++)
            {
                var boost = boosts[i];
                var seconds = WholeSecondsLeft(boost.EndsAt);
                shown[i].Label = boost.Label;
                shown[i].Seconds = seconds;
                lines.Append(boost.Label.ToUpperInvariant()).Append("  ").Append(seconds).AppendLine("s");
            }

            shownCount = count;
            text.text = lines.ToString().TrimEnd();
        }

        private static int WholeSecondsLeft(float endsAt) =>
            Mathf.CeilToInt(Mathf.Max(0f, endsAt - Time.time));
    }
}
