// Gokyuzu kubbesi: zenit -> ufuk renk gecisi, gunes diski ve hale (HDR: parlama efekti alir).
Shader "SmartDriver/FlightSky"
{
    Properties { }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Background" "Queue"="Background" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "FlightCommon.hlsl"

        struct Attributes { float4 positionOS : POSITION; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

        Varyings vert(Attributes v)
        {
            Varyings o;
            float3 ws = TransformObjectToWorld(v.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(ws);
            o.dir = v.positionOS.xyz;
            return o;
        }

        half4 frag(Varyings i) : SV_Target
        {
            float3 d = normalize(i.dir);
            float3 c = FlSkyColor(d);
            float s = saturate(dot(d, _FlSunDir.xyz));
            c += _FlSunCol.rgb * smoothstep(0.99955, 0.99975, s) * 9.0;
            // ufukta pus
            c = lerp(c, _FlFogCol.rgb, saturate(1.0 - abs(d.y) * 7.0) * 0.6 * _FlFogParams.w);
            return half4(FlTonemap(c), 1.0);
        }
        ENDHLSL

        Pass
        {
            Name "SkyForward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "Sky2D"
            Tags { "LightMode"="Universal2D" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
    FallBack Off
}
