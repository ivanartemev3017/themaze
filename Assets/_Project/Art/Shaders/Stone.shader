// Walls, wall tops, floor and ground of the maze. See MazeLighting.hlsl for how it is lit.
Shader "MazeRunner/Stone"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _BumpScale ("Bump", Range(0, 2)) = 1
        _Gloss ("Gloss", Range(0, 1)) = 0.3
        _Spec ("Specular", Range(0, 1)) = 0.2
        _Wet ("Puddles", Range(0, 1)) = 0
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
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale, _Gloss, _Spec, _Wet, _Grime;
            CBUFFER_END

            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; float4 tan : TANGENT; float2 uv : TEXCOORD0; float3 pivot : TEXCOORD1; };
            struct Varyings
            {
                float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1;
                half3 n : TEXCOORD2; half4 tan : TEXCOORD3; float baseY : TEXCOORD4;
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
                o.uv = v.uv; o.baseY = shock;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                half4 big = SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, (i.ws.xz + i.ws.y * 0.7) * 0.07);
                half3 gn = normalize(i.n);
                half isFloor = step(0.7, gn.y) * step(i.ws.y - i.baseY, 0.3);

                half puddle = _Wet * isFloor * smoothstep(0.50, 0.62, big.g);
                tn = lerp(tn, half3(0, 0, 1), puddle * 0.92);
                half3 bt = cross(gn, i.tan.xyz) * i.tan.w;
                half3 n = normalize(tn.x * i.tan.xyz + tn.y * bt + tn.z * gn);

                MR_Surface s;
                s.pos = i.ws; s.geoN = gn; s.n = n;
                s.view = normalize(_WorldSpaceCameraPos - i.ws);
                s.albedo = tex.rgb * _BaseColor.rgb * lerp(1.0, 0.62 + 0.76 * big.r, _Grime);
                half h = saturate(i.ws.y / _MR_Size.w);
                half wall = 1 - saturate(gn.y * 1.4);
                s.albedo *= lerp(1, lerp(0.55, 1.08, smoothstep(0.0, 0.55, h)), wall);   // damp, dirty base of walls
                s.ao = isFloor > 0.5 ? MR_FloorAO(i.ws.xz) : lerp(1, lerp(0.32, 1, smoothstep(0, 0.5, h)), wall);
                half lum = dot(tex.rgb, half3(0.3, 0.6, 0.1));
                s.gloss = lerp(_Gloss, 0.93, puddle);
                s.spec = lerp(_Spec * (0.4 + 1.2 * lum), 0.85, puddle);
                s.albedo *= 1 - puddle * 0.62;

                half vis = MR_TorchVisibility(i.ws, gn * (1 - isFloor));
                half3 c = MR_Light(s, MR_MoonShadow(i.ws + gn * 0.05), vis);
                return half4(MR_Air(c, i.ws, vis), 1);
            }
            ENDHLSL
        }
    }
}
