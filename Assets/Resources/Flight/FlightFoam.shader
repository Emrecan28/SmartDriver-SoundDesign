// Tekne izi / kopuk: kose alfa = yogunluk, dalga dokusu ile kirik kenarli beyaz kopuk.
Shader "SmartDriver/FlightFoam"
{
    Properties { }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-50" "IgnoreProjector"="True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "FlightCommon.hlsl"

        struct Attributes { float4 positionOS : POSITION; float4 uv : TEXCOORD0; float4 color : COLOR; };
        struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float a : TEXCOORD2; float sc : TEXCOORD3; };

        Varyings vert(Attributes v)
        {
            Varyings o;
            float3 ws = TransformObjectToWorld(v.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(ws);
            o.uv = v.uv;
            o.posWS = ws;
            o.a = v.color.a;
            o.sc = v.color.r;                       // tekne boyu / 80 (kopuk desen olcegi); eski izlerde 1
            return o;
        }

        half4 frag(Varyings i) : SV_Target
        {
            float t = _Time.y;
            float2 p = i.posWS.xz;
            float x = i.uv.x;                       // serit boyunca 0..1 (enine)
            float age = i.uv.z;                     // saniye
            float S = lerp(0.8, 3.2, saturate(i.sc));     // buyuk gemide kopuk lekeleri de buyuk
            float nA = SAMPLE_TEXTURE2D(_FlDetail, sampler_FlDetail, p / (2.6 * S) + float2(t * 0.015, 0.0)).g;
            float nB = SAMPLE_TEXTURE2D(_FlDetail, sampler_FlDetail, p / (0.85 * S)).r;
            float nC = SAMPLE_TEXTURE2D(_FlWaterN, sampler_FlWaterN, p / (9.0 * S) + float2(t * 0.01, -t * 0.006)).b;
            float young = saturate(1.0 - age / 4.0);
            // pervane akisi: ortada calkalanan beyaz kopuk (zamanla genisler, dagilir)
            float cw = lerp(0.1, 0.32, saturate(age / 7.0));
            float core = exp(-pow((x - 0.5) / cw, 2.0));
            float noise = nA * 0.6 + nB * 0.4;
            float churn = core * saturate((noise - 0.42 + young * 0.45) * 2.6);
            // Kelvin kollari: kenarlarda ince, kirik beyaz cizgiler
            float ex = min(x, 1.0 - x);
            float arms = exp(-pow((ex - 0.05) / 0.035, 2.0));
            float armF = arms * saturate((nC * 1.1 + nB * 0.7 - 0.55) * 3.0);
            // aradaki dantel kopuk
            float lace = saturate((nA - 0.56) * 5.0) * saturate((nC - 0.3) * 3.0) * (1.0 - core) * 0.55;
            // Kelvin tuyleri: kollarin icinde capraz, ince dalga sirtlari (gercek tekne izindeki "balik sirti" deseni)
            float halfW = max(i.uv.w, 0.5);
            float dxm = abs(x - 0.5) * 2.0 * halfW;               // iz ortasindan uzaklik (m)
            float lam = 2.4 * S;
            float ridge = 0.5 + 0.5 * sin((i.uv.y + dxm * 1.7) * 6.2831853 / lam);
            float featherMask = exp(-pow((ex - 0.13) / 0.085, 2.0)) * saturate(age / 0.8) * saturate(1.0 - age / 10.0);
            float feather = featherMask * saturate((ridge - 0.62) * 4.0) * saturate((nC * 1.2 + nB * 0.5 - 0.35) * 2.5) * 0.5;
            float foam = saturate(max(churn, armF) + lace + feather);
            // kopugun altinda havalanmis acik turkuaz su
            float aer = saturate(core * (0.6 + young * 0.6) + arms * 0.25);
            float3 L = _FlSunDir.xyz;
            float3 amb = _FlSkyCol.rgb * 0.8 + _FlHorizonCol.rgb * 0.4;
            float3 light = amb + _FlSunCol.rgb * saturate(L.y) * 0.8;
            float3 white = light * 0.92;
            float3 aerated = light * float3(0.32, 0.62, 0.66) * 0.55;
            float3 col = lerp(aerated, white, saturate(foam * 1.4));
            float a = saturate(foam * 1.15 + aer * 0.3 * (1.0 - foam)) * i.a;
            col = FlApplyFog(col, i.posWS, GetCameraPositionWS());
            return half4(FlTonemap(col), a);
        }
        ENDHLSL

        Pass
        {
            Name "FoamForward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "Foam2D"
            Tags { "LightMode"="Universal2D" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
    FallBack Off
}
