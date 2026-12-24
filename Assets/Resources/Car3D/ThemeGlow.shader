// Toplamali yumusak isik: kose rengi x alfa; uv (-1..1) verilirse disa dogru soner (lamba, krater, kiyi parlamasi).
Shader "SmartDriver/ThemeGlow"
{
    Properties { _Power ("Power", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" "IgnoreProjector"="True" }
        Pass
        {
            Name "GlowForward"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "ThemeCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Power;
            CBUFFER_END
            struct A { float4 p : POSITION; float4 c : COLOR; float4 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            Varyings vert(A v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.p.xyz);
                o.c = float4(FlToLinear(v.c.rgb), v.c.a);
                o.uv = v.uv.xy;
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float r = saturate(1.0 - dot(i.uv, i.uv));
                return float4(i.c.rgb * i.c.a * r * r * _Power, 0.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
