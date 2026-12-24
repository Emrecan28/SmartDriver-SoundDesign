using UnityEngine;

/// <summary>
/// Teknenin surekli sesi (ses is parcaciginda uretilir): egzozu suya veren motor, govdenin yardigi su ve kopuk,
/// patlayan kabarciklar, donuste dis taraftaki dalga, ruzgar, yelken cirpinmasi, kiyida kirilan dalga.
/// Tek seferlik sesler (duduk, zil, darbe, marti, telsiz) Sfx kliplerinden calar.
/// </summary>
public sealed class BoatVoice
{
    public volatile float Rpm = 700f, Load, Speed, Rev, Flank, Helm, Carve, CarvePan, Wind, WindPan, Luff, Surf, Master = 1f;

    private struct Bubble { public float P, Hz, Up, E, K, L, R; }

    private readonly float _rate;
    private readonly int _kind;               // 0 surat teknesi, 1 buyuk gemi, 2 yelkenli
    private readonly PulseEngine _eng;
    private readonly Surround _air;
    private readonly Bubble[] _bub = new Bubble[7];
    private SoundLab.Svf _waL, _waR, _foL, _foR, _laL, _laR, _caL, _caR, _cvL, _cvR, _wiL, _wiR, _whL, _whR, _lu, _suL, _suR, _shL, _shR, _tu;
    private float _rpm = 700f, _load, _rev, _fl, _cv, _wi, _lf, _sf, _mas, _gust, _lap, _lap2, _boost, _flap;
    private double _pSurf, _pFlap, _pCav;
    private uint _s = 88172645u;

    public BoatVoice(float rate, int kind)
    {
        _rate = rate;
        _kind = kind;
        _eng = kind == 1
            ? new PulseEngine(rate) { Cyl = 6, Pipe = 5.2f, Header = 1.3f, Reflect = 0.5f, Cut = 620f, Rough = 0.1f, Air = 0.45f, Intake = 0.16f, Clatter = 0.3f, Drive = 1.5f }
            : kind == 2
            ? new PulseEngine(rate) { Cyl = 3, Pipe = 1.5f, Header = 0.5f, Reflect = 0.45f, Cut = 850f, Rough = 0.16f, Air = 0.5f, Intake = 0.14f, Clatter = 0.34f, Drive = 1.4f, Water = 0.8f }
            : new PulseEngine(rate) { Cyl = 8, Bank = new[] { 0, 1, 1, 0, 1, 0, 0, 1 }, Pipe = 1.7f, Header = 0.7f, Reflect = 0.5f, Cut = 1250f, Rough = 0.15f, Air = 0.45f, Intake = 0.24f, Clatter = 0.08f, Drive = 1.7f, Water = 0.7f };
        _eng.Build();
        _air = new Surround(rate, 1.7f, 0.3f);
    }

    private float Rnd() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return (_s & 0xFFFFFF) / 8388608f - 1f; }
    private static float Sin(double p) => (float)System.Math.Sin(p * 6.283185307179586);
    private float Bp(float hz, float q) => 1.73f / q * Mathf.Sqrt(_rate * 0.5f * q / (1.57f * hz));

    public void Render(float[] data, int ch)
    {
        int frames = data.Length / Mathf.Max(1, ch);
        float block = frames / _rate;
        _rpm += (Rpm - _rpm) * Mathf.Min(1f, block * 16f);
        _load += (Load - _load) * Mathf.Min(1f, block * 10f);
        _rev += (Rev - _rev) * Mathf.Min(1f, block * 6f);
        _fl += (Flank - _fl) * Mathf.Min(1f, block * 3f);
        _cv += (Carve - _cv) * Mathf.Min(1f, block * 6f);
        _wi += (Wind - _wi) * Mathf.Min(1f, block * 2f);
        _lf += (Luff - _lf) * Mathf.Min(1f, block * 3f);
        _sf += (Surf - _sf) * Mathf.Min(1f, block * 0.8f);
        _boost += (_load - _boost) * Mathf.Min(1f, block * 1.2f);
        float spd = Speed, sp2 = spd * spd, helm = Helm > 0.5f ? 1.2f : 0.9f;
        float rpm = _rpm * (_kind == 1 ? 0.42f : _kind == 2 ? 0.6f : 1f), ld = Mathf.Lerp(0.16f, 1f, _load);
        _eng.Shape(rpm, ld);
        float gEn = (_kind == 1 ? 0.3f : _kind == 2 ? 0.2f : 0.3f) * helm;
        _tu.Set(2600f + 2400f * _boost, 15f, _rate);
        float gTu = _kind == 1 ? Bp(3500f, 15f) * 0.008f * _boost * _boost : 0f;

        float waHz = 420f + 1000f * spd;
        _waL.Set(waHz, 0.6f, _rate); _waR.Set(waHz * 1.08f, 0.6f, _rate);
        _foL.Set(3300f + 900f * spd, 0.6f, _rate); _foR.Set(3700f + 900f * spd, 0.6f, _rate);
        _laL.Set(360f, 0.9f, _rate); _laR.Set(420f, 0.9f, _rate);
        float gWa = Bp(waHz, 0.6f) * (0.004f + 0.085f * sp2), gFo = Bp(3600f, 0.6f) * (0.0015f + 0.034f * sp2), gLa = Bp(390f, 0.9f) * 0.035f * (1f - 0.8f * spd);
        _caL.Set(520f, 0.9f, _rate); _caR.Set(600f, 0.9f, _rate);
        float gCa = Bp(560f, 0.9f) * 0.075f * _rev;
        _cvL.Set(1700f, 0.6f, _rate); _cvR.Set(1850f, 0.6f, _rate);
        float gCv = Bp(1750f, 0.6f) * _cv * (0.02f + 0.075f * spd), cL = 1f - Mathf.Max(0f, CarvePan), cR = 1f + Mathf.Min(0f, CarvePan);
        float wHz = 360f + 700f * _wi + 700f * _fl, gWi = Bp(wHz, 0.6f) * (0.006f + 0.045f * _wi * _wi + 0.06f * _fl) * helm, wL = 1f - Mathf.Max(0f, WindPan), wR = 1f + Mathf.Min(0f, WindPan);
        _wiL.Set(wHz, 0.6f, _rate); _wiR.Set(wHz * 1.1f, 0.6f, _rate);
        _whL.Set(wHz * 2.7f, 5f, _rate); _whR.Set(wHz * 2.9f, 5f, _rate);
        float gWh = Bp(wHz * 2.8f, 5f) * 0.012f * _wi * _wi;               // tellerde hafif islik
        _lu.Set(900f, 0.7f, _rate);
        float gLu = Bp(900f, 0.7f) * Mathf.Max(0f, _lf - 0.12f) * 0.12f;
        float su = (float)_pSurf, wave = Mathf.Min(1f, su / 0.16f), fall = Mathf.Exp(-Mathf.Max(0f, su - 0.16f) * 4.2f), sw = wave * wave * fall;
        _suL.Set(240f + 1300f * sw, 0.6f, _rate); _suR.Set(280f + 1400f * sw, 0.6f, _rate);
        _shL.Set(3800f, 0.6f, _rate); _shR.Set(4300f, 0.6f, _rate);
        float gSu = Bp(700f, 0.6f) * _sf * (0.012f + 0.085f * sw), gSh = Bp(4000f, 0.6f) * _sf * 0.045f * sw * Mathf.Clamp01((su - 0.1f) * 9f);
        _pSurf += block / 7.3f;
        if (_pSurf >= 1.0) _pSurf -= 1.0;
        double cav = rpm / 60.0 * 1.5 / _rate, fr = (3.4 + 4.2 * _lf) / _rate;
        float dt = 1f / _rate, mk = 1f - Mathf.Exp(-dt / 0.02f), master = Master;
        float rate01 = (0.9f + 9f * spd + 6f * _rev + 7f * _sf * sw) * 64f * dt;      // 64 ornekte bir kabarcik olasiligi

        for (int i = 0, n = 0; i < data.Length; i += ch, n++)
        {
            float a = Rnd(), b = Rnd();
            _mas += (master - _mas) * mk;
            _gust += (b - _gust) * 0.00009f;
            _lap += (a - _lap) * 0.00022f; _lap2 += (b - _lap2) * 0.00022f;
            _eng.Tick(ld, 0f, out float l, out float r);
            l *= gEn; r *= gEn;
            if (gTu > 0f) { _tu.Tick(a); l += _tu.Band * gTu; r += _tu.Band * gTu; }
            if (gCa > 0.0001f)
            {
                _pCav += cav;
                if (_pCav >= 1.0) _pCav -= 1.0;
                _caL.Tick(a); _caR.Tick(b);
                float am = 0.65f + 0.35f * Sin(_pCav);
                l += _caL.Band * gCa * am; r += _caR.Band * gCa * am;
            }
            _air.Tick(ref l, ref r);

            // su: govde boyunca akan ses, ustunde kopuk; dururken bordayi yalayan kucuk dalgalar
            _waL.Tick(a); _waR.Tick(b); _foL.Tick(b); _foR.Tick(a); _laL.Tick(a); _laR.Tick(b);
            float lo = Mathf.Clamp01(_lap * 55f), ro = Mathf.Clamp01(_lap2 * 55f), sl = 1f + _lap * 14f, sr = 1f + _lap2 * 14f;
            l += (_waL.Band * gWa + _foL.Band * gFo) * sl + _laL.Band * gLa * lo * lo;
            r += (_waR.Band * gWa + _foR.Band * gFo) * sr + _laR.Band * gLa * ro * ro;
            if ((n & 63) == 0 && Mathf.Abs(a) < rate01) Spawn(spd);
            for (int k = 0; k < _bub.Length; k++)
            {
                if (_bub[k].E < 0.001f) continue;
                _bub[k].P += _bub[k].Hz * dt;
                if (_bub[k].P >= 1f) _bub[k].P -= 1f;
                _bub[k].Hz *= _bub[k].Up; _bub[k].E *= _bub[k].K;
                float v = Mathf.Sin(_bub[k].P * 6.2831853f) * _bub[k].E;
                l += v * _bub[k].L; r += v * _bub[k].R;
            }
            if (gCv > 0.0001f) { _cvL.Tick(a); _cvR.Tick(b); l += _cvL.Band * gCv * cL; r += _cvR.Band * gCv * cR; }
            _wiL.Tick(b); _wiR.Tick(a); _whL.Tick(a); _whR.Tick(b);
            float gu = Mathf.Clamp(1f + _gust * 26f, 0.45f, 1.7f);
            l += (_wiL.Band * gWi + _whL.Band * gWh * gu) * gu * wL; r += (_wiR.Band * gWi + _whR.Band * gWh * gu) * gu * wR;
            if (gLu > 0.0001f)
            {
                _pFlap += fr * (1f + _gust * 20f);
                if (_pFlap >= 1.0) { _pFlap -= 1.0; _flap = 0.6f + 0.4f * a; }     // bez her dalgada farkli sertlikte saklar
                float u = (float)_pFlap;
                _lu.Tick(a);
                float v = _lu.Band * gLu * _flap * (0.12f + Mathf.Exp(-u * 9f) + 0.45f * Mathf.Exp(-Mathf.Abs(u - 0.55f) * 16f));
                l += v * wL; r += v * wR;
            }
            if (_sf > 0.003f)
            {
                _suL.Tick(a); _suR.Tick(b); _shL.Tick(b); _shR.Tick(a);
                l += _suL.Band * gSu + _shL.Band * gSh; r += _suR.Band * gSu + _shR.Band * gSh;
            }
            l = SoundLab.Soft(l * 1.6f) * _mas;
            r = SoundLab.Soft(r * 1.6f) * _mas;
            if (ch == 1) { data[i] = (l + r) * 0.5f; continue; }
            data[i] = l; data[i + 1] = r;
            for (int c = 2; c < ch; c++) data[i + c] = 0f;
        }
    }

    /// <summary>Suda patlayan kabarcik: perdesi yukselen, cok kisa tin.</summary>
    private void Spawn(float spd)
    {
        for (int k = 0; k < _bub.Length; k++)
        {
            if (_bub[k].E >= 0.001f) continue;
            float hz = 420f * Mathf.Pow(5.5f, Mathf.Abs(Rnd())), d = 0.02f * Mathf.Sqrt(900f / hz), p = Rnd() * 0.8f, g = (0.012f + 0.02f * Mathf.Abs(Rnd())) * (1f + spd);
            _bub[k] = new Bubble { Hz = hz, Up = 1f + 0.35f / (d * _rate) * 0.5f, E = g, K = Mathf.Exp(-1f / (d * _rate)), L = Mathf.Sqrt(1f - p), R = Mathf.Sqrt(1f + p) };
            return;
        }
    }
}
