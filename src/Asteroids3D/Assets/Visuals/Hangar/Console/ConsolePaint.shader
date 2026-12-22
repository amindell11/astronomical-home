Shader "Hangar/ConsolePaint"
{
    Properties
    {
        _BaseMap("Baked paint and ink", 2D) = "white" {}
        _EmissionMap("Electronic emission", 2D) = "black" {}
        _Starlight("Faint starlight", Color) = (0.4614, 0.4845, 0.5271, 1)
        _LightResponse("Light response", Float) = 1
        _EmissionStrength("Emission strength", Float) = 1
        _EmissionTint("Emission tint", Color) = (1, 1, 1, 1)
        _ConstantEmission("Backlit lettering", Color) = (0, 0, 0, 1)
        _UseEmissionAlpha("Use display alpha", Float) = 0
        [PerRendererData] _DisplayIgnition("Display ignition age and activity", Vector) = (0, 0, 0, 0)
        _RecolorStrength("Recolor strength", Float) = 0
        _RecolorTint("Recolor tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Starlight;
                half _LightResponse;
                half _EmissionStrength;
                half4 _EmissionTint;
                half4 _ConstantEmission;
                half _UseEmissionAlpha;
                float4 _DisplayIgnition;
                half _RecolorStrength;
                half4 _RecolorTint;
            CBUFFER_END
            float4 _HangarLightPositions[8];
            float4 _HangarLightColors[8];
            float _HangarLightCount;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 illumination = _Starlight.rgb;
                int count = (int)_HangarLightCount;
                for (int i = 0; i < 8; i++)
                {
                    if (i >= count)
                        break;
                    float4 pos = _HangarLightPositions[i];
                    float4 color = _HangarLightColors[i];
                    float3 L = pos.xyz - input.positionWS;
                    float d2 = dot(L, L);
                    float range = pos.w;
                    float falloff = saturate(1.0 - d2 / (range * range));
                    falloff *= falloff;
                    illumination += color.rgb * saturate(dot(normal, L * rsqrt(max(d2, 1e-4)))) * falloff / (1.0 + d2) * _LightResponse;
                }
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half4 sampledEmission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv);
                half3 emission = sampledEmission.rgb * lerp(1, sampledEmission.a, _UseEmissionAlpha);
                if (_RecolorStrength > 0.001)
                {
                    half recolor = saturate(_RecolorStrength);
                    half paintLuma = dot(paint, half3(0.299, 0.587, 0.114));
                    paint = lerp(paint, _RecolorTint.rgb * saturate(paintLuma * 1.45), recolor);
                    half emissionLuma = dot(emission, half3(0.299, 0.587, 0.114));
                    emission = lerp(emission, _RecolorTint.rgb * (emissionLuma * 1.35), recolor);
                }
                half3 display = emission * _EmissionStrength * _EmissionTint.rgb;
                if (_DisplayIgnition.y > 0)
                {
                    float age = _DisplayIgnition.x;
                    float halfHeight = .5 * smoothstep(.035, .39, age);
                    float fromEdge = abs(input.uv.y - .5) - halfHeight;
                    float opened = 1 - smoothstep(-.005, .02, fromEdge);
                    float trace = exp(-abs(fromEdge) * 145) * smoothstep(-.015, .03, age) *
                        (1 - smoothstep(.19, .42, age));
                    float scan = exp(-abs(input.uv.y - frac(age * 1.6)) * 42) *
                        (1 - smoothstep(.32, .65, age));
                    float flash = (age - .38) * 10;
                    float ignition = 1 + .65 * exp(-flash * flash);
                    float settled = smoothstep(.43, .68, age);
                    float mask = lerp(opened * ignition * (.78 + scan * .28) * smoothstep(.01, .11, age), 1, settled);
                    display = display * mask + float3(.22, .68, 1.2) * trace;
                }
                return half4(paint * illumination + display + _ConstantEmission.rgb, 1);
            }
            ENDHLSL
        }
    }
}
