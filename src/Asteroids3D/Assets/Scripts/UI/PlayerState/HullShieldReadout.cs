using System;
using Ships.Damage;
using UI.Placement;
using UI.Projection;
using UnityEngine;
using UnityEngine.UI;

namespace UI.PlayerState
{
    /// <summary>
    /// A <see cref="StatusBarUI"/> binds one resource for life, so rebinding replaces both bars.
    /// </summary>
    public sealed class HullShieldReadout : MonoBehaviour
    {
        private static readonly Vector2 BarSize = new(88f, 6f);
        private const float BarX = 56f;
        private const float BarY = 74f;
        private const float LabelY = 65f;
        private static readonly Color LabelInk = new(.953f, .949f, .875f, .6f);

        private GameObject bars;

        public static HullShieldReadout Create(Transform parent, Font font, Material material,
            CanopyProjection projection, Func<bool> isVisible)
        {
            if (isVisible == null) throw new ArgumentNullException(nameof(isVisible));

            var rect = HudKit.Nest(parent, "HullShieldReadout");
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
            rect.sizeDelta = Vector2.zero;
            Label("SHIELD", -BarX);
            Label("HULL", BarX);
            InstrumentAppear.Attach(rect.gameObject, projection, isVisible);
            return rect.gameObject.AddComponent<HullShieldReadout>();

            void Label(string caption, float x)
            {
                var text = HudKit.Label(rect, caption, font, material, 5, LabelInk, TextAnchor.MiddleCenter);
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.rectTransform.sizeDelta = new Vector2(BarSize.x, 8f);
                text.rectTransform.anchoredPosition = new Vector2(x, LabelY);
                text.text = caption;
            }
        }

        public void Initialize(IDamageEvents damage)
        {
            if (damage == null) throw new ArgumentNullException(nameof(damage));
            if (bars)
            {
                // Destroy is deferred, so a stale bar would match a same-frame lookup.
                bars.SetActive(false);
                Destroy(bars);
            }

            var rect = HudKit.Nest(transform, "Bars");
            bars = rect.gameObject;
            StatusBarUI.Create(rect, damage.Shield, StatusBarUI.ShieldTint, new Vector2(-BarX, BarY), BarSize);
            StatusBarUI.Create(rect, damage.Health, StatusBarUI.HullTint, new Vector2(BarX, BarY), BarSize,
                pulsesWhenLow: true);
        }
    }
}
