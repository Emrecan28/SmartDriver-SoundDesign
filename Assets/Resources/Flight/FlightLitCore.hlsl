// SKY CAREER 3D ana golgelendirme (FlightLit.shader passlari tarafindan kullanilir).
// UV0 = (puruzluluk, metal, vernik, bayraklar)
// bayraklar: 1 cam, 2 isik, 4 cikartma, 8 su, 16 zemin dokusu, 32 bulut, 64 bitki
#ifndef FLIGHT_LIT_CORE_INCLUDED
#define FLIGHT_LIT_CORE_INCLUDED

#include "FlightCommon.hlsl"

// ---- deniz dalgalari (C# FlSea ile birebir ayni formul)
float4 _FlSea;        // x: genlik (m), y: dalga tepesi kopugu (0..1), zw: ruzgar yonu (xz)
float4 _FlSeaPatch;   // xy: kameranin altindaki dalga yamasinin merkezi, z: yari genislik, w: 1 = acik
float _FlSeaTime;

// dort yonlu dalga toplami: yukseklik + egim (dx, dz). dist: kameraya uzaklik (uzakta kisa dalgalar soner, titresmez)
float FlWaveH(float2 p, float dist, out float2 grad)
{
    float2 wd = _FlSea.zw;
    float wl = length(wd);
    wd = wl > 1e-4 ? wd / wl : float2(1.0, 0.0);
    float4 L = float4(41.0, 26.0, 15.0, 9.5);
    float4 A = float4(0.50, 0.30, 0.16, 0.09);
    float4 G = float4(0.0, 0.55, -0.65, 1.2);
    float h = 0.0;
    grad = float2(0.0, 0.0);
    [unroll] for (int k = 0; k < 4; k++)
    {
        float c = cos(G[k]);
        float s = sin(G[k]);
        float2 d = float2(wd.x * c - wd.y * s, wd.x * s + wd.y * c);
        float kk = 6.2831853 / L[k];
        float w = sqrt(9.81 * kk);
        float ph = dot(d, p) * kk - w * _FlSeaTime + k * 1.7;
        float a = _FlSea.x * A[k] * saturate(1.0 - dist / (L[k] * 60.0));
        h += a * sin(ph);
        grad += (a * kk * cos(ph)) * d;
    }
    return h;
}

// kose alfa = derinlik / 12: sig suda ve liman icinde dalga soner
float FlWaveDamp(float alpha) { return saturate(alpha * 12.0 / 5.0); }

// Berrak sig suda deniz dibindeki gunes kostikleri: iki kayan, yavasca kipirdayan hucre deseninin ince parlak
// kenarlari (gercek kostik agi gibi). Yalnizca yakin ve sig suda hesaplanir.
float FlCaustic(float2 p, float t)
{
    float c = 0.0;
    [unroll] for (int k = 0; k < 2; k++)
    {
        float sc = k == 0 ? 0.62 : 0.91;
        float2 q = p * sc + (k == 0 ? float2(t * 0.11, t * 0.07) : float2(-t * 0.08, t * 0.1));
        float2 ip = floor(q), fp = frac(q);
        float d1 = 8.0, d2 = 8.0;
        [unroll] for (int j = -1; j <= 1; j++)
            [unroll] for (int i2 = -1; i2 <= 1; i2++)
            {
                float2 g = float2(i2, j);
                float2 h = frac(sin(float2(dot(ip + g, float2(127.1, 311.7)), dot(ip + g, float2(269.5, 183.3)))) * 43758.5453);
                h = 0.5 + 0.42 * sin(t * (0.55 + 0.2 * k) + 6.2831 * h);
                float d = length(g + h - fp);
                if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
            }
        float e = saturate(1.0 - (d2 - d1) * 2.4);
        c += e * e * e * e * e * e;
    }
    return c * 0.5;
}

// dalga yamasi koseleri: gercek yukseklik (kameradan uzaklastikca duzlesir, uzak denize dikissiz birlesir)
float3 FlWaterDisplace(float3 ws, float alpha, float flags)
{
    if (FlFlag(flags, 256.0) > 0.5)
    {
        float dc = length(ws.xz - GetCameraPositionWS().xz);
        float fade = saturate((280.0 - dc) / 100.0);
        float2 g;
        ws.y += FlWaveH(ws.xz, 0.0, g) * fade * FlWaveDamp(alpha);
    }
    return ws;
}

// dalga yamasi ile duz deniz ust uste binmez: her piksel ikisinden yalnizca birine ait (kenarda titreyen cizgi olmaz)
void FlWaterClip(float3 ws, float flags)
{
    if (FlFlag(flags, 8.0) > 0.5 && _FlSeaPatch.w > 0.5)
    {
        float2 dd = abs(ws.xz - _FlSeaPatch.xy);
        float inside = max(dd.x, dd.y) - (_FlSeaPatch.z - 8.0);
        if (FlFlag(flags, 256.0) > 0.5) { if (inside >= 0.0) clip(-1.0); }
        else if (inside < 0.0) clip(-1.0);
    }
    else if (FlFlag(flags, 256.0) > 0.5) clip(-1.0);
}

TEXTURE2D(_DecalTop); SAMPLER(sampler_DecalTop);
TEXTURE2D(_DecalSide); SAMPLER(sampler_DecalSide);

CBUFFER_START(UnityPerMaterial)
    float4 _DecalTop_ST;
    float4 _DecalSide_ST;
    float4 _TopRect;
    float4 _SideRect;
    float4 _Tint;
    float4 _Flash;
    float _Emission;
    float _Cull;
    float _OffFactor;
    float _OffUnits;
CBUFFER_END

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 color : COLOR;
    float4 uv0 : TEXCOORD0;
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 posWS : TEXCOORD0;
    float3 nrmWS : TEXCOORD1;
    float4 color : TEXCOORD2;
    nointerpolation float4 mat : TEXCOORD3;
    float3 posOS : TEXCOORD4;
    float3 nrmOS : TEXCOORD5;
};

Varyings FlVert(Attributes v)
{
    Varyings o;
    float3 ws = TransformObjectToWorld(v.positionOS.xyz);
    ws = FlWaterDisplace(ws, v.color.a, floor(v.uv0.w + 0.5));
    o.positionCS = TransformWorldToHClip(ws);
    o.posWS = ws;
    o.nrmWS = TransformObjectToWorldNormal(v.normalOS);
    o.color = v.color;
    o.mat = v.uv0;
    o.posOS = v.positionOS.xyz;
    o.nrmOS = v.normalOS;
    return o;
}

// GGX dagilimi (enerji korunumlu, yumusak parlama)
float FlGGX(float nh, float rough)
{
    float a = max(rough * rough, 0.002);
    float a2 = a * a;
    float d = nh * nh * (a2 - 1.0) + 1.0;
    return a2 / (3.14159 * d * d);
}

// ---- parlak boya / cam yansimasi (araba, garaj): dokusuz, hesapla
float4 _FlStudio;     // x: 0 kapali, 1 studyo (tavan isik kutulari), 2 acik hava (ufuk + bina siluetleri); y: guc

float3 FlGlossEnv(float3 R, float rough)
{
    float e = 0.015 + rough * 0.3;
    float up = R.y;
    if (_FlStudio.x < 1.5)
    {
        float3 c = lerp(float3(0.045, 0.045, 0.05), float3(0.42, 0.43, 0.45), smoothstep(-0.05 - e, 0.05 + e, up));
        c = lerp(c, float3(0.085, 0.09, 0.105), smoothstep(0.08, 0.5, up));
        float2 p = R.xz / max(up, 0.04);
        float band = 0.0;
        [unroll] for (int k = -1; k <= 1; k++) band += 1.0 - smoothstep(0.24 - e, 0.27 + e * 2.0, abs(p.x - k * 1.25));
        band *= (1.0 - smoothstep(2.0, 2.6, abs(p.y))) * smoothstep(0.16, 0.3, up);
        c += band * float3(3.6, 3.55, 3.4);
        float2 az = normalize(R.xz + 1e-4);
        float box = smoothstep(0.80 - e, 0.86 + e, dot(az, float2(-0.70, -0.714))) + 0.6 * smoothstep(0.88 - e, 0.93 + e, dot(az, float2(0.99, 0.14)));
        c += box * smoothstep(0.02, 0.06 + e, up) * (1.0 - smoothstep(0.34 - e, 0.38 + e, up)) * float3(1.7, 1.72, 1.8);
        return c;
    }
    float3 sky = FlSkyColor(float3(R.x, max(up, 0.0), R.z));
    float a = atan2(R.z, R.x);
    float sil = 0.10 + 0.05 * sin(a * 5.0) * sin(a * 3.0 + 1.0) + 0.035 * smoothstep(-0.1, 0.1, sin(a * 17.0));
    float3 town = _FlHorizonCol.rgb * 0.26 + _FlGroundCol.rgb * 0.2;
    float3 road = _FlGroundCol.rgb * 0.3 + _FlHorizonCol.rgb * 0.05;
    float3 o = lerp(town, sky, smoothstep(sil - e, sil + e, up));
    return lerp(road, o, smoothstep(-0.03 - e, 0.01 + e, up));
}

float3 FlShade(Varyings i, float facing, float shadow)
{
    float flags = floor(i.mat.w + 0.5);
    float rough = saturate(i.mat.x);
    float metal = saturate(i.mat.y);
    float coat = saturate(i.mat.z);
    float isGlass = FlFlag(flags, 1);
    float isEmis = FlFlag(flags, 2);
    float isDecal = FlFlag(flags, 4);
    float isWater = FlFlag(flags, 8);
    float waveCrest = 0.0;
    float isGround = FlFlag(flags, 16);
    float isCloud = FlFlag(flags, 32);
    float isPlant = FlFlag(flags, 64);

    float3 albedo = FlToLinear(i.color.rgb) * _Tint.rgb;
    float3 N = normalize(i.nrmWS) * facing;
    float3 emisAdd = float3(0.0, 0.0, 0.0);
    float3 camPos = GetCameraPositionWS();
    float3 toCam = camPos - i.posWS;
    float dist = length(toCam);
    float3 V = toCam / max(dist, 1e-3);
    float3 L = _FlSunDir.xyz;

    if (isEmis > 0.5)
    {
        // uzaktaki kucuk lambalar piksel boyutuna iner: tam parlaklikta kalirsa (bloom ile) yanip soner gibi gorunur
        float far = saturate((dist - 500.0) / 1500.0);
        float3 e = albedo * 3.0 * _Emission * _FlExposure.z * lerp(1.0, 0.45, far);
        return FlApplyFog(e, i.posWS, camPos);
    }

    // --- ucak boya / cikartma
    if (isDecal > 0.5)
    {
        float3 nO = normalize(i.nrmOS);
        // ust doku ikiye bolunur: sol yarisi ustten, sag yarisi alttan gorunus (yalniz sag kanat cizilir, sol aynasi)
        float2 tuv = (float2(abs(i.posOS.x), i.posOS.z) - _TopRect.xy) / max(_TopRect.zw - _TopRect.xy, 1e-4);
        tuv.x = min(tuv.x, 0.998) * 0.5 + (nO.y < 0.0 ? 0.5 : 0.0);
        float2 suv = (float2(i.posOS.z, i.posOS.y) - _SideRect.xy) / max(_SideRect.zw - _SideRect.xy, 1e-4);
        float4 dt = SAMPLE_TEXTURE2D(_DecalTop, sampler_DecalTop, tuv);
        float4 ds = SAMPLE_TEXTURE2D(_DecalSide, sampler_DecalSide, suv);
        // renk alfa ile carpili saklanir (kenarda koyu sacak olmasin)
        dt.rgb /= max(dt.a, 0.004);
        ds.rgb /= max(ds.a, 0.004);
        float inT = step(0.0, tuv.y) * step(tuv.y, 1.0);
        float inS = step(0.0, suv.x) * step(suv.x, 1.0) * step(0.0, suv.y) * step(suv.y, 1.0);
        float wSide = smoothstep(0.35, 0.65, abs(nO.x));
        float wTop = (1.0 - wSide) * smoothstep(0.25, 0.6, abs(nO.y));
        albedo = lerp(albedo, FlToLinear(dt.rgb), dt.a * wTop * inT);
        albedo = lerp(albedo, FlToLinear(ds.rgb), ds.a * wSide * inS);
        float dark = ds.a * wSide * inS * step(dot(ds.rgb, float3(0.33, 0.33, 0.33)), 0.2);
        rough = lerp(rough, 0.04, dark);
        coat = lerp(coat, 1.0, dark);
        metal *= 1.0 - max(ds.a * wSide * inS, dt.a * wTop * inT);      // boyali yer parlak metal gibi davranmaz
        albedo *= i.color.a;                                             // pisirilmis ortam golgesi
    }

    // --- tekne yuzey desenleri (tik guverte, kapitone deri, karbon, kaymaz zemin): kose alfa = desen*32 + cm
    // uzakta desen pikselden incelince ortalama renge doner (ince cizgiler kayarken yanip sonmez)
    float3 fwO = fwidth(i.posOS);
    float3 nGeoOS = cross(ddx(i.posOS), ddy(i.posOS));
    nGeoOS = nGeoOS / max(length(nGeoOS), 1e-12);
    if (FlFlag(flags, 128) > 0.5)
    {
        float code = floor(i.color.a * 255.0 + 0.5);
        float pat = floor(code / 32.0);
        float pp = max(0.01, fmod(code, 32.0) / 100.0);
        float3 o = i.posOS;
        if (pat == 1.0 || pat == 3.0)
        {
            float sc = (pat == 1.0 ? o.x : o.z) / pp;
            float along = pat == 1.0 ? o.z : o.x;
            float fr = frac(sc);
            float aaS = saturate(1.5 - (pat == 1.0 ? fwO.x : fwO.z) / pp * 4.0);
            float seam = (1.0 - smoothstep(0.0, 0.07, min(fr, 1.0 - fr))) * aaS;
            float plank = frac(sin(floor(sc) * 91.7) * 43758.5);
            float grain = SAMPLE_TEXTURE2D(_FlDetail, sampler_FlDetail, float2(along * 0.35, floor(sc) * 0.173 + sc * 0.02)).r;
            albedo *= lerp(0.99, 0.84 + 0.3 * plank, aaS) * (0.85 + 0.3 * grain);
            albedo = lerp(albedo, albedo * 0.18, seam * 0.85) * lerp(0.9, 1.0, aaS);
            rough = lerp(rough, 0.75, seam);
        }
        else if (pat == 6.0)
        {
            float qa = (o.x + o.z) / pp, qb = (o.x - o.z) / pp;
            float la = abs(frac(qa) - 0.5), lb = abs(frac(qb) - 0.5);
            float puff = saturate(min(la, lb) * 4.0);
            float seamQ = 1.0 - smoothstep(0.0, 0.05, min(0.5 - la, 0.5 - lb));
            albedo *= (0.78 + 0.22 * puff) * (1.0 - 0.35 * seamQ);
        }
        else if (pat == 2.0)
        {
            float2 w = floor(o.xz / 0.006);
            float chk = lerp(0.5, fmod(w.x + w.y, 2.0), saturate(1.5 - max(fwO.x, fwO.z) / 0.006 * 2.0));
            albedo *= 0.75 + 0.5 * chk;
            rough = lerp(rough, 0.2, chk);
        }
        else if (pat == 4.0)
        {
            float2 g = frac(o.xz / 0.018) - 0.5;
            float dot2 = 1.0 - smoothstep(0.12, 0.2, length(g));
            albedo *= 0.93 + 0.1 * dot2;
            rough = max(rough, 0.7);
        }
        else if (pat == 5.0)
        {
            // bina cephesi: kat / pencere izgarasi (3.0 m x 3.2 m); pp = cephe cesidi; gece rastgele isikli pencereler
            float vert = 1.0 - smoothstep(0.35, 0.6, abs(N.y));
            float h = abs(N.x) > abs(N.z) ? o.z : o.x;
            float2 cell = float2(h / 3.0, (o.y - 0.6) / 3.2);
            float2 f = frac(cell);
            float2 id = floor(cell);
            float wx = 0.5 - abs(f.x - 0.5), wy = 0.5 - abs(f.y - 0.5);
            float aaW = saturate(1.4 - max(max(fwO.x, fwO.z), fwO.y) / 3.0 * 7.0);
            float win = lerp(0.3, step(0.16 + pp * 0.4, wx) * step(0.2, wy), aaW) * step(0.0, id.y) * vert;
            float rnd = frac(sin(dot(id + floor(o.xz * 0.013), float2(12.99, 78.23))) * 43758.55);
            float3 glass = lerp(float3(0.05, 0.08, 0.12), float3(0.12, 0.16, 0.2), rnd);
            albedo = lerp(albedo, glass, win);
            rough = lerp(rough, 0.06, win);
            coat = lerp(coat, 0.9, win * aaW);
            float lit = win * lerp(0.45, step(0.55, rnd), aaW) * saturate(_FlExposure.z - 0.5);
            emisAdd += float3(1.0, 0.78, 0.45) * lit * 0.9;
        }
        else if (pat == 0.0)
        {
            // konteyner: oluklu celik sac (yanlarda 0.28 m oluk, kapak yuzunde dikey kilit cubuklari), alt / ust kiris
            // koyu, catida pas lekeleri. Yuzey yonu nesne uzayindaki geometri normalinden (gemiyle donen kutuda da dogru).
            // pp: kat yuksekligi 2.6 m icin taban kaydirmasi (pp * 10 m)
            float3 nG = abs(nGeoOS);
            float topY = step(0.7, nG.y);
            float sideX = (1.0 - topY) * step(nG.z, nG.x);
            float u = sideX > 0.5 ? o.z : o.x;
            float per = sideX > 0.5 ? 0.28 : 0.31;
            float aaC = saturate(1.5 - (sideX > 0.5 ? fwO.z : fwO.x) / per * 3.0) * (1.0 - topY);
            float ph = u / per * 6.2831853;
            albedo *= 1.0 + 0.09 * sin(ph) * aaC;
            float3 tOS = sideX > 0.5 ? float3(0.0, 0.0, 1.0) : float3(1.0, 0.0, 0.0);
            N = normalize(N + TransformObjectToWorldDir(tOS) * cos(ph) * 0.4 * aaC);
            float fy = frac((o.y + pp * 10.0) / 2.6);
            float rail = saturate((1.0 - smoothstep(0.0, 0.035, fy)) + smoothstep(0.945, 0.975, fy));
            albedo *= 1.0 - 0.45 * rail * (1.0 - topY) * saturate(1.5 - fwO.y / 0.08);
            float rust = SAMPLE_TEXTURE2D(_FlDetail, sampler_FlDetail, o.xz * 0.21 + o.y * 0.05).r;
            albedo *= lerp(0.92 + 0.14 * rust, 0.78 + 0.3 * rust, topY);
            rough = lerp(rough, 0.72, topY);
        }
        else if (pat == 7.0)
        {
            float st = SAMPLE_TEXTURE2D(_FlDetail, sampler_FlDetail, float2(o.x * 0.05, o.z * 3.0)).r;
            albedo *= 0.9 + 0.2 * st;
        }
    }

    // --- zemin: cok olcekli doku + kabartma (mipmapli, uzakta kumlanma yok)
    if (isGround > 0.5)
    {
        float2 p = i.posWS.xz;
        float4 d1 = SAMPLE_TEXTURE2D(_FlDetail, sampler_FlDetail, p / 7.0);
        float4 d2 = SAMPLE_TEXTURE2D(_FlDetail, sampler_FlDetail, float2(p.y, -p.x) / 53.0);
        float4 d3 = SAMPLE_TEXTURE2D(_FlDetail, sampler_FlDetail, p / 610.0 + 0.37);
        float nearK = saturate(1.0 - dist / 900.0);
        float g = lerp(0.5, d1.r, nearK) * 0.45 + d2.g * 0.3 + d3.g * 0.25;
        // gri yuzeyler (asfalt / beton) daha ince ve sakin doku alir
        float sat = max(albedo.r, max(albedo.g, albedo.b)) - min(albedo.r, min(albedo.g, albedo.b));
        float paveK = saturate(1.0 - sat * 14.0);
        float amp = lerp(0.85, 0.32, paveK);
        albedo *= 1.0 + (g - 0.5) * amp * 2.0;
        // kabartma normali
        float2 bump = ((d1.ba - 0.5) * nearK * 0.9 + (d2.ba - 0.5) * 0.6) * lerp(1.0, 0.22, paveK);
        float flatK = saturate(N.y);
        N = normalize(N + float3(bump.x, 0.0, bump.y) * flatK);
        rough = max(rough, 0.8);
    }

    // --- su: kaydirilan iki katman dalga normali + kiyi kopugu
    float foam = 0.0;
    if (isWater > 0.5)
    {
        FlWaterClip(i.posWS, flags);
        float2 p = i.posWS.xz;
        float t = _Time.y;
        // uc katman, birbirine gore donuk (tekrar deseni gorunmesin)
        float2 r1 = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8);
        float2 r2 = float2(p.x * 0.28 + p.y * 0.96, -p.x * 0.96 + p.y * 0.28);
        float4 w1 = SAMPLE_TEXTURE2D(_FlWaterN, sampler_FlWaterN, r1 / 61.0 + float2(t * 0.010, t * 0.004));
        float4 w2 = SAMPLE_TEXTURE2D(_FlWaterN, sampler_FlWaterN, r2 / 173.0 + float2(-t * 0.004, t * 0.006));
        float4 w3 = SAMPLE_TEXTURE2D(_FlWaterN, sampler_FlWaterN, p / 19.0 + float2(t * 0.02, -t * 0.013));
        // yakinda ince kirisiklik (kapiler dalgacik): su yuzeyi keskin ve net gorunur
        float4 w4 = SAMPLE_TEXTURE2D(_FlWaterN, sampler_FlWaterN, float2(p.x * 0.6 - p.y * 0.8, p.x * 0.8 + p.y * 0.6) / 5.5 + float2(-t * 0.05, t * 0.035));
        float2 a1 = (w1.rg - 0.5); a1 = float2(a1.x * 0.8 + a1.y * 0.6, -a1.x * 0.6 + a1.y * 0.8);
        float2 a2 = (w2.rg - 0.5); a2 = float2(a2.x * 0.28 - a2.y * 0.96, a2.x * 0.96 + a2.y * 0.28);
        float2 n2 = a1 * 0.9 + a2 * 1.1 + (w3.rg - 0.5) * 0.45 * saturate(1.0 - dist / 500.0) + (w4.rg - 0.5) * 0.32 * saturate(1.0 - dist / 120.0);
        float k = lerp(0.55, 0.18, saturate(dist / 8000.0));
        // buyuk dalgalar (analitik egim) + kucuk kirisiklik (doku); sig suda / limanda sonumlu
        float damp = FlWaveDamp(i.color.a);
        float2 wg;
        float wh = FlWaveH(p, dist, wg) * damp;
        wg *= damp;
        waveCrest = wh / max(_FlSea.x * damp, 0.05);
        float rip = lerp(1.0, 0.7, saturate(_FlSea.x / 0.9));
        N = normalize(float3(-wg.x + n2.x * k * rip, 1.0, -wg.y + n2.y * k * rip));
        float shallow = 1.0 - i.color.a;            // kose alfa = derinlik
        foam = saturate((shallow - 0.9) * 10.0) * saturate(w1.b * 1.6 + w3.b * 0.8 - 0.35);
        // dalga tepelerinde beyaz kopuk (ruzgarli denizde artar), uzakta soner
        float crest = saturate((wh / max(_FlSea.x * 0.9, 0.05) - 0.45) * 2.2) * _FlSea.y;
        foam = max(foam, crest * saturate(w1.b * 1.3 + w3.b * 0.9 - 0.25) * saturate(1.0 - dist / 1500.0));
        rough = 0.05;
    }

    float ndl = dot(N, L);
    float diff = saturate(ndl);
    if (isPlant > 0.5) diff = saturate(ndl * 0.7 + 0.3);
    if (isCloud > 0.5) diff = saturate(ndl * 0.5 + 0.5);
    float sunVis = diff * shadow;

    // yarim kure ortam isigi + basit ortam kapamasi (asagi bakan yuzeyler karanlik)
    float3 skyAmb = _FlSkyCol.rgb * 0.75 + _FlHorizonCol.rgb * 0.35;
    float3 amb = lerp(_FlGroundCol.rgb, skyAmb, N.y * 0.5 + 0.5) * 1.35;
    amb *= lerp(0.85, 1.0, shadow);                 // golgede ortam biraz azalir

    float nv = saturate(dot(N, V));
    float3 F0 = lerp(float3(0.04, 0.04, 0.04), albedo, metal);
    float fres = pow(1.0 - nv, 5.0);
    float3 F = F0 + (1.0 - F0) * fres;

    float3 H = normalize(L + V);
    float nh = saturate(dot(N, H));
    float spec = min(FlGGX(nh, rough) * 0.25, 40.0);

    float3 col = albedo * (1.0 - metal) * (sunVis * _FlSunCol.rgb + amb);
    col += spec * F * _FlSunCol.rgb * sunVis;

    float3 R = reflect(-V, N);
    float3 env = FlSkyColor(R);
    float coatK = 0.55;
    if (_FlStudio.x > 0.5 && isWater < 0.5 && isGround < 0.5 && (coat > 0.5 || isGlass > 0.5 || (metal > 0.45 && _FlStudio.x < 1.5)))
    {
        env = lerp(env, FlGlossEnv(R, (coat > 0.5 || isGlass > 0.5) ? 0.04 : rough), _FlStudio.y);
        coatK = lerp(0.55, 1.0, _FlStudio.y);
    }
    float envK = (1.0 - rough) * (1.0 - rough);
    col += env * F * envK * (0.5 + 0.5 * metal) * lerp(0.6, 1.0, shadow);
    // vernik (araba boyasi gibi parlak kat)
    float coatSpec = min(FlGGX(nh, 0.08) * 0.25, 60.0);
    col += (env * (0.04 + 0.96 * fres) * coatK + coatSpec * 0.04 * _FlSunCol.rgb * sunVis) * coat;

    if (isGlass > 0.5)
    {
        col = albedo * 0.2 + env * (0.1 + 0.9 * fres) + coatSpec * 0.05 * _FlSunCol.rgb * sunVis;
    }
    if (isWater > 0.5)
    {
        float3 deep = albedo;
        float3 sky = FlSkyColor(R);
        float wf = 0.02 + 0.98 * pow(1.0 - nv, 5.0);
        float3 body = deep * (0.25 + 0.75 * saturate(L.y)) * (_FlSunCol.rgb * 0.45 * lerp(0.6, 1.0, shadow) + amb);
        // isik suya girer: dalga tepelerinde turkuaz parlama
        body += deep * pow(saturate(dot(-V, L) * 0.5 + 0.5), 4.0) * 0.25 * _FlSunCol.rgb;
        // dalga yamaclari: gunese bakan yuzler acik, arkalar koyu (yukaridan bakinca da dalga dokusu gorunur)
        float2 sl = N.xz / max(N.y, 0.3);
        float2 Ld = normalize(L.xz + 1e-4);
        body *= saturate(1.0 + dot(sl, Ld) * 1.1 - length(sl) * 0.2);
        // dalga tepeleri: gunes karsidayken isik ince tepeden gecer (alt yuzey sacilmasi): turkuaz parlama
        float sss = pow(saturate(dot(V, -normalize(L + N * 0.55))), 3.0) * saturate(waveCrest * 0.6 + 0.35);
        body += float3(0.05, 0.4, 0.36) * sss * _FlSunCol.rgb * 0.32 * shadow;
        // berrak sig su (kumsal / resif; liman suyu haric): dipte gunes kostikleri, su daha net gorunur
        float clearW = saturate((i.color.g - 0.5) / 0.3) * saturate(1.0 - dist / 240.0);
        if (clearW > 0.01)
        {
            float cs = FlCaustic(i.posWS.xz + N.xz * 0.8, _Time.y);
            body += _FlSunCol.rgb * cs * clearW * 0.3 * saturate(L.y * 1.6) * shadow;
        }
        col = lerp(body, sky, wf);
        // gunes parlamasi: uzakta (ve kopukte) yumusar; tek piksellik asiri parlak noktalar titresim yapmaz
        float gr = lerp(0.07, 0.24, saturate(dist / 600.0));
        col += _FlSunCol.rgb * min(FlGGX(saturate(dot(N, H)), gr) * 0.08, lerp(12.0, 3.0, saturate(dist / 1500.0))) * shadow * (1.0 - foam);
        col = lerp(col, (amb + _FlSunCol.rgb * saturate(L.y)) * 0.9, foam);
    }
    if (isCloud > 0.5)
    {
        col = albedo * (diff * _FlSunCol.rgb * 0.85 + amb * 1.1) + _FlSunCol.rgb * pow(1.0 - nv, 3.0) * 0.25;
    }

    col += emisAdd;
    col += _Flash.rgb * _Flash.a;          // vurgulama / carpma parlamasi (araba bulmacasi)
    col = FlApplyFog(col, i.posWS, camPos);
    // NaN / sonsuz koruma: tek bir bozuk piksel bile parlama (bloom) ile tum ekrana yayilir
    if (any(isnan(col)) || any(isinf(col))) col = float3(0.0, 0.0, 0.0);
    return clamp(col, 0.0, 64.0);
}
#endif
