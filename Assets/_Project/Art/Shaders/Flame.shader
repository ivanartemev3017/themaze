// Fire on one card that always faces the lens: tongues torn by two layers of rising noise, coloured by heat.
Shader "MazeRunner/Flame"
{
    Properties
    {
        [HDR] _Color ("Tint", Color) = (1, 0.62, 0.3, 1)
        _Burn ("Burn", Range(0, 1)) = 1
        _Lean ("Lean (world xz)", Vector) = (0, 0, 0, 0)
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "MazeLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float4 _Lean; half _Burn; float _Seed;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                // pos.x = -0.5..0.5 across, pos.y = 0..1 up; width and height come from the object's scale.
                float3 root = TransformObjectToWorld(float3(0, 0, 0));
                float sx = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x)), sy = length(float3(UNITY_MATRIX_M[0].y, UNITY_MATRIX_M[1].y, UNITY_MATRIX_M[2].y));
                float3 right = normalize(UNITY_MATRIX_V[0].xyz), eye = normalize(UNITY_MATRIX_V[2].xyz);
                // Seen from above fire is still a tongue, not a dot: it leans up the screen a little.
                float3 up = normalize(float3(0, 1, 0) + normalize(UNITY_MATRIX_V[1].xyz) * 0.55 * saturate(eye.y));
                float3 ws = root + right * v.pos.x * sx + (up * (v.pos.y - 0.12) * sy + float3(_Lean.x, 0, _Lean.y) * v.pos.y * v.pos.y * sy) * lerp(0.35, 1, _Burn);
                o.cs = TransformWorldToHClip(ws + eye * 0.12); o.uv = float2(v.pos.x * 2, v.pos.y);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y + _Seed; float2 p = float2(i.uv.x, i.uv.y);
                half n1 = SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, float2(p.x * 0.22 + _Seed, p.y * 0.20 - t * 0.55)).r;
                half n2 = SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, float2(p.x * 0.55 - t * 0.07, p.y * 0.42 - t * 1.05)).g;
                half n = n1 * 0.62 + n2 * 0.38;
                p.x += (n1 - 0.5) * 1.35 * p.y + (n2 - 0.5) * 0.7 * p.y;                 // the higher, the wilder
                half w = 0.52 * pow(saturate(p.y * 5.0 + 0.12), 0.5) * pow(saturate(1.04 - p.y), 0.85) + 0.02;
                half body = 1 - abs(p.x) / w;
                half heat = saturate(body * 1.25 + (n - 0.55) * 3.6 * (0.18 + p.y) - p.y * 0.62 + 0.10) * smoothstep(1.0, 0.72, i.uv.y) * smoothstep(1.0, 0.8, abs(i.uv.x));
                heat *= _Burn;
                half3 c = _Color.rgb * half3(1.0, 0.50, 0.16) * smoothstep(0.02, 0.45, heat) * 1.25;
                c += half3(1.0, 0.72, 0.30) * smoothstep(0.38, 0.85, heat) * 1.1 + half3(1.0, 0.95, 0.75) * smoothstep(0.78, 1.0, heat) * 1.0;
                c += half3(0.10, 0.22, 0.75) * smoothstep(0.22, 0.02, p.y) * smoothstep(0.0, 0.5, body) * 0.35 * _Burn;   // blue at the wick
                return half4(c, saturate(heat * 0.9));
            }
            ENDHLSL
        }
    }
}
