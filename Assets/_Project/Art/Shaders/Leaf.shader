// Ivy and other merged decoration: vertex colours, no textures, sways in the wind and jolts with the maze.
// uv.x = how far the vertex may swing, uv.y = phase.
Shader "MazeRunner/Leaf"
{
    Properties { _Tint ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "MazeLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; half4 col : COLOR; float2 uv : TEXCOORD0; float3 pivot : TEXCOORD1; };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half4 col : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.pos.xyz);
                float2 pv = TransformObjectToWorld(float3(v.pivot.x, 0, v.pivot.y)).xz;
                float shock = MR_ShockAt(pv);
                ws.y = (ws.y > 0 ? ws.y * MR_RiseAt(pv) : ws.y) + shock;
                float ph = _Time.y * 1.7 + v.uv.y * 6.28;
                ws.xz += v.uv.x * (float2(sin(ph), cos(ph * 0.83)) * 0.045 + shock * 0.5 * float2(sin(_Time.y * 34 + v.uv.y * 40), cos(_Time.y * 29)));
                o.ws = ws; o.cs = TransformWorldToHClip(ws); o.n = TransformObjectToWorldNormal(v.n); o.col = v.col * _Tint;
                return o;
            }
            half4 frag(Varyings i, half face : VFACE) : SV_Target
            {
                MR_Surface s;
                s.pos = i.ws; s.n = normalize(i.n); s.geoN = s.n; s.view = normalize(_WorldSpaceCameraPos - i.ws);
                s.albedo = i.col.rgb; s.gloss = 0.35; s.spec = 0.12; s.ao = i.col.a;
                half vis = MR_TorchVisibility(i.ws, s.n);
                return half4(MR_Air(MR_Light(s, MR_MoonShadow(i.ws + s.n * 0.1), vis), i.ws, vis), 1);
            }
            ENDHLSL
        }
    }
}
