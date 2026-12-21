using System;
using UI.Placement;
using UI.Projection;
using UI.Screens.Windows;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Elites
{
    /// <summary>
    /// The achievement card shown when an elite kill earns a ship: a green SHIP UNLOCKED tag between
    /// two rules that draw outward, the ship's name, and where to find it. It sits above centre so the
    /// companion's comm line below can comment on it.
    /// </summary>
    public sealed class ShipUnlockBanner : MonoBehaviour
    {
        private const float HoldSeconds = 4.2f;
        private const float FadeIn = .22f;
        private const float FadeOut = .6f;
        private const float RuleDrawSeconds = .4f;
        private const float RuleWidth = 64f;
        private const float RuleGap = 52f;
        private const float Lift = 64f;

        private CanvasGroup group;
        private Text shipName;
        private RectTransform leftRule;
        private RectTransform rightRule;
        private float shownAt = float.NegativeInfinity;

        public static ShipUnlockBanner Create(Transform parent, Font labelFont, Font headingFont, Material textMaterial,
            CanopyProjection projection, Func<bool> isVisible)
        {
            if (isVisible == null) throw new ArgumentNullException(nameof(isVisible));

            var root = HudKit.Nest(parent, "ShipUnlockBanner");
            root.anchoredPosition = new Vector2(0f, Lift);
            root.sizeDelta = new Vector2(420f, 60f);

            // The fade gets its own group: InstrumentAppear owns the root's alpha.
            var card = HudKit.Nest(root, "Card");
            HudKit.Stretch(card);

            var banner = root.gameObject.AddComponent<ShipUnlockBanner>();
            banner.group = card.gameObject.AddComponent<CanvasGroup>();
            banner.group.alpha = 0f;
            banner.group.interactable = banner.group.blocksRaycasts = false;

            var tag = CreateText(card, "Tag", labelFont, textMaterial, 9, 14f, WindowKit.Good);
            tag.text = "SHIP UNLOCKED";
            banner.leftRule = CreateRule(card, "Left rule", -RuleGap, new Vector2(1f, .5f));
            banner.rightRule = CreateRule(card, "Right rule", RuleGap, new Vector2(0f, .5f));
            banner.shipName = CreateText(card, "Ship name", headingFont, textMaterial, 18, -4f, WindowKit.Ink);
            var where = CreateText(card, "Where", labelFont, textMaterial, 7, -22f, WindowKit.Dim);
            where.text = "NOW IN YOUR HANGAR";

            InstrumentAppear.Attach(root.gameObject, projection, () => banner.group.alpha > 0f && isVisible());
            return banner;
        }

        private static Text CreateText(Transform parent, string name, Font font, Material material, int size, float y,
            Color color)
        {
            var text = HudKit.Label(parent, name, font, material, size, color, TextAnchor.MiddleCenter);
            text.rectTransform.anchoredPosition = new Vector2(0f, y);
            text.rectTransform.sizeDelta = new Vector2(420f, size + 8f);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return text;
        }

        // Pivoted on its inner end, so growing its width draws it outward from the tag.
        private static RectTransform CreateRule(Transform parent, string name, float x, Vector2 pivot)
        {
            var rect = HudKit.Fill(parent, name, WindowKit.Good).rectTransform;
            rect.pivot = pivot;
            rect.anchoredPosition = new Vector2(x, 14f);
            rect.sizeDelta = new Vector2(0f, .75f);
            return rect;
        }

        public void Show(string ship)
        {
            if (string.IsNullOrWhiteSpace(ship)) throw new ArgumentException("An unlocked ship needs a name.", nameof(ship));
            shipName.text = ship.ToUpperInvariant();
            shownAt = Time.unscaledTime;
            Apply();
        }

        private void LateUpdate() => Apply();

        private void Apply()
        {
            var elapsed = Time.unscaledTime - shownAt;
            group.alpha = Mathf.Clamp01(Mathf.Min(elapsed / FadeIn, (HoldSeconds - elapsed) / FadeOut));
            var drawn = RuleWidth * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / RuleDrawSeconds));
            leftRule.sizeDelta = rightRule.sizeDelta = new Vector2(drawn, .75f);
        }
    }
}
