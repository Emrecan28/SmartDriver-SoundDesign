// SKY CAREER 3D: kose renkli, gunes + gok yansimali, golgeli, sisli golgelendirici.
// UniversalForward: gercek 3D renderer (golgeler); Universal2D: 2D renderer yedegi.
Shader "SmartDriver/FlightLit"
{
    Properties
    {
        _DecalTop ("Decal Top", 2D) = "black" {}
        _DecalSide ("Decal Side", 2D) = "black" {}
        _TopRect ("Top Rect", Vector) = (0,0,0,0)
        _SideRect ("Side Rect", Vector) = (0,0,0,0)
        _Tint ("Tint", Color) = (1,1,1,1)
        _Flash ("Flash", Color) = (0,0,0,0)
        _Emission ("Emission Boost", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _OffFactor ("Offset Factor", Float) = 0
        _OffUnits ("Offset Units", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        ENDHLSL

        Pass
        {
            Name "FlightForward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            Offset [_OffFactor], [_OffUnits]

            HLSLPROGRAM
            #pragma vertex FlVert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FlightLitCore.hlsl"

            half4 frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float4 sc = TransformWorldToShadowCoord(i.posWS);
                Light ml = GetMainLight(sc, i.posWS, half4(1, 1, 1, 1));
                float sh = ml.shadowAttenuation;
                float3 c = FlShade(i, IS_FRONT_VFACE(facing, 1.0, -1.0), sh);
                return half4(FlTonemap(c), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Flight2D"
            Tags { "LightMode"="Universal2D" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            Offset [_OffFactor], [_OffUnits]

            HLSLPROGRAM
            #pragma vertex FlVert
            #pragma fragment frag
            #pragma target 3.0
            #include "FlightLitCore.hlsl"

            half4 frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 c = FlShade(i, IS_FRONT_VFACE(facing, 1.0, -1.0), 1.0);
                return half4(FlTonemap(c), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "FlightLitCore.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; };

            V vert(A v)
            {
                V o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - ws);
            #else
                float3 ld = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, ld));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                return o;
            }

            half4 frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "FlightLitCore.hlsl"
            struct A { float4 positionOS : POSITION; float4 color : COLOR; float4 uv0 : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; nointerpolation float flags : TEXCOORD1; };
            V vert(A v)
            {
                V o;
                float fl = floor(v.uv0.w + 0.5);
                float3 ws = FlWaterDisplace(TransformObjectToWorld(v.positionOS.xyz), v.color.a, fl);
                o.positionCS = TransformWorldToHClip(ws);
                o.ws = ws;
                o.flags = fl;
                return o;
            }
            half4 frag(V i) : SV_Target { FlWaterClip(i.ws, i.flags); return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
