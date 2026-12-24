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
    private AudioSource _wind, _screech, _rub;
    private EngineSynth _synth;
    private AudioSource[] _oneShots;
    private int _nextShot;

    // game-audio final: our sound layers (Resources/SoundDesign)
    private AudioSource _engLow, _engMid, _engHigh, _amb;
    private AudioClip _crashLight, _engineStart, _horn1, _horn2;

    private AudioClip _crash, _coin, _whoosh, _beep, _go, _blowoff, _brake;

    private Transform _car, _follow;   // sound object that travels with the car (3D sounds sit on it)
    private float _speed01, _throttle, _brakeAmt;
    private float _engVol = 1f;      // kazada sonumlenir
    private bool _running;
    private bool _paused;
    private float _coinStreakT = -10f;
    private int _coinStreak;

    private void Awake()
    {
        CarDef car = Garage.Selected;
        _car = new GameObject("CarSounds").transform;
        _car.SetParent(transform, false);
        _synth = EngineSynth.Create(_car, car != null ? car.Id : null);
        AudioClip wind = SoundBank.Get("sfx_wind_loop_01");
        _wind = NewSource(wind != null ? wind : Sfx.WindLoop, true);
        AudioClip scr = SoundBank.Get("foley_tyre_screech_01");
        _screech = NewSource(scr != null ? scr : Sfx.SkidLoop, true);
        _engLow = Layer("sfx_engine_loop_low_01");
        _engMid = Layer("sfx_engine_loop_mid_01");
        _engHigh = Layer("sfx_engine_loop_high_01");
        AudioClip amb = SoundBank.Get("amb_highway_loop_01");
        if (amb != null) { _amb = NewSource(amb, true); _amb.spatialBlend = 0f; SoundBank.Route(_amb, SoundBank.Ambience); }
        _rub = NewSource(Sfx.BrakeRubLoop, true);
        _crash = SoundBank.Or("sfx_car_crash_heavy_01", Sfx.CrashClip);
        _crashLight = SoundBank.Get("sfx_car_crash_light_01");
        _engineStart = SoundBank.Get("sfx_engine_start_01");
        _horn1 = SoundBank.Get("sfx_car_horn_01");
        _horn2 = SoundBank.Get("sfx_car_horn_02");
        _coin = SoundBank.Or("sfx_coin_pickup_01", Sfx.CoinClip);
        _whoosh = SoundBank.Or("sfx_traffic_car_pass_01", Sfx.PassClip);
        _beep = SoundBank.Or("ui_countdown_beep_01", Sfx.BeepClip);
        _go = SoundBank.Or("ui_countdown_go_01", Sfx.BeepGoClip);
        _blowoff = SoundBank.Or("sfx_turbo_blowoff_01", Sfx.BlowoffClip);
        _brake = SoundBank.Or("foley_brake_squeal_01", Sfx.BrakeClip);

        _oneShots = new AudioSource[5];
        for (int i = 0; i < _oneShots.Length; i++)
        {
            // every one-shot voice has its own object, so it can play from its own place in the world
            GameObject go = new GameObject("Shot" + i);
            go.transform.SetParent(_car, false);
            _oneShots[i] = NewSource(null, false, go);
        }
    }

    private void Start()
    {
        if (GameSettings.Sound) BeginLoops();
    }

    /// <summary>The car the sounds belong to. Without this the 3D sources stay at the start line and fade out.</summary>
    public void Follow(Transform car)
    {
        _follow = car;
        if (_follow != null) _car.position = _follow.position;
    }

    private void LateUpdate()
    {
        if (_follow != null) _car.position = _follow.position;
    }

    /// <summary>Engine layer loop: routed to SFX, faded by engine revs in Update.</summary>
    private AudioSource Layer(string name)
    {
        AudioClip c = SoundBank.Get(name);
        if (c == null) return null;
        return NewSource(c, true);
    }

    /// <summary>World sound: 3D on the car, SFX group. Music / ambience / UI switch themselves to 2D.</summary>
    private AudioSource NewSource(AudioClip clip, bool loop, GameObject on = null)
    {
        AudioSource s = (on != null ? on : _car.gameObject).AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.clip = clip;
        s.spatialBlend = 1f;
        s.minDistance = 60f;       // the camera is always closer than this: panning yes, fading no
        s.maxDistance = 600f;
        s.dopplerLevel = 0f;       // pitch is controlled by the engine revs
        s.volume = 0f;
        SoundBank.Route(s, SoundBank.SFX);
        return s;
    }

    private void BeginLoops()
    {
        Begin(_wind, 0f);
        Begin(_screech, 0f);
        Begin(_rub, 0f);
        Begin(_engLow, 0f);
        Begin(_engMid, 0f);
        Begin(_engHigh, 0f);
        Begin(_amb, 0f);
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
        if (_synth.Prof.Turbo) Shot(_blowoff, 0.32f, Random.Range(0.95f, 1.08f));
        if (_synth.Rpm01 > 0.55f) _synth.Pops(0.45f);
    }

    /// <summary>Frene basis ani: yalnizca hizliyken ve kisik (her dokunusta bagirmasin).</summary>
    public void BrakeDown()
    {
        if (_speed01 > 0.2f) Shot(_brake, 0.3f + 0.2f * Mathf.Min(1f, _speed01), Random.Range(0.95f, 1.05f));
    }

    public void Countdown(bool go)
    {
        // engine start (own recording) on the first countdown beep, so it is in sync with the race start
        if (!go && !_engineStarted) { _engineStarted = true; Shot(_engineStart, 0.6f, 1f); }
        Shot(go ? _go : _beep, go ? 0.4f : 0.28f, 1f, ui: true);
    }
    private bool _engineStarted;

    /// <summary>Near miss: plays from the side the other car is on (side: -1 left, +1 right).</summary>
    public void NearMiss(float side = 0f) =>
        Shot(_whoosh, 0.6f, Random.Range(0.92f, 1.1f), new Vector3(side * 8f, 0f, 0f));

    /// <summary>Arka arkaya toplanan coinlerde ses her seferinde biraz incelir.</summary>
    public void Coin()
    {
        float now = Time.unscaledTime;
        _coinStreak = now - _coinStreakT < 0.9f ? Mathf.Min(_coinStreak + 1, 8) : 0;
        _coinStreakT = now;
        Shot(_coin, 0.5f, Mathf.Pow(1.0595f, _coinStreak));
    }

    public void Crash()
    {
        _engVol = 0f;
        // uretilen carpisma: darbe + ezilen sac + kirilan cam + suruklenen parcalar (eski kayit hafifce altta)
        // layered crash: heavy hit + light debris (random pitch) + generated metal/glass underneath
        Shot(_crash, 0.66f, Random.Range(0.92f, 1.06f));
        Shot(_crashLight, 0.3f, Random.Range(0.85f, 1.15f));
        Shot(Sfx.CrashClip, 0.24f, Random.Range(0.96f, 1.04f));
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
    /// <summary>Horn (own Clio 5 recordings): random take + slight pitch variation. Key press trigger (H).</summary>
    public void Horn()
    {
        AudioClip h = Random.value < 0.5f ? _horn1 : _horn2;
        if (h == null) h = _horn1 ?? _horn2;
        Shot(h, 0.4f, Random.Range(0.97f, 1.03f));
    }

    private void Update()
    {
        bool sound = GameSettings.Sound;
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.hKey.wasPressedThisFrame) Horn();
#else
        if (Input.GetKeyDown(KeyCode.H)) Horn();
#endif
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
            if (_engLow != null) vol *= 0.5f;   // the car-specific engine and our recorded layers share the space
            // azami hizin ustunde devir son viteste yavasca yukselir ama sinira dayanmaz
            float sEng = _speed01 <= 1f ? _speed01 : 1f + 0.25f * (1f - Mathf.Exp(-(_speed01 - 1f) * 2f));
            _synth.Drive(dt, sEng, _throttle, _running, _brakeAmt > 0.2f, vol);
        }

        // our engine: low / mid / high loops crossfaded and pitched by speed through the gearbox (speed trigger)
        if (_engLow != null)
        {
            // The loops were made at 50 / 90 / 150 firings per second. Each one is pitched to the same target,
            // so the layers stay in tune with each other; the revs come from the gearbox, so gear shifts are heard.
            // same firing rate as the car's own engine synth (revs x cylinders / 2), an octave down if it is very high
            EngineSynth.Profile pr = _synth != null ? _synth.Prof : null;
            bool gas = pr != null && !pr.Electric;
            float fire = gas ? _synth.Rpm01 * pr.Redline / 60f * pr.Cyl * 0.5f : 40f;
            while (fire > 185f) fire *= 0.5f;
            float on = sound && _running && gas ? _engVol * (0.16f + 0.1f * _throttle) : 0f;
            float a = Mathf.Clamp01((fire - 55f) / 30f), b = Mathf.Clamp01((fire - 100f) / 40f);   // low>mid, mid>high
            const float Quarter = Mathf.PI * 0.5f;                                                 // equal-power crossfade
            Lerp(_engLow, on * Mathf.Cos(a * Quarter), fire / 50f, k);
            Lerp(_engMid, on * Mathf.Sin(a * Quarter) * Mathf.Cos(b * Quarter), fire / 90f, k);
            Lerp(_engHigh, on * Mathf.Sin(b * Quarter), fire / 150f, k);
        }
        Lerp(_amb, sound && _running ? 0.22f : 0f, 1f, k);

        float sw = Mathf.Min(_speed01, 1.3f);
        Lerp(_wind, sound && _running ? 0.03f + sw * sw * 0.13f : 0f, 0.9f + sw * 0.3f, k);
        // fren: hafif frende balata surtunmesi (hizla artar); lastik cigligi yalnizca sert frende ve hizliyken
        float kb = 1f - Mathf.Exp(-dt * 12f);
        float rub = sound && _running ? _brakeAmt * Mathf.Clamp01(sw * 1.6f) * 0.2f : 0f;
        Lerp(_rub, rub, 0.75f + sw * 0.5f, kb);
        float hard = Mathf.Clamp01((_brakeAmt - 0.4f) / 0.3f) * Mathf.Clamp01((sw - 0.25f) / 0.3f);
        float abs = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 75f);          // ABS titresimi
        Lerp(_screech, sound && _running ? hard * 0.36f * abs : 0f, 0.95f + sw * 0.12f, kb);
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

    private void Shot(AudioClip clip, float vol, float pitch, Vector3 offset = default, bool ui = false)
    {
        if (clip == null || !GameSettings.Sound || _oneShots == null) return;
        AudioSource s = _oneShots[_nextShot];
        _nextShot = (_nextShot + 1) % _oneShots.Length;
        s.Stop();
        s.clip = clip;
        s.loop = false;
        s.transform.localPosition = offset;
        s.spatialBlend = ui ? 0f : 1f;
        SoundBank.Route(s, ui ? SoundBank.UI : SoundBank.SFX);
        s.volume = vol;
        s.pitch = pitch;
        s.Play();
    }
}
