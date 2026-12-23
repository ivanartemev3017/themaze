// Walls, rubble, pipes, floor and ground of the maze. See MazeLighting.hlsl for how it is lit.
// Two scanned materials live in one: the stone itself and what has settled on it (moss, sand, copper).
// *_Color = albedo + height, *_Surf = normal xy, roughness, AO (Tools/pack_textures.py).
Shader "MazeRunner/Stone"
{
    Properties
    {
        _BaseMap ("Albedo + height", 2D) = "white" {}
        _SurfMap ("Normal xy, roughness, AO", 2D) = "gray" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Sat ("Saturation", Range(0, 1.5)) = 1
        _CapSat ("Growth saturation", Range(0, 1.5)) = 1
        _CapMap ("Growth albedo + height", 2D) = "white" {}
        _CapSurf ("Growth surface", 2D) = "gray" {}
        _CapColor ("Growth tint", Color) = (1,1,1,1)
        _CapScale ("Growth repeats", Float) = 1.3
        _CapTop ("Growth on tops", Range(0, 2)) = 1
        _CapCreep ("Growth creeping down", Range(0, 2)) = 0.6
        _CapFoot ("Growth at the foot", Range(0, 2)) = 0
        _BumpScale ("Bump", Range(0, 3)) = 1
        _Rough ("Roughness scale", Range(0, 2)) = 1
        _Metal ("Metal", Range(0, 1)) = 0
        _CapMetal ("Growth is metal", Range(0, 1)) = 0
        _Depth ("Parallax depth", Range(0, 0.1)) = 0
        _Wet ("Puddles", Range(0, 1)) = 0
        _Damp ("Damp walls", Range(0, 1)) = 0
        _Grime ("Grime", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "MazeLighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_SurfMap); TEXTURE2D(_CapMap); TEXTURE2D(_CapSurf);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _CapColor;
                float _CapScale;
                half _CapTop, _CapCreep, _CapFoot, _BumpScale, _Rough, _Metal, _CapMetal, _Depth, _Wet, _Damp, _Grime, _Sat, _CapSat;
            CBUFFER_END

            // col.r = trim painted by the sculptor (iron rails), col.g = baked occlusion
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; float4 tan : TANGENT; float2 uv : TEXCOORD0; float3 pivot : TEXCOORD1; half4 col : COLOR; };
            struct Varyings
            {
                float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1;
                half3 n : TEXCOORD2; half4 tan : TEXCOORD3; float2 low : TEXCOORD4; half2 col : TEXCOORD5;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.pos.xyz);
                float3 n = TransformObjectToWorldNormal(v.n);
                // pivot.z = 1: part of a wall block that moves as one piece; 0: ground that bends per vertex.
                float2 pv = v.pivot.z > 0.5 ? TransformObjectToWorld(float3(v.pivot.x, 0, v.pivot.y)).xz : ws.xz;
                if (v.pivot.z > 0.5) ws.y = ws.y > 0 ? ws.y * MR_RiseAt(pv) : ws.y;
                float shock = MR_ShockAt(pv);
                ws.y += shock;
                if (v.pivot.z < 0.5 && _MR_Shock.w > 0.001)
                {
                    float2 r = pv - _MR_Shock.xy; float d = length(r) + 1e-3;
                    n = normalize(n + float3(r.x, 0, r.y) / d * shock * (d - _MR_Shock.z) * 1.6);
                }
                o.ws = ws; o.cs = TransformWorldToHClip(ws); o.n = n;
                o.tan = half4(TransformObjectToWorldDir(v.tan.xyz), v.tan.w);
                o.uv = v.uv; o.low = float2(shock, v.pivot.z); o.col = v.col.rg;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 gn = normalize(i.n);
                half isFloor = 1 - step(0.5, i.low.y);
                half3 bt = cross(gn, i.tan.xyz) * i.tan.w;
                half3 view = normalize(_WorldSpaceCameraPos - i.ws);

                // Cobbles stand out of the ground: the picture slides under the eye by its own height map.
                float2 uv = i.uv;
                if (_Depth * _MR_Detail > 0.001)
                {
                    float2 dir = float2(dot(view, i.tan.xyz), dot(view, bt)) / (dot(view, gn) + 0.35) * _Depth;
                    uv += dir * (SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - 0.75);
                    uv += dir * (SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - 0.75) * 0.5;
                }

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                half4 surf = SAMPLE_TEXTURE2D(_SurfMap, sampler_BaseMap, uv);
                half4 big = SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, (i.ws.xz + i.ws.y * 0.7) * 0.07);
                half patch = SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, i.uv * 0.61 + i.ws.xz * 0.013).r;
                half h = saturate(i.ws.y / _MR_Size.w);

                half3 albedo = lerp((half3)dot(tex.rgb, half3(0.3, 0.59, 0.11)), tex.rgb, _Sat) * _BaseColor.rgb;
                half2 nxy = (surf.rg * 2 - 1) * _BumpScale;
                half rough = saturate(surf.b * _Rough), ao = surf.a, metal = _Metal;

                // Growth: thick on tops, creeping down from the edge and up from the ground, always into the joints first.
                half up = smoothstep(0.30, 0.80, gn.y);
                half want = i.col.x * 2.5 + (1 - isFloor) * (up * _CapTop + (1 - up) * (_CapCreep * smoothstep(0.55, 1.0, h) + _CapFoot * smoothstep(0.42, 0.0, h))) + isFloor * _CapTop * smoothstep(0.52, 0.85, big.r);
                half k = saturate((want * (0.45 + 1.1 * patch) - (tex.a * 0.55 + 0.28)) * 5.0 * step(0.01, want));
                if (k > 0.004)
                {
                    float2 cuv = i.uv * _CapScale;
                    half4 cap = SAMPLE_TEXTURE2D(_CapMap, sampler_BaseMap, cuv), cs = SAMPLE_TEXTURE2D(_CapSurf, sampler_BaseMap, cuv);
                    k = saturate(k * (0.55 + 0.9 * cap.a));
                    albedo = lerp(albedo, lerp((half3)dot(cap.rgb, half3(0.3, 0.59, 0.11)), cap.rgb, _CapSat) * _CapColor.rgb * (0.7 + 0.6 * patch), k);
                    nxy = lerp(nxy, (cs.rg * 2 - 1) * 1.2, k);
                    rough = lerp(rough, cs.b, k); ao = lerp(ao, cs.a, k); metal = lerp(metal, _CapMetal, k);
                }

                albedo *= lerp(1.0, 0.60 + 0.80 * big.r, _Grime);
                half wall = 1 - saturate(gn.y * 1.4);
                albedo *= lerp(1, lerp(0.62, 1.06, smoothstep(0.0, 0.5, h)), wall);     // dirt thrown up from the ground

                // Water: soaks the stone, fills the joints, then stands in puddles with rings on them.
                half damp = _Damp * saturate(big.g * 1.6 - 0.35 + wall * (0.5 - h) * 0.8);
                half puddle = _Wet * isFloor * smoothstep(0.46, 0.60, big.g + (0.5 - tex.a) * 0.22);
                half soak = saturate(max(damp, _Wet * isFloor * smoothstep(0.30, 0.55, big.g)));
                albedo *= 1 - soak * 0.42;
                rough = lerp(rough, rough * 0.42, soak);
                if (puddle > 0.01)
                {
                    float2 rp = i.ws.xz * 0.9; float t = _Time.y * 0.05;
                    half2 wave = SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, rp + t).rg + SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, rp * 1.7 - t * 1.3).gr - 1;
                    nxy = lerp(nxy, wave * 0.05, puddle * 0.94);
                    rough = lerp(rough, 0.07, puddle); ao = lerp(ao, 1, puddle); albedo *= 1 - puddle * 0.55; metal *= 1 - puddle;
                }

                MR_Surface s;
                half nz = sqrt(saturate(1 - dot(nxy, nxy) * 0.6));
                s.n = normalize(nxy.x * i.tan.xyz + nxy.y * bt + max(nz, 0.25) * gn);
                s.pos = i.ws; s.geoN = gn; s.view = view; s.albedo = albedo; s.metal = metal; s.soft = 0;
                s.rough = clamp(rough, 0.06, 1);
                half baked = lerp(i.col.y, 1, isFloor);
                half room = isFloor > 0.5 ? MR_FloorAO(i.ws.xz) : lerp(1, lerp(0.34, 1, smoothstep(0, 0.5, h)), wall);
                s.ao = room * baked * ao * MR_BodyAO(i.ws, gn);

                half vis = MR_TorchVisibility(i.ws, gn * (1 - isFloor));
                half moon = MR_MoonShadow(i.ws + gn * 0.05);
                float3 at = i.ws + gn * 0.03, tl = _MR_Torch.xyz - at; float td = length(tl);
                moon *= MR_RunnerShadow(at, _MR_MoonDir.xyz, 5, 6);
                if (td < 6) vis *= lerp(1, MR_RunnerShadow(at, tl / td, 3.2, td), 0.8 * saturate((6 - td) * 0.5));
                return half4(MR_Air(MR_Light(s, moon, vis), i.ws, vis), 1);
            }
            ENDHLSL
        }
    }
}
