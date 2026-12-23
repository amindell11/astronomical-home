#ifndef GLASS_SHIELD_CORE
#define GLASS_SHIELD_CORE

// Lengths are in shield units: one unit is one pixel at 1080p with the flight camera at its base zoom.

#define GLASS_HITS 6
#define GLASS_SEGS 28
#define GLASS_PI 3.14159265

#define ARRIVE 0.30
#define SHED 0.46
#define SPLINTER 0.34
#define BREAK_LIFE 0.9
#define BREAK_SWEEP 0.20
#define GLASS_WAVES 8.0

// Kinds: 0 skirt outside the rim, 1 rim plate, 2 upper plate, 3 table plate, 4 hit mark, 5 loose chip,
// 6 splinter thrown by a hit.

struct GlassVertex
{
    float3 pos, nrm, cen;
    float s;                // arc length along the rim
    float4 edge;            // rim segment this plate hangs off
    float seed, col, prevCol, nextCol;
    float2 ab;
    float kind;
    float4 group;           // shard centre, seed
    float4 mask;            // 1 where a plate edge is also a shard edge
};

struct GlassSurf
{
    float3 pos, nrm;
    float alpha;
    float2 ab, local;
    float s;
    float4 edge, state, seg, misc, mask;
    float2 view;            // how much of this plate's glass is in view, and the shimmer crossing it
};

// The frame of a piece that is still part of the shield.
static const float4x4 GLASS_HELD = float4x4(1.0, 0.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 0.0, 1.0);

// A break lets its pieces go in waves from the last hit, so each wave can be handed to the world on its own.
float4x4 GlassWave(float2 at)
{
    float far = saturate(distance(at, _Break.xy) / (_Size * 1.2));
    return _WaveFrame[int(min(floor(far * GLASS_WAVES), GLASS_WAVES - 1.0))];
}

// Glass comes into view as a wave from where the shield was woken, and winks out plate by plate.
float2 GlassView(float2 at, float seed)
{
    float front = _Wake.z * 1.3 - distance(at, _Wake.xy) / (_Size * 1.6);
    float wave = smoothstep(0.0, 0.12, front);
    float shimmer = wave * (1.0 - smoothstep(0.12, 0.50, front)) * (1.0 - _Wake.w);
    float lag = frac(seed * 7.13) * 0.6;
    float kept = smoothstep(lag, lag + 0.4, _Show);
    float before = smoothstep(lag, lag + 0.4, _Wake.w);
    return float2(kept * max(before, wave), shimmer);
}

float GlassHash(float x) { return frac(sin(x * 127.1) * 43758.5453); }
float GlassNoise(float x) { float i = floor(x); float f = frac(x); f = f * f * (3.0 - 2.0 * f); return lerp(GlassHash(i), GlassHash(i + 1.0), f); }
float GlassOut(float k) { k = 1.0 - saturate(k); return 1.0 - k * k * k; }
float2 GlassSpin(float2 p, float a) { float c = cos(a); float s = sin(a); return float2(p.x * c - p.y * s, p.x * s + p.y * c); }
float3 GlassSpin3(float3 p, float3 k, float a) { float c = cos(a); return p * c + cross(k, p) * sin(a) + k * dot(k, p) * (1.0 - c); }

// A segment's value is the time it last changed: positive came back, negative was knocked off.
float GlassSegAge(float v) { return _Clock - abs(v); }
float GlassSegOn(float v) { return step(0.0, v) * step(ARRIVE, GlassSegAge(v)); }

void GlassOver(inout float4 acc, float3 c, float a)
{
    a = saturate(a);
    acc = float4(acc.rgb * (1.0 - a) + c * a, acc.a * (1.0 - a) + a);
}

float3 GlassTint()
{
    float l = dot(_Tint.rgb, float3(0.3, 0.6, 0.1));
    return max(lerp(float3(l, l, l), _Tint.rgb, _Vivid), 0.0);
}

// Linear blending makes faint light strokes look stronger than drawn; this pulls them back.
float GlassFaint(float a) { a = saturate(a); return a * (0.45 + 0.55 * a); }

// ------------------------------------------------------------------------------------------ vertex

GlassSurf ShieldVertex(GlassVertex v, float3 lightDir)
{
    GlassSurf o;
    float3 p = v.pos;
    float3 n = v.nrm;
    float alpha = 1.0;
    float flash = 0.0;
    float crack = 0.0;
    float aux = 0.0;
    float2 ab = v.ab;
    float2 local = v.pos.xy;
    float tb = _Break.z;
    float breaking = step(0.0, tb);
    // Loose pieces are drawn where they were let go, not where the ship has since moved or turned.
    float4x4 loose = GLASS_HELD;
    if (v.kind < 0.5 && breaking > 0.5) loose = GlassWave(v.cen.xy);

    if (v.kind > 0.5 && v.kind < 3.5)
    {
        float dent = 0.0;
        for (int i = 0; i < GLASS_HITS; i++)
        {
            float age = _HitB[i].x;
            if (age < 0.0 || age > 0.7) continue;
            float amp = _HitB[i].y;
            float d = distance(v.cen.xy, _HitA[i].xy);
            float reach = _Size * lerp(0.26, 0.66, saturate(amp));
            float wait = age - d / (_Size * 5.0);
            float lit = step(0.0, wait + 0.004) * exp(-max(wait, 0.0) * 8.5) * (1.0 - smoothstep(reach * 0.25, reach, d));
            flash += lit * lerp(0.55, 1.5, saturate(amp));
            dent += amp * exp(-d * d / (reach * reach * 0.16)) * exp(-age * 9.0) * cos(age * 26.0);
        }
        p -= n * dent * _Size * 0.035;

        if (breaking > 0.5)
        {
            float wait2 = tb - distance(v.cen.xy, _Break.xy) / (_Size * 1.2) * BREAK_SWEEP * 0.7;
            crack = step(0.0, wait2);
            flash = crack * exp(-max(wait2, 0.0) * 14.0);
            float gs = v.group.w;
            float s2 = frac(gs * 7.31);
            float s3 = frac(gs * 13.77);
            float far = saturate(distance(v.group.xy, _Break.xy) / (_Size * 1.2));
            float tf = max(tb - 0.05 - far * BREAK_SWEEP, 0.0);
            float life = (v.kind < 1.5 ? 0.50 : 0.26) + 0.22 * s2;
            float k = saturate(tf / life);
            // Everything flies from a point just inside the rim where the last shot landed, the near side furthest.
            float2 blast = _Break.xy + _BreakShot.xy * _Size * 0.22;
            float2 away = normalize(normalize(v.group.xy - blast + 0.0001) + 0.3 * normalize(v.group.xy + 0.0001) + 0.0001);
            float dist = _Size * (0.34 + 0.55 * s3) * lerp(1.7, 0.45, far) * GlassOut(k);
            float3 axis = normalize(float3(gs - 0.5, s2 - 0.5, 0.5 * (s3 - 0.5)) + 0.0001);
            float ang = (1.6 + 3.6 * s3) * tf * (gs > 0.5 ? 1.0 : -1.0);
            float3 rel = GlassSpin3(p - v.group.xyz, axis, ang) * lerp(1.0, 0.30, smoothstep(0.35, 1.0, k));
            p = v.group.xyz + rel + float3(away * dist, 4.0 * k + 2.0);
            n = GlassSpin3(n, axis, ang);
            loose = GlassWave(v.group.xy);
            alpha = crack * (1.0 - smoothstep(0.62, 1.0, k));
        }
        else alpha = step(0.5, _Alive);
    }

    if (v.kind > 5.5)
    {
        // Splinters leave every hit back along the shot, so a hit too light to cost a chip still shows its side.
        float4 ha = _HitA[int(v.col)];
        float4 hb = _HitB[int(v.col)];
        float4 hc = _HitC[int(v.col)];
        float age = hb.x;
        float amp = hb.y;
        float r1 = frac(v.seed + ha.w * 3.71);
        float r2 = frac(r1 * 17.3);
        float r3 = frac(r1 * 31.7);
        float life = SPLINTER * (0.72 + 0.28 * r2);
        float k = saturate(age / life);
        alpha = step(0.0, age) * step(age, life) * step(v.prevCol + 0.5, hc.z);
        float2 dir = GlassSpin(hc.xy, (r1 - 0.5) * 1.5);
        float2 t = float2(-dir.y, dir.x);
        float len = (0.040 * _Size + 4.0) * (0.7 + 0.7 * r3) * (0.75 + 0.35 * amp);
        float dist = (_Size * (0.14 + 0.30 * r2) + 8.0) * (0.55 + 0.55 * amp) * GlassOut(k);
        loose = _HitFrame[int(v.col)];
        float ang = (r1 > 0.5 ? 1.0 : -1.0) * (0.8 + 2.6 * r3) * GlassOut(k * 0.8);
        float2 span2 = float2(len * 0.62 + 4.0, 7.0 + 0.03 * _Size);
        local = (v.ab * 2.0 - 1.0) * span2;
        float2 q = GlassSpin(local * (1.0 - smoothstep(0.45, 1.0, k)), ang);
        p = float3(ha.xy + t * (q.x + (r3 - 0.5) * 0.10 * _Size) + dir * (q.y + dist), v.pos.z + 5.5);
        ab = float2(len * 0.5, 0.62);
        aux = 1.0 - k;
        n = float3(0.0, 0.0, 1.0);
    }
    else if (v.kind > 4.5)
    {
        // One loose chip per segment: it flies home on recharge and is knocked off by a hit.
        float sv = _Seg[int(v.col)];
        float age = GlassSegAge(sv);
        float2 a = v.edge.xy;
        float2 b = v.edge.zw;
        float2 t = normalize(b - a);
        float2 outw = float2(-t.y, t.x);
        float2 up = outw;
        float2 mid = 0.5 * (a + b);
        float len = length(b - a);
        float r1 = v.seed;
        float r2 = frac(r1 * 17.3);
        float spin = r1 > 0.5 ? 1.0 : -1.0;
        float dist = 0.0;
        float ang = 0.0;
        float size = 1.0;
        if (sv > 0.0)
        {
            float k = saturate(age / ARRIVE);
            alpha = step(age, ARRIVE) * smoothstep(0.0, 0.25, k);
            float back = 1.0 - k * k;
            dist = _Size * (0.20 + 0.16 * r2) * back;
            ang = spin * 1.1 * back;
            size = lerp(0.55, 1.0, k);
            aux = k;
        }
        else
        {
            // A chip waiting its turn in a break has a negative age and sits in place.
            float4 thrown = _SegThrow[int(v.col)];
            float life = breaking > 0.5 ? BREAK_LIFE * (0.62 + 0.38 * r2) : SHED * (0.75 + 0.25 * r2);
            float k = saturate(age / life);
            alpha = step(age, life);
            outw = thrown.xy;
            dist = _Size * (0.16 + 0.20 * r2) * thrown.z * GlassOut(k) + 2.0;
            ang = spin * (0.5 + 2.2 * r2) * GlassOut(k * 0.8);
            size = 1.0 - smoothstep(0.35, 1.0, k);
            aux = 1.0 - k;
            loose = _SegFrame[int(v.col)];
        }
        float2 span2 = float2(len * 0.62 + 4.0, 9.0 + 0.05 * _Size);
        local = (v.ab * 2.0 - 1.0) * span2;
        float2 q = GlassSpin(local * size, ang);
        p = float3(mid + t * q.x + up * q.y + outw * dist, v.pos.z + 3.0);
        ab = float2(len * 0.5, 1.0);
        n = float3(0.0, 0.0, 1.0);
    }
    else if (v.kind > 3.5)
    {
        float4 ha = _HitA[int(v.col)];
        float4 hb = _HitB[int(v.col)];
        float amp = hb.y;
        float age = hb.x;
        float2 outw = normalize(hb.zw + 0.00001);
        float r = (0.36 * _Size + 14.0) * amp + 0.01;
        local = (v.ab * 2.0 - 1.0) * 1.25;
        p = float3(ha.xy + (float2(outw.y, -outw.x) * local.x + outw * local.y) * r, v.pos.z + 5.0);
        float life = 0.19 + 0.08 * amp;
        alpha = step(0.0, age) * step(age, life);
        aux = age / life;
        flash = ha.w;
        ab = float2(r, 0.0);
        n = float3(0.0, 0.0, 1.0);
    }

    p = mul(loose, float4(p, 1.0)).xyz;
    n = normalize(mul((float3x3)loose, n));

    float own = _Seg[int(v.col)];
    o.seg = float4(GlassSegOn(own), GlassSegOn(_Seg[int(v.prevCol)]), GlassSegOn(_Seg[int(v.nextCol)]),
        GlassSegOn(own) * exp(-max(GlassSegAge(own) - ARRIVE, 0.0) * 9.0));
    o.pos = p;
    o.nrm = n;
    o.alpha = alpha;
    o.ab = ab;
    o.local = local;
    o.s = v.s;
    o.edge = v.edge;
    o.state = float4(flash, crack, alpha, aux);
    float2 e = v.edge.zw - v.edge.xy;
    float shade = 0.5 - 0.5 * dot(normalize(float2(-e.y, e.x) + 0.0001), normalize(lightDir.xy + 0.0001));
    float facing = smoothstep(0.60, 0.66, abs(dot(n, lightDir)));
    o.misc = float4(v.kind, v.seed, facing, lerp(0.82, 1.35, shade));
    o.mask = v.mask;
    o.view = GlassView(v.cen.xy, v.seed);
    return o;
}

// ---------------------------------------------------------------------------------------- fragment

// A struck-flint mark: flat blades that tear away from the point of contact.
float4 GlassBurst(GlassSurf i, float aa, float z)
{
    float k = i.state.w;
    float seed = i.state.x;
    float2 q = i.local;
    aa /= i.ab.x;
    z /= i.ab.x;
    float tint = 0.0;
    float white = 0.0;
    float ink = 0.0;
    float gone = GlassOut(k);
    for (int r = 0; r < 11; r++)
    {
        float f = float(r);
        float h1 = GlassHash(f * 3.1 + seed * 17.0);
        float h2 = GlassHash(f * 5.7 + seed * 29.0);
        // 0 and 1 run along the rim, 2 to 7 fan outward, the rest are short and point inward
        float ang = f < 1.5 ? f * GLASS_PI + (h1 - 0.5) * 0.25 : f < 7.5 ? 0.28 + (f - 2.0 + 0.7 * h1) * 0.43 : -0.5 - (f - 8.0 + h1) * 0.72;
        float len = f < 1.5 ? 1.0 : f < 7.5 ? 0.46 + 0.52 * h2 : 0.20 + 0.16 * h2;
        float wide = f < 1.5 ? 0.085 : f < 7.5 ? 0.062 + 0.05 * h1 : 0.06;
        float2 p = GlassSpin(q, -ang);
        float start = len * lerp(-0.10, 0.86, gone);
        float stop = len * (0.80 + 0.38 * gone);
        float u = (p.x - start) / max(stop - start, 0.001);
        float w = wide * (1.0 - 0.75 * gone) * (u < 0.26 ? u / 0.26 : (1.0 - u) / 0.74);
        float inside = step(0.0, u) * step(u, 1.0);
        float y = abs(p.y);
        tint = max(tint, inside * (1.0 - smoothstep(w - aa, w + aa, y)));
        white = max(white, inside * (1.0 - smoothstep(w * 0.36 - aa, w * 0.36 + aa, y)) * step(f, 7.5));
        ink = max(ink, inside * (1.0 - smoothstep(w + 2.3 * z - aa, w + 2.3 * z + aa, y)));
    }
    float core = 0.20 * (1.0 - smoothstep(0.0, 0.55, k));
    float diamond = abs(q.x) * 0.62 + abs(q.y);
    float coreA = (1.0 - smoothstep(core - aa, core + aa, diamond)) * step(0.01, core);
    float4 acc = float4(0.0, 0.0, 0.0, 0.0);
    GlassOver(acc, _Ink.rgb, ink * 0.85 * (1.0 - k * k));
    GlassOver(acc, GlassTint() * _Glow * 1.1, tint);
    GlassOver(acc, float3(1.0, 1.0, 0.98) * _Glow * 1.5, max(white, coreA));
    return acc;
}

// The knocked-off piece: a sliver of rim, white on its outer edge, tinted glass behind it.
float4 GlassChip(GlassSurf i, float aa, float z)
{
    float2 q = i.local;
    float lenh = max(i.ab.x, 0.01);
    float life = i.state.w;
    float seed = i.misc.y;
    float u = q.x / lenh;
    float tall = (4.5 + 0.030 * _Size) * (0.75 + 0.5 * seed) * i.ab.y;
    float skew = abs(u + q.y / lenh * 0.45);
    float bottom = -tall * (1.0 - 0.75 * abs(u - (seed - 0.5) * 0.9));
    float ends = 1.0 - smoothstep(1.0 - aa / lenh, 1.0 + aa / lenh, skew);
    float under = 1.0 - smoothstep(-aa, aa, q.y);
    float body = ends * under * smoothstep(bottom - aa, bottom + aa, q.y);
    float lw = _Line * 1.15 * z;
    float edge = ends * under * smoothstep(-lw - aa, -lw + aa, q.y);
    float m = 2.0 * z;
    float inkA = (1.0 - smoothstep(1.0 + (m - aa) / lenh, 1.0 + (m + aa) / lenh, skew))
        * smoothstep(bottom - m - aa, bottom - m + aa, q.y) * (1.0 - smoothstep(m - aa, m + aa, q.y));
    float4 acc = float4(0.0, 0.0, 0.0, 0.0);
    GlassOver(acc, _Ink.rgb, inkA * 0.8);
    GlassOver(acc, lerp(GlassTint(), float3(1.0, 1.0, 1.0), 0.12) * _Glow * 0.9, body * 0.85);
    GlassOver(acc, float3(1.0, 1.0, 0.98) * _Glow * lerp(0.9, 1.4, life), edge);
    return acc * i.state.z;
}

// The plates, the rim glass, and the light that runs along the rim while something is happening to it.
float4 GlassShell(GlassSurf i, float aa, float z, float texel, float covered)
{
    float kind = i.misc.x;
    float frontEnd = _Front > 0.5 ? smoothstep(0.0, 10.0, covered) : 1.0;

    float3 tintC = GlassTint() * _Glow;
    float3 pale = lerp(GlassTint(), float3(1.0, 1.0, 1.0), 0.45) * _Glow;
    float3 hot = float3(1.0, 1.0, 0.98) * _Glow * 1.4;
    float4 acc = float4(0.0, 0.0, 0.0, 0.0);
    float yn = (i.local.y - _YRange.x) / (_YRange.y - _YRange.x);
    float tb = _Break.z;
    float flick = 1.0;
    if (_Level < 0.3 && _Charge < 0.5 && tb < 0.0) flick = lerp(0.45, 1.0, step(0.34, GlassHash(floor(i.s / 14.0) * 7.1 + floor(_Clock * 11.0))));

    float flow = _Charge * pow(0.5 + 0.5 * sin(6.2832 * (yn * 1.35 - _Clock * 1.25)), 5.0);
    float band = 0.0;
    float ringFlash = 0.0;
    if (_FullAge >= 0.0 && _FullAge < 1.0)
    {
        float at = (yn - (_FullAge / 0.30 * 1.3 - 0.15)) / 0.15;
        band = exp(-at * at);
        ringFlash = exp(-_FullAge * 5.0);
    }

    if (kind > 0.5)
    {
        float fx = max(fwidth(i.ab.x), 0.00001);
        float fy = max(fwidth(i.ab.y), 0.00001);
        float4 ed = float4(i.ab.y / fy, (1.0 - i.ab.x) / fx, (1.0 - i.ab.y) / fy, i.ab.x / fx) * texel;
        float4 far4 = float4(1000.0, 1000.0, 1000.0, 1000.0);
        float4 eb = lerp(far4, ed, i.mask);
        float4 ei = lerp(ed, far4, i.mask);
        float outline = min(min(eb.x, eb.y), min(eb.z, eb.w));
        float facet = min(min(ei.x, ei.y), min(ei.z, ei.w));
        float tone = lerp(0.42, 1.0, i.misc.z);
        float pa = i.state.z;
        float lineB = 1.0 - smoothstep(0.75 * z - aa, 0.75 * z + aa, outline);
        float lineI = 1.0 - smoothstep(0.40 * z - aa, 0.40 * z + aa, facet);
        if (i.state.y > 0.5)
        {
            // Broken: crack lines first, then thin clear shards. The ship always shows through.
            float heat = i.state.x;
            float glass = kind < 1.5 ? 0.46 : kind < 2.5 ? 0.13 : 0.03;
            GlassOver(acc, lerp(tintC, hot, 0.2 * heat), GlassFaint(glass * lerp(0.6, 1.0, i.misc.z)) * pa);
            GlassOver(acc, lerp(pale, hot, heat), lineB * pa * heat * (kind < 1.5 ? 1.0 : 0.4));
            if (kind < 1.5) GlassOver(acc, pale, (1.0 - smoothstep(1.3 * z - aa, 1.3 * z + aa, ed.x)) * pa);
        }
        else
        {
            // The shimmer runs along the plate lines more than it fills the glass.
            float e = i.state.x * frontEnd + 0.40 * flow + 0.75 * band + 0.25 * i.view.y;
            float eLine = e + 0.6 * i.view.y;
            float body = i.view.x * 0.11 * (kind < 1.5 ? 1.0 : kind < 2.5 ? 0.7 : 0.25) * i.misc.z * _Level;
            if (kind < 1.5)
            {
                // The rim's own glass holds the edge: a flat wedge per facet, light on the lit side and shade on the other.
                float held = i.seg.x * frontEnd * flick * i.view.x * pa;
                float lean = i.misc.y > 0.5 ? i.ab.x : 1.0 - i.ab.x;
                float deep = (2.2 + 0.030 * _Size) * _Edge * z * lerp(0.45, 1.35, lean);
                float strip = 1.0 - smoothstep(deep - aa, deep + aa, ed.x);
                float3 edgeTone = lerp(GlassTint() * 0.40, lerp(GlassTint(), float3(1.0, 1.0, 1.0), 0.30), i.misc.z);
                edgeTone = lerp(edgeTone, pale, i.view.y);
                // Mid-tone glass shades a bright cloud and lifts dark space, so it shows over both.
                GlassOver(acc, GlassTint() * lerp(0.40, 0.75, i.misc.z), _Glass * 0.30 * held);
                GlassOver(acc, edgeTone, _Glass * lerp(1.45, 1.20, i.misc.z) * strip * held);
                body *= i.seg.x;
            }
            GlassOver(acc, lerp(tintC, hot, saturate(0.20 * e - 0.12)), GlassFaint(min(0.42 * e * tone + body, 0.62)) * pa);
            GlassOver(acc, lerp(pale, hot, saturate(e)), lineB * GlassFaint(min(0.95 * eLine + body, 1.0)) * pa);
            GlassOver(acc, pale, lineI * GlassFaint(min(0.6 * eLine + 0.5 * body, 0.7)) * 0.6 * pa);
        }
    }

    if (kind < 1.5)
    {
        float2 a = i.edge.xy;
        float2 ab = i.edge.zw - a;
        float len = length(ab);
        float2 t = ab / len;
        float2 rel = i.local - a;
        float d = t.y * rel.x - t.x * rel.y;            // inside the rim is positive
        float along = saturate(dot(rel, t) / len);
        float s = i.s;

        float crest = 0.0;
        float inner = 0.0;
        float heat = 0.0;
        float run = 0.0;
        for (int h = 0; h < GLASS_HITS; h++)
        {
            float age = _HitB[h].x;
            if (age < 0.0 || age > 0.5) continue;
            float amp = _HitB[h].y;
            float ds = s - _HitA[h].z;
            ds -= _Perim * floor(ds / _Perim + 0.5);
            float side = ds < 0.0 ? 0.0 : 5.0;
            ds = abs(ds);
            float life = 0.20 + 0.17 * saturate(amp);
            float k = saturate(age / life);
            float reach = _Perim * lerp(0.09, 0.25, saturate(amp)) * (0.42 + 0.58 * GlassOut(age / 0.14));
            float x = ds / reach;
            float span = x < 1.0 ? pow(max(1.0 - x, 0.0), 0.7) : 0.0;
            float tooth = (0.075 * _Size + 5.0) * (0.8 + 0.5 * amp);
            float cell = ds / tooth + _HitA[h].w * 7.0 - age * 5.0;
            float saw = frac(cell);
            float cut = GlassHash(floor(cell) + side + floor(_HitA[h].w * 41.0));
            float high = amp * (6.0 + 0.130 * _Size) * (1.0 - k) * (1.0 - k * 0.4);
            crest = max(crest, high * span * (0.34 + 0.66 * saw * (0.45 + 0.55 * cut)));
            inner = max(inner, high * 0.75 * span * (0.15 + 0.85 * frac(cell * 0.83 + 0.4) * cut));
            heat = max(heat, span * (1.0 - k) * min(1.0, 0.5 + amp * 0.6));
            float front = (ds - age * _Size * 3.4) / (0.10 * _Size);
            run += exp(-front * front) * exp(-age * 6.0) * amp;
        }

        // once broken, nothing may linger at the hull that could pass for a shield
        float gone = tb >= 0.0 ? 1.0 - smoothstep(0.06, 0.12, tb) : 1.0;
        crest *= gone;
        inner *= gone;
        heat *= gone;
        float snap = tb >= 0.0 ? 1.0 - smoothstep(0.05, 0.13, tb) : 0.0;
        float present = max(i.seg.x, snap) * frontEnd;
        float lift = step(0.4, crest) * frontEnd;
        float taper = lerp(smoothstep(0.0, 0.16, along), 1.0, i.seg.y) * lerp(smoothstep(0.0, 0.16, 1.0 - along), 1.0, i.seg.z);
        taper = lerp(taper, 1.0, snap) * lerp(0.35, 1.0, frontEnd);
        float energy = saturate(0.45 * flow + band + 0.7 * ringFlash + i.seg.w + heat + 0.7 * run + snap * 2.0);
        // The line is light passing through, never the shield's outline: with no energy it is not drawn.
        float bright = energy * flick;

        float wob = (GlassNoise(s / 11.0 + _Boil * 31.7) - 0.5) * 0.9;
        float weight = (0.78 + 0.44 * GlassNoise(s / 23.0 + _Boil * 13.3 + 40.0)) * i.misc.w;
        float w = _Line * z * weight * taper * (1.0 + 0.5 * energy + 1.2 * snap + 0.35 * _Front);
        float dc = d - wob * z;
        float outer = 0.5 * w + crest;
        float drawn = step(0.05, w);

        // one flat wedge of tint behind each segment, like a single stroke of a flat brush
        float lean = i.misc.y > 0.5 ? along : 1.0 - along;
        float deep = (3.0 + 0.040 * _Size) * lerp(0.12, 0.75 + 0.5 * i.misc.y, lean) * i.misc.w * taper;
        float bevel = (1.0 - smoothstep(deep - aa, deep + aa, dc)) * smoothstep(-aa, aa, dc);
        GlassOver(acc, lerp(tintC, pale, energy * 0.5), bevel * present * GlassFaint((0.40 + 0.15 * _Front) * bright + 0.4 * energy));
        float barbs = (1.0 - smoothstep(inner - aa, inner + aa, dc)) * smoothstep(-aa, aa, dc) * step(0.6, inner) * frontEnd;
        GlassOver(acc, tintC, barbs * 0.85);

        // ink under, tint body, white edge
        float shown = max(present * drawn * saturate(energy * 2.5), lift);
        float inkOut = outer + 2.6 * z;
        float inkIn = 0.5 * w + 1.0 * z;
        float inkA = smoothstep(-inkOut - aa, -inkOut + aa, dc) * (1.0 - smoothstep(inkIn - aa, inkIn + aa, dc));
        GlassOver(acc, _Ink.rgb, inkA * shown * lerp(0.80, 0.88, energy) * flick);
        float bodyA = smoothstep(-outer - aa, -outer + aa, dc) * (1.0 - smoothstep(-aa, aa, dc)) * lift;
        GlassOver(acc, tintC * 1.1, bodyA);
        float whiteOut = 0.5 * w + crest * 0.20;
        float core = smoothstep(-whiteOut - aa, -whiteOut + aa, dc) * (1.0 - smoothstep(0.5 * w - aa, 0.5 * w + aa, dc));
        GlassOver(acc, lerp(pale, hot, saturate(energy * 1.2)), core * max(present * drawn * GlassFaint(bright), lift));

        if (kind < 0.5 && tb >= 0.03 && tb < 0.40 + BREAK_SWEEP)
        {
            float far = saturate(distance(i.local, _Break.xy) / (_Size * 1.2));
            float k = saturate((tb - 0.03 - far * BREAK_SWEEP) / 0.37);
            float ring = abs(d + 2.0 + (_Skirt - 5.0) * lerp(1.0, 0.45, far) * GlassOut(k));
            float th = (2.1 * (1.0 - k) + 0.15) * z;
            float dash = smoothstep(0.24, 0.27, frac(s / _Perim * 7.0 + 0.13)) * frontEnd;
            GlassOver(acc, _Ink.rgb, (1.0 - smoothstep(th + 1.6 * z - aa, th + 1.6 * z + aa, ring)) * dash * 0.5 * (1.0 - k));
            GlassOver(acc, lerp(hot, pale, k), (1.0 - smoothstep(th - aa, th + aa, ring)) * dash * (1.0 - k * k));
        }
    }
    return acc;
}

float4 ShieldFragment(GlassSurf i, float texel)
{
    // Strokes keep their weight on screen as the camera pulls back.
    float z = clamp(texel * _ScreenParams.y / 1080.0, 0.7, 2.0);
    float aa = max(0.7 * texel, 0.02);
    float kind = i.misc.x;
    float covered = i.local.y - _FrontCos * length(i.local);
    float4 acc = float4(0.0, 0.0, 0.0, 0.0);
    if (kind > 4.5) acc = GlassChip(i, aa, z);
    else if (kind > 3.5) acc = GlassBurst(i, aa, z);
    else if (_Front < 0.5 || covered > 0.0) acc = GlassShell(i, aa, z, texel, covered);
    return acc;
}

#endif
