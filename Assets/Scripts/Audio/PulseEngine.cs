using UnityEngine;

/// <summary>
/// Pistonlu motorun ses modeli (araba, pervaneli ucak, tekne ortak). Gercek motordaki sirayla kurulur:
/// her ateslemede silindirden bir basinc darbesi cikar -> darbeler atesleme sirasina gore sol / sag egzoz koluna dagilir
/// (V8'in homurtusu buradan gelir) -> egzoz borusunda gidip gelen dalga (geciktirme hatti) tinlar -> susturucu tizleri keser.
/// Ustune emis hisirtisi ve supap tikirtisi eklenir. Ses is parcaciginda ornek ornek calisir; bellek ayirmaz.
/// </summary>
public sealed class PulseEngine
{
    public int Cyl = 4;
    public int[] Bank;                 // atesleme sirasinda hangi kol (0 / 1); bos: tek kol
    public float Pipe = 3f;            // egzoz borusu (m)
    public float Header = 0.7f;        // manifold (m)
    public float Reflect = 0.55f;      // borunun tinlamasi
    public float Cut = 1400f;          // susturucu: tam gazda kesim (Hz)
    public float Rough = 0.12f;        // silindirler arasi fark
    public float Air = 0.35f;          // darbenin icindeki akis gurultusu
    public float Intake = 0.3f, Clatter = 0.1f, Drive = 1.5f;
    public float Water;                // 0..1: egzoz suyun altindan / icinden cikar (tekne)
    public bool Pops;

    private readonly float _rate;
    private readonly float[][] _pipe = new float[2][], _head = new float[2][];
    private readonly int[] _pi = new int[2], _hi = new int[2];
    private readonly float[] _dec = new float[2], _att = new float[2], _plp = new float[2];
    private SoundLab.Svf _m0, _m1, _in, _cl, _dcL, _dcR, _wat;
    private float[] _tab;
    private int _i, _popLeft;
    private double _phase;
    private float _lev = 0.02f, _g = 1f, _kd, _ka, _step, _tick, _bub = 1f, _bubT = 1f;
    private uint _s = 747796405u;

    public PulseEngine(float rate) { _rate = rate; }

    /// <summary>Ayarlar degisince cagrilir (ana is parcacigi, ses baslamadan).</summary>
    public void Build()
    {
        for (int b = 0; b < 2; b++)
        {
            float k = b == 0 ? 1f : 1.06f;                                   // iki kol tam esit uzunlukta olmaz
            _pipe[b] = new float[Mathf.Max(8, (int)(2f * Pipe * k / 480f * _rate))];
            _head[b] = new float[Mathf.Max(4, (int)(2f * Header * k / 560f * _rate))];
            _pi[b] = _hi[b] = 0;
        }
        _tab = new float[Mathf.Max(1, Cyl)];
        for (int i = 0; i < _tab.Length; i++) _tab[i] = 1f + Rough * Rnd();
        _dcL.Set(62f, 0.7f, _rate); _dcR.Set(62f, 0.7f, _rate); _cl.Set(3400f, 0.9f, _rate); _wat.Set(9f, 0.7f, _rate);
    }

    public float Rnd()
    {
        _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5;
        return (_s & 0xFFFFFF) / 8388608f - 1f;
    }

    public void Burble(float seconds) { if (Pops) _popLeft = Mathf.Max(_popLeft, (int)(seconds * _rate)); }

    /// <summary>Her 32 ornekte bir: devir ve gaza bagli filtre ayarlari.</summary>
    public void Shape(float rpm, float load)
    {
        float fire = Mathf.Max(4f, rpm / 60f * Cyl * 0.5f);
        _step = fire / _rate;
        float td = Mathf.Clamp(0.17f / fire * (Bank != null ? 1.5f : 1f), 0.0007f, 0.0075f);
        _kd = Mathf.Exp(-1f / (td * _rate));
        _ka = Mathf.Exp(-1f / (td * 0.09f * _rate));
        float cut = Mathf.Clamp(Cut * (0.65f + 1.15f * load) + rpm * 0.14f, 90f, _rate * 0.3f);
        _m0.Set(cut, 0.8f, _rate); _m1.Set(cut * 1.05f, 0.8f, _rate);
        _in.Set(150f + rpm * 0.055f, 1.5f, _rate);
        // devirle ve arabayla degisen ham seviyeyi yaklastir: rolanti duyulur, ust devir ezilmez
        _g = Mathf.Pow(0.3f / Mathf.Sqrt(_lev + 1e-4f), 0.7f) * (0.55f + 0.45f * load);
    }

    public void Tick(float load, float cut, out float l, out float r)
    {
        float n = Rnd();
        _phase += _step;
        if (_phase >= 1.0)
        {
            _phase -= 1.0;
            _i = (_i + 1) % Cyl;
            int b = Bank != null ? Bank[_i % Bank.Length] : 0;
            float frac = _step > 0f ? (float)_phase / _step : 0f;             // atesleme iki ornek arasina duser: cizirti olmasin
            float a = (1f - cut) * _tab[_i] * (1f + Rough * (1.1f - 0.7f * load) * Rnd()) * (0.34f + 0.66f * load);
            if (_popLeft > 0 && Rnd() > 0.3f) a += 1.1f + 0.9f * Rnd();         // yanmamis yakit egzozda tutusur
            _dec[b] += a * Mathf.Pow(_kd, frac);
            _att[b] += a * Mathf.Pow(_ka, frac);
            _tick = 1f;
            if (Water > 0f) _bubT = 1f - Water * 0.55f * (0.5f + 0.5f * Rnd());
        }
        if (_popLeft > 0) _popLeft--;
        _tick *= 0.9955f;
        if (Water > 0f) { _wat.Tick(n * 9f); _bub += (_bubT * (1f + Water * Mathf.Clamp(_wat.Low, -0.5f, 0.5f)) - _bub) * 0.004f; }

        float o0 = Side(0, n), o1 = Bank != null ? Side(1, n) : 0f;
        _m0.Tick(o0);
        float open = 0.05f + 0.13f * load, a0 = _m0.Low + 0.6f * _m0.Band + open * _m0.High, a1 = a0;
        if (Bank != null) { _m1.Tick(o1); a1 = _m1.Low + 0.6f * _m1.Band + open * _m1.High; }
        float pulse = _dec[0] - _att[0] + _dec[1] - _att[1];
        _in.Tick(n * (0.25f + pulse) + pulse * 0.4f);
        _cl.Tick(n * _tick * _tick);
        float side = _in.Band * Intake * (0.15f + load) + _cl.Band * Clatter;
        float x = Bank != null ? a0 * 0.68f + a1 * 0.32f : a0, y = Bank != null ? a1 * 0.68f + a0 * 0.32f : a0;
        x = x * _bub + side; y = y * _bub + side;
        _lev += (x * x + y * y - 2f * _lev) * 0.00015f;
        x = (float)System.Math.Tanh(x * Drive * _g);
        y = (float)System.Math.Tanh(y * Drive * _g);
        _dcL.Tick(x); _dcR.Tick(y);
        l = _dcL.High; r = _dcR.High;
    }

    private float Side(int b, float n)
    {
        _dec[b] *= _kd; _att[b] *= _ka;
        float p = (_dec[b] - _att[b]) * 1.7f;
        float x = p * (1f + n * Air);
        float[] q = _pipe[b];
        int i = _pi[b];
        _plp[b] += (q[i] - _plp[b]) * 0.55f;             // borunun acik ucundan ters donen dalga, tizleri kayipli
        float y = x - Reflect * _plp[b];
        q[i] = y;
        _pi[b] = i + 1 == q.Length ? 0 : i + 1;
        float[] h = _head[b];
        int j = _hi[b];
        float z = y - 0.42f * h[j];
        h[j] = z;
        _hi[b] = j + 1 == h.Length ? 0 : j + 1;
        return z;
    }
}

/// <summary>Acik alanda sesin cevresi: iki kanala farkli gecikmeyle donen birkac yumusak yansima (stereo genislik).</summary>
public sealed class Surround
{
    private readonly float[] _l, _r;
    private readonly int[] _d = new int[4];
    private readonly float _mix;
    private int _i;
    private float _a, _b;

    public Surround(float rate, float size, float mix)
    {
        _mix = mix;
        float[] ms = { 11.3f, 17.9f, 14.1f, 23.7f };
        for (int i = 0; i < 4; i++) _d[i] = (int)(ms[i] * size * 0.001f * rate);
        _l = new float[_d[3] + 2];
        _r = new float[_d[3] + 2];
    }

    public void Tick(ref float l, ref float r)
    {
        int n = _l.Length;
        float x = _r[(_i + n - _d[0]) % n] * 0.6f + _l[(_i + n - _d[1]) % n] * 0.4f, y = _l[(_i + n - _d[2]) % n] * 0.6f + _r[(_i + n - _d[3]) % n] * 0.4f;
        _a += (x - _a) * 0.35f; _b += (y - _b) * 0.35f;
        _l[_i] = l + _a * 0.3f; _r[_i] = r + _b * 0.3f;
        _i = (_i + 1) % n;
        l += _a * _mix; r += _b * _mix;
    }
}
