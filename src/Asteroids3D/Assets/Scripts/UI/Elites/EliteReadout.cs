using System;
using Substrate.Sectors.Elements.Elites;
using UI.Placement;
using UI.Projection;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Elites
{
    public sealed class EliteReadout : MonoBehaviour
    {
        private const float BarWidth = 240f;
        private const float HullHeight = 3f;
        private const float ShieldHeight = 1.5f;
        // The extraction announcement's timings, so the two banners read as one style.
        private const float BannerSeconds = 2.05f;
        private const float BannerFadeIn = .22f;
        private const float BannerFadeOut = .45f;

        private RectTransform bar;
        private Text nameLabel;
        private Image hullFill;
        private Image shieldFill;
        private Text banner;
        private IEliteStatus elite;
        private bool wasPresent;
        private float arrivedAt = float.NegativeInfinity;

        public static EliteReadout Create(Transform parent, Font labelFont, Font headingFont, Material textMaterial,
            CanopyProjection projection, Func<bool> isVisible)
        {
            if (isVisible == null) throw new ArgumentNullException(nameof(isVisible));

            var root = HudKit.Nest(parent, "EliteReadout");
            HudKit.Stretch(root);

            var bar = HudKit.Nest(root, "Elite bar");
            HudKit.Anchor(bar, new Vector2(.5f, 1f));
            bar.anchoredPosition = new Vector2(0f, -44f);
            bar.sizeDelta = new Vector2(BarWidth, 24f);

            var nameLabel = HudKit.Label(bar, "Elite name", labelFont, textMaterial, 10, Color.white,
                TextAnchor.UpperCenter);
            HudKit.Anchor(nameLabel.rectTransform, new Vector2(.5f, 1f));
            nameLabel.rectTransform.sizeDelta = new Vector2(BarWidth, 16f);
            var shieldFill = CreateBar(bar, "Elite shield", -16f, ShieldHeight, Color.white);
            CreateBar(bar, "Elite hull track", -19.5f, HullHeight, new Color(1f, 1f, 1f, .25f));
            var hullFill = CreateBar(bar, "Elite hull", -19.5f, HullHeight, Color.white);
            InstrumentAppear.Attach(bar.gameObject, projection, isVisible);

            var banner = HudKit.Label(root, "Elite arrival", headingFont, textMaterial, 13, Color.white,
                TextAnchor.MiddleCenter);
            banner.rectTransform.sizeDelta = new Vector2(420f, 28f);
            banner.enabled = false;
            InstrumentAppear.Attach(banner.gameObject, projection,
                () => banner.enabled && banner.color.a > 0f && isVisible());

            bar.gameObject.SetActive(false);
            var readout = root.gameObject.AddComponent<EliteReadout>();
            readout.bar = bar;
            readout.nameLabel = nameLabel;
            readout.hullFill = hullFill;
            readout.shieldFill = shieldFill;
            readout.banner = banner;
            return readout;
        }

        // Left-anchored, so a fill's width reads its fraction from the bar's left end.
        private static Image CreateBar(Transform parent, string name, float y, float height, Color color)
        {
            var image = HudKit.Fill(parent, name, color);
            HudKit.Anchor(image.rectTransform, new Vector2(0f, 1f));
            image.rectTransform.anchoredPosition = new Vector2(0f, y);
            image.rectTransform.sizeDelta = new Vector2(BarWidth, height);
            return image;
        }

        /// <summary>Null unbinds and hides the readout.</summary>
        public void Bind(IEliteStatus elite)
        {
            this.elite = elite;
            wasPresent = false;
            arrivedAt = float.NegativeInfinity;
            Apply();
        }

        private void LateUpdate() => Apply();

        private void Apply()
        {
            var present = elite != null && elite.Present;
            if (present && !wasPresent)
            {
                arrivedAt = Time.unscaledTime;
                nameLabel.text = banner.text = elite.Name.ToUpperInvariant();
            }
            wasPresent = present;

            bar.gameObject.SetActive(present);
            if (present)
            {
                hullFill.rectTransform.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(elite.HullPct), HullHeight);
                shieldFill.rectTransform.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(elite.ShieldPct), ShieldHeight);
            }

            var elapsed = Time.unscaledTime - arrivedAt;
            banner.enabled = present && elapsed < BannerSeconds;
            banner.color = new Color(1f, 1f, 1f,
                Mathf.Clamp01(Mathf.Min(elapsed / BannerFadeIn, (BannerSeconds - elapsed) / BannerFadeOut)));
        }
    }
}
