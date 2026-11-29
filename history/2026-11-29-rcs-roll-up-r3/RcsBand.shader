Shader "Astronomical/Vfx/Rcs Band"
{
    Properties
    {
        _ShapeMap ("Shape", 2D) = "black" {}
        _Columns ("Columns", Float) = 4
        _Rows ("Rows", Float) = 2
        _Shade ("Shade (0 rim, 1 mid, 2 core)", Float) = 0
        _Alpha ("Alpha", Float) = 1
        _StencilRef ("Stencil Ref", Float) = 32
        [HideInInspector] _Frame ("Frame", Float) = 0
        [HideInInspector] _Channel ("Channel", Vector) = (1, 0, 0, 0)
        [HideInInspector] _BaseColor ("Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+100" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Stencil { Ref [_StencilRef] ReadMask 96 WriteMask 96 Comp Greater Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_ShapeMap); SAMPLER(sampler_ShapeMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _ShapeMap_ST;
                float _Columns;
                float _Rows;
                float _Shade;
                float _Alpha;
                float _StencilRef;
                float _Frame;
                float4 _Channel;
                float4 _BaseColor;
            CBUFFER_END
            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct Varying { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
            Varying Vert(Input v) { Varying o; o.position=TransformObjectToHClip(v.vertex.xyz); o.uv=v.uv; return o; }
            half4 Frag(Varying i):SV_Target
            {
                float col = fmod(_Frame, _Columns);
                float row = floor(_Frame / _Columns);
                float2 uv = float2((col + i.uv.x) / _Columns, 1 - (row + 1 - i.uv.y) / _Rows);
                float m = dot(SAMPLE_TEXTURE2D(_ShapeMap, sampler_ShapeMap, uv), _Channel);
                clip(m - 0.5);
                float3 b = _BaseColor.rgb;
                float3 rgb = _Shade < 0.5 ? b * 0.5 : (_Shade < 1.5 ? min(b * 1.05 + 0.12, float3(1, 1, 1)) : min(0.75 + 0.3 * b, float3(1, 1, 1)));
                return half4(rgb * _Alpha, _Alpha);
            }
            ENDHLSL
        }
    }
}
