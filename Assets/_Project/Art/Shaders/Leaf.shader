// Ivy: scanned leaves cut out by alpha, bent by the light that shines through them, swaying and jolting with the maze.
// uv = place in the leaf atlas, uv2.xy = block pivot, uv2.z = how far the vertex may swing, color = tint + occlusion.
// Without a picture (gravel in the air) it is plain coloured stone.
Shader "MazeRunner/Leaf"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _BaseMap ("Leaves", 2D) = "white" {}
        _Cut ("Alpha cut", Range(0, 1)) = 0
        _Through ("Light through the leaf", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "MazeLighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Cut, _Through;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; half4 col : COLOR; float2 uv : TEXCOORD0; float3 pivot : TEXCOORD1; };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; half4 col : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.pos.xyz);
                float shock = 0;
                if (_Cut > 0)
                {
                    float2 pv = TransformObjectToWorld(float3(v.pivot.x, 0, v.pivot.y)).xz;
                    shock = MR_ShockAt(pv);
                    ws.y = (ws.y > 0 ? ws.y * MR_RiseAt(pv) : ws.y) + shock;
                    float ph = _Time.y * 1.7 + dot(v.pos.xyz, float3(2.3, 1.1, 1.9));
                    ws.xz += v.pivot.z * (float2(sin(ph), cos(ph * 0.83)) * 0.045 + shock * 0.5 * float2(sin(_Time.y * 34 + ph), cos(_Time.y * 29 + ph)));
                }
                o.ws = ws; o.cs = TransformWorldToHClip(ws); o.n = TransformObjectToWorldNormal(v.n); o.col = v.col * _Tint; o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i, half face : VFACE) : SV_Target
            {
                half4 tex = half4(1, 1, 1, 1);
                if (_Cut > 0)
                {
                    tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                    // One pixel of soft edge for MSAA instead of a saw.
                    tex.a = saturate((tex.a - _Cut) / max(fwidth(tex.a), 0.0001) + 0.5);
                    clip(tex.a - 0.01);
                }
                MR_Surface s;
                s.pos = i.ws; s.n = normalize(i.n); s.geoN = s.n; s.view = normalize(_WorldSpaceCameraPos - i.ws);
                s.albedo = i.col.rgb * tex.rgb; s.rough = lerp(0.8, 0.42, step(0.01, _Cut)); s.metal = 0; s.soft = 1.5; s.ao = _Cut > 0 ? i.col.a : 1;
                half vis = MR_TorchVisibility(i.ws, s.n);
                half moon = MR_MoonShadow(i.ws + s.n * 0.1);
                half3 c = MR_Light(s, moon, vis);
                if (_Through > 0)
                {
                    float3 td = _MR_Torch.xyz - i.ws; float d2 = dot(td, td);
                    half back = saturate(-dot(s.n, td * rsqrt(d2 + 1e-4)));
                    c += s.albedo * half3(1.1, 1.25, 0.5) * _MR_TorchCol.rgb * (MR_Falloff(d2 + 1.5, _MR_Torch.w) * back * vis * _Through);
                    c += s.albedo * half3(0.8, 1.2, 0.6) * _MR_MoonCol.rgb * (saturate(-dot(s.n, _MR_MoonDir.xyz)) * moon * _Through);
                }
                return half4(MR_Air(c, i.ws, vis), tex.a);
            }
            ENDHLSL
        }
    }
}
