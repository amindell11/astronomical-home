#ifndef DRAWN_LIGHTING_INCLUDED
#define DRAWN_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "DrawnScreenSize.hlsl"

// Linear-space scene globals. An unset strength leaves the material shadow unchanged.
half4 _DrawnLocaleShadowTint;
half _DrawnLocaleShadowStrength;

half4 _DrawnBackgroundVeilColor;
half _DrawnBackgroundVeilStrength;

half3 DrawnBackgroundVeil(half3 color, float worldZ)
{
    // Ramp starts past the thickest flown hull (+-3.55) and reaches full strength at FlyOverFloor (6).
    half depth = smoothstep(4.5, 6.0, worldZ);
    return lerp(color, _DrawnBackgroundVeilColor.rgb, depth * saturate(_DrawnBackgroundVeilStrength));
}

half3 DrawnShadowTint(half3 materialShadow)
{
    return lerp(materialShadow, _DrawnLocaleShadowTint.rgb, saturate(_DrawnLocaleShadowStrength));
}

Light DrawnMainLight(float3 positionWS)
{
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        return GetMainLight(ComputeScreenPos(TransformWorldToHClip(positionWS)));
    #else
        return GetMainLight(TransformWorldToShadowCoord(positionWS));
    #endif
}

half DrawnCelPlane(half facing, half threshold, half softness)
{
    half transition = max(softness, fwidth(facing));
    return smoothstep(threshold - transition, threshold + transition, facing);
}

half3 DrawnDiffuse(half3 shadow, half plane, half attenuation, half castStrength, half paintLighting)
{
    half3 diffuse = lerp(shadow, 1, plane * attenuation);
    diffuse = lerp(diffuse, lerp(shadow, 1, attenuation), paintLighting);
    return diffuse * lerp(1, attenuation, castStrength);
}

half3 DrawnPaletteIllumination(half3 normal, Light light, half ambientStrength)
{
    half3 illumination = light.color * light.distanceAttenuation + max(SampleSH(normal), 0) * ambientStrength;
    half peak = max(illumination.r, max(illumination.g, illumination.b));
    return illumination / max(1, peak);
}

half3 DrawnDamageFlash(half3 color, half3 flashColor, half amount)
{
    return lerp(color, flashColor, amount);
}

half3 DrawnApplySoot(half3 albedo, half vertexRed, half strength, out half soot)
{
    soot = smoothstep(0.22, 0.72, vertexRed) * strength;
    return lerp(albedo * (1 - strength * 0.18), half3(0.065, 0.055, 0.05), soot * 0.88);
}

half DrawnSizeFade(float clipW, float radius, float projectionY)
{
    return radius > 0 ? saturate(2 * DrawnOnScreenRadius(clipW, projectionY) / radius - 1) : 1;
}

half DrawnSizeFade(float clipW, float radius)
{
    return DrawnSizeFade(clipW, radius, UNITY_MATRIX_P[1][1]);
}

void DrawnClipDebris(float2 pixel, half visibility, float bias)
{
    clip(visibility - InterleavedGradientNoise(pixel, 0) - bias);
}

half4 DrawnFog(half3 color, half fog)
{
    return half4(MixFog(color, fog), 1);
}

#endif
