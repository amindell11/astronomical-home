using UnityEngine;
using UnityEngine.Serialization;

namespace UI.Hangar.Hardware
{
    [CreateAssetMenu(fileName = "HangarLightProfile", menuName = "Astronomical/UI/Hangar light")]
    public sealed class HangarLightProfile : ScriptableObject
    {
        [Tooltip("Faint starlight on the painted console.")]
        [SerializeField] private Color ambient = new(0.4614f, 0.4845f, 0.5271f);

        [Tooltip("Brightness of the baked emission on the painted console.")]
        [SerializeField, Range(0f, 4f)] private float emissionStrength = 1f;

        [Tooltip("How strongly the painted console answers the lights in the room. Dark paint needs more.")]
        [SerializeField, Range(0f, 40f)] private float lightResponse = 1f;

        [Tooltip("Tint on the projector lens's own glow.")]
        [SerializeField, ColorUsage(false, true)] private Color lensTint = Color.white;

        [Tooltip("Color of the light at the projector lens.")]
        [SerializeField] private Color hologramSpillColor = new(1f, .87f, .70f);

        [Tooltip("Intensity of the light at the projector lens.")]
        [SerializeField, Range(0f, 200f)] private float hologramSpill = 8.45f;

        [Tooltip("Color of the spill light at the launch button. Green while the button is armed. Raising a channel tints that spill toward it.")]
        [SerializeField] private Color launchSpillColor = new(.18f, 1f, .38f);

        [Tooltip("Intensity of the spill light at the launch button, in the console light's units. 0 to 200. Raising it throws more green light onto the console around the button.")]
        [SerializeField, Range(0f, 200f)] private float launchSpill = 30f;

        [Tooltip("HDR self-glow of the launch button's paint while launch is available. Green. Raising a channel makes that part of the glow hotter.")]
        [SerializeField, ColorUsage(false, true)] private Color launchGlow = new(.30f, 1.45f, .46f);

        [Tooltip("Angular speed of the arrow-cap pulse, in radians per second. 0.5 to 10. Raising it makes the four arrow caps breathe faster.")]
        [SerializeField, Range(.5f, 10f)] private float buttonPulseSpeed = 3.2f;

        [Tooltip("Resting emission on each arrow cap, as a multiple of its tint. 0 to 1.5. Raising it brightens the caps when the pulse is at its low point.")]
        [SerializeField, Range(0f, 1.5f)] private float buttonBaseGlow = .38f;

        [Tooltip("Extra emission added at the peak of the arrow-cap pulse, as a multiple of the tint. 0 to 1.5. Raising it makes the pulse swing brighter.")]
        [SerializeField, Range(0f, 1.5f)] private float buttonPulseGlow = .34f;

        [Tooltip("Extra emission on an arrow cap while the pointer is over it, as a multiple of the tint. 0 to 2. Raising it makes a hovered cap brighter.")]
        [SerializeField, Range(0f, 2f)] private float buttonHoverGlow = .42f;

        [Tooltip("Extra brightness of an arrow legend at the peak of the pulse, added to its rest brightness of 1. 0 to 2. Raising it makes the arrow glyphs pulse harder.")]
        [SerializeField, Range(0f, 2f)] private float buttonLegendPulse = .45f;

        [Tooltip("Angular speed of the launch-cap pulse while launch is available, in radians per second. 0.5 to 10. Raising it makes the launch button breathe faster.")]
        [SerializeField, Range(.5f, 10f)] private float launchPulseSpeed = 4.0f;

        [Tooltip("Peak-to-trough swing of launch glow, as a fraction of the rest glow. 0 to 1. Raising it deepens the pulse; 0 holds the glow steady.")]
        [SerializeField, Range(0f, 1f)] private float launchPulseDepth = .35f;

        [Tooltip("Extra launch glow while the pointer is over the button, as a multiple of the rest glow. 0 to 2. Raising it makes a hovered launch button brighter.")]
        [SerializeField, Range(0f, 2f)] private float launchHoverBoost = .45f;

        [Tooltip("Emission tint of the ship arrows, and of the weapon arrows while the primary slot is shown. Raising a channel pushes those caps toward that colour.")]
        [SerializeField] private Color primaryButtonTint = new(.68f, .92f, 1f);

        [Tooltip("Emission tint of the weapon arrows while the secondary slot is shown. Raising a channel pushes those caps toward that colour.")]
        [SerializeField] private Color secondaryButtonTint = new(1f, .74f, .24f);

        [Tooltip("HDR colour of the outline around a ship arrow, or a weapon arrow on the primary slot, while the pointer is over it. Brighter channels make a hotter outline.")]
        [SerializeField, ColorUsage(false, true)] private Color buttonHoverOutlineColor = new(.82f, .96f, 1.3f);

        [Tooltip("HDR colour of the outline around a weapon arrow while the secondary slot is shown and the pointer is over it. Brighter channels make a hotter outline.")]
        [SerializeField, ColorUsage(false, true)] private Color secondaryHoverOutlineColor = new(1.3f, .92f, .42f);

        [Tooltip("HDR colour of the outline around the launch button while the pointer is over it and launch is available. Brighter channels make a hotter outline.")]
        [SerializeField, ColorUsage(false, true)] private Color launchHoverOutlineColor = new(.55f, 1.45f, .72f);

        [Tooltip("Color the launch lamps blink after the button is pressed.")]
        [SerializeField, ColorUsage(false, true)] private Color launchPressedColor = new(.25f, .55f, 1f);

        [Tooltip("How fast the status lamps' blink noise moves. Higher blinks more often.")]
        [SerializeField, Range(.1f, 10f)] private float statusLampBlinkSpeed = 2.5f;

        [Tooltip("Roughly how much of the time each status lamp is lit.")]
        [SerializeField, Range(0f, 1f)] private float statusLampLitShare = .55f;

        [Tooltip("How soft a status lamp's switch on and off is. Small snaps; larger fades.")]
        [SerializeField, Range(.01f, .5f)] private float statusLampStepWidth = .06f;

        [Tooltip("Brightness of a lit status lamp's lens, as a multiple of its own color.")]
        [SerializeField, Range(0f, 4f)] private float statusLampBrightness = .5f;

        [Tooltip("Brightness of each status lamp's glow card, as a multiple of its lens.")]
        [SerializeField, Range(0f, 4f)] private float statusLampGlow = .4f;

        [Tooltip("Intensity of the main screen's spill light.")]
        [SerializeField, Range(0f, 200f)] private float mainScreenSpill = 4.55f;

        [Tooltip("Intensity of each weapon screen's spill light.")]
        [SerializeField, Range(0f, 200f)] private float weaponScreenSpill = 1.3f;

        [Tooltip("Color behind the picture on every screen.")]
        [SerializeField] private Color displayBacking = Color.black;

        [Tooltip("Brightness of each lamp's glow card.")]
        [SerializeField, Range(0f, 4f)] private float lampGlow = 1f;

        [Tooltip("Extra width and height around each lamp's lens.")]
        [SerializeField, Range(.05f, 3f)] private float lampGlowSize = .5f;

        [Tooltip("Brightness of each overhead light's glow card.")]
        [SerializeField, Range(0f, 4f), FormerlySerializedAs("downlightGlow")] private float overheadGlow = 1f;

        [Tooltip("Extra width and height around each overhead light's lens.")]
        [SerializeField, Range(.05f, 4f), FormerlySerializedAs("downlightGlowSize")] private float overheadGlowSize = .9f;

        [Tooltip("How strongly the overhead lights shine on the console.")]
        [SerializeField, Range(0f, 60f)] private float overheadLight = 6f;

        [Tooltip("Brightness of the soft glow on the projector lens.")]
        [SerializeField, Range(0f, 4f)] private float lensGlow = 1f;

        [Tooltip("Width and height of the projector lens glow.")]
        [SerializeField, Range(.2f, 6f)] private float lensGlowSize = 2f;

        public Color Ambient => ambient;
        public float EmissionStrength => emissionStrength;
        public float LightResponse => lightResponse;
        public Color LensTint => lensTint;
        public Color HologramSpillColor => hologramSpillColor;
        public float HologramSpill => hologramSpill;
        public Color LaunchSpillColor => launchSpillColor;
        public float LaunchSpill => launchSpill;
        public Color LaunchGlow => launchGlow;
        public float ButtonPulseSpeed => buttonPulseSpeed;
        public float ButtonBaseGlow => buttonBaseGlow;
        public float ButtonPulseGlow => buttonPulseGlow;
        public float ButtonHoverGlow => buttonHoverGlow;
        public float ButtonLegendPulse => buttonLegendPulse;
        public float LaunchPulseSpeed => launchPulseSpeed;
        public float LaunchPulseDepth => launchPulseDepth;
        public float LaunchHoverBoost => launchHoverBoost;
        public Color PrimaryButtonTint => primaryButtonTint;
        public Color SecondaryButtonTint => secondaryButtonTint;
        public Color ButtonHoverOutlineColor => buttonHoverOutlineColor;
        public Color SecondaryHoverOutlineColor => secondaryHoverOutlineColor;
        public Color LaunchHoverOutlineColor => launchHoverOutlineColor;
        public Color LaunchPressedColor => launchPressedColor;
        public float StatusLampBlinkSpeed => statusLampBlinkSpeed;
        public float StatusLampLitShare => statusLampLitShare;
        public float StatusLampStepWidth => statusLampStepWidth;
        public float StatusLampBrightness => statusLampBrightness;
        public float StatusLampGlow => statusLampGlow;
        public float MainScreenSpill => mainScreenSpill;
        public float WeaponScreenSpill => weaponScreenSpill;
        public Color DisplayBacking => displayBacking;
        public float LampGlow => lampGlow;
        public float LampGlowSize => lampGlowSize;
        public float OverheadGlow => overheadGlow;
        public float OverheadGlowSize => overheadGlowSize;
        public float OverheadLight => overheadLight;
        public float LensGlow => lensGlow;
        public float LensGlowSize => lensGlowSize;
    }
}
