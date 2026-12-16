using System;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Displays
{
    public sealed class HangarStatBar : MonoBehaviour
    {
        private const float EaseSeconds = .33f;

        [SerializeField]
        [Tooltip("Rank cells in fill order, outer cell first. Show lights rank divided by the cell count, easing over a third of a second.")]
        private Image[] segments;

        internal float Fill { get; private set; }
        internal float Target { get; private set; }
        internal int Rank => Mathf.RoundToInt(Target * segments.Length);

        private void Awake()
        {
            if (segments == null || segments.Length == 0)
                throw new InvalidOperationException("HangarStatBar needs its segments.");
            Paint();
        }

        public void Show(int rank) => Target = (float)rank / segments.Length;

        private void Update()
        {
            if (Mathf.Approximately(Fill, Target)) return;
            Fill = Mathf.MoveTowards(Fill, Target, Time.unscaledDeltaTime / EaseSeconds);
            Paint();
        }

        private void Paint()
        {
            var lit = Fill * segments.Length;
            for (var i = 0; i < segments.Length; i++)
                segments[i].color = Color.Lerp(HangarPalette.Unlit, HangarPalette.BlueWhite, Mathf.Clamp01(lit - i));
        }
    }
}
