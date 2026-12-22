// Pickups: glowing crystal without textures. Bright edges, faceted sparkle, and a tint that always reads from above.
Shader "MazeRunner/Gem"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.4, 0.9, 1, 1)
        _Glow ("Core glow", Range(0, 2)) = 0.45
        _Metal ("Metal", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+2" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "MazeLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Glow, _Metal;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float3 n : NORMAL; };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(v.pos.xyz);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.n);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.n), view = normalize(_WorldSpaceCameraPos - i.ws);
                half nv = abs(dot(n, view));
                half rim = pow(1 - nv, 2.0);
                // Two fake studio lights turn with the facets: that is the sparkle.
                half s1 = pow(saturate(dot(n, normalize(half3(0.5, 0.8, -0.3) + view))), 24);
                half s2 = pow(saturate(dot(n, normalize(half3(-0.7, 0.4, 0.2) + view))), 12);
                half up = n.y * 0.5 + 0.5;
                half3 c = _Color.rgb * (_Glow * (0.45 + 0.9 * up) + rim * lerp(1.5, 0.5, _Metal));
                c += lerp(half3(1, 1, 1), _Color.rgb * 1.6, _Metal) * (s1 * 1.6 + s2 * 0.5);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
