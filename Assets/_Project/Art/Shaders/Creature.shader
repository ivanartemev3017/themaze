// The spider and the runner: invisible in the dark except for a cold rim, until the torch finds them.
Shader "MazeRunner/Creature"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        [HDR] _Rim ("Rim", Color) = (0.2, 0.3, 0.5, 1)
        _Freeze ("Freeze", Range(0, 1)) = 0
        _Rough ("Roughness", Range(0, 1)) = 0.5
        _RoughTex ("Roughness from the picture", Range(0, 1)) = 0.3
        _Metal ("Metal", Range(0, 1)) = 0
        _Lift ("Fill light", Range(0, 1)) = 0
        _Skin ("Pores", Range(0, 2)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+1" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Creature.hlsl"
            Varyings vert(Attributes v) { return Body(v, 0); }
            half4 frag(Varyings i) : SV_Target
            {
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), 1.3);
                half pores = 0;
                if (_Skin > 0)
                {
                    // Chitin is never smooth: fine pits, larger dents.
                    half2 a = SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, i.uv * 9).rg - 0.5, b = SAMPLE_TEXTURE2D(_MR_Noise, sampler_MR_Noise, i.uv * 31).rg - 0.5;
                    tn.xy += (a * 0.7 + b * 0.8) * _Skin; pores = a.x + b.y;
                }
                half3 gn = normalize(i.n);
                half3 n = normalize(tn.x * i.tan.xyz + tn.y * cross(gn, i.tan.xyz) * i.tan.w + tn.z * gn);
                half3 albedo = lerp(tex * _BaseColor.rgb * (1 + pores * 0.5 * _Skin), half3(0.45, 0.7, 0.95), _Freeze * 0.8);
                half rough = saturate(_Rough + (0.5 - dot(tex, half3(0.3, 0.6, 0.1))) * _RoughTex + pores * 0.25 * _Skin);
                return Shade(i, n, gn, albedo, lerp(rough, 0.12, _Freeze), 1);
            }
            ENDHLSL
        }
    }
}
