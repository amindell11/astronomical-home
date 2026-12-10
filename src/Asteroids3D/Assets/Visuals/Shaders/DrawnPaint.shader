Shader "Astronomical/Drawn/Paint"
{
    Properties
    {
        _BaseMap ("Base Pigment (Multiplies Palette)", 2D) = "white" {}
        [ToggleUI] _LightDrivenPaint ("Light-Driven Hull Paint", Float) = 0
        _PaintLightingBias ("Authored Shadow Influence", Range(0,2)) = 1.2
        _PaintDetailMip ("Fixed Brush Detail Scale", Range(0,8)) = 5
        _PaintShadowMap ("Painted Shadow Mask", 2D) = "black" {}
        _PaintLightMap ("Painted Light Mask", 2D) = "black" {}
        _PaintInkMap ("Panel Ink Mask", 2D) = "black" {}
        _PaintShadowStrength ("Shadow Depth", Range(0,2)) = 1
        _PaintLightStrength ("Painted Light", Range(0,2)) = 1
        _PaintInkStrength ("Panel Ink", Range(0,2)) = 1
        _PaintSaturation ("Paint Saturation", Range(0,2)) = 1
        _PaintEmissionBlend ("Painted Indicator Blend", Range(0,1)) = 0
        _PaintLightColor ("Painted Light Color", Color) = (0.82,0.93,0.88,1)
        _PaintInkColor ("Panel Ink Color", Color) = (0.006,0.012,0.018,1)
        [HideInInspector] _PaintRegionCount ("Authored Palette Regions", Float) = 0
        [HideInInspector] _PaintRegionLightLift ("Region Highlight Lift", Float) = 0.25
        [HideInInspector] _PaintRegionMask0 ("Region Coverage 0", 2D) = "black" {}
        [HideInInspector] _PaintRegionMask1 ("Region Coverage 1", 2D) = "black" {}
        [HideInInspector] _PaintRegionMask2 ("Region Coverage 2", 2D) = "black" {}
        [HideInInspector] _PaintRegionMask3 ("Region Coverage 3", 2D) = "black" {}
        [HideInInspector] _PaintRegionColor0 ("Region 0", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor1 ("Region 1", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor2 ("Region 2", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor3 ("Region 3", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor4 ("Region 4", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor5 ("Region 5", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor6 ("Region 6", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor7 ("Region 7", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor8 ("Region 8", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor9 ("Region 9", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor10 ("Region 10", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor11 ("Region 11", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor12 ("Region 12", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor13 ("Region 13", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor14 ("Region 14", Color) = (0,0,0,1)
        [HideInInspector] _PaintRegionColor15 ("Region 15", Color) = (0,0,0,1)
        _DamageFlash ("Damage Flash", Range(0,1)) = 0
        _DebrisVisibility ("Debris Visibility", Range(0,1)) = 1
        _InkFadeRadius ("Fade Out Below On-Screen Radius (Pixels, 0 = never)", Float) = 0
        [ToggleUI] _ContourMaskWrite ("Block Foreground Contours", Float) = 1
        _SootStrength ("Destruction Soot", Range(0,1)) = 0
        [MainColor] _BaseColor ("Hull Color / Hit Flash", Color) = (1,1,1,1)
        _PaperColor ("Surface Palette", Color) = (0.65,0.7,0.75,1)
        _AmbientStrength ("Ambient Strength", Range(0,1)) = 1
        _LineStrength ("Base Pigment Dark Mark Strength", Range(0,1)) = 0.35
        _LineThreshold ("Base Pigment Dark Mark Threshold", Range(0,1)) = 0.12
        _LineSoftness ("Base Pigment Dark Mark Transition", Range(0.001,0.2)) = 0.08
        _ShadowColor ("Shadow Plane Tint", Color) = (0.38,0.46,0.62,1)
        _ShadowThreshold ("Shadow Plane Threshold", Range(-1,1)) = 0.15
        _ShadowSoftness ("Shadow Transition", Range(0.01,0.5)) = 0.08
        _CastShadowStrength ("Cast Shadow Darkness", Range(0,1)) = 0
        _SpecularStrength ("Highlight Strength", Range(0,1)) = 0.12
        _EmissionMap ("Localized Emission", 2D) = "black" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0,0,0,1)
        _EmissionStrength ("Emission Strength", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Assets/Visuals/Shaders/DrawnLighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _PaperColor, _ShadowColor, _EmissionColor;
            half4 _PaintLightColor, _PaintInkColor;
            half _PaintShadowStrength, _PaintLightStrength, _PaintInkStrength;
            half _PaintSaturation, _PaintEmissionBlend;
            half _LightDrivenPaint, _PaintLightingBias, _PaintDetailMip;
            half _PaintRegionCount, _PaintRegionLightLift;
            half4 _PaintRegionColor0, _PaintRegionColor1, _PaintRegionColor2, _PaintRegionColor3;
            half4 _PaintRegionColor4, _PaintRegionColor5, _PaintRegionColor6, _PaintRegionColor7;
            half4 _PaintRegionColor8, _PaintRegionColor9, _PaintRegionColor10, _PaintRegionColor11;
            half4 _PaintRegionColor12, _PaintRegionColor13, _PaintRegionColor14, _PaintRegionColor15;
            half _LineStrength, _LineThreshold, _LineSoftness;
            half _AmbientStrength, _ShadowThreshold, _ShadowSoftness;
            half _SpecularStrength, _EmissionStrength, _CastShadowStrength;
            half _DebrisVisibility, _SootStrength, _DamageFlash;
            float _InkFadeRadius;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "DrawnPaint"
            Stencil { Ref 1 WriteMask [_ContourMaskWrite] Comp Always Pass Replace }
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex PaintVertex
            #pragma fragment PaintFragment
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            TEXTURE2D(_PaintShadowMap); SAMPLER(sampler_PaintShadowMap);
            TEXTURE2D(_PaintLightMap); SAMPLER(sampler_PaintLightMap);
            TEXTURE2D(_PaintInkMap); SAMPLER(sampler_PaintInkMap);
            TEXTURE2D(_PaintRegionMask0); SAMPLER(sampler_PaintRegionMask0);
            TEXTURE2D(_PaintRegionMask1);
            TEXTURE2D(_PaintRegionMask2);
            TEXTURE2D(_PaintRegionMask3);
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
            struct PaintInput
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct PaintOutput
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
                half soot : TEXCOORD4;
                half paintFacing : TEXCOORD5;
                half sizeFade : TEXCOORD6;
            };
            PaintOutput PaintVertex(PaintInput input)
            {
                PaintOutput output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fog = ComputeFogFactor(position.positionCS.z);
                output.soot = input.color.r;
                output.paintFacing = input.normalOS.z;
                output.sizeFade = DrawnSizeFade(position.positionCS.w, _InkFadeRadius);
                return output;
            }
            half4 PaintFragment(PaintOutput input) : SV_Target
            {
                DrawnClipDebris(input.positionCS.xy, _DebrisVisibility * input.sizeFade, 0);
                half3 normal = NormalizeNormalPerPixel(input.normalWS);
                Light light = DrawnMainLight(input.positionWS);
                half ndl = dot(normal, light.direction);
                half paintLighting = 0;
                half3 pigment = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half luminance = dot(pigment, half3(0.2126,0.7152,0.0722));
                half marks = 1 - smoothstep(_LineThreshold, _LineThreshold + _LineSoftness, luminance);
                half shadow = SAMPLE_TEXTURE2D(_PaintShadowMap, sampler_PaintShadowMap, input.uv).r * _PaintShadowStrength;
                half paintedLight = SAMPLE_TEXTURE2D(_PaintLightMap, sampler_PaintLightMap, input.uv).r * _PaintLightStrength;
                half ink = SAMPLE_TEXTURE2D(_PaintInkMap, sampler_PaintInkMap, input.uv).r * _PaintInkStrength;
                half3 basePalette = _PaperColor.rgb;
                half3 lightPalette = _PaintLightColor.rgb;
                if (_PaintRegionCount > 0)
                {
                    half4 w0 = SAMPLE_TEXTURE2D(_PaintRegionMask0, sampler_PaintRegionMask0, input.uv);
                    half4 w1 = 0, w2 = 0, w3 = 0;
                    if (_PaintRegionCount > 4)
                        w1 = SAMPLE_TEXTURE2D(_PaintRegionMask1, sampler_PaintRegionMask0, input.uv);
                    if (_PaintRegionCount > 8)
                        w2 = SAMPLE_TEXTURE2D(_PaintRegionMask2, sampler_PaintRegionMask0, input.uv);
                    if (_PaintRegionCount > 12)
                        w3 = SAMPLE_TEXTURE2D(_PaintRegionMask3, sampler_PaintRegionMask0, input.uv);
                    basePalette = w0.x * _PaintRegionColor0.rgb + w0.y * _PaintRegionColor1.rgb
                                + w0.z * _PaintRegionColor2.rgb + w0.w * _PaintRegionColor3.rgb
                                + w1.x * _PaintRegionColor4.rgb + w1.y * _PaintRegionColor5.rgb
                                + w1.z * _PaintRegionColor6.rgb + w1.w * _PaintRegionColor7.rgb
                                + w2.x * _PaintRegionColor8.rgb + w2.y * _PaintRegionColor9.rgb
                                + w2.z * _PaintRegionColor10.rgb + w2.w * _PaintRegionColor11.rgb
                                + w3.x * _PaintRegionColor12.rgb + w3.y * _PaintRegionColor13.rgb
                                + w3.z * _PaintRegionColor14.rgb + w3.w * _PaintRegionColor15.rgb;
                    basePalette /= max(dot(w0 + w1 + w2 + w3, half4(1, 1, 1, 1)), 0.0001h);
                    lightPalette = lerp(basePalette, 1, _PaintRegionLightLift);
                }
                basePalette *= pigment;
                half3 albedo = basePalette * (1 - shadow);
                albedo = lerp(albedo, lightPalette, saturate(paintedLight));
                if (_LightDrivenPaint > 0)
                {
                    half broadShadow = SAMPLE_TEXTURE2D_LOD(_PaintShadowMap, sampler_PaintShadowMap,
                        input.uv, _PaintDetailMip).r * _PaintShadowStrength;
                    half broadLight = saturate(SAMPLE_TEXTURE2D_LOD(_PaintLightMap, sampler_PaintLightMap,
                        input.uv, _PaintDetailMip).r * _PaintLightStrength);
                    half3 broadPaint = lerp(basePalette * (1 - broadShadow), lightPalette, broadLight);
                    half3 brush = albedo / max(broadPaint, 0.001h);
                    half response = ndl + (broadLight - broadShadow) * _PaintLightingBias;
                    half lit = DrawnCelPlane(response, _ShadowThreshold, _ShadowSoftness);
                    half3 relit = basePalette * lerp(DrawnShadowTint(_ShadowColor.rgb), 1, lit);
                    relit = lerp(relit, lightPalette,
                        smoothstep(0.7h, 1.0h, response) * saturate(_PaintLightStrength));
                    // Side-wall darkness stays authored; only the broad hull faces participate.
                    paintLighting = smoothstep(0.65h, 0.9h, abs(input.paintFacing));
                    albedo = lerp(albedo, relit * brush, paintLighting);
                }
                albedo = lerp(albedo, _PaintInkColor.rgb, saturate(ink));
                half indicator = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).r;
                albedo = lerp(albedo, _EmissionColor.rgb, saturate(indicator * _PaintEmissionBlend));
                if (_PaintSaturation != 1)
                {
                    half3 paintHSV = RgbToHsv(albedo);
                    paintHSV.y = saturate(paintHSV.y * _PaintSaturation);
                    albedo = HsvToRgb(paintHSV);
                }
                albedo *= 1 - marks * _LineStrength;
                albedo *= _BaseColor.rgb;
                albedo = DrawnDamageFlash(albedo, _BaseColor.rgb, _DamageFlash);
                half soot;
                albedo = DrawnApplySoot(albedo, input.soot, _SootStrength, soot);

                half plane = DrawnCelPlane(ndl, _ShadowThreshold, _ShadowSoftness);
                half3 diffuse = DrawnDiffuse(DrawnShadowTint(_ShadowColor.rgb), plane, light.shadowAttenuation,
                    _CastShadowStrength, paintLighting);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half highlight = pow(saturate(dot(normal, SafeNormalize(light.direction + view))), 48);
                half3 color = albedo * diffuse * DrawnPaletteIllumination(normal, light, _AmbientStrength);
                color += light.color * highlight * _SpecularStrength * light.shadowAttenuation * (1 - soot);
                color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb * _EmissionColor.rgb * _EmissionStrength * (1 - _SootStrength) * (1 - _PaintEmissionBlend);
                color = DrawnBackgroundVeil(color, input.positionWS.z);
                return DrawnFog(color, input.fog);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment DebrisShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            half4 DebrisShadowFragment(Varyings input) : SV_Target
            {
                DrawnClipDebris(input.positionCS.xy, _DebrisVisibility, 0);
                return ShadowPassFragment(input);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex PaintNormalsVertex
            #pragma fragment PaintNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct NormalsOutput
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
            };
            NormalsOutput PaintNormalsVertex(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                NormalsOutput output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                return output;
            }
            half4 PaintNormalsFragment(NormalsOutput input) : SV_Target
            {
                DrawnClipDebris(input.positionCS.xy, _DebrisVisibility, 0);
                half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = saturate(PackNormalOctQuadEncode(normalWS) * 0.5 + 0.5);
                    return half4(PackFloat2To888(oct), 0);
                #else
                    return half4(normalWS, 0);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            float4 DepthVertex(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }
            half DepthFragment(float4 positionCS : SV_POSITION) : SV_Target
            {
                DrawnClipDebris(positionCS.xy, _DebrisVisibility, 0);
                return positionCS.z;
            }
            ENDHLSL
        }
    }
}
