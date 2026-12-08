using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kodla uretilen motor / egzoz sesi (dosya yok, oyun boyutuna yuk yok). Her araba kendi karakterinde:
/// silindir sayisi ve atesleme duzensizligi (V tipi "burble"), egzoz tinisi (rezonansli filtre), devir siniri,
/// vites sayisi, turbo / patlama sesleri. Elektrikli arabada motor vinlamasi.
///  - Devir: hiz + vites; gaz tam basiliyken sinira gelince kesici ("brrap") calar, sonra vites atar.
///  - Vites gecisi: kisa yakit kesmesi, devir duser; sportif arabalarda egzoz patlamasi, turbolularda blow-off.
///  - Azami hizda gaz basili kalirsa son viteste kesici duyulur.
/// Ses ayari kapaliysa susar. OnAudioFilterRead ses is parcaciginda ornek ornek uretir.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class EngineSynth : MonoBehaviour
{
    public sealed class Profile
    {
        public int Cyl = 4;
        public float Idle = 850f, Redline = 6500f;
        public int Gears = 5;
        public float ExhaustHz = 1400f;     // egzoz tinisi (filtre)
        public float Q = 1.4f;              // rezonans
        public float Rough = 0.15f;         // atesleme duzensizligi
        public float Noise = 0.25f;         // hava / mekanik gurultu
        public float Drive = 1.6f;          // doygunluk (hirlama)
        public float ShiftTime = 0.18f;     // vites gecis suresi
        public float LimiterHold = 0.0f;    // vites atmadan once kesicide kalma suresi (sportif)
        public bool Pops;                   // gaz kesince / viteste patlama
        public bool Turbo;                  // blow-off
        public bool Electric;
        public float Gain = 1f;
        public int[] Uneven;                // silindir basina atesleme agirligi (V8 / boxer karakteri)
    }

    public static readonly Dictionary<string, Profile> Profiles = new Dictionary<string, Profile>
    {
        // TOURA - aile vani: dolgun, sakin dort silindir dizel karakteri
        { "rookie", new Profile { Cyl = 4, Idle = 780f, Redline = 4600f, Gears = 5, ExhaustHz = 820f, Q = 1.1f, Rough = 0.1f, Noise = 0.42f, Drive = 1.3f, ShiftTime = 0.32f, Gain = 0.95f } },
        // ELARA - kompakt sedan: duz, temiz dort silindir
        { "bolt", new Profile { Cyl = 4, Idle = 850f, Redline = 6200f, Gears = 5, ExhaustHz = 1250f, Q = 1.3f, Rough = 0.08f, Noise = 0.22f, Drive = 1.4f, ShiftTime = 0.26f } },
        // LUMA - sehir hatchback: uc silindir, kendine has titrek ses
        { "frost", new Profile { Cyl = 3, Idle = 900f, Redline = 6400f, Gears = 5, ExhaustHz = 1450f, Q = 1.5f, Rough = 0.22f, Noise = 0.24f, Drive = 1.5f, ShiftTime = 0.24f, Uneven = new[] { 3, 2, 3 } } },
        // ZEPHRA - sportif hatch: turbo dort silindir, blow-off ve hafif patlamalar
        { "desertfox", new Profile { Cyl = 4, Idle = 900f, Redline = 6900f, Gears = 6, ExhaustHz = 1700f, Q = 1.8f, Rough = 0.12f, Noise = 0.2f, Drive = 2.0f, ShiftTime = 0.14f, LimiterHold = 0.12f, Pops = true, Turbo = true } },
        // QUANTA - elektrikli: motor vinlamasi, vites yok
        { "redhawk", new Profile { Electric = true, Idle = 0f, Redline = 16000f, Gears = 1, Gain = 0.9f } },
        // VIRTUA - premium spor sedan: V6 cift turbo, sert ve bogazdan
        { "midnight", new Profile { Cyl = 6, Idle = 800f, Redline = 7300f, Gears = 8, ExhaustHz = 1900f, Q = 2.0f, Rough = 0.2f, Noise = 0.18f, Drive = 2.3f, ShiftTime = 0.1f, LimiterHold = 0.15f, Pops = true, Turbo = true, Uneven = new[] { 3, 2, 3, 2, 3, 2 } } },
        // FJORDA - luks SUV: yumusak, ipeksi sira alti
        { "apex", new Profile { Cyl = 6, Idle = 700f, Redline = 6300f, Gears = 8, ExhaustHz = 1150f, Q = 1.2f, Rough = 0.06f, Noise = 0.16f, Drive = 1.4f, ShiftTime = 0.2f, Gain = 0.9f } },
        // VANTA - performans coupe: agresif sira alti cift turbo, patlamali
        { "stormgt", new Profile { Cyl = 6, Idle = 850f, Redline = 7600f, Gears = 7, ExhaustHz = 2300f, Q = 2.2f, Rough = 0.14f, Noise = 0.16f, Drive = 2.6f, ShiftTime = 0.08f, LimiterHold = 0.2f, Pops = true, Turbo = true } },
        // ZENITH R - pist arabasi: yuksek devirli boxer alti, cigliksi
        { "phantom", new Profile { Cyl = 6, Idle = 1000f, Redline = 9000f, Gears = 7, ExhaustHz = 3200f, Q = 2.6f, Rough = 0.12f, Noise = 0.14f, Drive = 2.8f, ShiftTime = 0.06f, LimiterHold = 0.22f, Pops = true, Uneven = new[] { 3, 3, 2, 3, 3, 2 } } },
    };

    public static Profile For(string carId) => carId != null && Profiles.TryGetValue(carId, out Profile p) ? p : Profiles["bolt"];

    // ------------------------------------------------------------------ ana is parcacigindan ayarlanan degerler
    private Profile _p;
    private volatile float _rpm, _load, _volume;
    private volatile float _cut;             // 0 = tam yanma, 0.55 = vites gecisi, 0.86 = kesici
    private volatile int _popBurst;          // >0: bu kadar ornek boyunca rastgele patlamalar
    private int _rate = 48000;

    // ses is parcacigi durumu
    private double _phase, _cphase;
    private int _cyl;
    private float _amp;
    private float _lp1, _bp1, _lp2, _bp2, _hpIn, _hpOut, _elPhase1, _elPhase2;
    private uint _seed = 22222;
    private float _rpmS, _loadS, _volS;

    public static EngineSynth Create(Transform parent, string carId)
    {
        GameObject go = new GameObject("EngineSynth");
        go.transform.SetParent(parent, false);
        AudioSource src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;
        src.spatialBlend = 0f;
        src.volume = 1f;
        // bos (sessiz) dongu: OnAudioFilterRead uzerine yazar
        int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
        src.clip = AudioClip.Create("engine_silence", 1024, 1, rate, false);
        EngineSynth e = go.AddComponent<EngineSynth>();
        e._rate = rate;
        e.Configure(carId);
        src.Play();
        return e;
    }

    public void Configure(string carId)
    {
        _p = For(carId);
        _rpm = _p.Electric ? 0f : _p.Idle;
        _rpmS = _rpm;
    }

    public Profile Prof => _p;

    /// <summary>Ana is parcacigindan: devir, yuk (gaz 0..1), yakit kesmesi (0..1), cikis seviyesi.</summary>
    public void Set(float rpm, float load, float cut, float volume)
    {
        _rpm = rpm;
        _load = Mathf.Clamp01(load);
        _cut = Mathf.Clamp01(cut);
        _volume = Mathf.Max(0f, volume);
    }

    /// <summary>Egzoz patlamalari (gaz kesince / vites atinca).</summary>
    public void Pops(float seconds)
    {
        if (_p == null || !_p.Pops) return;
        _popBurst = Mathf.Max(_popBurst, (int)(seconds * _rate));
    }

    private float Rand()
    {
        _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5;
        return (_seed & 0xFFFFFF) / 8388608f - 1f;
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        Profile p = _p;
        if (p == null) { System.Array.Clear(data, 0, data.Length); return; }
        int n = data.Length / channels;
        float sr = _rate;
        float rpmT = _rpm, loadT = _load, volT = _volume;
        float cut = _cut;
        int pops = _popBurst;
        float k = 1f - Mathf.Exp(-1f / (sr * 0.012f));     // ~12 ms yumusatma (tiklama olmasin)
        float kv = 1f - Mathf.Exp(-1f / (sr * 0.03f));

        for (int i = 0; i < n; i++)
        {
            _rpmS += (rpmT - _rpmS) * k;
            _loadS += (loadT - _loadS) * k;
            _volS += (volT - _volS) * kv;
            float y;
            if (p.Electric)
            {
                // elektrik motoru: hiza bagli iki tonlu vinlama + inverter hissi + yol ugultusu
                float f1 = 90f + _rpmS * 0.11f, f2 = f1 * 2.71f;
                _elPhase1 += f1 / sr; if (_elPhase1 > 1f) _elPhase1 -= 1f;
                _elPhase2 += f2 / sr; if (_elPhase2 > 1f) _elPhase2 -= 1f;
                float whine = Mathf.Sin(_elPhase1 * 6.2831853f) * (0.22f + 0.25f * _loadS) + Mathf.Sin(_elPhase2 * 6.2831853f) * 0.07f * (0.3f + _loadS);
                float rn = Rand();
                _lp1 += (rn - _lp1) * 0.05f;
                y = whine * (0.4f + 0.6f * Mathf.Clamp01(_rpmS / 4000f)) + _lp1 * 0.6f * Mathf.Clamp01(_rpmS / 9000f);
            }
            else
            {
                float fire = _rpmS / 60f * p.Cyl * 0.5f;
                _phase += fire / sr;
                _cphase += _rpmS / 60f / sr * 0.5;
                if (_cphase > 1.0) _cphase -= 1.0;
                if (_phase >= 1.0)
                {
                    _phase -= 1.0;
                    _cyl = (_cyl + 1) % p.Cyl;
                    float w = p.Uneven != null ? p.Uneven[_cyl % p.Uneven.Length] / 2.5f : 1f;
                    _amp = (1f - cut) * w * (1f + Rand() * p.Rough) * (0.55f + 0.45f * _loadS);
                }
                float ph = (float)_phase;
                float env = Mathf.Exp(-ph * 7f);
                float pulse = _amp * (env * 1.1f - 0.16f) + _amp * Rand() * env * env * p.Noise * 0.6f;
                // patlamalar (sportif arabalarda gaz kesince)
                if (pops > 0)
                {
                    pops--;
                    if (Rand() > 0.9993f) _bp2 += 3.5f * (0.6f + 0.4f * Rand());
                }
                // egzoz: devir ve gazla parlayan rezonansli alcak geciren filtre (state-variable)
                float fc = p.ExhaustHz * 0.7f * (0.55f + 0.5f * _loadS) * (0.7f + 0.5f * Mathf.Clamp01(_rpmS / p.Redline));
                float f = Mathf.Clamp(2f * Mathf.Sin(Mathf.PI * Mathf.Min(fc, sr * 0.2f) / sr), 0.001f, 0.99f);
                float q = 1f / Mathf.Min(p.Q, 1.6f);
                float hp1 = pulse - _lp1 - q * _bp1;
                _bp1 += f * hp1; _lp1 += f * _bp1;
                // ikinci kademe: borunun boguk govdesi
                float f2c = Mathf.Clamp(2f * Mathf.Sin(Mathf.PI * Mathf.Min(fc * 0.45f, sr * 0.2f) / sr), 0.001f, 0.99f);
                float hp2 = _lp1 - _lp2 - 0.9f * _bp2;
                _bp2 += f2c * hp2; _lp2 += f2c * _bp2;
                float crank = Mathf.Sin((float)_cphase * 6.2831853f);          // krank govdesi: "gidiyor" hissi veren bas
                float raw = _lp1 * 0.6f + _lp2 * 0.7f + _bp1 * 0.08f + crank * 0.22f * (0.5f + 0.5f * _loadS);
                float d = p.Drive * 0.6f * (0.7f + 0.5f * _loadS);
                y = (float)System.Math.Tanh(raw * d) * 0.6f;
            }
            // dc / cok alcak frekanslari temizle
            float hp = y - _hpIn + 0.995f * _hpOut;
            _hpIn = y; _hpOut = hp;
            float o = hp * _volS * p.Gain;
            for (int c = 0; c < channels; c++) data[i * channels + c] = o;
        }
        _popBurst = pops;
    }

    // ------------------------------------------------------------------ vites kutusu (DRIVE)
    private int _gear;
    private float _rpmM, _shiftT, _limT, _cutT;
    private bool _cutting, _wasRunning;

    public int Gear => _gear;

    // vitesin devir sinirina geldigi hiz (0..1 azami hiz). Son vites "overdrive": azami hizda ~%70 devir (bagirmaz).
    private float GearTop(int g) => g >= _p.Gears - 1 ? 1.38f : 0.8f * Mathf.Pow((g + 1f) / Mathf.Max(1, _p.Gears - 1), 0.9f);
    private float RpmFor(int g, float s) => _p.Idle * 0.9f + s / GearTop(g) * (_p.Redline - _p.Idle * 0.9f);

    /// <summary>
    /// Her kare: hiz (0..1), gaz (0..1), surus / fren durumu -> devir, vites, kesici.
    /// Donus: 1 = vites atti, 2 = vites dusurdu, 0 = yok.
    /// </summary>
    public int Drive(float dt, float speed01, float throttle, bool running, bool braking, float volume)
    {
        if (_p == null) return 0;
        int ev = 0;
        float load, cut = 0f;
        if (_p.Electric)
        {
            float t = running ? speed01 * _p.Redline * 0.92f : 0f;
            _rpmM += (t - _rpmM) * Mathf.Min(1f, dt * 6f);
            Set(_rpmM, running ? throttle : 0f, 0f, volume);
            return 0;
        }
        if (!running)
        {
            float t = _p.Idle + throttle * (_p.Redline * 0.7f - _p.Idle);
            _rpmM += (t - _rpmM) * Mathf.Min(1f, dt * 5f);
            _gear = 0; _shiftT = 0f; _limT = 0f; _wasRunning = false;
            Set(_rpmM, throttle * 0.6f + 0.1f, 0f, volume);
            return 0;
        }
        if (!_wasRunning)
        {
            // surus basladi: hiza uyan vitesten basla (birinciden vites vites atlamasin)
            _gear = 0;
            while (_gear < _p.Gears - 1 && RpmFor(_gear, speed01) > _p.Redline * 0.78f) _gear++;
            _wasRunning = true;
        }
        load = braking ? 0f : throttle;
        if (_shiftT > 0f) { _shiftT -= dt; cut = 0.55f; load = 0.2f; }
        float target = RpmFor(_gear, speed01);
        bool sporty = _p.LimiterHold > 0f;
        float shiftAt = sporty ? _p.Redline * 0.985f : _p.Redline * (0.8f + 0.12f * throttle);
        if (_shiftT <= 0f && _gear < _p.Gears - 1 && throttle > 0.3f && target >= shiftAt)
        {
            if (sporty && throttle > 0.8f && _limT < _p.LimiterHold) _limT += dt;          // once kesiciye vur, sonra vites
            else { _gear++; _shiftT = _p.ShiftTime; _limT = 0f; ev = 1; }
        }
        else if (target < shiftAt) _limT = 0f;
        if (_shiftT <= 0f && _gear > 0)
        {
            float down = throttle > 0.3f ? _p.Redline * 0.42f : _p.Redline * 0.3f;
            if (target < down && RpmFor(_gear - 1, speed01) < _p.Redline * 0.85f) { _gear--; ev = 2; }
        }
        if (target >= _p.Redline * 0.985f && throttle > 0.6f && _shiftT <= 0f && _gear < _p.Gears - 1)
        {
            // devir siniri: yakit kesip acarak "brrap" sesi
            _cutT += dt;
            if (_cutT > 0.035f) { _cutT = 0f; _cutting = !_cutting; }
            if (_cutting) { cut = 0.86f; target = _p.Redline * 0.965f; }
            else target = _p.Redline;
        }
        else _cutting = false;
        if (target > _p.Redline) target = _p.Redline;
        float rate = _shiftT > 0f ? _p.Redline * 4.5f : (target > _rpmM ? _p.Redline * (1.2f + 1.8f * throttle) : _p.Redline * 1.3f);
        _rpmM = Mathf.MoveTowards(_rpmM, target, rate * dt);
        if (_rpmM < _p.Idle) _rpmM = _p.Idle;
        if (ev == 1) Pops(0.12f);
        Set(_rpmM, load, cut, volume);
        return ev;
    }

    public float Rpm01 => _p == null ? 0f : Mathf.Clamp01(_rpmM / _p.Redline);

    // ------------------------------------------------------------------ garaj: sec / satin al -> motoru calistir ve kesiciye kadar gaz ver
    private static GameObject _preview;

    /// <summary>Garaj: secilen arabanin motoru. Ayni anda tek gosteri (art arda secimde eskisi hemen susar).</summary>
    public static void RevPreview(string carId)
    {
        if (_preview != null) Destroy(_preview);
        _preview = null;
        if (!GameSettings.Sound) return;
        _preview = new GameObject("EngineRevPreview");
        _preview.AddComponent<RevRunner>().Run(carId);
    }

    private sealed class RevRunner : MonoBehaviour
    {
        public void Run(string id) { StartCoroutine(Go(id)); }

        private IEnumerator Go(string id)
        {
            EngineSynth e = Create(transform, id);
            Profile p = e.Prof;
            float idle = p.Electric ? 600f : p.Idle, red = p.Redline;
            float vol = 0.42f;
            float t = 0f;
            // calisma + rolanti
            while (t < 0.55f) { t += Time.unscaledDeltaTime; e.Set(idle * (1f + 0.5f * Mathf.Exp(-t * 6f)), 0.2f, 0f, vol * Mathf.Clamp01(t * 6f)); yield return null; }
            for (int rev = 0; rev < 2; rev++)
            {
                float rpm = idle;
                t = 0f;
                while (rpm < red * 0.995f && t < 1.2f)
                {
                    t += Time.unscaledDeltaTime;
                    rpm = Mathf.MoveTowards(rpm, red, (p.Electric ? 14000f : red * 1.6f) * Time.unscaledDeltaTime);
                    e.Set(rpm, 1f, 0f, vol);
                    yield return null;
                }
                // kesici
                t = 0f;
                if (!p.Electric)
                {
                    while (t < (rev == 0 ? 0.32f : 0.5f))
                    {
                        t += Time.unscaledDeltaTime;
                        bool cutNow = Mathf.Repeat(t, 0.07f) < 0.035f;
                        e.Set(red * (cutNow ? 0.965f : 1f), 1f, cutNow ? 0.86f : 0f, vol);
                        yield return null;
                    }
                }
                e.Pops(0.5f);
                t = 0f;
                while (t < 0.7f)
                {
                    t += Time.unscaledDeltaTime;
                    rpm = Mathf.MoveTowards(rpm, idle, red * 1.4f * Time.unscaledDeltaTime);
                    e.Set(rpm, 0f, 0f, vol);
                    yield return null;
                }
            }
            t = 0f;
            while (t < 0.4f) { t += Time.unscaledDeltaTime; e.Set(idle, 0.1f, 0f, vol * (1f - t / 0.4f)); yield return null; }
            Destroy(gameObject);
        }
    }
}
