// Ucagin yere dusen golgesi: modeli gunes yonunde zemin duzlemine izdusurur, stencil ile tek kat karartir.
Shader "SmartDriver/FlightShadow"
{
    Properties
    {
        _ShadowY ("Ground Y", Float) = 0
        _Alpha ("Alpha", Float) = 0.4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Name "FlightShadow"
            Tags { "LightMode"="Universal2D" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            Offset -4, -10
            Stencil
            {
                Ref 64
                ReadMask 64
                WriteMask 64
                Comp NotEqual
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "FlightCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _ShadowY;
                float _Alpha;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 L = _FlSunDir.xyz;
                float t = (ws.y - _ShadowY) / max(L.y, 0.15);
                ws -= L * t;
                ws.y = _ShadowY + 0.04;
                o.positionCS = TransformWorldToHClip(ws);
                o.posWS = ws;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return half4(0.02, 0.03, 0.06, _Alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
