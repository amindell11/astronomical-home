using UnityEngine;

namespace Ships.Visuals
{
    /// <summary>
    /// Every knob of the RCS jet: a soft gas puff the RCS jet shader draws from these numbers each
    /// frame, on a card that faces the camera about its jet axis. Shape lengths are fractions of one
    /// drawing's height, widths fractions of its half-width; <see cref="FrameLength"/> sizes a drawing
    /// in its socket's units. <see cref="Write"/> is the whole profile-to-shader mapping.
    /// </summary>
    [CreateAssetMenu(fileName = "RcsJetFeel", menuName = "Game/Ships/RCS Jet Feel")]
    public sealed class RcsJetFeel : ScriptableObject
    {
        // A drawing is 0.8 times as wide as it is tall, so its half-width is 0.4 of its height.
        private const float HalfWidthPerLength = 0.4f;

        private static readonly int ShapeA = Shader.PropertyToID("_ShapeA");
        private static readonly int ShapeB = Shader.PropertyToID("_ShapeB");
        private static readonly int ShapeC = Shader.PropertyToID("_ShapeC");
        private static readonly int ShapeD = Shader.PropertyToID("_ShapeD");
        private static readonly int LookA = Shader.PropertyToID("_LookA");
        private static readonly int LookB = Shader.PropertyToID("_LookB");
        private static readonly int LookC = Shader.PropertyToID("_LookC");

        [Tooltip("The RCS jet material every jet draws with. Its shader reads every knob below each frame.")]
        [SerializeField] private Material material;

        [Header("Size")]
        [Tooltip("Length of one whole drawing at full demand, in the jet socket's own units, so jets grow with the ship's scale (a strafe socket unit is about 2 m on the Vanguard; a roll socket's is two thirds of that along the jet). The gas itself ends sooner (see Length). Raise it to make every jet longer and wider together. Around 0.5 gives a short puff; past about 0.7 the jets read as long streaks.")]
        [SerializeField, Range(0.15f, 1.5f)] private float frameLength = 0.5f;

        [Tooltip("Width of the roll jets (the ones firing up and down off the wings) as a multiple of the other jets' width. Below 1 makes them slimmer, which keeps them small when they point at the camera. 0.5 to 1.5 is sensible.")]
        [SerializeField, Range(0.2f, 2f)] private float rollWidthScale = 1f;

        [Tooltip("How far a roll jet leans outward from straight up or down, in degrees, away from the ship's centreline. 0 fires straight at the camera when the ship is level; around 20 lets a level jet show a little length.")]
        [SerializeField, Range(0f, 50f)] private float rollTilt = 20f;

        [Header("Shape")]
        [Tooltip("Gas length as a fraction of the drawing. 0.3 is a stub, 1 fills the whole drawing. Each band's own length is a share of this.")]
        [SerializeField, Range(0.3f, 1f)] private float length = 0.64f;

        [Tooltip("Width at the wide end, as a fraction of the drawing's half-width. Higher is a fatter puff.")]
        [SerializeField, Range(0.2f, 1f)] private float width = 0.8f;

        [Tooltip("Width at the nozzle as a share of the end width. 1 is a straight tube; low values pinch the gas to a point at the nozzle.")]
        [SerializeField, Range(0.05f, 1f)] private float nozzle = 0.26f;

        [Tooltip("How the jet opens from nozzle to end. Below 1 opens out early, like a trumpet; above 1 stays thin, then opens late.")]
        [SerializeField, Range(0.3f, 2.5f)] private float flareCurve = 0.65f;

        [Tooltip("Share of the jet's length that rounds off at the end. 0 is a flat cut; 0.5 is a round cloud end. Seen end-on, this is what opens into rings.")]
        [SerializeField, Range(0f, 0.6f)] private float endRound = 0.48f;

        [Tooltip("Length, as a fraction of the drawing, over which the gas swells from nothing at the nozzle. Higher rounds the nozzle end more.")]
        [SerializeField, Range(0.01f, 0.3f)] private float headRound = 0.06f;

        [Tooltip("How many ragged bites each side of a band has along its length. 0 gives smooth sides; 3 to 5 reads hand-drawn.")]
        [SerializeField, Range(0, 8)] private int notches = 3;

        [Tooltip("How deep the bites cut into the band, as a fraction of its width. 0 is smooth; past 0.5 the sides break up.")]
        [SerializeField, Range(0f, 0.7f)] private float notchDepth = 0.3f;

        [Tooltip("How much deeper the bites cut toward the end, so the tail breaks up into wisps. 0 keeps them even along the jet.")]
        [SerializeField, Range(0f, 1.5f)] private float wisp = 1f;

        [Header("Bands")]
        [Tooltip("Mid band width as a share of the rim haze around it. Higher leaves less haze showing at the sides.")]
        [SerializeField, Range(0.3f, 0.95f)] private float midWidth = 0.6f;

        [Tooltip("Mid band length as a share of the gas length. The mid band is the part that reads as the jet; the rim haze trails past it.")]
        [SerializeField, Range(0.3f, 1f)] private float midLength = 0.76f;

        [Tooltip("Core width as a share of the rim haze. The core is the near-white heart at the nozzle.")]
        [SerializeField, Range(0.1f, 0.8f)] private float coreWidth = 0.27f;

        [Tooltip("Core length as a share of the gas length. Short keeps the white heart close to the nozzle.")]
        [SerializeField, Range(0.1f, 0.9f)] private float coreLength = 0.36f;

        [Tooltip("Rim haze colour as a share of the flame colour. Lower is darker and moodier; 1 is the plain flame colour.")]
        [SerializeField, Range(0.2f, 1f)] private float rimShade = 0.58f;

        [Tooltip("Rim haze opacity, 0 to 1. Low keeps the haze a faint veil around the jet.")]
        [SerializeField, Range(0.1f, 1f)] private float rimAlpha = 0.3f;

        [Tooltip("Mid band opacity, 0 to 1, before the end-on brightening.")]
        [SerializeField, Range(0.2f, 1f)] private float midAlpha = 0.52f;

        [Tooltip("Core opacity, 0 to 1, before the end-on brightening. Lower lets the flame colour show through the white core.")]
        [SerializeField, Range(0.2f, 1f)] private float coreAlpha = 0.7f;

        [Tooltip("How much every band thins toward the end. 0 keeps full opacity to the tip; near 1 fades the tail to nothing, which reads more like gas.")]
        [SerializeField, Range(0f, 1f)] private float tailFade = 0.95f;

        [Tooltip("Blur on the mid and core band edges, in pixels of a 160-pixel-tall drawing. 0 gives crisp one-screen-pixel cel edges at any zoom; higher is more diffuse.")]
        [SerializeField, Range(0f, 6f)] private float softness;

        [Tooltip("Share of its own radius over which the rim haze fades in from its outer edge. Higher is a softer, more misty haze with no visible boundary; 0 is a hard edge.")]
        [SerializeField, Range(0f, 1f)] private float hazeEdge = 0.6f;

        [Tooltip("Where along the rim haze, as a share of its length, it starts fading to nothing toward the tail. Lower starts the fade sooner.")]
        [SerializeField, Range(0f, 0.9f)] private float hazeTailStart = 0.3f;

        [Tooltip("Narrowest the core draws, in screen pixels either side of the axis, so the white heart survives the game's zoom. 0 lets it vanish when small.")]
        [SerializeField, Range(0f, 3f)] private float coreMinPixels = 1.2f;

        [Header("Glow")]
        [Tooltip("Strength of the soft flame-coloured glow around the mid band, 0 to 1.5. 0 turns it off.")]
        [SerializeField, Range(0f, 1.5f)] private float glow = 0.17f;

        [Tooltip("How far the glow reaches past the mid band, in pixels of a 160-pixel-tall drawing. Higher spreads it wider and fainter.")]
        [SerializeField, Range(2f, 30f)] private float glowRadius = 7f;

        [Header("Turning")]
        [Tooltip("How much brighter the mid band and core get as the jet points at the camera. 0 keeps them even; 1 doubles their opacity end-on, capped at fully opaque. The rim haze never brightens.")]
        [SerializeField, Range(0f, 2f)] private float endOnBoost = 0.5f;

        [Header("Motion")]
        [Tooltip("How many times a second each jet steps to a new drawing, like hand animation. 12 is classic; higher is busier.")]
        [SerializeField, Range(4f, 24f)] private float framesPerSecond = 12f;

        [Tooltip("How many different drawings a jet steps through. More drawings repeat less.")]
        [SerializeField, Range(2, 16)] private int frames = 8;

        [Tooltip("On, each step picks a random drawing; off, the drawings play in order and loop.")]
        [SerializeField] private bool randomOrder = true;

        [Tooltip("How much a drawing's length varies from step to step, as a fraction. 0 is steady; 0.2 flickers noticeably.")]
        [SerializeField, Range(0f, 0.3f)] private float lengthWobble = 0.17f;

        [Tooltip("How much a drawing's width varies from step to step, as a fraction. 0 is steady.")]
        [SerializeField, Range(0f, 0.3f)] private float widthWobble = 0.13f;

        [Header("Firing")]
        [Tooltip("Seconds a jet takes to grow from nothing to its demanded size when it lights. 0 snaps on.")]
        [SerializeField, Range(0f, 0.4f)] private float igniteTime = 0.04f;

        [Tooltip("Seconds a jet takes to shrink to nothing once it stops firing. 0 snaps off.")]
        [SerializeField, Range(0f, 0.6f)] private float cutoffTime = 0.22f;

        public Material Material => material;
        public float FrameLength => frameLength;
        public float RollWidthScale => rollWidthScale;
        public float RollTilt => rollTilt;
        public float FramesPerSecond => framesPerSecond;
        public int Frames => frames;
        public bool RandomOrder => randomOrder;
        public float IgniteTime => igniteTime;
        public float CutoffTime => cutoffTime;

        /// <summary>Widest the drawing's gas reaches either side of the axis, in drawing heights.</summary>
        private float WidestHalfWidth => width * (1f + widthWobble) * HalfWidthPerLength;

        /// <summary>Glow falloff distance, in drawing heights.</summary>
        private float GlowSigma => glowRadius / 160f;

        public void Write(MaterialPropertyBlock block)
        {
            block.SetVector(ShapeA, new Vector4(length, width, nozzle, flareCurve));
            block.SetVector(ShapeB, new Vector4(endRound, headRound, notches, notchDepth));
            block.SetVector(ShapeC, new Vector4(wisp, midWidth, midLength, coreWidth));
            block.SetVector(ShapeD, new Vector4(coreLength, tailFade, softness / 160f, coreMinPixels));
            block.SetVector(LookA, new Vector4(rimShade, rimAlpha, midAlpha, coreAlpha));
            block.SetVector(LookB, new Vector4(glow, GlowSigma, endOnBoost, hazeEdge));
            block.SetVector(LookC, new Vector4(hazeTailStart, lengthWobble, widthWobble, WidestHalfWidth + 2.5f * GlowSigma));
        }
    }
}
