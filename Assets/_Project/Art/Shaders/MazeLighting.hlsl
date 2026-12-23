// Shared lighting for everything that lives in the maze. Driven by MazeLight.cs.
//
// Real shadows without shadow maps: the maze is a grid, so occlusion is analytic.
//  * Torch  - a 1D polar map (_MR_Occ) rebuilt every frame on the CPU: for each direction, the distance to the
//             first wall, plus the nearest low occluder (a rising wall, a spider) with its height.
//  * Moon   - the shadow ray is intersected with the walls stored in _MR_Walls (one texel per cell).
//  * AO     - distance to the walls of the current cell, from the same texture.
#ifndef MAZE_LIGHTING_INCLUDED
#define MAZE_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

#define MR_LIGHTS 6
#define MR_HALF_THICK 0.35
#define MR_HALF_PILLAR 0.475

float4 _MR_Torch;       // xyz position, w range
float4 _MR_TorchCol;    // rgb
float4 _MR_MoonDir;     // xyz towards the moon
float4 _MR_MoonCol;     // rgb
float4 _MR_AmbSky, _MR_AmbGround;
float4 _MR_Size;        // cells x, cells z, cell size, wall height
float4 _MR_Shock;       // x, z, ring radius, amplitude
float4 _MR_Rise;        // x, z, front radius, front width (the maze growing out of the ground)
float4 _MR_Fog;         // rgb, density
float4 _MR_Mist;        // rgb, amount
float  _MR_Haze;        // how thick the air is
float4 _MR_LPos[MR_LIGHTS];  // xyz, range
float4 _MR_LCol[MR_LIGHTS];  // rgb
float  _MR_LCount;
#define MR_BODIES 4
float4 _MR_Body[MR_BODIES];  // xyz foot point, w radius; 0 is the runner
float  _MR_Detail;           // 1 = everything, 0 = what a slow phone can afford

TEXTURE2D(_MR_Walls);  SAMPLER(sampler_MR_Walls);   // west, east, south, north raised 0..1
TEXTURE2D(_MR_Occ);    SAMPLER(sampler_MR_Occ);     // wall distance, low occluder distance, its height
TEXTURE2D(_MR_Noise);  SAMPLER(sampler_MR_Noise);   // tiling smooth noise in RG

// ---- geometry motion -------------------------------------------------------
float MR_Hash(float2 p) { return frac(sin(dot(floor(p * 2.0 + 0.5), float2(12.9898, 78.233))) * 43758.5453); }

float MR_RiseAt(float2 pivot)
{
    float t = saturate((_MR_Rise.z - distance(pivot, _MR_Rise.xy) - MR_Hash(pivot) * 3.0) / max(0.01, _MR_Rise.w));
    float u = t - 1.0;                       // ease-out-back: blocks overshoot, then settle
    return t >= 1.0 ? 1.0 : 1.0 + 2.2 * u * u * u + 1.2 * u * u;
}

float MR_ShockAt(float2 xz)
{
    float d = (distance(xz, _MR_Shock.xy) - _MR_Shock.z) * 0.62;
    return exp(-d * d) * _MR_Shock.w;
}

// ---- grid lookups ----------------------------------------------------------
half4 MR_Walls(float2 cell)
{
    float2 inside = step(0.0, cell) * step(cell, _MR_Size.xy - 1.0);
    return SAMPLE_TEXTURE2D_LOD(_MR_Walls, sampler_MR_Walls, (cell + 0.5) / _MR_Size.xy, 0) * (inside.x * inside.y);
}

half MR_FloorAO(float2 xz)
{
    float cs = _MR_Size.z;
    float2 c = floor(xz / cs), f = xz - c * cs;
    half4 w = MR_Walls(c) * MR_RiseAt(xz);
    float4 d = float4(f.x, cs - f.x, f.y, cs - f.y) - MR_HALF_THICK;
    half4 k = lerp((half4)1, 0.28 + 0.72 * smoothstep(-0.1, 1.25, d), w);
    float2 q = min(f, cs - f) - MR_HALF_PILLAR;             // corner pillar
    float pd = length(max(q, 0));
    half p = lerp(1, 0.4 + 0.6 * smoothstep(0, 0.8, pd), MR_RiseAt(xz));
    half inside = (c.x >= 0 && c.y >= 0 && c.x < _MR_Size.x && c.y < _MR_Size.y) ? 1 : 0;
    return lerp(1, min(k.x * k.y * k.z * k.w, p), inside);
}

half MR_MoonShadow(float3 p)
{
    float cs = _MR_Size.z;
    float2 h = _MR_MoonDir.xz;
    float len = max(1e-3, length(h)); h /= len;
    float slope = _MR_MoonDir.y / len;
    float2 c = floor(p.xz / cs), f = p.xz - c * cs;
    half lit = 1;
    // Wall across X, then across Z: where does the ray cross it, and how high is it there?
    float tx = max(0, (h.x > 0 ? cs - MR_HALF_THICK - f.x : f.x - MR_HALF_THICK) / max(1e-3, abs(h.x)));
    float tz = max(0, (h.y > 0 ? cs - MR_HALF_THICK - f.y : f.y - MR_HALF_THICK) / max(1e-3, abs(h.y)));
    half4 wx = MR_Walls(float2(c.x, floor((p.z + h.y * tx) / cs)));
    half4 wz = MR_Walls(float2(floor((p.x + h.x * tz) / cs), c.y));
    float rise = MR_RiseAt(p.xz);
    float topX = (h.x > 0 ? wx.y : wx.x) * _MR_Size.w * rise;
    float topZ = (h.y > 0 ? wz.w : wz.z) * _MR_Size.w * rise;
    lit *= smoothstep(-0.05, 0.28 + tx * 0.08, p.y + 0.12 + tx * slope - topX);
    lit *= smoothstep(-0.05, 0.28 + tz * 0.08, p.y + 0.12 + tz * slope - topZ);
    return lit;
}

// ---- torch -----------------------------------------------------------------
half MR_TorchTap(float a, float dist, float y)
{
    float4 o = SAMPLE_TEXTURE2D_LOD(_MR_Occ, sampler_MR_Occ, float2(a, 0.5), 0);
    half lit = 1 - saturate((dist - o.r - 0.10) * 5.0);
    float rayH = lerp(_MR_Torch.y, y, saturate(o.g / max(dist, 1e-3)));
    half low = saturate((dist - o.g - 0.15) * 4.0) * saturate((o.b - rayH) * 6.0);
    return lit * (1 - low);
}

half MR_TorchVisibility(float3 p, float3 n)
{
    float2 d = p.xz + n.xz * 0.30 - _MR_Torch.xz;
    float dist = length(d);
    float a = atan2(d.y, d.x) * 0.15915494 + 0.5;
    const float s = 0.0042;                  // the flame has a size: soft edges that widen with distance
    half v = MR_TorchTap(a, dist, p.y) * 0.3;
    v += (MR_TorchTap(a - s, dist, p.y) + MR_TorchTap(a + s, dist, p.y)) * 0.22;
    v += (MR_TorchTap(a - s * 2.1, dist, p.y) + MR_TorchTap(a + s * 2.1, dist, p.y)) * 0.13;
    return v;
}

half MR_Falloff(float d2, float range)
{
    float k = saturate(1.0 - d2 / (range * range));
    return k * k / (0.95 + 0.075 * d2);
}

// ---- bodies ------------------------------------------------------------------
// Everyone alive presses the light out of the ground under them; the runner also throws a real shadow.
half MR_BodyAO(float3 p, half3 n)
{
    half ao = 1;
    for (int i = 0; i < MR_BODIES; i++)
    {
        float r = _MR_Body[i].w;
        float3 d = _MR_Body[i].xyz + float3(0, r * 0.9, 0) - p;
        float d2 = dot(d, d) + 1e-3;
        ao *= 1 - saturate(dot(n, d * rsqrt(d2)) * 0.6 + 0.4) * saturate(r * r / d2) * 0.8;
    }
    return ao;
}

// Shadow of the runner: a capsule between the ray and the light (Inigo Quilez).
half MR_RunnerShadow(float3 ro, float3 rd, float k, float reach)
{
    float r = _MR_Body[0].w; if (r <= 0.01) return 1;
    float3 a = _MR_Body[0].xyz + float3(0, r, 0), ba = float3(0, 1.35, 0), oa = ro - a;
    float oad = dot(oa, rd), dba = dot(rd, ba), baba = dot(ba, ba), oaba = dot(oa, ba);
    float2 th = float2(-oad * baba + dba * oaba, oaba - oad * dba) / max(1e-4, baba - dba * dba);
    th.x = clamp(th.x, 1e-3, reach); th.y = saturate(th.y);
    float d = length(a + ba * th.y - ro - rd * th.x) - r * 0.8;
    half s = saturate(k * d / th.x + 0.5);
    return s * s * (3 - 2 * s);
}

// ---- surface -----------------------------------------------------------------
struct MR_Surface { float3 pos; half3 n; float3 geoN; half3 view; half3 albedo; half rough; half metal; half ao; half soft; };  // soft: how much the fire is held back at arm's length

// GGX in the form mobile chips like (no divisions by tiny numbers, no overflow in half).
half3 MR_Spec(half3 n, half3 v, half3 l, half rough, half3 f0)
{
    float3 h = normalize(float3(l) + float3(v));
    float nh = saturate(dot(n, h)); half lh = saturate(dot(l, h));
    float a = max(0.045, rough * rough), a2 = a * a;
    float d = nh * nh * (a2 - 1) + 1.0001;
    half spec = a2 / (max(0.1, lh * lh) * (a * 4 + 2) * d * d);
    return min(spec, 24) * f0;
}

// What a glossy stone mirrors here: the sky above, wet darkness below, the moon behind the clouds.
half3 MR_Mirror(half3 r, half rough)
{
    half up = smoothstep(-0.25 - rough * 0.5, 0.35 + rough, r.y);
    half3 c = lerp(_MR_AmbGround.rgb * 0.6, _MR_AmbSky.rgb * 1.25, up);
    half m = saturate(dot(r, _MR_MoonDir.xyz)); m *= m; m *= m;
    return c + _MR_MoonCol.rgb * (m * m * 0.5 + m * 0.12) * (1 - rough * 0.6);
}

// Dust and smoke: no surface, only light passing through.
half3 MR_AccentsAt(float3 pos)
{
    half3 sum = 0;
    int count = (int)_MR_LCount;
    for (int i = 0; i < count; i++) { float3 d = _MR_LPos[i].xyz - pos; sum += _MR_LCol[i].rgb * MR_Falloff(dot(d, d), _MR_LPos[i].w); }
    return sum * 0.7;
}

half3 MR_Accents(MR_Surface s, half3 diff, half3 f0)
{
    half3 sum = 0;
    int count = (int)_MR_LCount;
    for (int i = 0; i < count; i++)
    {
        float3 d = _MR_LPos[i].xyz - s.pos;
        float d2 = dot(d, d);
        half3 l = d * rsqrt(d2 + 1e-4);
        half3 c = _MR_LCol[i].rgb * MR_Falloff(d2, _MR_LPos[i].w);
        half nl = dot(s.n, l);
        sum += c * (diff * saturate(nl * 0.8 + 0.2) + MR_Spec(s.n, s.view, l, max(s.rough, 0.25), f0) * saturate(nl));
    }
    return sum;
}

half3 MR_Light(MR_Surface s, half moonShadow, half torchVis)
{
    half3 f0 = lerp(half3(0.04, 0.04, 0.04), s.albedo, s.metal);
    half3 diff = s.albedo * (1 - s.metal * 0.85);
    half nv = saturate(dot(s.n, s.view));
    half fr = 1 - nv; fr *= fr; fr *= fr;
    half gloss = 1 - s.rough;

    half3 amb = lerp(_MR_AmbGround.rgb, _MR_AmbSky.rgb, s.n.y * 0.5 + 0.5);
    half3 c = diff * amb * s.ao;
    c += MR_Mirror(reflect(-s.view, s.n), s.rough) * (f0 + max(gloss - f0, 0) * fr) * (s.ao * s.ao) / (s.rough * s.rough + 1);

    half3 moonL = _MR_MoonDir.xyz; half ml = saturate(dot(s.n, moonL));
    c += (diff + MR_Spec(s.n, s.view, moonL, s.rough, f0)) * _MR_MoonCol.rgb * (moonShadow * ml);

    float3 td = _MR_Torch.xyz - s.pos;
    float d2 = dot(td, td), dist = sqrt(d2 + 1e-4);
    half3 tl = td / dist;
    half3 torch = _MR_TorchCol.rgb * MR_Falloff(d2 + s.soft, _MR_Torch.w) / (1 + s.soft * 0.35 / (0.3 + d2));
    half aoT = lerp(1, s.ao, 0.55), nl = dot(s.n, tl);
    c += (diff * saturate(nl * 0.88 + 0.12) + MR_Spec(s.n, s.view, tl, s.rough, f0) * saturate(nl * 1.4)) * torch * torchVis * aoT;
    c += diff * torch * 0.07 * s.ao;         // bounced light: corridors next to the runner are never pitch black
    c += MR_Accents(s, diff, f0) * aoT;
    return c;
}

half3 MR_Haze(float3 ray, float dist)
{
    float3 q = _MR_Torch.xyz - _WorldSpaceCameraPos;
    float b = dot(q, ray), h = sqrt(max(dot(q, q) - b * b, 0) + 0.12);
    half air = (atan((dist - b) / h) + atan(b / h)) / h;
    return _MR_TorchCol.rgb * (air * _MR_Haze * saturate(1.15 - h / 7.0));   // walls keep the glow from spreading for ever
}

// ---- air -------------------------------------------------------------------
half3 MR_Air(half3 c, float3 pos, half torchVis)
{
    float t = _Time.y;
    half n = SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, pos.xz * 0.045 + float2(t * 0.011, t * 0.007)).r;
    n *= SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, pos.xz * 0.10 - float2(t * 0.017, -t * 0.012)).g;
    float2 out2 = max(0, max(-pos.xz, pos.xz - _MR_Size.xy * _MR_Size.z));       // thinner over the wasteland outside
    half m = saturate(n * 2.1 - 0.24) * saturate(1.0 - pos.y * 0.75) * _MR_Mist.a * (1 - 0.6 * saturate(max(out2.x, out2.y)));
    float3 td = _MR_Torch.xyz - pos;
    half3 mist = _MR_Mist.rgb * (_MR_AmbSky.rgb * 1.7 + dot(_MR_MoonCol.rgb, 0.33) * 0.30 + _MR_TorchCol.rgb * MR_Falloff(dot(td, td), _MR_Torch.w) * torchVis * 0.32);
    c = lerp(c, mist, m);
    float3 ray = pos - _WorldSpaceCameraPos;
    float dist = length(ray); ray /= max(dist, 1e-3);
    c = lerp(_MR_Fog.rgb, c, exp2(-_MR_Fog.a * dist * _MR_Fog.a * dist));
    // The fire lights the air itself: light scattered towards the lens all along the ray, solved exactly.
    return c + MR_Haze(ray, dist);
}
#endif
