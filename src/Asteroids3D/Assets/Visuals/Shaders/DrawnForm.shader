Shader "Astronomical/Drawn/Form"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Albedo Tint / Hit Flash", Color) = (1,1,1,1)
        [Normal][NoScaleOffset] _BumpMap ("Sculpted Normal", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0,2)) = 1
        [NoScaleOffset] _SurfaceMask ("Finish Coverage (R)", 2D) = "white" {}
        _ShadowColor ("Shadow Plane Tint", Color) = (0.38,0.46,0.62,1)
        _ShadowThreshold ("Shadow Plane Threshold", Range(-1,1)) = 0.15
        _ShadowSoftness ("Shadow Transition", Range(0.01,0.5)) = 0.08
        _CastShadowStrength ("Cast Shadow Darkness", Range(0,1)) = 0
        _AmbientStrength ("Ambient Strength", Range(0,1)) = 1
        _SatinColor ("Broad Satin Color", Color) = (0.52,0.54,0.89,1)
        _SatinStrength ("Broad Satin Strength", Range(0,1)) = 0.26
        _SatinPower ("Broad Satin Sharpness", Range(4,32)) = 12
        _SpecularColor ("Moving Highlight Color", Color) = (0.78,0.80,0.98,1)
        _SpecularStrength ("Moving Highlight Strength", Range(0,2)) = 0.20
        _SpecularPower ("Moving Highlight Sharpness", Range(16,192)) = 96
        _EdgeColor ("Light-facing Edge Color", Color) = (0.74,0.76,0.96,1)
        _EdgeStrength ("Light-facing Edge Strength", Range(0,2)) = 0.62
        _EdgePower ("Light-facing Edge Falloff", Range(1,8)) = 3.6
        _RimColor ("Grazing Rim Color", Color) = (0.25,0.23,0.46,1)
        _RimStrength ("Grazing Rim Strength", Range(0,1)) = 0.28
        _RimPower ("Grazing Rim Falloff", Range(1,6)) = 2.8
        _DamageFlash ("Damage Flash", Range(0,1)) = 0
        _SootStrength ("Destruction Soot", Range(0,1)) = 0
        _DebrisVisibility ("Debris Visibility", Range(0,1)) = 1
        _InkFadeRadius ("Fade Below On-screen Radius (Pixels, 0 = Never)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "DrawnLighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _ShadowColor, _SatinColor, _SpecularColor, _EdgeColor, _RimColor;
            half _BumpScale, _ShadowThreshold, _ShadowSoftness, _CastShadowStrength, _AmbientStrength;
            half _SatinStrength, _SatinPower, _SpecularStrength, _SpecularPower;
            half _EdgeStrength, _EdgePower, _RimStrength, _RimPower;
            half _DamageFlash, _SootStrength, _DebrisVisibility;
            float _InkFadeRadius;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_SurfaceMask); SAMPLER(sampler_SurfaceMask);

        struct FormInput
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
        };
        struct FormOutput
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half4 tangentWS : TEXCOORD2;
            float2 uv : TEXCOORD3;
            half fog : TEXCOORD4;
            half soot : TEXCOORD5;
            half sizeFade : TEXCOORD6;
        };
        FormOutput FormVertex(FormInput input)
        {
            FormOutput output;
            VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
            output.positionCS = position.positionCS;
            output.positionWS = position.positionWS;
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.fog = ComputeFogFactor(position.positionCS.z);
            output.soot = input.color.r;
            output.sizeFade = DrawnSizeFade(position.positionCS.w, _InkFadeRadius);
            return output;
        }
        half3 FormNormal(FormOutput input)
        {
            half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
            half3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
            return NormalizeNormalPerPixel(TransformTangentToWorld(normalTS,
                half3x3(input.tangentWS.xyz, bitangent, input.normalWS)));
        }
        ENDHLSL
        Pass
        {
            Name "DrawnForm"
            Tags { "LightMode"="UniversalForwardOnly" }
            Stencil { Ref 1 WriteMask 1 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex FormVertex
            #pragma fragment FormFragment
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            half4 FormFragment(FormOutput input) : SV_Target
            {
                DrawnClipDebris(input.positionCS.xy, _DebrisVisibility * input.sizeFade, 0);
                half3 normal = FormNormal(input);
                Light light = DrawnMainLight(input.positionWS);
                half ndl = dot(normal, light.direction);
                half plane = DrawnCelPlane(ndl, _ShadowThreshold, _ShadowSoftness);
                half3 diffuse = DrawnDiffuse(DrawnShadowTint(_ShadowColor.rgb), plane,
                    light.shadowAttenuation, _CastShadowStrength, 0);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                albedo = DrawnDamageFlash(albedo, _BaseColor.rgb, _DamageFlash);
                half soot;
                albedo = DrawnApplySoot(albedo, input.soot, _SootStrength, soot);
                half3 illumination = DrawnPaletteIllumination(normal, light, _AmbientStrength);
                half3 color = albedo * diffuse * illumination;

                half mask = SAMPLE_TEXTURE2D(_SurfaceMask, sampler_SurfaceMask, input.uv).r;
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 halfway = SafeNormalize(light.direction + view);
                half3 formNormal = NormalizeNormalPerPixel(input.normalWS);
                half broad = pow(saturate(dot(formNormal, halfway)), _SatinPower) * mask;
                half wrap = saturate(dot(formNormal, light.direction) * 0.7 + 0.3);
                color *= lerp(1, 0.72 + 0.42 * wrap, saturate(mask * 2) * _SatinStrength);
                half keyIntensity = max(light.color.r, max(light.color.g, light.color.b)) * light.distanceAttenuation;
                half keyVisibility = saturate(keyIntensity) * light.shadowAttenuation * (1 - soot);
                half lit = smoothstep(-0.10, 0.22, ndl) * keyVisibility;
                color += _SatinColor.rgb * (_SatinStrength * broad / (1 + 1.35 * broad)) * lit;

                half sharp = pow(saturate(dot(normal, halfway)), _SpecularPower) * smoothstep(0.15, 0.45, mask);
                color += _SpecularColor.rgb * (_SpecularStrength * sharp / (1 + 1.5 * sharp)) * lit;
                half edge = pow(1 - saturate(dot(normal, view)), _EdgePower)
                    * smoothstep(0.18, 0.78, ndl) * smoothstep(0.08, 0.30, mask);
                color += _EdgeColor.rgb * (_EdgeStrength * edge / (1 + 1.1 * edge)) * keyVisibility;
                half3 rimNormal = NormalizeNormalPerPixel(lerp(formNormal, normal, 0.35));
                half grazing = pow(1 - saturate(dot(rimNormal, view)), _RimPower);
                half rim = grazing * smoothstep(0.04, 0.21, mask) * 0.35 * lerp(1, 0.45, plane);
                color += _RimColor.rgb * (_RimStrength * rim) * (1 - soot) * max(illumination.r, max(illumination.g, illumination.b));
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
            #pragma vertex FormShadowVertex
            #pragma fragment FormShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            struct ShadowOutput
            {
                float4 positionCS : SV_POSITION;
                half sizeFade : TEXCOORD0;
            };
            ShadowOutput FormShadowVertex(Attributes input)
            {
                ShadowOutput output;
                output.positionCS = GetShadowPositionHClip(input);
                // URP's unity_WorldToCamera has positive forward depth, including during shadow rendering.
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float cameraDepth = mul(unity_WorldToCamera, float4(world, 1)).z;
                float clipW = lerp(cameraDepth, 1, unity_OrthoParams.w);
                output.sizeFade = DrawnSizeFade(clipW, _InkFadeRadius, unity_CameraProjection[1][1]);
                return output;
            }
            half4 FormShadowFragment(ShadowOutput input) : SV_Target
            {
                DrawnClipDebris(input.positionCS.xy, _DebrisVisibility * input.sizeFade, 0);
                return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex FormVertex
            #pragma fragment FormNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 FormNormalsFragment(FormOutput input) : SV_Target
            {
                DrawnClipDebris(input.positionCS.xy, _DebrisVisibility * input.sizeFade, 0);
                half3 normal = FormNormal(input);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = saturate(PackNormalOctQuadEncode(normal) * 0.5 + 0.5);
                    return half4(PackFloat2To888(oct), 0);
                #else
                    return half4(normal, 0);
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
            #pragma vertex FormVertex
            #pragma fragment FormDepthFragment
            half FormDepthFragment(FormOutput input) : SV_Target
            {
                DrawnClipDebris(input.positionCS.xy, _DebrisVisibility * input.sizeFade, 0);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
