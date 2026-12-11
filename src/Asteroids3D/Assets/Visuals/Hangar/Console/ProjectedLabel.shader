Shader "Hangar/ProjectedLabel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Font texture", 2D) = "white" {}
        _Fan ("Projection fan", Float) = 0
        [PerRendererData] _Tint("Tint", Color) = (0.22, 0.58, 1.0, 1.0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Fan;
                half4 _Tint;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                if (_Fan > 1.5)
                {
                    float2 p = input.uv * 2.0 - 1.0;
                    float radial = dot(p, p);
                    float glow = exp2(-4.0 * radial) * saturate(1.0 - radial);
                    return half4(_Tint.rgb * (glow * 0.36), 0.0);
                }
                if (_Fan > 0.5)
                {
                    float width = lerp(0.28, 1.0, input.uv.y);
                    float across = abs(input.uv.x * 2.0 - 1.0) / width;
                    float side = 1.0 - smoothstep(0.1, 1.0, across);
                    float fade = (1.0 - smoothstep(0.03, 1.0, input.uv.y)) * smoothstep(0.0, 0.08, input.uv.y);
                    return half4(_Tint.rgb * (side * fade * 0.20), 0.0);
                }
                half coverage = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a * input.color.a;
                return half4(input.color.rgb * coverage, 0.0);
            }
            ENDHLSL
        }
    }
}
