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
float4 _MR_LPos[MR_LIGHTS];  // xyz, range
float4 _MR_LCol[MR_LIGHTS];  // rgb
float  _MR_LCount;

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

struct MR_Surface { float3 pos; half3 n; float3 geoN; half3 view; half3 albedo; half gloss; half spec; half ao; };

half3 MR_Spec(MR_Surface s, half3 l, half3 col)
{
    half3 h = normalize(l + s.view);
    return col * (pow(saturate(dot(s.n, h)), 8.0 + 220.0 * s.gloss * s.gloss) * s.spec * (0.4 + 5.0 * s.gloss));
}

half3 MR_Accents(float3 pos, half3 n)
{
    half3 sum = 0;
    int count = (int)_MR_LCount;
    for (int i = 0; i < count; i++)
    {
        float3 d = _MR_LPos[i].xyz - pos;
        float d2 = dot(d, d);
        sum += _MR_LCol[i].rgb * (saturate(dot(n, d * rsqrt(d2 + 1e-4)) * 0.8 + 0.2) * MR_Falloff(d2, _MR_LPos[i].w));
    }
    return sum;
}

half3 MR_Light(MR_Surface s, half moonShadow, half torchVis)
{
    half3 amb = lerp(_MR_AmbGround.rgb, _MR_AmbSky.rgb, s.n.y * 0.5 + 0.5) * s.ao;
    half3 moonL = _MR_MoonDir.xyz;
    half3 moon = _MR_MoonCol.rgb * moonShadow;
    half3 c = s.albedo * (amb + moon * saturate(dot(s.n, moonL))) + MR_Spec(s, moonL, moon);

    float3 td = _MR_Torch.xyz - s.pos;
    float d2 = dot(td, td);
    half3 tl = td * rsqrt(d2 + 1e-4);
    half fall = MR_Falloff(d2, _MR_Torch.w);
    half3 torch = _MR_TorchCol.rgb * fall;
    half aoT = lerp(1, s.ao, 0.45);
    c += (s.albedo * saturate(dot(s.n, tl) * 0.85 + 0.15) + MR_Spec(s, tl, 1)) * torch * torchVis * aoT;
    c += s.albedo * torch * 0.07 * s.ao;     // bounced light: corridors next to the runner are never pitch black
    c += s.albedo * MR_Accents(s.pos, s.n) * aoT;
    return c;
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
    float dist = distance(pos, _WorldSpaceCameraPos);
    return lerp(_MR_Fog.rgb, c, exp2(-_MR_Fog.a * dist * _MR_Fog.a * dist));
}
#endif
