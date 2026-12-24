// Uzay fonu: lacivert bosluk, yumusak bulutsu ve yildizlar.
Shader "SmartDriver/SpaceSky"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Background" }
        Pass
        {
            Name "SkyForward"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "ThemeCommon.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; };
            Varyings vert(float4 v : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.xyz);
                o.p = v.xz;
                return o;
            }
            float2 Hash(float2 p) { return frac(sin(float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)))) * 43758.5453); }
            float3 Stars(float2 p, float dens, float size)
            {
                float2 c = floor(p), f = frac(p), h = Hash(c);
                if (h.x > dens) return 0.0;
                float2 at = 0.25 + 0.5 * Hash(c + 17.0);
                float d = length(f - at) / (size * (0.45 + h.y));
                float tw = 0.75 + 0.25 * sin(_Time.y * (0.7 + h.y * 2.0) + h.x * 300.0);
                return lerp(float3(1.0, 0.82, 0.64), float3(0.66, 0.82, 1.0), Hash(c + 5.0).x) * exp(-d * d * 2.5) * tw;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float2 p = i.p * 0.0016;
                float4 a = TN(p + 0.12);
                float4 b = TN(p * 2.3 + (a.ba - 0.5) * 0.22);
                float4 c = TN(p * 5.9 + (b.ba - 0.5) * 0.12);
                float cloud = a.b * 0.55 + b.b * 0.3 + c.a * 0.15;
                float neb = smoothstep(0.44, 0.74, cloud);
                float dust = smoothstep(0.5, 0.66, b.a * 0.6 + c.b * 0.4);
                float3 tint = lerp(float3(0.055, 0.075, 0.25), float3(0.21, 0.065, 0.24), smoothstep(0.42, 0.62, a.a));
                tint = lerp(tint, float3(0.04, 0.2, 0.27), smoothstep(0.55, 0.7, b.b) * 0.6);
                float3 col = float3(0.004, 0.006, 0.017) + tint * neb * (1.0 - 0.55 * dust) * 0.8;
                col += Stars(i.p * 0.16, 0.34, 0.055) * 0.55;
                col += Stars(i.p * 0.055 + 3.0, 0.2, 0.034) * 1.5;
                return float4(FlTonemap(col), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
