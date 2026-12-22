// The spider's shadow on a wall: its own skinned mesh, flattened onto the wall plane as seen from a low light.
// The legs in the shadow are the real legs. Only drawn where a wall actually stands right now.
Shader "MazeRunner/WallShadow"
{
    Properties
    {
        _LightAt ("Light position", Vector) = (0, 1, 0, 0)
        _WallAt ("Point on the wall", Vector) = (0, 0, 0, 0)
        _WallN ("Wall normal (towards the corridor)", Vector) = (0, 0, -1, 0)
        _Side ("Wall channel (W E S N)", Vector) = (0, 0, 0, 1)
        _Strength ("Strength", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+5" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            Cull Off
            Offset -1, -1
            Stencil { Ref 1 Comp NotEqual Pass Replace }   // overlapping legs darken the wall once
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "MazeLighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _LightAt, _WallAt, _WallN, _Side;
                float _Strength;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float ok : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.pos.xyz);
                float3 d = ws - _LightAt.xyz;
                float away = dot(_LightAt.xyz - _WallAt.xyz, _WallN.xyz);
                float speed = -dot(d, _WallN.xyz);
                o.ok = (speed > 0.12 && away > 0.2) ? 1 : 0;
                float3 p = _LightAt.xyz + d * (away / max(speed, 0.12)) + _WallN.xyz * 0.03;
                o.ws = p;
                o.cs = TransformWorldToHClip(p);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 cell = floor((i.ws.xz + _WallN.xz * 0.8) / _MR_Size.z);
                float top = dot(MR_Walls(cell), (half4)_Side) * _MR_Size.w;
                float a = _Strength;
                clip(min(i.ok - 0.99, min(top - i.ws.y, i.ws.y)));
                a *= 1 - 0.22 * saturate(i.ws.y / _MR_Size.w);      // dissolves towards the top
                return half4(lerp(half3(1, 1, 1), half3(0.05, 0.015, 0.025), a), 1);
            }
            ENDHLSL
        }
    }
}
