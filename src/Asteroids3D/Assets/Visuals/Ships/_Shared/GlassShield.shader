Shader "Ships/Glass Shield"
{
    Properties
    {
        _Tint ("Faction tint, set per ship", Color) = (0.51, 0.749, 0.76, 1)
        _Ink ("Ink", Color) = (0.02, 0.035, 0.08, 1)
        _Line ("Flash line width, pixels at 1080p", Range(1, 4)) = 2.3
        _Glass ("Edge glass strength", Range(0, 1)) = 0.42
        _Glow ("Brightness, 1 is paper white", Range(0.5, 3)) = 1.3
        _Vivid ("Tint saturation", Range(0.5, 2)) = 1.3
        _KeyLight ("Direction to the key light, world", Vector) = (-0.45, 0.55, -0.70, 0)
        [HideInInspector] _Unit ("", Float) = 0.0277778
        [HideInInspector] _Size ("", Float) = 92
        [HideInInspector] _Perim ("", Float) = 300
        [HideInInspector] _Skirt ("", Float) = 37
        [HideInInspector] _YRange ("", Vector) = (-50, 50, 0, 0)
        [HideInInspector] _Clock ("", Float) = 100
        [HideInInspector] _Boil ("", Float) = 0
        [HideInInspector] _Level ("", Float) = 1
        [HideInInspector] _Alive ("", Float) = 1
        [HideInInspector] _Charge ("", Float) = 0
        [HideInInspector] _FullAge ("", Float) = -1
        [HideInInspector] _Show ("", Float) = 1
        [HideInInspector] _Wake ("", Vector) = (0, 0, 100, 1)
        [HideInInspector] _Edge ("", Float) = 1
        [HideInInspector] _Front ("", Float) = 0
        [HideInInspector] _FrontCos ("", Float) = -1
        [HideInInspector] _Break ("", Vector) = (0, 0, -1, 0)
        [HideInInspector] _BreakShot ("", Vector) = (0, -1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Tint, _Ink, _KeyLight, _YRange, _Break, _BreakShot, _Wake;
            float _Line, _Glow, _Vivid, _Unit, _Size, _Perim, _Skirt, _Clock, _Boil, _Level, _Alive, _Charge;
            float _FullAge, _Show, _Front, _FrontCos, _Glass, _Edge;
            float4 _HitA[6];
            float4 _HitB[6];
            float4 _HitC[6];
            float _Seg[28];
            float4 _SegThrow[28];
            float4x4 _SegFrame[28];
            float4x4 _HitFrame[6];
            float4x4 _WaveFrame[8];

            #include "GlassShieldCore.hlsl"

            struct Input
            {
                float3 vertex : POSITION;
                float3 normal : NORMAL;
                float4 t0 : TEXCOORD0;
                float4 t1 : TEXCOORD1;
                float4 t2 : TEXCOORD2;
                float4 t3 : TEXCOORD3;
                float4 t4 : TEXCOORD4;
                float4 t5 : TEXCOORD5;
            };

            struct Varying
            {
                float4 position : SV_POSITION;
                float4 place : TEXCOORD0;
                float arc : TEXCOORD1;
                nointerpolation float4 edge : TEXCOORD2;
                nointerpolation float4 state : TEXCOORD3;
                nointerpolation float4 seg : TEXCOORD4;
                nointerpolation float4 misc : TEXCOORD5;
                nointerpolation float4 mask : TEXCOORD6;
                nointerpolation float2 view : TEXCOORD7;
            };

            Varying Vert(Input i)
            {
                GlassVertex v;
                v.pos = i.vertex;
                v.nrm = i.normal;
                v.cen = i.t0.xyz;
                v.s = i.t0.w;
                v.edge = i.t1;
                v.seed = i.t2.x;
                v.col = i.t2.y;
                v.prevCol = i.t2.z;
                v.nextCol = i.t2.w;
                v.ab = i.t3.xy;
                v.kind = i.t3.z;
                v.group = i.t4;
                v.mask = i.t5;

                // The drawing is laid out with z to the camera; the game's z runs away from it.
                float3 key = normalize(TransformWorldToObjectDir(_KeyLight.xyz));
                GlassSurf s = ShieldVertex(v, float3(key.xy, -key.z));
                Varying o;
                o.position = s.alpha > 0.0
                    ? TransformObjectToHClip(float3(s.pos.xy, -s.pos.z) * _Unit)
                    : float4(2.0, 2.0, 2.0, 1.0);
                o.place = float4(s.ab, s.local);
                o.arc = s.s;
                o.edge = s.edge;
                o.state = s.state;
                o.seg = s.seg;
                o.misc = s.misc;
                o.mask = s.mask;
                o.view = s.view;
                return o;
            }

            float4 Frag(Varying i) : SV_Target
            {
                GlassSurf s = (GlassSurf)0;
                s.ab = i.place.xy;
                s.local = i.place.zw;
                s.s = i.arc;
                s.edge = i.edge;
                s.state = i.state;
                s.seg = i.seg;
                s.misc = i.misc;
                s.mask = i.mask;
                s.view = i.view;
                // A hit mark's coordinates run 0 to 1, so its texel is scaled back to shield units.
                float scale = i.misc.x > 3.5 && i.misc.x < 4.5 ? i.place.x : 1.0;
                float texel = max(length(ddx(i.place.zw)), length(ddy(i.place.zw))) * scale;
                return ShieldFragment(s, texel);
            }
            ENDHLSL
        }
    }
}
