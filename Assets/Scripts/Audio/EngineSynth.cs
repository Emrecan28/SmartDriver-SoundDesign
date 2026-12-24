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
        public float ExhaustHz = 1400f;     // susturucu: tam gazda kesim (Hz), dusuk = boguk, yuksek = acik
        public float Pipe = 3f, Header = 0.7f;   // egzoz / manifold uzunlugu (m): motorun "sesinin rengi"
        public float Reflect = 0.5f;        // borunun tinlamasi
        public float Rough = 0.12f;         // silindirler arasi fark
        public float Noise = 0.35f;         // egzozdaki hava
        public float Intake = 0.3f;         // emis hisirtisi
        public float Clatter = 0.08f;       // supap / enjektor tikirtisi
        public float Drive = 1.6f;          // doygunluk
        public float ShiftTime = 0.18f;     // vites gecis suresi
        public float LimiterHold = 0.0f;    // vites atmadan once kesicide kalma suresi (sportif)
        public bool Pops;                   // gaz kesince / viteste patlama
        public bool Turbo;                  // blow-off
        public bool Electric;
        public float Gain = 1f;
        public int[] Bank;                  // atesleme sirasinda hangi egzoz kolu (V motorlarin homurtusu)
    }

    public static readonly Dictionary<string, Profile> Profiles = new Dictionary<string, Profile>
    {
        // KERVAN - aile vani: dolgun, sakin dort silindirli dizel
        { "rookie", new Profile { Gain = 0.95f, Cyl = 4, Idle = 780f, Redline = 4600f, Gears = 5, ExhaustHz = 900f, Pipe = 3.4f, Header = 0.8f, Reflect = 0.42f, Rough = 0.09f, Noise = 0.45f, Intake = 0.22f, Clatter = 0.3f, Drive = 1.4f, ShiftTime = 0.32f } },
        // POYRAZ - kompakt sedan: duz, temiz dort silindir
        { "bolt", new Profile { Gain = 0.95f, Cyl = 4, Idle = 850f, Redline = 6200f, Gears = 5, ExhaustHz = 1250f, Pipe = 3.1f, Reflect = 0.45f, Rough = 0.08f, Noise = 0.32f, Intake = 0.26f, Drive = 1.4f, ShiftTime = 0.26f } },
        // PIRE 16V - 90'lar sicak hatchback: atmosferik, emisi duyulan, istekli
        { "frost", new Profile { Gain = 0.85f, Cyl = 4, Idle = 950f, Redline = 7300f, Gears = 5, ExhaustHz = 1900f, Pipe = 2.5f, Header = 0.55f, Reflect = 0.52f, Rough = 0.15f, Noise = 0.35f, Intake = 0.55f, Clatter = 0.12f, Drive = 1.7f, ShiftTime = 0.18f } },
        // MELTEM S - roadster: 9000 devir cikan atmosferik dort silindir
        { "desertfox", new Profile { Gain = 0.75f, Cyl = 4, Idle = 900f, Redline = 9000f, Gears = 6, ExhaustHz = 2700f, Pipe = 2.1f, Header = 0.45f, Reflect = 0.55f, Rough = 0.09f, Noise = 0.3f, Intake = 0.6f, Drive = 1.8f, ShiftTime = 0.11f, LimiterHold = 0.16f } },
        // AMPER - elektrikli
        { "redhawk", new Profile { Gain = 1.9f, Electric = true, Idle = 0f, Redline = 16000f, Gears = 1 } },
        // KARAYEL V6 - spor sedan: cift turbolu V6
        { "midnight", new Profile { Gain = 0.92f, Cyl = 6, Bank = new[] { 0, 1, 0, 1, 0, 1 }, Idle = 800f, Redline = 7300f, Gears = 8, ExhaustHz = 2100f, Pipe = 2.5f, Header = 0.6f, Reflect = 0.52f, Rough = 0.14f, Noise = 0.32f, Intake = 0.4f, Drive = 1.9f, ShiftTime = 0.1f, LimiterHold = 0.15f, Pops = true, Turbo = true } },
        // KACKAR - luks SUV: ipeksi sira alti
        { "apex", new Profile { Gain = 0.88f, Cyl = 6, Idle = 700f, Redline = 6300f, Gears = 8, ExhaustHz = 1150f, Pipe = 3.3f, Header = 0.75f, Reflect = 0.42f, Rough = 0.05f, Noise = 0.26f, Intake = 0.24f, Clatter = 0.05f, Drive = 1.4f, ShiftTime = 0.2f } },
        // DORU V8 - kas arabasi: capraz krank V8 homurtusu
        { "stormgt", new Profile { Gain = 0.95f, Cyl = 8, Bank = new[] { 0, 1, 1, 0, 1, 0, 0, 1 }, Idle = 700f, Redline = 6900f, Gears = 6, ExhaustHz = 1800f, Pipe = 2.7f, Header = 0.65f, Reflect = 0.58f, Rough = 0.14f, Noise = 0.34f, Intake = 0.3f, Drive = 2f, ShiftTime = 0.12f, LimiterHold = 0.18f, Pops = true } },
        // PARS GT - luks kupe: sira alti cift turbo
        { "prime", new Profile { Gain = 0.8f, Cyl = 6, Idle = 850f, Redline = 7600f, Gears = 7, ExhaustHz = 2600f, Pipe = 2.3f, Header = 0.5f, Reflect = 0.58f, Rough = 0.1f, Noise = 0.3f, Intake = 0.42f, Drive = 2.1f, ShiftTime = 0.08f, LimiterHold = 0.2f, Pops = true, Turbo = true } },
        // ATMACA RS - pist arabasi: 9000 devirli boxer alti
        { "phantom", new Profile { Gain = 0.85f, Cyl = 6, Bank = new[] { 0, 1, 0, 1, 0, 1 }, Idle = 1000f, Redline = 9000f, Gears = 7, ExhaustHz = 3400f, Pipe = 1.7f, Header = 0.42f, Reflect = 0.6f, Rough = 0.1f, Noise = 0.32f, Intake = 0.6f, Clatter = 0.12f, Drive = 2.1f, ShiftTime = 0.06f, LimiterHold = 0.22f, Pops = true } },
    };

    public static Profile For(string carId) => carId != null && Profiles.TryGetValue(carId, out Profile p) ? p : Profiles["bolt"];

    // ------------------------------------------------------------------ ana is parcacigindan ayarlanan degerler
    private Profile _p;
    private volatile float _rpm, _load, _volume;
    private volatile float _cut;             // 0 = tam yanma, 0.55 = vites gecisi, 0.86 = kesici
    private volatile int _popBurst;          // >0: bu kadar ornek boyunca rastgele patlamalar
    private int _rate = 48000;

    // ses is parcacigi durumu
    private volatile EngineVoice _voice;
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
        SoundBank.Route(src, SoundBank.SFX);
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
        _voice = new EngineVoice(_p, _rate);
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

    private void OnAudioFilterRead(float[] data, int channels)
    {
        EngineVoice v = _voice;
        if (v == null) { System.Array.Clear(data, 0, data.Length); return; }
        float rpmT = _rpm, loadT = _load, volT = _volume, cut = _cut;
        if (_popBurst > 0) { v.Burble(_popBurst / (float)_rate); _popBurst = 0; }
        float k = 1f - Mathf.Exp(-1f / (_rate * 0.012f)), kv = 1f - Mathf.Exp(-1f / (_rate * 0.03f));   // tiklama olmasin
        for (int i = 0; i < data.Length; i += channels)
        {
            _rpmS += (rpmT - _rpmS) * k;
            _loadS += (loadT - _loadS) * k;
            _volS += (volT - _volS) * kv;
            v.Tick(_rpmS, _loadS, cut, out float l, out float r);
            l = SoundLab.Soft(l * _volS); r = SoundLab.Soft(r * _volS);
            if (channels == 1) { data[i] = (l + r) * 0.5f; continue; }
            data[i] = l; data[i + 1] = r;
            for (int c = 2; c < channels; c++) data[i + c] = 0f;
        }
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
