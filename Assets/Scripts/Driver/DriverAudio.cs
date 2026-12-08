using UnityEngine;

/// <summary>
/// DRIVE modu sesleri. Motor: secili arabanin kendi sentez motoru (EngineSynth) - silindir sayisi, egzoz tinisi,
/// vitesler, vites gecis kesmesi, devir siniri (kesici), patlamalar, turbo blow-off. Ayrica ruzgar (hizla artar),
/// fren cigligi, fren ani, coin, yakin gecis, geri sayim ve kaza sesleri. Muzik MusicPlayerController'dan gelir
/// (tum ekranlarda ayni seviye). Ses ayari kapaliysa hicbiri calmaz; oyun duraklayinca donguler durur.
/// </summary>
[DisallowMultipleComponent]
public sealed class DriverAudio : MonoBehaviour
{
    private const string Folder = "Driver/Audio/";

    private AudioSource _wind, _screech, _rub;
    private static AudioClip _crashGen, _rubGen;
    private EngineSynth _synth;
    private AudioSource[] _oneShots;
    private int _nextShot;

    private AudioClip _crash, _coin, _whoosh, _beep, _go, _blowoff, _brake;

    private float _speed01, _throttle, _brakeAmt;
    private float _engVol = 1f;      // kazada sonumlenir
    private bool _running;
    private bool _paused;
    private float _coinStreakT = -10f;
    private int _coinStreak;

    private void Awake()
    {
        CarDef car = Garage.Selected;
        _synth = EngineSynth.Create(transform, car != null ? car.Id : null);
        _wind = Loop("wind");
        _screech = Loop("tire_screech");
        if (_rubGen == null) _rubGen = MakeBrakeRub();
        _rub = NewSource(_rubGen, true);
        if (_crashGen == null) _crashGen = MakeCrash();
        _crash = Clip("crash");
        _coin = Clip("coin");
        _whoosh = Clip("whoosh");
        _beep = Clip("beep");
        _go = Clip("beep_go");
        _blowoff = Clip("blowoff");
        _brake = Clip("brake");

        _oneShots = new AudioSource[5];
        for (int i = 0; i < _oneShots.Length; i++) _oneShots[i] = NewSource(null, false);
    }

    private void Start()
    {
        if (GameSettings.Sound) BeginLoops();
    }

    private static AudioClip Clip(string name) => Resources.Load<AudioClip>(Folder + name);

    private AudioSource Loop(string name)
    {
        AudioClip c = Clip(name);
        return c != null ? NewSource(c, true) : null;
    }

    private AudioSource NewSource(AudioClip clip, bool loop)
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.clip = clip;
        s.spatialBlend = 0f;
        s.volume = 0f;
        return s;
    }

    private void BeginLoops()
    {
        Begin(_wind, 0f);
        Begin(_screech, 0f);
        Begin(_rub, 0f);
    }

    private static void Begin(AudioSource s, float vol)
    {
        if (s == null || s.isPlaying) return;
        s.volume = vol;
        // dongulerin hepsi ayni anda baslamasin (faz farki -> daha dolgun ses)
        if (s.clip != null) s.timeSamples = Random.Range(0, s.clip.samples);
        s.Play();
    }

    // ------------------------------------------------------------------ disaridan
    /// <summary>Her kare: hiz (0..1, azami hiza gore), gaz (0..1), fren (0..1), surus devam ediyor mu.</summary>
    public void SetState(float speed01, float throttle, float brake, bool running)
    {
        _speed01 = Mathf.Max(0f, speed01);       // azami hizin ustune cikabilir (hiz limitsiz)
        _throttle = Mathf.Clamp01(throttle);
        _brakeAmt = Mathf.Clamp01(brake);
        _running = running;
    }

    public void GasDown() { }      // motor sentezi gazi kendisi duyurur

    public void GasUp()
    {
        if (_synth == null || _synth.Prof == null) return;
        if (_synth.Prof.Turbo) Shot(_blowoff, 0.3f, Random.Range(0.95f, 1.08f));
        if (_synth.Rpm01 > 0.55f) _synth.Pops(0.45f);
    }

    /// <summary>Frene basis ani: yalnizca hizliyken ve kisik (her dokunusta bagirmasin).</summary>
    public void BrakeDown()
    {
        if (_speed01 > 0.3f) Shot(_brake, 0.16f + 0.14f * Mathf.Min(1f, _speed01), Random.Range(0.95f, 1.05f));
    }

    public void Countdown(bool go) => Shot(go ? _go : _beep, 0.55f, 1f);

    public void NearMiss() => Shot(_whoosh, 0.6f, Random.Range(0.9f, 1.1f));

    /// <summary>Arka arkaya toplanan coinlerde ses her seferinde biraz incelir.</summary>
    public void Coin()
    {
        float now = Time.unscaledTime;
        _coinStreak = now - _coinStreakT < 0.9f ? Mathf.Min(_coinStreak + 1, 8) : 0;
        _coinStreakT = now;
        Shot(_coin, 0.42f, Mathf.Pow(1.0595f, _coinStreak));
    }

    public void Crash()
    {
        _engVol = 0f;
        // uretilen carpisma: darbe + ezilen sac + kirilan cam + suruklenen parcalar (eski kayit hafifce altta)
        Shot(_crashGen, 1f, Random.Range(0.96f, 1.04f));
        Shot(_crash, 0.3f, Random.Range(0.9f, 1f));
    }

    /// <summary>Odullu "devam" sonrasi: carpismada kisilan muzigi geri ac.</summary>
    public void Revive()
    {
        _engVol = 1f;
    }

    public void StopAll()
    {
        _running = false;
        _engVol = 0f;
    }

    // ------------------------------------------------------------------ dongu
    private void Update()
    {
        bool sound = GameSettings.Sound;
        bool paused = Time.timeScale <= 0f;
        if (paused != _paused)
        {
            _paused = paused;
            SetPaused(paused);
        }
        if (paused) return;
        if (sound && _wind != null && !_wind.isPlaying) BeginLoops();   // ses sonradan acildiysa

        float dt = Time.unscaledDeltaTime;
        float k = 1f - Mathf.Exp(-dt * 8f);

        // motor: arabaya ozgu sentez + vites kutusu
        if (_synth != null)
        {
            float vol = sound ? 0.42f * _engVol : 0f;
            // azami hizin ustunde devir son viteste yavasca yukselir ama sinira dayanmaz
            float sEng = _speed01 <= 1f ? _speed01 : 1f + 0.25f * (1f - Mathf.Exp(-(_speed01 - 1f) * 2f));
            _synth.Drive(dt, sEng, _throttle, _running, _brakeAmt > 0.2f, vol);
        }

        float sw = Mathf.Min(_speed01, 1.3f);
        Lerp(_wind, sound && _running ? 0.05f + sw * sw * 0.2f : 0f, 0.9f + sw * 0.3f, k);
        // fren: hafif frende balata surtunmesi (hizla artar); lastik cigligi yalnizca sert frende ve hizliyken
        float kb = 1f - Mathf.Exp(-dt * 12f);
        float rub = sound && _running ? _brakeAmt * Mathf.Clamp01(sw * 1.6f) * 0.2f : 0f;
        Lerp(_rub, rub, 0.75f + sw * 0.5f, kb);
        float hard = Mathf.Clamp01((_brakeAmt - 0.75f) / 0.25f) * Mathf.Clamp01((sw - 0.4f) / 0.3f);
        float abs = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 75f);          // ABS titresimi
        Lerp(_screech, sound && _running ? hard * 0.2f * abs : 0f, 0.95f + sw * 0.12f, kb);
    }

    private static void Lerp(AudioSource s, float vol, float pitch, float k)
    {
        if (s == null) return;
        s.volume = Mathf.Lerp(s.volume, vol, k);
        s.pitch = Mathf.Lerp(s.pitch, pitch, k);
    }

    private void SetPaused(bool paused)
    {
        AudioSource[] all = GetComponentsInChildren<AudioSource>();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null) continue;
            if (paused) all[i].Pause();
            else if (all[i].loop && all[i].clip != null) all[i].UnPause();
        }
    }

    private void Shot(AudioClip clip, float vol, float pitch)
    {
        if (clip == null || !GameSettings.Sound || _oneShots == null) return;
        AudioSource s = _oneShots[_nextShot];
        _nextShot = (_nextShot + 1) % _oneShots.Length;
        s.Stop();
        s.clip = clip;
        s.loop = false;
        s.volume = vol;
        s.pitch = pitch;
        s.Play();
    }
    // ------------------------------------------------------------------ uretilen sesler (dosya gerektirmez)
    private static float Rnd(ref uint r)
    {
        r ^= r << 13; r ^= r >> 17; r ^= r << 5;
        return (r & 0xFFFFFF) / 8388608f - 1f;
    }

    /// <summary>Balata surtunmesi: orta bantta yumusak hisirti, dongu ekleri capraz gecisli.</summary>
    private static AudioClip MakeBrakeRub()
    {
        const int rate = 44100;
        int n = (int)(rate * 1.4f), fade = rate / 8;
        float[] d = new float[n + fade];
        uint rng = 24680u;
        float lp1 = 0f, lp2 = 0f;
        float a1 = 1f - Mathf.Exp(-6.2831853f * 1500f / rate), a2 = 1f - Mathf.Exp(-6.2831853f * 380f / rate);
        for (int i = 0; i < d.Length; i++)
        {
            float nz = Rnd(ref rng);
            lp1 += (nz - lp1) * a1;
            lp2 += (lp1 - lp2) * a2;
            float wob = 0.8f + 0.2f * Mathf.Sin(i / (float)rate * 6.2831853f * 9f);
            d[i] = (lp1 - lp2) * 2.4f * wob;
        }
        float[] o = new float[n];
        for (int i = 0; i < n; i++)
        {
            float v = d[i];
            if (i < fade) { float t = i / (float)fade; v = v * t + d[n + i] * (1f - t); }
            o[i] = Mathf.Clamp(v, -1f, 1f);
        }
        AudioClip c = AudioClip.Create("brake_rub", n, 1, rate, false);
        c.SetData(o, 0);
        return c;
    }

    /// <summary>
    /// Carpisma: (1) alcak govde darbesi, (2) ezilen sac - uc rezonansli metal tinisi, (3) kirilan cam - yuksek
    /// frekansli catirti ve cingirtilar, (4) asfaltta suruklenen parca, (5) dokulen kucuk parcalar.
    /// </summary>
    private static AudioClip MakeCrash()
    {
        const int rate = 44100;
        int n = (int)(rate * 2.3f);
        float[] d = new float[n];
        uint rng = 97531u;
        float[] rf = { 290f, 830f, 2100f }, rr = { 0.9988f, 0.9982f, 0.9972f }, rg = { 0.9f, 0.6f, 0.35f };
        float[] y1 = new float[3], y2 = new float[3], a1 = new float[3], a2 = new float[3];
        for (int k = 0; k < 3; k++) { a1[k] = 2f * rr[k] * Mathf.Cos(6.2831853f * rf[k] / rate); a2[k] = rr[k] * rr[k]; }
        const int G = 9;
        float[] gf = new float[G], gon = new float[G], gdec = new float[G];
        for (int k = 0; k < G; k++)
        {
            gf[k] = 2600f + 4800f * Mathf.Abs(Rnd(ref rng));
            gon[k] = 0.02f + 0.55f * Mathf.Abs(Rnd(ref rng)) * (k / (float)G);
            gdec[k] = 14f + 22f * Mathf.Abs(Rnd(ref rng));
        }
        float hp = 0f, lpS = 0f, lpS2 = 0f, click = 0f;
        double ph = 0.0;
        float aH = 1f - Mathf.Exp(-6.2831853f * 3500f / rate);
        float aS = 1f - Mathf.Exp(-6.2831853f * 1900f / rate), aS2 = 1f - Mathf.Exp(-6.2831853f * 700f / rate);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float nz = Rnd(ref rng), nz2 = Rnd(ref rng);
            // (1) darbe
            ph += (36.0 + 50.0 * System.Math.Exp(-t * 18.0)) / rate;
            float thump = (float)System.Math.Sin(ph * 6.283185307) * Mathf.Exp(-t * 7f) * 0.9f;
            float bang = nz * Mathf.Exp(-t * 30f) * 0.8f;
            // (2) sac: kisa gurultu darbesiyle uyarilan rezonatorler + ezilme hisirtisi
            float ex = nz * (Mathf.Exp(-t * 16f) + 0.25f * Mathf.Exp(-Mathf.Abs(t - 0.16f) * 30f));
            float metal = 0f;
            for (int k = 0; k < 3; k++)
            {
                float y = a1[k] * y1[k] - a2[k] * y2[k] + ex * (1f - rr[k]) * 14f;
                y2[k] = y1[k]; y1[k] = y;
                metal += y * rg[k];
            }
            float crunch = nz2 * Mathf.Exp(-t * 6f) * 0.3f;
            // (3) cam
            hp += (nz - hp) * aH;
            float glass = (nz - hp) * (Mathf.Exp(-Mathf.Max(0f, t - 0.015f) * 20f) * 0.5f + Mathf.Exp(-Mathf.Abs(t - 0.22f) * 16f) * 0.2f);
            for (int k = 0; k < G; k++)
            {
                float tt = t - gon[k];
                if (tt > 0f) glass += Mathf.Sin(6.2831853f * gf[k] * tt) * Mathf.Exp(-tt * gdec[k]) * 0.09f;
            }
            // (4) suruklenme: 0.15 - 1.3 sn
            lpS += (nz2 - lpS) * aS;
            lpS2 += (lpS - lpS2) * aS2;
            float st = t - 0.15f;
            float scrape = st > 0f ? (lpS - lpS2) * 1.6f * Mathf.Exp(-st * 2.6f) * (0.7f + 0.3f * Mathf.Sin(t * 70f)) : 0f;
            // (5) dokulen parcalar
            if (t > 0.25f && t < 1.7f && (rng & 0x3FF) == 5) click = 0.45f * (1f - t / 1.7f);
            click *= 0.992f;
            float bits = (nz - hp) * click;

            float sm = thump + bang + metal * 0.9f + crunch + glass + scrape + bits;
            sm = sm / (1f + Mathf.Abs(sm));
            d[i] = sm * Mathf.Clamp01((2.3f - t) / 0.3f);
        }
        AudioClip c = AudioClip.Create("crash_gen", n, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }
}
