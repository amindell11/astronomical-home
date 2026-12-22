Shader "Hangar/ConsoleComposite"
{
    Properties
    {
        [PerRendererData] _MainTex("Console camera", 2D) = "black" {}
        [HideInInspector] _WakeEye("Eye opening", Vector) = (0, 0, 0, 0)
        [HideInInspector] _WakeLens("Lens ignition", Vector) = (0, 0, 0, 0)
        [HideInInspector] _WakeOverheadLeft("Left overhead ignition", Vector) = (0, 0, 0, 0)
        [HideInInspector] _WakeOverheadRight("Right overhead ignition", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _WakeEye;
            float4 _WakeLens;
            float4 _WakeOverheadLeft;
            float4 _WakeOverheadRight;

            float Overhead(float2 uv, float2 aspect, float4 lamp)
            {
                float2 d = (uv - lamp.xy) * aspect;
                float below = max(-d.y, 0);
                float across = d.x + lamp.w * below;
                float strip = exp(-length(float2(max(0, abs(d.x) - .19), d.y)) * 62);
                float falloff = exp(-6 * below) * smoothstep(-.018, .016, -d.y);
                float width = 1 - smoothstep(.145 + .25 * below, .225 + .45 * below, abs(across));
                float strands = .8 + .2 * sin(across * 31 / (below + .86));
                return lamp.z * (.16 * strip + .07 * falloff * width * strands);
            }

            half4 Frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                half4 cockpit = tex2D(_MainTex, uv);
                if (_WakeEye.w <= 0)
                    return cockpit;

                float2 aspect = float2(_MainTex_TexelSize.z * _MainTex_TexelSize.y, 1);
                float radius = .008 * _WakeEye.z;
                if (radius > .0002)
                {
                    half4 samples = cockpit * 2;
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * 2.399963;
                        float2 tap = float2(cos(angle), sin(angle)) * sqrt((i + .5) / 8);
                        samples += tex2D(_MainTex, uv + radius * tap / aspect);
                    }
                    cockpit = samples / 10;
                }

                float2 lens = (uv - _WakeLens.xy) * aspect;
                float streak = exp(-abs(lens.x) * 4.1 - abs(lens.y) * 174);
                float spot = exp(-length(lens) * 11);
                float flare = streak * (.018 * _WakeLens.z + .055 * _WakeLens.w)
                    + spot * (.023 * _WakeLens.z + .092 * _WakeLens.w);
                float seconds = _WakeEye.x;
                float3 flareColor = lerp(float3(.27, .65, 1.13), float3(1, .79, .56), smoothstep(2.44, 3.79, seconds));
                float shafts = Overhead(uv, aspect, _WakeOverheadLeft) + Overhead(uv, aspect, _WakeOverheadRight);
                cockpit.rgb += (flareColor * flare + float3(.39, .73, 1) * shafts) * _WakeEye.w;

                float blink = (seconds - .52) * 5.4;
                float flutter = exp(-blink * blink);
                float edge = (uv.x - .5) * 2;
                float upper = .34 + .99 * _WakeEye.y - .092 * flutter - .205 * edge * edge;
                float lower = .42 - .66 * _WakeEye.y + .054 * flutter + .080 * edge * edge;
                float lids = smoothstep(-.21, .17, upper - uv.y) * smoothstep(-.14, .23, uv.y - lower);
                float exposure = smoothstep(.035, .91, seconds) * (.81 + .19 * smoothstep(.4, 1.25, seconds));
                float2 centered = (uv - .5) * 1.38;
                float vignette = 1 - .32 * dot(centered, centered);
                float light = lerp(1, vignette * exposure * lerp(lids, 1, smoothstep(.92, 1.52, seconds)), _WakeEye.w);
                return half4(cockpit.rgb * light, 1 - (1 - cockpit.a) * light);
            }
            ENDCG
        }
    }
}
