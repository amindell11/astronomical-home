using System;
using System.Text;
using Substrate.Services.Objectives;
using UI.Placement;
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
        private (string Label, bool Held, int Seconds)[] shown = Array.Empty<(string, bool, int)>();
        private Text text;
        private IObjectiveService objectives;

        public static BoostReadout Create(Transform parent, Font font, Material material, CanopyProjection projection = null,
            Func<bool> isVisible = null)
        {
            var text = HudKit.Label(parent, "BoostReadout", font, material, 9, Colour, TextAnchor.UpperCenter);
            HudKit.Anchor(text.rectTransform, new Vector2(.5f, 1f));
            text.rectTransform.anchoredPosition = new Vector2(0f, -150f);
            text.rectTransform.sizeDelta = new Vector2(420f, 60f);
            text.enabled = false;
            var readout = text.gameObject.AddComponent<BoostReadout>();
            readout.text = text;
            readout.enabled = false;
            InstrumentAppear.Attach(text.gameObject, projection, () => text.enabled && (isVisible?.Invoke() ?? true));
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
            var changed = count != shown.Length;
            if (changed) shown = new (string, bool, int)[count];
            for (var i = 0; i < count; i++)
            {
                var boost = boosts[i];
                sinceStart = Mathf.Min(sinceStart, Time.time - boost.StartedAt);
                var now = (boost.Label, boost.Held, WholeSecondsLeft(boost));
                changed |= shown[i] != now;
                shown[i] = now;
            }
            text.color = sinceStart < FlashSeconds ? Color.Lerp(Color.white, Colour, sinceStart / FlashSeconds) : Colour;
            if (!changed) return;

            lines.Clear();
            foreach (var (label, held, seconds) in shown)
            {
                lines.Append(label.ToUpperInvariant());
                if (held) lines.AppendLine(" \u00B7 NEXT WAVE");
                else lines.Append("  ").Append(seconds).AppendLine("s");
            }
            text.text = lines.ToString().TrimEnd();
        }

        private static int WholeSecondsLeft(SectorBoost boost) =>
            boost.Held ? 0 : Mathf.CeilToInt(Mathf.Max(0f, boost.EndsAt - Time.time));
    }
}
