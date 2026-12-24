// Oyuncunun arabasinin altindaki yumusak isik: kutunun cevresinde disa dogru sonen hafif bir hale.
// Yerel xz = arabanin merkezine gore metre. Kasitli olarak soluktur, goz yormaz.
Shader "SmartDriver/CarMarker"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.93, 0.72, 1)
        _Half ("Half Size (xy), Radius (z), Spread (w)", Vector) = (0.9, 2.1, 0.7, 0.9)
        _Alpha ("Alpha", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" "IgnoreProjector"="True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float4 _Half;
            float _Alpha;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; };

        Varyings vert(Attributes v)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
            o.p = v.positionOS.xz;
            return o;
        }

        half4 frag(Varyings i) : SV_Target
        {
            float2 q = abs(i.p) - _Half.xy + _Half.z;
            float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - _Half.z;   // yuvarlak koseli kutuya uzaklik
            float k = saturate(1.0 - max(d, 0.0) / _Half.w);
            return half4(_Color.rgb, saturate(k * k * _Alpha * _Color.a));
        }
        ENDHLSL

        Pass
        {
            Name "MarkerForward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "Marker2D"
            Tags { "LightMode"="Universal2D" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
    FallBack Off
}
