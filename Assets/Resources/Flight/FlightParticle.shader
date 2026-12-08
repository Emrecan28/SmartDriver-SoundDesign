// Parcaciklar (duman, buhar, alev, parlama): kameraya donen yumusak kartlar.
// POSITION = parcacik merkezi (dunya), TEXCOORD0 = (kose x, kose y, boyut, varyant*10 + donus), COLOR = renk + saydamlik.
// _Additive = 0: saydam duman (gunes / gok ile aydinlanir, sise karisir). 1: toplamali alev / parlama (isik yayar).
Shader "SmartDriver/FlightParticle"
{
    Properties
    {
        _PuffTex ("Puff", 2D) = "white" {}
        _Src ("Src Blend", Float) = 5
        _Dst ("Dst Blend", Float) = 10
        _Additive ("Additive", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "FlightCommon.hlsl"

        TEXTURE2D(_PuffTex); SAMPLER(sampler_PuffTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _PuffTex_ST;
            float _Src;
            float _Dst;
            float _Additive;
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
            float2 local : TEXCOORD5;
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
            float variant = floor(v.uv.w / 10.0);
            float rot = v.uv.w - variant * 10.0;
            float sn, cs;
            sincos(rot, sn, cs);
            float2 kr = float2(k.x * cs - k.y * sn, k.x * sn + k.y * cs);
            float3 ws = c + (right * kr.x + up * kr.y) * size;
            o.positionCS = TransformWorldToHClip(ws);
            float2 cell = float2(fmod(variant, 2.0), floor(variant / 2.0)) * 0.5;
            o.uv = cell + (k * 0.5 + 0.5) * 0.5;
            o.local = k;
            o.posWS = ws;
            float3 toCam = normalize(camPos - c);
            o.nrm = normalize(right * kr.x + up * kr.y + toCam * 0.8);
            o.color = v.color;
            float d = distance(camPos, c);
            o.fade = size > 0.0001 ? saturate((d - size * 0.25) / (size * 0.9 + 0.4)) : 0.0;   // kameranin icinden gecerken saydamlas
            return o;
        }

        float FogAmount(float3 posWS, float3 camPos)
        {
            float dist = distance(posWS, camPos);
            float h = max(0.0, min(posWS.y, camPos.y));
            float dens = _FlFogParams.x * exp(-h * _FlFogParams.y);
            float f = 1.0 - exp(-max(0.0, dist - _FlFogParams.z) * dens);
            return min(f, _FlFogParams.w);
        }

        half4 frag(Varyings i) : SV_Target
        {
            float4 t = SAMPLE_TEXTURE2D(_PuffTex, sampler_PuffTex, i.uv);
            float3 camPos = GetCameraPositionWS();
            if (_Additive > 0.5)
            {
                // alev: merkezde sicak (beyaza kayar), kenarda renkli; atlas pufu ile yumusak kenar
                float r = saturate(1.0 - length(i.local));
                float a = t.a * i.color.a * i.fade * (0.35 + 0.65 * r);
                float3 col = FlToLinear(i.color.rgb);
                col = lerp(col, float3(1.0, 0.95, 0.85), r * r * 0.55);
                float3 e = col * a * 3.2;
                e *= 1.0 - FogAmount(i.posWS, camPos);
                return half4(FlTonemap(e), 1.0);
            }
            float a = t.a * i.color.a * i.fade;
            clip(a - 0.003);
            float3 L = _FlSunDir.xyz;
            float lit = saturate(dot(i.nrm, L) * 0.55 + 0.55);
            float3 albedo = FlToLinear(i.color.rgb);
            float3 amb = _FlSkyCol.rgb * 0.42 + _FlHorizonCol.rgb * 0.22;
            float3 col = albedo * (_FlSunCol.rgb * lit * 0.7 + amb);
            col *= 0.82 + 0.36 * t.r;
            col = FlApplyFog(col, i.posWS, camPos);
            return half4(FlTonemap(col), a);
        }
        ENDHLSL

        Pass
        {
            Name "ParticleForward"
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst]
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
            Name "Particle2D"
            Tags { "LightMode"="Universal2D" }
            Blend [_Src] [_Dst]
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
