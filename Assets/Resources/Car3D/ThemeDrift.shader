// Havada suzulen parcaciklar (kar, kor, kul, duman): hareket tamamen kose golgelendiricisinde, islemciye yuk olmaz.
// POSITION = kutu icindeki rastgele yer (0..1), TEXCOORD0 = (kose x, kose y, boyut carpani, faz).
Shader "SmartDriver/ThemeDrift"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Min ("Box Min", Vector) = (0,0,0,0)
        _Box ("Box Size", Vector) = (1,1,1,0)
        _Vel ("Velocity (xyz), Sway (w)", Vector) = (0,-1,0,0.3)
        _Size ("Size (x), Grow (y), Twinkle (z), Hardness (w)", Vector) = (0.1,0,0,1)
        _Src ("Src", Float) = 5
        _Dst ("Dst", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" "IgnoreProjector"="True" }
        Pass
        {
            Name "DriftForward"
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "ThemeCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _Min, _Box, _Vel, _Size;
                float _Src, _Dst;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float a : TEXCOORD1; };
            Varyings vert(float4 p : POSITION, float4 uv : TEXCOORD0)
            {
                Varyings o;
                float t = _Time.y;
                float3 u = frac(p.xyz + _Vel.xyz * t * (0.75 + 0.5 * uv.w) / _Box.xyz);
                float3 w = _Min.xyz + u * _Box.xyz;
                w.x += sin(t * (0.6 + uv.w) + uv.w * 40.0) * _Vel.w;
                w.z += cos(t * (0.5 + uv.w * 0.8) + uv.w * 23.0) * _Vel.w;
                float life = _Vel.y < 0.0 ? 1.0 - u.y : u.y;
                float size = _Size.x * uv.z * (1.0 + _Size.y * life);
                w += (UNITY_MATRIX_V[0].xyz * uv.x + UNITY_MATRIX_V[1].xyz * uv.y) * size;
                o.positionCS = TransformWorldToHClip(w);
                o.uv = uv.xy;
                o.a = smoothstep(0.0, 0.14, life) * (1.0 - smoothstep(0.55, 1.0, life)) * lerp(1.0, 0.5 + 0.5 * sin(t * 6.0 * (0.6 + uv.w) + uv.w * 60.0), _Size.z);
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float r = saturate(1.0 - dot(i.uv, i.uv));
                float a = saturate(r * r * _Size.w) * i.a * _Color.a;
                return float4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
