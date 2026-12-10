using System;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Substrate.Services.Locales
{
    /// <summary>
    /// The <see cref="RenderSettings"/> values and drawn-shader shadow and background-veil globals a locale owns. A <see cref="LocaleSky"/>
    /// serializes one and writes it while its locale is shown; the locale service captures the active scene's values in
    /// the same shape, so restoring them overwrites every value a locale wrote.
    /// </summary>
    [Serializable]
    public struct LocaleLighting
    {
        public AmbientMode ambientMode;
        [ColorUsage(false, true)] public Color ambientSkyColor;
        [ColorUsage(false, true)] public Color ambientEquatorColor;
        [ColorUsage(false, true)] public Color ambientGroundColor;
        public float ambientIntensity;
        public bool fog;
        public FogMode fogMode;
        public Color fogColor;
        public float fogDensity;
        public float fogStartDistance;
        public float fogEndDistance;
        public DefaultReflectionMode reflectionMode;
        public Texture reflection;
        public float reflectionIntensity;
        [Tooltip("This locale's own directional light; unassigned lets the brightest directional light lead.")]
        public Light sun;
        [Tooltip("The shadow colour every drawn material's own shadow colour blends toward under this locale.")]
        [ColorUsage(false)] public Color shadowTint;
        [Tooltip("How far drawn shadows move from each material's shadow colour to the shadow tint; 0 leaves them unchanged.")]
        [Range(0, 1)] public float shadowStrength;
        [Tooltip("Atmospheric veil colour blended over fly-over background geometry under this locale, ramping in from world Z = 4.5 to full strength at Z = 6 so scenery recedes in colour instead of gray. Pick a deep hue from the locale's sky or haze.")]
        [ColorUsage(false)] public Color backgroundVeilColor;
        [Tooltip("Maximum blend toward the background veil colour (ramping in from world Z = 4.5 to full strength at Z = 6); 0 disables the veil and 0.15 to 0.25 gives a subtle atmospheric wash while leaving Z = 0 gameplay untouched.")]
        [Range(0, 1)] public float backgroundVeilStrength;

        private static readonly int ShadowTintId = Shader.PropertyToID("_DrawnLocaleShadowTint");
        private static readonly int ShadowStrengthId = Shader.PropertyToID("_DrawnLocaleShadowStrength");
        private static readonly int BackgroundVeilColorId = Shader.PropertyToID("_DrawnBackgroundVeilColor");
        private static readonly int BackgroundVeilStrengthId = Shader.PropertyToID("_DrawnBackgroundVeilStrength");

        // A captured tint or veil is already in shader space; converting it back would not round-trip.
        private Vector4? capturedShadowTint;
        private Vector4? capturedBackgroundVeilColor;

        public static LocaleLighting Capture() => new()
        {
            ambientMode = RenderSettings.ambientMode,
            ambientSkyColor = RenderSettings.ambientSkyColor,
            ambientEquatorColor = RenderSettings.ambientEquatorColor,
            ambientGroundColor = RenderSettings.ambientGroundColor,
            ambientIntensity = RenderSettings.ambientIntensity,
            fog = RenderSettings.fog,
            fogMode = RenderSettings.fogMode,
            fogColor = RenderSettings.fogColor,
            fogDensity = RenderSettings.fogDensity,
            fogStartDistance = RenderSettings.fogStartDistance,
            fogEndDistance = RenderSettings.fogEndDistance,
            reflectionMode = RenderSettings.defaultReflectionMode,
            reflection = RenderSettings.customReflectionTexture,
            reflectionIntensity = RenderSettings.reflectionIntensity,
            sun = RenderSettings.sun,
            shadowStrength = Shader.GetGlobalFloat(ShadowStrengthId),
            capturedShadowTint = Shader.GetGlobalVector(ShadowTintId),
            backgroundVeilStrength = Shader.GetGlobalFloat(BackgroundVeilStrengthId),
            capturedBackgroundVeilColor = Shader.GetGlobalVector(BackgroundVeilColorId)
        };

        public void Apply()
        {
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientSkyColor = ambientSkyColor;
            RenderSettings.ambientEquatorColor = ambientEquatorColor;
            RenderSettings.ambientGroundColor = ambientGroundColor;
            RenderSettings.ambientIntensity = ambientIntensity;
            RenderSettings.fog = fog;
            RenderSettings.fogMode = fogMode;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.fogStartDistance = fogStartDistance;
            RenderSettings.fogEndDistance = fogEndDistance;
            RenderSettings.defaultReflectionMode = reflectionMode;
            RenderSettings.customReflectionTexture = reflection;
            RenderSettings.reflectionIntensity = reflectionIntensity;
            RenderSettings.sun = sun;
            Shader.SetGlobalVector(ShadowTintId, capturedShadowTint ?? (Vector4)shadowTint.linear);
            Shader.SetGlobalFloat(ShadowStrengthId, shadowStrength);
            Shader.SetGlobalVector(BackgroundVeilColorId, capturedBackgroundVeilColor ?? (Vector4)backgroundVeilColor.linear);
            Shader.SetGlobalFloat(BackgroundVeilStrengthId, backgroundVeilStrength);
        }

#if UNITY_EDITOR
        // Leaving play mode reloads the scene's RenderSettings but keeps shader globals, so restore edit mode's own.
        [InitializeOnLoadMethod]
        private static void KeepEditModeShadowAcrossPlay() => EditorApplication.playModeStateChanged += change =>
        {
            const string key = "LocaleLighting.EditModeShadow";
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                var tint = Shader.GetGlobalVector(ShadowTintId);
                var veil = Shader.GetGlobalVector(BackgroundVeilColorId);
                SessionState.SetIntArray(key, new[]
                {
                    BitConverter.SingleToInt32Bits(tint.x), BitConverter.SingleToInt32Bits(tint.y),
                    BitConverter.SingleToInt32Bits(tint.z), BitConverter.SingleToInt32Bits(tint.w),
                    BitConverter.SingleToInt32Bits(Shader.GetGlobalFloat(ShadowStrengthId)),
                    BitConverter.SingleToInt32Bits(veil.x), BitConverter.SingleToInt32Bits(veil.y),
                    BitConverter.SingleToInt32Bits(veil.z), BitConverter.SingleToInt32Bits(veil.w),
                    BitConverter.SingleToInt32Bits(Shader.GetGlobalFloat(BackgroundVeilStrengthId))
                });
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                var bits = SessionState.GetIntArray(key, null);
                if (bits == null || bits.Length < 10) return;
                Shader.SetGlobalVector(ShadowTintId, new Vector4(BitConverter.Int32BitsToSingle(bits[0]),
                    BitConverter.Int32BitsToSingle(bits[1]), BitConverter.Int32BitsToSingle(bits[2]),
                    BitConverter.Int32BitsToSingle(bits[3])));
                Shader.SetGlobalFloat(ShadowStrengthId, BitConverter.Int32BitsToSingle(bits[4]));
                Shader.SetGlobalVector(BackgroundVeilColorId, new Vector4(BitConverter.Int32BitsToSingle(bits[5]),
                    BitConverter.Int32BitsToSingle(bits[6]), BitConverter.Int32BitsToSingle(bits[7]),
                    BitConverter.Int32BitsToSingle(bits[8])));
                Shader.SetGlobalFloat(BackgroundVeilStrengthId, BitConverter.Int32BitsToSingle(bits[9]));
                SessionState.EraseIntArray(key);
            }
        };
#endif
    }
}
