Shader "Astronomical/Vfx/RCS Jet"
{
    // One RCS jet drawn from its knobs on a card that faces the camera about the jet axis. The jet is a
    // solid of revolution: each band is the union of its cross-section rings, drawn as ellipses (radius
    // across, radius * cos(phi) along the axis), swept along an axis drawn L * sin(phi) long, where phi is
    // the angle between the jet axis and the camera line. The card's object -Y is the jet axis; its
    // object X and Y scales are one drawing's world width and length.
    Properties
    {
        [HideInInspector] _ShapeA ("Length, width, nozzle, flare", Vector) = (0.64, 0.8, 0.26, 0.65)
        [HideInInspector] _ShapeB ("End round, head round, notches, notch depth", Vector) = (0.48, 0.06, 3, 0.3)
        [HideInInspector] _ShapeC ("Wisp, mid width, mid length, core width", Vector) = (1, 0.6, 0.76, 0.27)
        [HideInInspector] _ShapeD ("Core length, tail fade, softness, core min px", Vector) = (0.36, 0.95, 0, 1.2)
        [HideInInspector] _LookA ("Rim shade, rim alpha, mid alpha, core alpha", Vector) = (0.58, 0.3, 0.52, 0.7)
        [HideInInspector] _LookB ("Glow, glow sigma, end-on boost, haze edge", Vector) = (0.17, 0.044, 0.5, 0.6)
        [HideInInspector] _LookC ("Haze tail start, length wobble, width wobble, card half width", Vector) = (0.3, 0.17, 0.13, 0.47)
        [HideInInspector] _Frame ("Frame", Float) = 0
        [HideInInspector] _Base ("Flame colour (sRGB)", Vector) = (1, 1, 1, 1)
        [HideInInspector] _Opacity ("Opacity", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            #define RINGS 16
            #define HALF_WIDTH_PER_LENGTH 0.4

            CBUFFER_START(UnityPerMaterial)
                float4 _ShapeA;
                float4 _ShapeB;
                float4 _ShapeC;
                float4 _ShapeD;
                float4 _LookA;
                float4 _LookB;
                float4 _LookC;
                float _Frame;
                float4 _Base;
                float _Opacity;
            CBUFFER_END

            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct Varying
            {
                float4 position:SV_POSITION;
                float2 card:TEXCOORD0;   // world units: across the axis, along the drawn axis from the nozzle
                float4 view:TEXCOORD1;   // |cos phi|, sin phi, drawing length, drawing width (world)
            };

            float Hash(uint seed, uint i)
            {
                uint h = seed * 747796405u + i * 2891336453u + 0x9E3779B9u;
                h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
                return h * (1.0 / 4294967296.0);
            }

            float Wobble(uint frame, uint i, float amount) { return 1 + (Hash(9001u + frame * 7919u, i) * 2 - 1) * amount; }

            // The ragged bites along one side of a band: a smooth random walk, negative inward.
            float Zig(uint seed, float depth, float y)
            {
                float notches = _ShapeB.z;
                if (notches <= 0 || depth <= 0) return 0;
                float u = y * notches * (0.8 + 0.45 * Hash(seed, 65u)) + Hash(seed, 64u);
                float cell = floor(u);
                uint i = (uint)cell & 63u;
                float f = u - cell;
                float s = f * f * (3 - 2 * f);
                return -depth * lerp(Hash(seed, i), Hash(seed, (i + 1u) & 63u), s);
            }

            // Half-width at distance y from the nozzle, as a share of the end width: narrow nozzle, flaring cone, rounded end.
            float Profile(float y, float length, float headRound)
            {
                if (y < 0 || y > length || length <= 0) return 0;
                float t = y / length;
                float top = sqrt(min(y / headRound, 1));
                float cone = _ShapeA.z + (1 - _ShapeA.z) * pow(abs(t), _ShapeA.w);
                float c = _ShapeB.x;
                float k = c > 0 && t > 1 - c ? (t - (1 - c)) / c : 0;
                return top * cone * sqrt(max(0, 1 - k * k));
            }

            Varying Vert(Input v)
            {
                Varying o;
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float3 across = mul((float3x3)UNITY_MATRIX_M, float3(1, 0, 0));
                float3 along = mul((float3x3)UNITY_MATRIX_M, float3(0, 1, 0));
                float width = length(across);
                float drawn = length(along);
                float3 axis = -along / max(drawn, 1e-6);
                float3 toCamera = GetWorldSpaceNormalizeViewDir(origin);
                float cosPhi = dot(axis, toCamera);
                float sinPhi = sqrt(saturate(1 - cosPhi * cosPhi));
                float3 up = axis - toCamera * cosPhi;
                up = dot(up, up) > 1e-6 ? normalize(up) : UNITY_MATRIX_V[1].xyz;
                float3 right = normalize(cross(toCamera, up));

                float reach = _ShapeA.x * (1 + _LookC.y) * drawn;
                float halfWidth = _LookC.w * width;
                float u = (v.uv.x * 2 - 1) * halfWidth;
                float s = lerp(-halfWidth, reach * sinPhi + halfWidth, v.uv.y);
                // The card sits at the depth of whichever end is nearer the camera.
                float3 world = origin + up * s + right * u + toCamera * max(0, cosPhi * reach);
                o.position = TransformWorldToHClip(world);
                o.card = float2(u, s);
                o.view = float4(abs(cosPhi), sinPhi, drawn, width);
                return o;
            }

            struct Band
            {
                float widthShare, lengthShare, headShare, depth;
                uint seed;
            };

            // A band's cross-section ring at y: x is its radius, y its centre's offset across the axis (world).
            float2 Ring(Band b, float y, float drawingLength, float wobbleWidth, float width)
            {
                float p = Profile(y, drawingLength * b.lengthShare, _ShapeB.y * b.headShare) * _ShapeA.y * wobbleWidth * b.widthShare;
                if (p <= 0) return 0;
                float grow = 1 + _ShapeC.x * 3 * min(y / drawingLength, 1);
                float left = p * (1 + max(-0.95, Zig(b.seed + 1u, b.depth, y) * grow));
                float right = p * (1 + max(-0.95, Zig(b.seed + 2u, b.depth, y) * grow));
                float scale = HALF_WIDTH_PER_LENGTH * width;
                return float2((left + right) * 0.5 * scale, (right - left) * 0.5 * scale);
            }

            float Mask(float e, float radius, float edge, bool haze)
            {
                if (haze && _LookB.w > 0) return smoothstep(0, _LookB.w, e / radius);
                return saturate(e / edge + 0.5);
            }

            struct Pixel
            {
                float u, s, cosPhi, axial, width, edge, coreMin, lengthNow, widthNow;
            };

            // One band's coverage from the ring at y (or, for the body, the swept side through this row).
            float Cover(Band b, Pixel p, float y, bool body, bool haze, bool core, float fade, out float e)
            {
                e = -1e6;
                float2 ring = Ring(b, y, p.lengthNow, p.widthNow, p.width);
                float radius = ring.x;
                if (radius <= 0) return 0;
                if (core) radius = max(radius, p.coreMin);
                if (body)
                    e = min(radius - abs(p.u - ring.y), (p.lengthNow * b.lengthShare - y) * p.axial);
                else
                {
                    float2 q = float2((p.u - ring.y) / radius, (p.s - y * p.axial) / max(radius * p.cosPhi, 1e-5));
                    e = radius * (1 - length(q));
                }
                return Mask(e, radius, p.edge, haze) * fade;
            }

            half4 Frag(Varying i):SV_Target
            {
                float u = i.card.x, s = i.card.y;
                float cosPhi = i.view.x, sinPhi = i.view.y, drawn = i.view.z, width = i.view.w;
                float px = max(fwidth(u), 1e-6);
                float edge = px + _ShapeD.z * drawn;
                float coreMin = _ShapeD.w * px;
                uint frame = (uint)_Frame;
                float lengthNow = _ShapeA.x * Wobble(frame, 0u, _LookC.y);
                float widthNow = Wobble(frame, 1u, _LookC.z);

                Band rim, mid, core;
                rim.widthShare = 1;           rim.lengthShare = 1;           rim.headShare = 1;    rim.depth = _ShapeB.w;        rim.seed = 97u + frame * 13u;
                mid.widthShare = _ShapeC.y;   mid.lengthShare = _ShapeC.z;   mid.headShare = 0.8;  mid.depth = _ShapeB.w;        mid.seed = 194u + frame * 13u;
                core.widthShare = _ShapeC.w;  core.lengthShare = _ShapeD.x;  core.headShare = 0.6; core.depth = _ShapeB.w * 0.7; core.seed = 291u + frame * 13u;

                float axial = drawn * sinPhi;
                float pad = _LookC.w * width;
                float y0 = 0, y1 = lengthNow;
                if (axial > 1e-5)
                {
                    y0 = max(0, (s - pad * cosPhi) / axial);
                    y1 = min(lengthNow, (s + pad * cosPhi) / axial);
                }

                Pixel p;
                p.u = u; p.s = s; p.cosPhi = cosPhi; p.axial = axial; p.width = width; p.edge = edge;
                p.coreMin = coreMin; p.lengthNow = lengthNow; p.widthNow = widthNow;
                float3 m = 0;
                float nearestMid = -1e6;
                [loop] for (int j = 0; j <= RINGS; j++)
                {
                    // The last pass is the swept side: the ring whose centre lies on this pixel's row.
                    bool body = j == RINGS;
                    if (body && axial <= 1e-5) break;
                    float y = body ? s / axial : lerp(y0, y1, (j + 0.5) / RINGS);
                    if (!body && y0 > y1) continue;
                    float t = min(y / lengthNow, 1);
                    float fade = 1 - _ShapeD.y * pow(abs(t), 1.5);
                    float mist = 1 - smoothstep(_LookC.x, 0.95, t);
                    float e;
                    m.x = max(m.x, Cover(rim, p, y, body, true, false, fade * mist, e));
                    m.y = max(m.y, Cover(mid, p, y, body, false, false, fade, e));
                    nearestMid = max(nearestMid, e);
                    m.z = max(m.z, Cover(core, p, y, body, false, true, fade, e));
                }

                float boost = 1 + _LookB.z * cosPhi;
                float3 b = _Base.rgb;
                float3 tint = b * _LookA.x;
                tint = lerp(tint, min(b * 1.05 + 0.12, float3(1, 1, 1)), m.y);
                tint = lerp(tint, min(0.75 + 0.3 * b, float3(1, 1, 1)), m.z);
                float alpha = m.x * _LookA.y;
                alpha = lerp(alpha, min(1, _LookA.z * boost), m.y);
                alpha = lerp(alpha, min(1, _LookA.w * boost), m.z);
                alpha *= _Opacity;
                float sigma = max(_LookB.y * width, 1e-5);
                float glow = nearestMid > -1e5 ? exp(-pow(max(0, -nearestMid) / sigma, 2)) * _LookB.x * _Opacity : 0;
                float3 rgb = SRGBToLinear(tint) * alpha + SRGBToLinear(b) * glow * (1 - alpha);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
