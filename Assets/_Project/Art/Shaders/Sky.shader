// What hangs over the maze when the camera is down between the walls: torn clouds, a moon behind them, haze at the horizon.
Shader "MazeRunner/Sky"
{
    Properties { _Cloud ("Cloud cover", Range(0, 1)) = 0.6 }
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "MazeLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Cloud;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; };
            struct Varyings { float4 cs : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o; o.dir = v.pos.xyz;
                o.cs = TransformWorldToHClip(_WorldSpaceCameraPos + v.pos.xyz * 90);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir); half3 fog = _MR_Fog.rgb;
                float2 p = d.xz / (max(d.y, 0.0) + 0.16); float t = _Time.y;
                half a = SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, p * 0.052 + t * 0.0016).r;
                half b = SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, p * 0.13 - t * float2(0.0021, 0.0012)).g;
                half e = SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, p * 0.36 + t * 0.003).r;
                half cloud = smoothstep(0.62 - 0.5 * _Cloud, 1.05 - 0.4 * _Cloud, a * 0.55 + b * 0.33 + e * 0.18);
                half m = saturate(dot(d, normalize(_MR_MoonDir.xyz))); half halo = pow(m, 9), disc = smoothstep(0.9982, 0.9988, m);
                half3 moon = _MR_MoonCol.rgb * 2.2;
                half3 c = _MR_AmbSky.rgb * 0.22 + moon * halo * 0.22;
                c = lerp(c, _MR_AmbSky.rgb * (0.10 + 1.5 * b * b * e) + moon * halo * (0.25 + 0.95 * (1 - a)), cloud);
                c += moon * disc * (1 - cloud * 0.85) * 5;
                half up = smoothstep(-0.02, 0.42, d.y);
                return half4(lerp(fog, c, up) + MR_Haze(d, 60), 1);
            }
            ENDHLSL
        }
    }
}
