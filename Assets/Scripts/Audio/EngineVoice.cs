using UnityEngine;

/// <summary>Bir arabanin motor sesi: EngineSynth.Profile -> ornekler. Hem surus sirasinda canli, hem kisa klip kurarken kullanilir.</summary>
public sealed class EngineVoice
{
    private readonly EngineSynth.Profile _p;
    private readonly PulseEngine _e;
    private readonly Surround _air;
    private readonly float _rate;
    private int _k;
    private double _a, _b, _c;
    private float _boost, _wob;
    private SoundLab.Svf _wh, _wh2, _rl, _rr, _tb;

    public EngineVoice(EngineSynth.Profile p, float rate)
    {
        _p = p;
        _rate = rate;
        _air = new Surround(rate, 1f, 0.32f);
        if (p.Electric) return;
        _e = new PulseEngine(rate)
        {
            Cyl = p.Cyl, Bank = p.Bank, Pipe = p.Pipe, Header = p.Header, Reflect = p.Reflect, Cut = p.ExhaustHz, Rough = p.Rough,
            Air = p.Noise, Intake = p.Intake, Clatter = p.Clatter, Drive = p.Drive, Pops = p.Pops
        };
        _e.Build();
    }

    public void Burble(float seconds) { if (_e != null) _e.Burble(seconds); }

    public void Tick(float rpm, float load, float cut, out float l, out float r)
    {
        bool shape = (_k++ & 31) == 0;
        if (_p.Electric) Electric(rpm, load, shape, out l, out r);
        else
        {
            if (shape)
            {
                _e.Shape(rpm, load);
                _boost += (load * Mathf.Clamp01(rpm / _p.Redline * 1.6f - 0.3f) - _boost) * 0.0025f;
                if (_p.Turbo) _tb.Set(3800f + 5200f * _boost, 16f, _rate);
            }
            _e.Tick(load, cut, out l, out r);
            if (_p.Turbo)
            {
                _tb.Tick(_e.Rnd());                                   // turbo islik: dar bantli hava, saf ton degil
                float w = _tb.Band * 0.02f * _boost;
                l += w; r += w;
            }
        }
        _air.Tick(ref l, ref r);
        l *= _p.Gain; r *= _p.Gain;
    }

    /// <summary>Elektrik motoru: rotorun uc mertebesi, dar bantli hava ve hizla artan lastik / yol sesi.</summary>
    private void Electric(float rpm, float load, bool shape, out float l, out float r)
    {
        float f = 70f + rpm * 0.052f, go = Mathf.Clamp01(rpm / 5000f), n = Rnd(), m = Rnd();
        if (shape)
        {
            _wh.Set(f * 3f, 11f, _rate); _wh2.Set(f * 8f, 14f, _rate);
            _rl.Set(300f + rpm * 0.05f, 0.7f, _rate); _rr.Set(340f + rpm * 0.052f, 0.7f, _rate);
            _wob += (Rnd() - _wob) * 0.02f;
        }
        f *= 1f + _wob * 0.012f;
        _a += f / _rate; _b += f * 3.0 / _rate; _c += f * 8.0 / _rate;
        if (_a >= 1.0) _a -= 1.0;
        if (_b >= 1.0) _b -= 1.0;
        if (_c >= 1.0) _c -= 1.0;
        _wh.Tick(n); _wh2.Tick(m); _rl.Tick(n); _rr.Tick(m);
        float g = go * (0.35f + 0.65f * load);
        float s = Sin(_a) * 0.2f * g + (Sin(_b) * 0.11f + _wh.Band * 0.05f) * g + (Sin(_c) * 0.03f + _wh2.Band * 0.02f) * g * load;
        float road = 0.22f * Mathf.Clamp01(rpm / 11000f);
        l = s + _rl.Band * road;
        r = s + _rr.Band * road;
    }

    private uint _s = 362436069u;
    private float Rnd() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return (_s & 0xFFFFFF) / 8388608f - 1f; }
    private static float Sin(double p) => (float)System.Math.Sin(p * 6.283185307179586);
}
