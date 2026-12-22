// The spider: invisible in the dark except for a cold rim, until the torch finds it.
Shader "MazeRunner/Creature"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        [HDR] _Rim ("Rim", Color) = (0.2, 0.3, 0.5, 1)
        _Freeze ("Freeze", Range(0, 1)) = 0
        _Gloss ("Gloss", Range(0, 1)) = 0.55
        _Spec ("Specular", Range(0, 1)) = 0.4
        _Lift ("Fill light", Range(0, 1)) = 0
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
            #include "MazeLighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _Rim;
                half _Freeze, _Gloss, _Spec, _Lift;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; float4 tan : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; half3 n : TEXCOORD2; half4 tan : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(v.pos.xyz);
                o.ws.y += MR_ShockAt(o.ws.xz);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.n);
                o.tan = half4(TransformObjectToWorldDir(v.tan.xyz), v.tan.w);
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), 1);
                half3 gn = normalize(i.n);
                half3 n = normalize(tn.x * i.tan.xyz + tn.y * cross(gn, i.tan.xyz) * i.tan.w + tn.z * gn);
                MR_Surface s;
                s.pos = i.ws; s.n = n; s.geoN = gn; s.view = normalize(_WorldSpaceCameraPos - i.ws);
                s.albedo = lerp(tex * _BaseColor.rgb, half3(0.45, 0.7, 0.95), _Freeze * 0.8);
                s.gloss = lerp(_Gloss, 0.9, _Freeze); s.spec = lerp(_Spec, 0.9, _Freeze);
                s.ao = lerp(0.35, 1, saturate(i.ws.y * 1.3));
                // Only walls hide it from the torch; its own shadow is cast on the floor behind it.
                float2 d = i.ws.xz - _MR_Torch.xz;
                float occ = SAMPLE_TEXTURE2D_LOD(_MR_Occ, sampler_MR_Occ, float2(atan2(d.y, d.x) * 0.15915494 + 0.5, 0.5), 0).r;
                half vis = 1 - saturate((length(d) - occ - 0.2) * 3.0);
                half3 c = MR_Light(s, lerp(1, MR_MoonShadow(i.ws), 0.75), vis);
                c += s.albedo * _Lift * (0.55 + 0.45 * n.y);
                half rim = pow(1 - saturate(dot(n, s.view)), 3.0);
                half air = saturate(dot(_MR_AmbSky.rgb, 0.33) * 9);       // the rim is sky light: gone at nightfall
                c += _Rim.rgb * rim * lerp(0.15 + 0.85 * air, 3, _Freeze);
                return half4(MR_Air(c, i.ws + float3(0, 1, 0), vis), 1);
            }
            ENDHLSL
        }
    }
}
