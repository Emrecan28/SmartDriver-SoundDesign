// Volkan bolumlerinin lavi: suruklenen koyu kabuk plakalari, aralarinda parlayan eriyik; kiyida daha sicak.
Shader "SmartDriver/Lava"
{
    Properties { _Glow ("Glow", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "LavaForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "ThemeCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Glow;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; };
            Varyings vert(float4 v : POSITION)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.p = w.xz;
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.p;
                float shore = saturate(1.0 - RoadDist(p) / 8.0);
                float4 wide = TN(p * 0.0085 + t * float2(0.0016, 0.0009));
                float2 warp = TN(p * 0.021 - t * float2(0.0011, 0.002)).ba - 0.5;
                float2 q = p * 0.034 + warp * 0.11 + float2(0.0, t * 0.0042);
                float4 a = TN(q);                                             // plakalar (~3 m)
                float4 b = TN(q * 2.7 + 0.31);                                // plakalarin uzerindeki ince catlaklar
                float hot = smoothstep(0.54, 0.8, wide.b);                    // yer yer acik eriyik goller
                float w = lerp(0.085, 0.46, hot) + shore * shore * 0.2;
                float melt = 1.0 - smoothstep(w * 0.3, w, a.r + (b.b - 0.5) * 0.14);
                float fine = (1.0 - smoothstep(0.0, 0.13, b.r)) * (0.3 + 0.5 * hot + 0.35 * shore) * smoothstep(0.42, 0.62, a.b);
                float pulse = 0.9 + 0.1 * sin(t * 1.1 + a.g * 9.0 + wide.b * 14.0);
                float heat = saturate(max(melt, fine) * pulse);

                // kabuk: hucreden hucreye degisen koyu tas, sol ustten hafif isikli kabartma
                float2 e = float2(0.006, 0.0);
                float h0 = smoothstep(0.0, 0.5, a.r) + b.b * 0.35;
                float hx = smoothstep(0.0, 0.5, TN(q + e.xy).r), hy = smoothstep(0.0, 0.5, TN(q + e.yx).r);
                float lit = saturate(0.62 + (hx - smoothstep(0.0, 0.5, a.r)) * 1.6 - (hy - smoothstep(0.0, 0.5, a.r)) * 1.6);
                float3 crust = lerp(float3(0.030, 0.017, 0.020), float3(0.088, 0.055, 0.056), a.g * 0.6 + b.a * 0.4) * (0.45 + 1.1 * lit) * (0.7 + 0.4 * h0);
                crust += float3(0.42, 0.075, 0.012) * (1.0 - smoothstep(w * 0.5, w + 0.3, a.r)) * 0.42;    // eriyigin kabuga vuran isigi

                float flow = TN(q * 1.7 + float2(t * 0.012, -t * 0.009)).b;                                 // eriyigin icindeki akinti
                float k = saturate(heat * (0.42 + flow * 0.78));
                float3 molten = lerp(float3(0.62, 0.055, 0.008), float3(1.1, 0.24, 0.025), smoothstep(0.15, 0.6, k));
                molten = lerp(molten, float3(1.5, 0.62, 0.1), smoothstep(0.66, 1.0, k));
                float3 c = lerp(crust, molten * _Glow, smoothstep(0.02, 0.4, heat));
                c += float3(0.3, 0.06, 0.01) * shore * shore * 0.35 * _Glow;
                return float4(FlTonemap(c), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
