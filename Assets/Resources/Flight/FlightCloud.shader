// Yumusak kumulus bulutlari: kameraya donen kartlar (billboard), gunes yonune gore aydinlanan kenarlar.
// POSITION = puf merkezi, TEXCOORD0 = (kose x, kose y, boyut, varyant), COLOR = golge/ton.
Shader "SmartDriver/FlightCloud"
{
    Properties
    {
        _PuffTex ("Puff", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "FlightCommon.hlsl"

        TEXTURE2D(_PuffTex); SAMPLER(sampler_PuffTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _PuffTex_ST;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float4 uv : TEXCOORD0; float4 color : COLOR; };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 posWS : TEXCOORD1;
            float3 nrm : TEXCOORD2;
            float4 color : TEXCOORD3;
            float fade : TEXCOORD4;
        };

        Varyings vert(Attributes v)
        {
            Varyings o;
            float3 c = TransformObjectToWorld(v.positionOS.xyz);
            float3 camPos = GetCameraPositionWS();
            float3 right = UNITY_MATRIX_V[0].xyz;
            float3 up = UNITY_MATRIX_V[1].xyz;
            float2 k = v.uv.xy;
            float size = v.uv.z;
            float3 ws = c + (right * k.x + up * k.y) * size;
            o.positionCS = TransformWorldToHClip(ws);
            float variant = v.uv.w;
            float2 cell = float2(fmod(variant, 2.0), floor(variant / 2.0)) * 0.5;
            o.uv = cell + (k * 0.5 + 0.5) * 0.5;
            o.posWS = ws;
            float3 toCam = normalize(camPos - c);
            o.nrm = normalize(right * k.x + up * k.y + toCam * 0.6);
            o.color = v.color;
            float d = distance(camPos, c);
            o.fade = saturate((d - size * 0.6) / (size * 1.2));     // icinden gecerken saydamlas
            return o;
        }

        half4 frag(Varyings i) : SV_Target
        {
            float4 t = SAMPLE_TEXTURE2D(_PuffTex, sampler_PuffTex, i.uv);
            float a = t.a * i.color.a * i.fade;
            clip(a - 0.004);
            float3 L = _FlSunDir.xyz;
            float lit = saturate(dot(i.nrm, L) * 0.6 + 0.55);
            float3 camPos = GetCameraPositionWS();
            float3 V = normalize(i.posWS - camPos);
            float silver = pow(saturate(dot(V, L)), 6.0) * (1.0 - t.a) * 2.5;      // gunese karsi gumus kenar
            float3 shadowCol = _FlSkyCol.rgb * 0.55 + _FlHorizonCol.rgb * 0.45;
            float3 col = lerp(shadowCol * 0.85, _FlSunCol.rgb * 0.62 + _FlSkyCol.rgb * 0.18, lit * i.color.r);
            col *= 0.85 + 0.3 * t.r;
            col += _FlSunCol.rgb * silver * 0.3;
            col = FlApplyFog(col, i.posWS, camPos);
            return half4(FlTonemap(col), a);
        }
        ENDHLSL

        Pass
        {
            Name "CloudForward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Name "Cloud2D"
            Tags { "LightMode"="Universal2D" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
    }
    FallBack Off
}
