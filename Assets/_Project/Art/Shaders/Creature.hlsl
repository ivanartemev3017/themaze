#ifndef CREATURE_INCLUDED
#define CREATURE_INCLUDED
#include "MazeLighting.hlsl"
TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor, _Rim, _HairColor;
    half _Freeze, _Rough, _RoughTex, _Metal, _Lift, _Skin, _Shell, _HairLength, _HairScale, _HairThin;
CBUFFER_END
struct Attributes { float4 pos : POSITION; float3 n : NORMAL; float4 tan : TANGENT; float2 uv : TEXCOORD0; };
struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; half3 n : TEXCOORD2; half4 tan : TEXCOORD3; };

Varyings Body(Attributes v, float lift)
{
    Varyings o;
    o.n = TransformObjectToWorldNormal(v.n);
    o.ws = TransformObjectToWorld(v.pos.xyz) + (o.n + float3(0, -0.35, 0) * lift * 6) * lift;
    o.ws.y += MR_ShockAt(o.ws.xz);
    o.cs = TransformWorldToHClip(o.ws);
    o.tan = half4(TransformObjectToWorldDir(v.tan.xyz), v.tan.w);
    o.uv = v.uv;
    return o;
}

half4 Shade(Varyings i, half3 n, half3 gn, half3 albedo, half rough, half ao)
{
    MR_Surface s;
    s.pos = i.ws; s.n = n; s.geoN = gn; s.view = normalize(_WorldSpaceCameraPos - i.ws);
    s.albedo = albedo; s.rough = clamp(rough, 0.08, 1); s.metal = _Metal; s.soft = 3.2;
    s.ao = lerp(0.35, 1, saturate(i.ws.y * 1.3)) * lerp(0.55, 1, saturate(gn.y * 0.5 + 0.7)) * ao;
    // Only walls hide it from the torch; its own shadow is cast on the floor behind it.
    float2 d = i.ws.xz - _MR_Torch.xz;
    float occ = SAMPLE_TEXTURE2D_LOD(_MR_Occ, sampler_MR_Occ, float2(atan2(d.y, d.x) * 0.15915494 + 0.5, 0.5), 0).r;
    half vis = 1 - saturate((length(d) - occ - 0.2) * 3.0);
    half3 c = MR_Light(s, lerp(1, MR_MoonShadow(i.ws), 0.75), vis);
    c += s.albedo * _Lift * (0.55 + 0.45 * n.y);
    half rim = 1 - saturate(dot(n, s.view)); rim *= rim * rim;
    half air = saturate(dot(_MR_AmbSky.rgb, 0.33) * 9);       // the rim is sky light: gone at nightfall
    c += _Rim.rgb * rim * lerp(0.15 + 0.85 * air, 3, _Freeze) * (0.35 + 0.65 * saturate(n.y + 0.5));
    return half4(MR_Air(c, i.ws + float3(0, 1, 0), vis), 1);
}
#endif
