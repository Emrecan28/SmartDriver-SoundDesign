// Uzay istasyonunun altindaki Dunya: harita dokusu (alfa = bulut), gunes, gece sehir isiklari, denizde parlama, hava tabakasi.
// _Halo = 1: ayni kurenin biraz buyugu, kenarin disina tasan hava isigi olarak toplanir.
Shader "SmartDriver/Planet"
{
    Properties
    {
        _Map ("Map", 2D) = "gray" {}
        _Sun ("Sun Direction", Vector) = (0.4, 0.8, -0.3, 0)
        _Drift ("Cloud Drift", Float) = 0
        _Halo ("Halo", Float) = 0
        _Src ("Src", Float) = 1
        _Dst ("Dst", Float) = 0
        _ZW ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "PlanetForward"
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite [_ZW]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "ThemeCommon.hlsl"
            TEXTURE2D(_Map); SAMPLER(sampler_Map);
            CBUFFER_START(UnityPerMaterial)
                float4 _Map_ST;
                float4 _Sun;
                float _Drift, _Halo, _Src, _Dst, _ZW;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; float3 o : TEXCOORD2; };
            Varyings vert(float4 p : POSITION, float3 n : NORMAL)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(p.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.n = TransformObjectToWorldNormal(n);
                o.v = GetCameraPositionWS() - w;
                o.o = n;
                return o;
            }
            float4 Map(float3 d, float shift)
            {
                float2 uv = float2(atan2(d.z, d.x) / 6.2831853 + 0.5, asin(clamp(d.y, -1.0, 1.0)) / 3.1415927 + 0.5);
                float2 dx = ddx(uv), dy = ddy(uv);
                dx.x -= round(dx.x); dy.x -= round(dy.x);          // dikis cizgisi olmasin
                return SAMPLE_TEXTURE2D_GRAD(_Map, sampler_Map, uv + float2(shift, 0.0), dx, dy);
            }
            float4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.n), v = normalize(i.v), s = normalize(_Sun.xyz), d = normalize(i.o);
                float nv = saturate(dot(n, v)), ns = dot(n, s);
                float day = smoothstep(-0.12, 0.35, ns);
                float3 air = float3(0.20, 0.50, 1.0);
                if (_Halo > 0.5)
                    return float4(FlTonemap(air * pow(saturate(nv * 2.7), 2.6) * (1.0 - smoothstep(0.36, 0.62, nv)) * 0.8 * smoothstep(-0.35, 0.4, ns)), 1.0);
                float4 m = Map(d, 0.0);
                float cloud = smoothstep(0.3, 0.95, Map(d, _Drift).a), shade = smoothstep(0.3, 0.95, Map(normalize(d + float3(0.012, 0.01, 0.0)), _Drift).a);
                float3 ground = m.rgb + float3(0.004, 0.026, 0.06) * (1.0 - smoothstep(-0.02, 0.06, m.g - m.b));
                float land = smoothstep(-0.02, 0.06, m.g - m.b);
                float sea = (1.0 - land) * pow(saturate(dot(reflect(-v, n), s)), 18.0);
                float3 c = ground * (0.03 + 1.35 * saturate(ns * 0.8 + 0.2)) * (1.0 - 0.5 * shade * (1.0 - cloud));
                c += float3(1.0, 0.86, 0.66) * sea * 0.22 * (1.0 - cloud);
                float2 g = float2(atan2(d.z, d.x), d.y) * 3.2;
                float city = land * smoothstep(0.56, 0.7, TN(g * 0.5).b) * smoothstep(0.55, 0.75, TN(g * 3.7).a);
                c += float3(1.0, 0.62, 0.24) * city * (1.0 - day) * 0.9 * (1.0 - cloud * 0.8);
                c = lerp(c, float3(0.62, 0.69, 0.80) * (0.02 + 1.0 * saturate(ns * 0.9 + 0.1)), cloud * 0.82);
                float rim = pow(1.0 - nv, 3.2);
                c = lerp(c, air * (0.03 + 0.95 * day), saturate(rim * 0.95));
                return float4(FlTonemap(c), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
