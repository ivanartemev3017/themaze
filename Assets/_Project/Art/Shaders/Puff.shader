// Every particle: dust, smoke, flame, embers. Soft procedural blob eroded by noise, lit by the torch.
// Premultiplied output: _Add 0 = smoke that covers, 1 = fire that adds.
Shader "MazeRunner/Puff"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1,1,1,1)
        _Add ("Additive", Range(0, 1)) = 0
        _Lit ("Lit", Range(0, 1)) = 1
        _Erode ("Erode", Range(0, 1)) = 0.7
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "MazeLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Add, _Lit, _Erode;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; half4 col : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float2 nuv : TEXCOORD1; float3 ws : TEXCOORD2; half4 col : COLOR; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.pos.xyz);
                o.cs = TransformWorldToHClip(ws);
                o.uv = v.uv * 2 - 1;
                o.nuv = v.uv * 0.55 + ws.xz * 0.05 + float2(0, -_Time.y * 0.08);
                o.ws = ws;
                float3 td = _MR_Torch.xyz - ws;
                half3 l = _MR_AmbSky.rgb * 1.5 + _MR_MoonCol.rgb * 0.6 + _MR_TorchCol.rgb * MR_Falloff(dot(td, td), _MR_Torch.w) * 0.55 + MR_Accents(ws, normalize(half3(0, 1, 0)));
                o.col = v.col * _Color;
                o.col.rgb *= lerp((half3)1, l, _Lit);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half r = saturate(1 - dot(i.uv, i.uv));
                half n = SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, i.nuv).r;
                half a = smoothstep(0, 1, r * (1.15 - n * _Erode * 0.5) - n * _Erode * 0.45 * (1 - r)) * i.col.a;
                // Melts into floor and walls instead of being cut by them (no depth texture needed: the maze is a grid).
                float cs = _MR_Size.z;
                float2 c = floor(i.ws.xz / cs), f = i.ws.xz - c * cs;
                half4 w = MR_Walls(c) * _MR_Size.w;
                half4 d = saturate((float4(f.x, cs - f.x, f.y, cs - f.y) - MR_HALF_THICK) * 1.7);
                d = max(d, saturate((i.ws.y - w) * 2.0));
                half fade = d.x * d.y * d.z * d.w * saturate(i.ws.y * 2.2 + 0.25);
                a *= lerp(1, fade, _Lit);
                return half4(i.col.rgb * a, a * (1 - _Add));
            }
            ENDHLSL
        }
    }
}
