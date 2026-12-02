using System;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Displays
{
    public sealed class HangarStatBar : MonoBehaviour
    {
        private const float EaseSeconds = .33f;
        private static readonly Color Lit = new(.62f, .80f, 1f, 1f);
        internal static readonly Color Unlit = new(.26f, .31f, .37f, 1f);

        [SerializeField]
        [Tooltip("Rank cells in fill order, outer cell first. Show lights rank divided by the cell count, easing over a third of a second.")]
        private Image[] segments;

        private float target;
        private float shown;

        internal float Fill => shown;
        internal float Target => target;
        internal int Rank => Mathf.RoundToInt(target * segments.Length);

        private void Awake()
        {
            if (segments == null || segments.Length == 0)
                throw new InvalidOperationException("HangarStatBar needs its segments.");
            Paint();
        }

        public void Show(int rank)
        {
            target = (float)rank / segments.Length;
        }

        private void Update()
        {
            if (Mathf.Approximately(shown, target)) return;
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime / EaseSeconds);
            Paint();
        }

        private void Paint()
        {
            var lit = shown * segments.Length;
            for (var i = 0; i < segments.Length; i++)
                segments[i].color = Color.Lerp(Unlit, Lit, Mathf.Clamp01(lit - i));
        }
    }
}
