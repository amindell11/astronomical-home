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
        [SerializeField, Range(0f, 200f)] private float launchSpill = 5f;

        [Tooltip("HDR self-glow of the launch key's green body while launch is available. Raising a channel makes that part of the glow hotter.")]
        [SerializeField, ColorUsage(false, true)] private Color launchGlow = new(.10f, .50f, .22f);

        [Tooltip("Speed of the slow breath shared by the launch key's body glow and its rim, in radians per second. 0.5 to 10. Raising it makes that breath faster.")]
        [SerializeField, Range(.5f, 10f)] private float launchPulseSpeed = 2.4f;

        [Tooltip("Swing of the launch breath, as a fraction of the rest glow and rim. 0 to 1. Raising it deepens the breath; 0 holds both steady.")]
        [SerializeField, Range(0f, 1f)] private float launchPulseDepth = .3f;

        [Tooltip("Extra launch-body glow while the pointer is over the key, added to the breath, as a multiple of the rest glow. 0 to 2. Raising it makes a hovered launch key brighter.")]
        [SerializeField, Range(0f, 2f)] private float launchHoverBoost = .35f;

        [Tooltip("HDR colour of the lit rim around the launch key while launch is available. It breathes with the body. Raising a channel makes that part of the rim hotter.")]
        [SerializeField, ColorUsage(false, true)] private Color launchRimColor = new(.36f, 1.35f, .58f);

        [Tooltip("HDR colour of the launch key's rim while the pointer is over it. Raising a channel makes that part of the rim hotter.")]
        [SerializeField, ColorUsage(false, true)] private Color launchHoverRimColor = new(.80f, 1.7f, .92f);

        [Tooltip("Colour of the faint backlight on the four arrow caps. Raising a channel pushes the caps toward that colour.")]
        [SerializeField] private Color buttonTint = new(.68f, .92f, 1f);

        [Tooltip("Steady strength of the faint backlight on the four arrow caps, as a multiple of their tint. 0 to 1.5. Raising it brightens every cap.")]
        [SerializeField, Range(0f, 1.5f)] private float buttonGlow = .14f;

        [Tooltip("Extra backlight on an arrow cap while the pointer is over it, as a multiple of its tint. 0 to 2. Raising it makes a hovered cap brighter.")]
        [SerializeField, Range(0f, 2f)] private float buttonHoverGlow = .42f;

        [Tooltip("HDR colour of the thin outline around an arrow cap while the pointer is over it. Raising a channel makes that part of the outline hotter.")]
        [SerializeField, ColorUsage(false, true)] private Color buttonHoverOutlineColor = new(.82f, .96f, 1.3f);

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
        public float LaunchPulseSpeed => launchPulseSpeed;
        public float LaunchPulseDepth => launchPulseDepth;
        public float LaunchHoverBoost => launchHoverBoost;
        public Color LaunchRimColor => launchRimColor;
        public Color LaunchHoverRimColor => launchHoverRimColor;
        public Color ButtonTint => buttonTint;
        public float ButtonGlow => buttonGlow;
        public float ButtonHoverGlow => buttonHoverGlow;
        public Color ButtonHoverOutlineColor => buttonHoverOutlineColor;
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
