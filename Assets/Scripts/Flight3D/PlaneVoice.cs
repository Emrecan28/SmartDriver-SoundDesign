using UnityEngine;

/// <summary>
/// Ucagin surekli sesi (ses is parcaciginda uretilir).
///  - Jet: iki kanala ayri hisirti veren egzoz ugultusu, govdeyi titreten bas, kanat gecis tonu + cevresindeki dar bantli hava,
///    kalkis gucunde fan paletlerinin "testere"si; savas ucaginda art yakici catirtisi.
///  - Pervane: her palanin gecisi ayri bir basinc darbesi; cift motorluda sol ve sag motor hafif farkli devirde.
///  - Pistonlu: alti silindirli PulseEngine + pervane.
///  - Ruzgar, pist gurultusu (beton derzleriyle), fren.
/// Tekerlek, takim, ikaz ve telsiz sesleri Sfx kliplerinden calar.
/// </summary>
public sealed class PlaneVoice
{
    public volatile int Type;                 // FlAudio.Engine
    public volatile float N1 = 0.2f, Air, Ground, Cockpit, Rev, Brake, Mach, Load = 1f, Turn, TurnPan, Master = 1f;

    private const int Blades = 22;
    private readonly float _rate;
    private readonly float[] _fan = new float[Blades], _prop = new float[8];
    private readonly PulseEngine _pis;
    private readonly Surround _air;
    private SoundLab.Svf _roL, _roR, _teL, _teR, _low, _fnL, _fnR, _saw, _tuL, _tuR, _crL, _crR, _wiL, _wiR, _hiL, _hiR, _gr, _tyL, _tyR, _brL, _brR, _swL, _swR;
    private float _n1 = 0.2f, _rev, _brk, _trn, _pan, _mas, _wob, _gust, _hold, _crk = 0.5f, _joint;
    private double _pFan, _pShaft, _pTurb, _pA, _pB, _pJoint, _t;
    private uint _s = 2463534242u;

    public PlaneVoice(float rate)
    {
        _rate = rate;
        for (int i = 0; i < Blades; i++) _fan[i] = 0.65f + 0.35f * Rnd();
        for (int i = 0; i < _prop.Length; i++) _prop[i] = 1f + 0.12f * Rnd();
        _pis = new PulseEngine(rate) { Cyl = 6, Pipe = 0.9f, Header = 0.5f, Reflect = 0.42f, Cut = 2100f, Rough = 0.14f, Air = 0.4f, Intake = 0.3f, Clatter = 0.12f, Drive = 1.5f };
        _pis.Build();
        _air = new Surround(rate, 1.4f, 0.3f);
    }

    private float Rnd() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return (_s & 0xFFFFFF) / 8388608f - 1f; }
    private static float Sin(double p) => (float)System.Math.Sin(p * 6.283185307179586);

    /// <summary>Beyaz gurultunun bu filtreden 1 RMS cikmasi icin gereken carpan.</summary>
    private float Lp(float hz) => 1.73f * Mathf.Sqrt(_rate * 0.5f / (1.1f * hz));
    private float Bp(float hz, float q) => 1.73f / q * Mathf.Sqrt(_rate * 0.5f * q / (1.57f * hz));

    public void Render(float[] data, int ch)
    {
        int frames = data.Length / Mathf.Max(1, ch);
        float block = frames / _rate;
        _n1 += (N1 - _n1) * Mathf.Min(1f, block * 14f);
        _trn += (Turn - _trn) * Mathf.Min(1f, block * 5f);
        _pan += (TurnPan - _pan) * Mathf.Min(1f, block * 4f);
        _rev += (Rev - _rev) * Mathf.Min(1f, block * 5f);
        _brk += (Brake - _brk) * Mathf.Min(1f, block * 8f);
        float air = Air, gnd = Ground, rev = _rev;
        bool mil = Type == (int)FlAudio.Engine.Military, tprop = Type == (int)FlAudio.Engine.Turboprop, pis = Type == (int)FlAudio.Engine.Piston, jet = !tprop && !pis;
        float on = Mathf.Clamp01(_n1 / 0.08f), thr = Mathf.Clamp01((_n1 - 0.2f) / 0.8f), ck = Cockpit > 0.5f ? 1f : 0f, eng = on * (1f - 0.42f * ck);
        float buffet = mil ? Mathf.Clamp01(1f - Mathf.Abs(Mach - 0.99f) / 0.1f) : 0f, gHum = mil ? Mathf.Clamp01((Load - 3f) / 5f) : 0f;
        float burn = mil ? Mathf.Clamp01((thr - 0.8f) / 0.2f) : 0f;

        // kokpitte tizler kesilir
        float dark = 1f - 0.45f * ck;
        float roHz = ((mil ? 330f : 250f) + (mil ? 1500f : 1050f) * thr * thr + 350f * rev) * dark, teHz = (900f + 1900f * thr + 400f * rev) * dark;
        _roL.Set(roHz, 0.6f, _rate); _roR.Set(roHz * 1.05f, 0.6f, _rate);
        _teL.Set(teHz, 0.7f, _rate); _teR.Set(teHz * 1.08f, 0.7f, _rate);
        _low.Set(mil ? 95f : 78f, 0.8f, _rate);
        float gRo = Lp(roHz) * (0.024f + (mil ? 0.115f : 0.095f) * Mathf.Pow(thr, 1.35f) + 0.07f * rev * (0.4f + thr)) * eng;
        float gTe = Bp(teHz, 0.7f) * (0.006f + (mil ? 0.075f : 0.055f) * thr * thr + 0.04f * rev) * eng;
        float gLo = Lp(85f) * ((mil ? 0.1f : 0.07f) * thr * thr + 0.012f + 0.05f * rev + 0.05f * burn + 0.07f * buffet + 0.03f * gHum) * on;
        float fanF = 620f + 2300f * _n1;
        _fnL.Set(fanF, 13f, _rate); _fnR.Set(fanF * 1.015f, 13f, _rate);
        float gFan = (0.012f + 0.02f * thr) * (mil ? 0.6f : 1f) * eng, gFn = Bp(fanF, 13f) * gFan * 0.9f;
        float shaft = 42f + 62f * _n1, gSaw = Mathf.Clamp01((thr - 0.6f) / 0.4f) * (mil ? 0.035f : 0.06f) * eng;
        _saw.Set(1150f * dark, 0.8f, _rate);
        float tuHz = tprop ? 3300f + 2600f * _n1 : 5200f + 2600f * _n1;
        _tuL.Set(tuHz, 18f, _rate); _tuR.Set(tuHz * 1.012f, 18f, _rate);
        float gTu = Bp(tuHz, 18f) * (tprop ? 0.012f + 0.016f * thr : 0.005f + 0.006f * thr) * eng * (1f - 0.5f * ck);
        _crL.Set(1500f, 0.6f, _rate); _crR.Set(1650f, 0.6f, _rate);
        float gCr = Bp(1500f, 0.6f) * 0.075f * burn * (1f - 0.4f * ck);

        float rpm = tprop ? 1050f + 1000f * _n1 : 800f + 1900f * _n1;
        double bl = rpm / 60.0 * (tprop ? 6.0 : 3.0) / _rate;
        float gPr = (tprop ? 0.13f + 0.24f * thr : 0.12f + 0.22f * thr) * eng, sharp = 3f + 7f * thr;
        float mean = 0.4f / Mathf.Sqrt(sharp) * (1f + 0.125f / sharp);
        _swL.Set(900f + 900f * thr, 0.7f, _rate); _swR.Set(960f + 900f * thr, 0.7f, _rate);
        float gSw = Bp(1200f, 0.7f) * (0.03f + 0.07f * thr) * eng;
        if (pis) _pis.Shape(rpm, Mathf.Lerp(0.25f, 1f, thr));

        float wiHz = 380f + 1100f * air, gWi = Bp(wiHz, 0.6f) * (air * air * (ck > 0f ? 0.1f : 0.07f) * (1f + 0.9f * _trn) + buffet * 0.03f + gHum * 0.015f);
        _wiL.Set(wiHz, 0.6f, _rate); _wiR.Set(wiHz * 1.09f, 0.6f, _rate);
        _hiL.Set(3600f, 0.6f, _rate); _hiR.Set(3900f, 0.6f, _rate);
        float gHi = Bp(3600f, 0.6f) * air * air * (ck > 0f ? 0.03f : 0.02f) * (1f + _trn);
        _gr.Set(105f, 0.8f, _rate); _tyL.Set(480f + 500f * gnd, 0.7f, _rate); _tyR.Set(520f + 500f * gnd, 0.7f, _rate);
        float gGr = Lp(105f) * gnd * 0.09f, gTy = Bp(700f, 0.7f) * gnd * gnd * 0.05f, jn = gnd * 60f / 7.5f / _rate;
        _brL.Set(820f, 1.1f, _rate); _brR.Set(900f, 1.1f, _rate);
        float gBr = Bp(850f, 1.1f) * _brk * 0.06f;
        float tl = 1f - Mathf.Max(0f, _pan), tr = 1f + Mathf.Min(0f, _pan), jd = Mathf.Exp(-1f / (0.028f * _rate)), dt = 1f / _rate, mk = 1f - Mathf.Exp(-dt / 0.02f), master = Master;

        for (int i = 0; i < data.Length; i += ch)
        {
            float a = Rnd(), b = Rnd(), l = 0f, r = 0f;
            _t += dt;
            _wob += (a - _wob) * 0.0008f;
            _gust += (b - _gust) * 0.00012f;
            _mas += (master - _mas) * mk;
            if (jet || tprop)
            {
                float k = tprop ? 0.4f : 1f, fl = rev > 0.01f ? 1f + rev * 0.3f * Sin(_t * 27.0) : 1f;
                _roL.Tick(a); _roR.Tick(b); _teL.Tick(b); _teR.Tick(a);
                l += (_roL.Low * gRo + _teL.Band * gTe) * k * fl;
                r += (_roR.Low * gRo + _teR.Band * gTe) * k * fl;
                _tuL.Tick(a); _tuR.Tick(b);
                l += _tuL.Band * gTu; r += _tuR.Band * gTu;
            }
            if (jet)
            {
                _low.Tick(a + b);
                float lo = _low.Low * gLo * 0.7f;
                _pFan += fanF * (1f + _wob * 0.12f) * dt;
                if (_pFan >= 1.0) _pFan -= 1.0;
                float s2 = Sin(_pFan * 2.0) * 0.3f, sh = 0.75f + 6f * _wob;
                _fnL.Tick(a); _fnR.Tick(b);
                l += lo + (Sin(_pFan) + s2) * gFan * sh + _fnL.Band * gFn;
                r += lo + (Sin(_pFan + 0.21) + s2) * gFan * sh + _fnR.Band * gFn;
                if (gSaw > 0.0005f)
                {
                    _pShaft += shaft * dt;
                    if (_pShaft >= 1.0) _pShaft -= 1.0;
                    float x = (float)_pShaft * Blades;
                    int n = Mathf.Min(Blades - 1, (int)x);
                    _saw.Tick((1f - 2f * (x - n)) * _fan[n]);
                    float v = _saw.Band * gSaw;
                    l += v; r += v;
                }
                if (burn > 0.001f)
                {
                    // art yakici: basinc sivri tepelerle dalgalanir, "yirtilma" gibi duyulur
                    if (--_hold <= 0f) { _crk = 0.35f + 1.1f * a * a; _hold = 40f + 260f * Mathf.Abs(b); }
                    _crL.Tick(a); _crR.Tick(b);
                    float x = _crL.Band * gCr * _crk, y = _crR.Band * gCr * _crk;
                    l += x + 5f * x * Mathf.Abs(x); r += y + 5f * y * Mathf.Abs(y);
                }
            }
            else
            {
                _pA += bl;
                if (_pA >= _prop.Length) _pA -= _prop.Length;
                float p1 = (Mathf.Exp(sharp * (Sin(_pA + 0.25) - 1f)) - mean) * _prop[(int)_pA], p2 = p1;
                if (tprop)
                {
                    _pB += bl * 1.011;
                    if (_pB >= _prop.Length) _pB -= _prop.Length;
                    p2 = (Mathf.Exp(sharp * (Sin(_pB + 0.25) - 1f)) - mean) * _prop[(int)_pB];
                }
                _swL.Tick(a); _swR.Tick(b);
                l += (p1 * 0.7f + p2 * 0.3f) * gPr + _swL.Band * gSw * (0.35f + p1);
                r += (p2 * 0.7f + p1 * 0.3f) * gPr + _swR.Band * gSw * (0.35f + p2);
                if (pis)
                {
                    _pis.Tick(Mathf.Lerp(0.25f, 1f, thr), 1f - on, out float x, out float y);
                    l += x * 0.2f * eng; r += y * 0.2f * eng;
                }
            }
            _air.Tick(ref l, ref r);

            float gu = Mathf.Clamp(1f + _gust * 22f, 0.55f, 1.6f);
            _wiL.Tick(b); _wiR.Tick(a); _hiL.Tick(a); _hiR.Tick(b);
            l += (_wiL.Band * gWi + _hiL.Band * gHi) * gu * tl;
            r += (_wiR.Band * gWi + _hiR.Band * gHi) * gu * tr;
            if (gnd > 0.002f)
            {
                _pJoint += jn;
                if (_pJoint >= 1.0) { _pJoint -= 1.0; _joint = 0.7f + 0.3f * a; }
                _joint *= jd;
                _gr.Tick(a); _tyL.Tick(a); _tyR.Tick(b);
                float g = _gr.Low * gGr * (1f + 2.2f * _joint);
                l += g + _tyL.Band * gTy * (1f + _joint); r += g + _tyR.Band * gTy * (1f + _joint);
                if (gBr > 0.0001f) { _brL.Tick(a); _brR.Tick(b); l += _brL.Band * gBr; r += _brR.Band * gBr; }
            }
            l = SoundLab.Soft(l * 1.05f) * _mas;
            r = SoundLab.Soft(r * 1.05f) * _mas;
            if (ch == 1) { data[i] = (l + r) * 0.5f; continue; }
            data[i] = l; data[i + 1] = r;
            for (int c = 2; c < ch; c++) data[i + c] = 0f;
        }
        if (_t > 1000.0) _t -= 1000.0;
    }
}
