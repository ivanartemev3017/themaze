// Bristles of the spider: the same skin drawn a few times, each a little further out, only where a hair passes through.
Shader "MazeRunner/Hair"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        [HDR] _Rim ("Rim", Color) = (0.2, 0.3, 0.5, 1)
        _HairColor ("Hair", Color) = (0.2, 0.16, 0.13, 1)
        _Freeze ("Freeze", Range(0, 1)) = 0
        _Rough ("Roughness", Range(0, 1)) = 0.6
        _RoughTex ("-", Float) = 0
        _Metal ("-", Float) = 0
        _Lift ("Fill light", Range(0, 1)) = 0
        _Skin ("-", Float) = 0
        _Shell ("Shell 0..1", Range(0, 1)) = 0.5
        _HairLength ("Length, metres", Range(0, 0.2)) = 0.05
        _HairScale ("Hairs per picture", Float) = 90
        _HairThin ("Thinness", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest+1" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Creature.hlsl"
            Varyings vert(Attributes v) { return Body(v, _Shell * _HairLength); }
            half4 frag(Varyings i) : SV_Target
            {
                float2 g = i.uv * _HairScale, id = floor(g), f = frac(g) - 0.5;
                float2 r = frac(sin(float2(dot(id, float2(127.1, 311.7)), dot(id, float2(269.5, 183.3)))) * 43758.5453);
                half tall = 0.35 + 0.65 * r.y;                                       // every hair has its own length
                half thick = (1 - _Shell / tall) * (0.42 - 0.26 * _HairThin);
                clip(thick - length(f + (r - 0.5) * 0.45) );
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half3 gn = normalize(i.n);
                half3 n = normalize(gn + (i.tan.xyz * (r.x - 0.5) + cross(gn, i.tan.xyz) * (r.y - 0.5)) * 1.1);
                half3 albedo = lerp(lerp(_HairColor.rgb, tex * _BaseColor.rgb, 0.25) * (0.45 + 0.9 * _Shell), half3(0.6, 0.85, 1), _Freeze * 0.8);
                return Shade(i, n, gn, albedo, _Rough, 0.4 + 0.6 * _Shell);
            }
            ENDHLSL
        }
    }
}
