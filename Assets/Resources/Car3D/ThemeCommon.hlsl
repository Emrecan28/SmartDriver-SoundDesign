// Tema yuzeylerinin ortak dokulari (ThemeArt.cs uretir).
#ifndef THEME_COMMON_INCLUDED
#define THEME_COMMON_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "../Flight/FlightCommon.hlsl"
TEXTURE2D(_ThemeNoise); SAMPLER(sampler_ThemeNoise);   // R hucre kenarina uzaklik, G hucre rastgelesi, B iri, A ince gurultu
TEXTURE2D(_ThemeDist); SAMPLER(sampler_ThemeDist);     // yola isaretli uzaklik: 0.5 = yol kenari, buyuk = disari
float4 _ThemeDistST;                                   // xy: olcek, zw: kaydirma (dunya xz -> uv)
float4 TN(float2 p) { return SAMPLE_TEXTURE2D(_ThemeNoise, sampler_ThemeNoise, p); }
/// yol kenarina uzaklik (hucre, 1 hucre = 0.36 m): disarida arti, yolda eksi
float RoadDist(float2 xz) { return (SAMPLE_TEXTURE2D(_ThemeDist, sampler_ThemeDist, xz * _ThemeDistST.xy + _ThemeDistST.zw).r - 0.5) * 40.0; }
#endif
