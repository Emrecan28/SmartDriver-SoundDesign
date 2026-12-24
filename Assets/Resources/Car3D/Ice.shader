// Buz pisti: kiyida karla karisan, ortada derinlesen saydam buz; altta kalan catlaklar bakis acisiyla kayar.
Shader "SmartDriver/Ice"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "IceForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "ThemeCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varyings { float4 positionCS : SV_POSITION; float3 w : TEXCOORD0; };
            Varyings vert(float4 v : POSITION)
            {
                Varyings o;
                o.w = TransformObjectToWorld(v.xyz);
                o.positionCS = TransformWorldToHClip(o.w);
                return o;
            }
            float Line(float r, float w) { return 1.0 - smoothstep(w * 0.35, w, r); }
            float4 frag(Varyings i) : SV_Target
            {
                float2 p = i.w.xz;
                float3 V = normalize(GetCameraPositionWS() - i.w);
                float2 par = V.xz / max(V.y, 0.3);
                float4 n0 = TN(p * 0.019), n1 = TN(p * 0.083 + 0.4);
                float e = max(0.0, -RoadDist(p));                                  // kiyidan iceri (hucre)

                float2 pd = p - par * 0.9;                                         // buzun 0.9 m altindaki katman
                float4 deep = TN(pd * 0.027 + 0.17);
                float body = smoothstep(0.5, 9.0, e + (n0.b - 0.5) * 7.0);
                float3 col = lerp(float3(0.47, 0.71, 0.80), float3(0.135, 0.395, 0.56), body);
                col *= 0.84 + 0.34 * smoothstep(0.3, 0.72, deep.b);                // alttaki acik / koyu su
                col = lerp(col, float3(0.52, 0.76, 0.86), Line(deep.r, 0.05) * 0.3 * smoothstep(0.4, 0.6, deep.a));   // derindeki catlak
                // yuzey catlaklari: iri kirik agi + yer yer ince dallar
                float4 cr = TN(p * 0.017 + (n1.ba - 0.5) * 0.02);
                float mask = smoothstep(0.42, 0.6, n0.a);
                float cracks = Line(cr.r, 0.018) * 0.85 * mask + Line(TN(p * 0.052 + 0.63).r, 0.03) * 0.4 * smoothstep(0.55, 0.7, n0.b);
                col = lerp(col, float3(0.86, 0.95, 0.98), saturate(cracks));
                // paten izleri ve hava kabarciklari
                float skate = TN(float2(p.x * 0.012 + p.y * 0.006, p.y * 0.22 - p.x * 0.31)).a;
                col += 0.05 * smoothstep(0.6, 0.74, skate);
                col += 0.10 * smoothstep(0.7, 0.8, TN(pd * 0.31).a) * (1.0 - body * 0.6);

                float sh = GetMainLight(TransformWorldToShadowCoord(i.w), i.w, half4(1, 1, 1, 1)).shadowAttenuation;
                float3 amb = (_FlSkyCol.rgb * 0.75 + _FlHorizonCol.rgb * 0.35) * 1.35;
                float3 light = _FlSunCol.rgb * saturate(_FlSunDir.y) * lerp(0.12, 1.0, sh) + amb;

                // kiyida ve lekeler halinde ince kar
                float snow = 1.0 - smoothstep(0.0, 1.0, (e - 0.1 - n1.b * 1.3) * 0.9);
                snow = max(snow, 0.4 * smoothstep(0.66, 0.8, n0.b * 0.6 + n1.a * 0.4));
                col = lerp(col, float3(0.70, 0.77, 0.86), snow);
                col *= lerp(float3(0.50, 0.66, 0.84), 1.0, smoothstep(0.0, 2.2, e));      // yiginin dibindeki mavi golge: yolun siniri belli olsun
                col *= light;

                // genis, yumusak gok parlamasi (ayna gibi degil, cilali buz)
                float3 N = normalize(float3((n1.b - 0.5) * 0.22, 1.0, (n1.a - 0.5) * 0.22));
                float3 R = reflect(-V, N);
                float sheen = pow(saturate(dot(R, normalize(float3(-0.16, 0.82, 0.55)))), 22.0);
                float band = smoothstep(0.52, 0.66, TN(float2(p.x * 0.010 + p.y * 0.0062, 0.3)).b);
                col += (_FlSkyCol.rgb + _FlHorizonCol.rgb) * (0.34 * sheen + 0.10 * band) * (1.0 - snow) * lerp(0.45, 1.0, sh);
                return float4(FlTonemap(col), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
