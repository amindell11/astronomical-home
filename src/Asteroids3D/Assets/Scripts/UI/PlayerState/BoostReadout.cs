using System;
using System.Text;
using Substrate.Services.Objectives;
using UI.Projection;
using UnityEngine;
using UnityEngine.UI;

namespace UI.PlayerState
{
    /// <summary>
    /// Lists the boosts in force under the phase display: a timed one with its whole seconds left, a held one
    /// as waiting for the next wave. The text flashes white once as a held boost starts counting down.
    /// </summary>
    public sealed class BoostReadout : MonoBehaviour
    {
        private static readonly Color Colour = new(.72f, .48f, 1f, 1f);
        private const float FlashSeconds = .45f;

        private readonly StringBuilder lines = new();
        private ShownBoost[] shown = Array.Empty<ShownBoost>();
        private int shownCount;
        private Text text;
        private IObjectiveService objectives;

        private struct ShownBoost
        {
            public string Label;
            public bool Held;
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

            var sinceStart = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
                sinceStart = Mathf.Min(sinceStart, Time.time - boosts[i].StartedAt);
            text.color = sinceStart < FlashSeconds ? Color.Lerp(Color.white, Colour, sinceStart / FlashSeconds) : Colour;

            var changed = count != shownCount;
            if (!changed)
            {
                for (var i = 0; i < count; i++)
                {
                    var boost = boosts[i];
                    var seconds = WholeSecondsLeft(boost);
                    if (shown[i].Label != boost.Label || shown[i].Held != boost.Held || shown[i].Seconds != seconds)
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
                var seconds = WholeSecondsLeft(boost);
                shown[i].Label = boost.Label;
                shown[i].Held = boost.Held;
                shown[i].Seconds = seconds;
                lines.Append(boost.Label.ToUpperInvariant());
                if (boost.Held) lines.AppendLine(" \u00B7 NEXT WAVE");
                else lines.Append("  ").Append(seconds).AppendLine("s");
            }

            shownCount = count;
            text.text = lines.ToString().TrimEnd();
        }

        private static int WholeSecondsLeft(SectorBoost boost) =>
            boost.Held ? 0 : Mathf.CeilToInt(Mathf.Max(0f, boost.EndsAt - Time.time));
    }
}
