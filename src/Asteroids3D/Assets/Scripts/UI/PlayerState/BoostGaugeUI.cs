using Ships.Command;
using UnityEngine;
using UnityEngine.UI;

namespace UI.PlayerState
{
    /// <summary>
    /// Draws the keystone's cooldown as a radial fill, and as two half arcs, one per
    /// charge, when the kit has two, shading the part of each half that is not lit.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class BoostGaugeUI : MonoBehaviour
    {
        [Tooltip("Share of the circle left open at the end of each half arc when the keystone has two charges.")]
        [SerializeField, Range(0f, .1f)] private float chargeGap = .02f;

        [Tooltip("Tint drawn over the track where a charge is spent or still refilling, when the keystone has two charges.")]
        [SerializeField] private Color spentShade = new Color(0.043f, 0.078f, 0.149f, 0.85f);

        [Header("Colors")]
        [Tooltip("Fill tint while the cooldown is running.")]
        [SerializeField] private Color coolingColor = new Color(0.25f, 0.45f, 0.6f, 0.6f);

        [Tooltip("Fill tint once boost is ready.")]
        [SerializeField] private Color readyColor = new Color(0.1f, 0.9f, 1f, 0.9f);

        [Tooltip("Pulses per second between the cooling and ready tints while the keystone waits for a follow-up press.")]
        [SerializeField, Min(0.1f)] private float followUpPulseHz = 4f;

        private Image fill;
        private Quaternion upright;
        private Image left;
        private Image rightShade;
        private Image leftShade;
        private IShipStatus status;

        private void Awake()
        {
            fill = GetComponent<Image>();
            upright = fill.rectTransform.localRotation;
        }

        public void Initialize(IShipStatus status)
        {
            this.status = status;
            Apply();
        }

        private void Update()
        {
            if (status == null) return;
            Apply();
        }

        private void Apply()
        {
            if (!fill) return;

            if (status == null)
            {
                fill.fillAmount = 0f;
                fill.rectTransform.localRotation = upright;
                if (left) left.enabled = false;
                if (rightShade) rightShade.enabled = false;
                if (leftShade) leftShade.enabled = false;
                return;
            }

            var ready = 1f - status.BoostCooldownPct;
            var colour = status.KeystoneFollowUpOpen
                ? Color.Lerp(coolingColor, readyColor, 0.5f + 0.5f * Mathf.Cos(Time.unscaledTime * followUpPulseHz * Mathf.PI * 2f))
                : status.BoostAvailable ? readyColor : coolingColor;
            fill.color = colour;
            if (status.KeystoneCharges < 2)
            {
                if (left) left.enabled = false;
                if (rightShade) rightShade.enabled = false;
                if (leftShade) leftShade.enabled = false;
                fill.fillAmount = ready;
                fill.rectTransform.localRotation = upright;
                return;
            }

            if (!left) left = CreateArc("Left charge", (int)Image.Origin360.Bottom, fill.fillClockwise);
            if (!rightShade) rightShade = CreateArc("Right charge shade", (int)Image.Origin360.Bottom, false);
            if (!leftShade) leftShade = CreateArc("Left charge shade", (int)Image.Origin360.Top, false);
            left.enabled = true;
            rightShade.enabled = true;
            leftShade.enabled = true;
            left.color = colour;
            rightShade.color = spentShade;
            leftShade.color = spentShade;
            var half = .5f - chargeGap;
            // Each gap trails its arc; half a gap clockwise centres both on the vertical axis.
            fill.rectTransform.localRotation = upright * Quaternion.Euler(0f, 0f, -chargeGap * 180f);
            var open = status.KeystoneFollowUpOpen;
            // The left half is the first charge: it spends first and refills first.
            left.fillAmount = open ? 0f : half * Mathf.Clamp01(ready * 2f);
            fill.fillAmount = open ? half : half * Mathf.Clamp01(ready * 2f - 1f);
            rightShade.fillAmount = .5f - fill.fillAmount;
            leftShade.fillAmount = .5f - left.fillAmount;
        }

        private Image CreateArc(string name, int fillOrigin, bool clockwise)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = fill.gameObject.layer;
            go.transform.SetParent(fill.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            var image = go.AddComponent<Image>();
            image.sprite = fill.sprite;
            image.material = fill.material;
            image.type = fill.type;
            image.fillMethod = fill.fillMethod;
            image.fillClockwise = clockwise;
            image.preserveAspect = fill.preserveAspect;
            image.raycastTarget = false;
            image.fillOrigin = fillOrigin;
            return image;
        }
    }
}
