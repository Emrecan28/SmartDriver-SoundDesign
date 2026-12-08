// Ortak isik / sis / ton esleme / doku yardimcilari (3D ucus modu).
// Global degerler FlEnv.cs tarafindan ayarlanir.
#ifndef FLIGHT_COMMON_INCLUDED
#define FLIGHT_COMMON_INCLUDED

float4 _FlSunDir;      // xyz: gunese dogru yon (dunya)
float4 _FlSunCol;      // rgb: gunes isigi (lineer)
float4 _FlSkyCol;      // rgb: zenit
float4 _FlHorizonCol;  // rgb: ufuk
float4 _FlGroundCol;   // rgb: yerden yansiyan ortam
float4 _FlFogCol;      // rgb: sis rengi
float4 _FlFogParams;   // x: yogunluk, y: yukseklik azalmasi, z: baslangic, w: en fazla
float4 _FlExposure;    // x: pozlama, y: 1 = golgelendiricide ton esleme (son isleme yoksa), z: lamba parlakligi

TEXTURE2D(_FlDetail);  SAMPLER(sampler_FlDetail);   // R ince, G orta doku, BA egim (kabartma)
TEXTURE2D(_FlWaterN);  SAMPLER(sampler_FlWaterN);   // RG dalga normali, B kopuk

float3 FlToLinear(float3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }

// interpolasyon hatasina karsi tamsayiya yuvarlanmis bayrak testi
float FlFlag(float flags, float bit) { return fmod(floor(flags / bit + 0.001), 2.0); }

float3 FlSkyColor(float3 dir)
{
    float y = dir.y;
    float up = saturate(y);
    float3 sky = lerp(_FlHorizonCol.rgb, _FlSkyCol.rgb, pow(up, 0.5));
    float3 below = lerp(_FlHorizonCol.rgb, _FlGroundCol.rgb * 0.9 + _FlFogCol.rgb * 0.3, saturate(-y * 4.0));
    float3 c = y >= 0.0 ? sky : below;
    float s = saturate(dot(dir, _FlSunDir.xyz));
    c += _FlSunCol.rgb * (pow(s, 10.0) * 0.16 + pow(s, 120.0) * 0.5);
    return c;
}

float3 FlApplyFog(float3 c, float3 posWS, float3 camPos)
{
    float3 d = posWS - camPos;
    float dist = length(d);
    float3 dir = d / max(dist, 1e-3);
    float h = max(0.0, min(posWS.y, camPos.y));
    float dens = _FlFogParams.x * exp(-h * _FlFogParams.y);
    float f = 1.0 - exp(-max(0.0, dist - _FlFogParams.z) * dens);
    f = min(f, _FlFogParams.w);
    float s = saturate(dot(dir, _FlSunDir.xyz));
    float3 fogc = _FlFogCol.rgb + _FlSunCol.rgb * pow(s, 8.0) * 0.22;
    return lerp(c, fogc, f);
}

// Son isleme (URP ACES) varsa sadece pozlama; yoksa burada ACES.
float3 FlTonemap(float3 c)
{
    c *= _FlExposure.x;
    if (_FlExposure.y > 0.5)
    {
        c = (c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14);
        c = saturate(c);
    }
    return c;
}
#endif
