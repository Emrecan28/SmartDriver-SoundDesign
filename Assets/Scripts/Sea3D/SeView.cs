using UnityEngine;

/// <summary>
/// Tekne kamerasi: TAKIP (arkadan, tekne boyuna gore mesafe), YAKIN, YUKSEK (kus bakisi, yanasma icin) ve DUMEN
/// (kaptan gozu, dalgayla sallanir). Parmakla surukleyince tekne etrafinda doner, birakinca yavasca geri gelir.
/// </summary>
public sealed class SeCamera : MonoBehaviour
{
    public enum Mode { Chase, Close, High, Helm }

    public Camera Cam { get; private set; }
    public Mode Current { get; private set; } = Mode.Chase;
    public SeBoat Target;
    public SeInput In;

    /// <summary>Sabit kamera (ara sahne / vinc / yukleme): Fixed acikken konum ve bakis noktasi kullanilir.</summary>
    public bool Fixed;
    public Vector3 FixedPos, FixedLook;
    public float FixedFov = 50f;

    private float _yaw, _orbitYaw, _orbitPitch, _orbitIdle, _shake, _impulse;

    public static SeCamera Create(Transform parent)
    {
        GameObject go = new GameObject("SeaCamera");
        go.transform.SetParent(parent, false);
        go.tag = "MainCamera";
        Camera c = go.AddComponent<Camera>();
        c.orthographic = false;
        c.fieldOfView = 60f;
        c.nearClipPlane = 0.5f;
        c.farClipPlane = 30000f;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.55f, 0.72f, 0.92f);
        c.allowHDR = false;
        // tek ses dinleyicisi: onceki sahne (menu) kapanana kadar onun dinleyicisi de acik kaliyordu ("2 audio listeners" uyarisi)
        foreach (AudioListener al in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) al.enabled = false;
        go.AddComponent<AudioListener>();
        SeCamera sc = go.AddComponent<SeCamera>();
        sc.Cam = c;
        return sc;
    }

    public void SetMode(Mode m)
    {
        Current = m;
        _orbitYaw = _orbitPitch = 0f;
        if (Target != null) _yaw = Target.Yaw;
        Cam.nearClipPlane = m == Mode.Helm ? 0.15f : m == Mode.High ? 1.5f : 0.5f;
    }

    public Mode Next()
    {
        Mode m = (Mode)(((int)Current + 1) % 4);
        SetMode(m);
        return m;
    }

    public static string Name(Mode m)
    {
        switch (m)
        {
            case Mode.Close: return "CLOSE CHASE";
            case Mode.High: return "HIGH VIEW";
            case Mode.Helm: return "HELM";
            default: return "CHASE";
        }
    }

    public void Impulse(float k) => _impulse = Mathf.Max(_impulse, k);

    public void Snap()
    {
        if (Target == null) return;
        _yaw = Target.Yaw;
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (Fixed)
        {
            float fdt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            // elde tutulan kamera hissi: cok hafif, yavas salinim (sabit sehpa gibi olu durmasin)
            float tt = Time.unscaledTime;
            Vector3 sway = new Vector3(Mathf.PerlinNoise(tt * 0.23f, 1.7f) - 0.5f, Mathf.PerlinNoise(4.1f, tt * 0.19f) - 0.5f, Mathf.PerlinNoise(tt * 0.17f, 8.3f) - 0.5f) * 0.7f;
            transform.position = Vector3.Lerp(transform.position, FixedPos + sway, 1f - Mathf.Exp(-fdt * 2.5f));
            Quaternion want = Quaternion.LookRotation(FixedLook - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-fdt * 3.5f));
            float ff = Cam.aspect < 1f ? Mathf.Min(FixedFov * 1.28f, 84f) : FixedFov;
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, ff, 1f - Mathf.Exp(-fdt * 3f));
            return;
        }
        if (Target == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (In != null)
        {
            Vector2 d = In.ConsumeCamDrag();
            if (d.sqrMagnitude > 0f)
            {
                _orbitYaw += d.x * 80f;
                _orbitPitch = Mathf.Clamp(_orbitPitch - d.y * 50f, -25f, 60f);
                _orbitIdle = 0f;
            }
            else if (!In.CamTouching)
            {
                _orbitIdle += dt;
                if (_orbitIdle > 2.5f)
                {
                    _orbitYaw = Mathf.LerpAngle(_orbitYaw, 0f, dt * 1.4f);
                    _orbitPitch = Mathf.Lerp(_orbitPitch, 0f, dt * 1.4f);
                }
            }
        }

        SeBoat b = Target;
        float L = Mathf.Max(4f, b.Length);
        float spd = Mathf.Abs(b.U);
        float vmax = b.Spec.MaxKn / SeBoat.Kn;
        float slam = Mathf.Clamp01(spd / Mathf.Max(1f, vmax)) * b.WaveHeight;
        _impulse = Mathf.MoveTowards(_impulse, 0f, dt * 1.5f);
        _shake += dt * 23f;
        float amt = slam * 0.12f + _impulse;           // seyirde kamera titremesi cok hafif
        Vector2 jit = new Vector2(Mathf.PerlinNoise(_shake, 0.4f) - 0.5f, Mathf.PerlinNoise(0.8f, _shake) - 0.5f) * amt;

        Vector3 bp = b.transform.position;
        _yaw = Mathf.LerpAngle(_yaw, b.Yaw + (b.U < -0.5f ? 0f : 0f), 1f - Mathf.Exp(-dt * 2.6f));
        float fov = 58f;
        switch (Current)
        {
            case Mode.Helm:
            {
                Transform v = b.Visual != null ? b.Visual : b.transform;
                transform.position = b.HelmPoint;
                Quaternion look = Quaternion.Euler(0f, b.Yaw, 0f) * Quaternion.Euler(4f - _orbitPitch * 0.6f, _orbitYaw, 0f);
                // dalga sallantisinin yarisi kameraya gecer (mide bulandirmasin)
                Quaternion sway = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(Quaternion.Euler(0f, b.Yaw, 0f)) * v.rotation, 0.5f);
                transform.rotation = look * sway * Quaternion.Euler(jit.y * 3f, jit.x * 3f, 0f);
                fov = 64f;
                break;
            }
            case Mode.High:
            {
                Quaternion rot = Quaternion.Euler(0f, _yaw + _orbitYaw, 0f);
                float h = 26f + L * 2.2f + spd * 0.6f;
                Vector3 want = bp - rot * Vector3.forward * (h * 0.45f) + Vector3.up * h;
                transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-dt * 4f));
                transform.rotation = Quaternion.LookRotation(bp + rot * Vector3.forward * (L * 0.8f) - transform.position);
                fov = 52f;
                break;
            }
            default:
            {
                bool close = Current == Mode.Close;
                float dist = close ? 5f + L * 0.95f : 10f + L * 1.6f;
                float h = close ? 1.6f + L * 0.22f : 3f + L * 0.35f;
                dist += spd * (close ? 0.08f : 0.16f);
                float pitch = Mathf.Atan2(h, dist) * Mathf.Rad2Deg + _orbitPitch;
                Quaternion rot = Quaternion.Euler(pitch, _yaw + _orbitYaw, 0f);
                Vector3 pivot = bp + Vector3.up * (L * 0.12f + 0.6f);
                Vector3 want = pivot - rot * Vector3.forward * Mathf.Sqrt(dist * dist + h * h);
                float floor = 1.1f;
                if (FlWorld.Instance != null) floor = Mathf.Max(floor, FlWorld.Instance.TerrainHeight(want.x, want.z) + 1.5f);
                if (want.y < floor) want.y = floor;
                transform.position = want;
                // dikey ekranda tekne alt kisimda, onundeki su ve hedef gorunsun
                Vector3 fwd = Quaternion.Euler(0f, _yaw + _orbitYaw, 0f) * Vector3.forward;
                Vector3 lookAt = pivot + fwd * L * (Cam.aspect < 1f ? 0.9f : 0.5f) + Vector3.up * (Cam.aspect < 1f ? L * 0.08f : 0f);
                transform.rotation = Quaternion.LookRotation(lookAt - want) * Quaternion.Euler(jit.y * 2f, jit.x * 2f, 0f);
                fov = (close ? 62f : 58f) + Mathf.Clamp01(spd / Mathf.Max(1f, vmax)) * 8f;
                break;
            }
        }
        if (Cam.aspect < 1f) fov = Mathf.Min(fov * 1.28f, 84f);
        // FLANK: hiz hissi (gorus acisi hafif genisler)
        float flankK = b.Flank * Mathf.Clamp01(spd / Mathf.Max(1f, vmax * 0.6f));
        fov += 7f * flankK;
        Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, fov, 1f - Mathf.Exp(-dt * 2.5f));
    }
}

/// <summary>
/// Prosedurel tekne sesleri (dosya gerektirmez, oyun boyutu artmaz). Her ses oyuncunun o anki hareketine baglidir:
///  - Motor: tekne sinifina gore karakter (surat teknesi V8, buyuk gemi / romorkor agir dizel, yelkenli kucuk dizel);
///    gaz kolu = devir + yuk; ileri / bos / geri gecisinde vites "tak"; geri viteste pervane kopurmesi.
///  - Gaz kolu: kucuk teknelerde kol tirnagi "tik", buyuk gemilerde makine telgrafi zili (kademe degisince).
///  - Donus: dis tarafta govdenin suyu yaran hisirtisi (stereo, donus yonune gore); buyuk gemide dumen hidroligi.
///  - Dalga: govde dalga cukuruna oturdugunda gercek dalgaya gore "sap" (hiz arttikca sert), dururken hafif su sesi.
///  - Ruzgar: gorunen ruzgar (gercek ruzgar + tekne hizi), geldigi taraftan duyulur; FLANK'te sert esinti.
///    Yelkenli: yelken kapinca bez cirpinmasi, tramola / kavancoda yelken dolma "fump"u.
///  - Cevre: kiyiya yakin dalga kirilmasi, liman / kiyi yakininda marti sesleri.
///  - Korna: kucuk teknede iki tonlu, buyuk gemide derin, yankili gemi dudugu. Carpma darbesi, yakinlik bip'i
///    (park sensoru gibi: yaklastikca sik, engelin oldugu taraftan), telsiz ve kisa bip'ler.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public sealed class SeAudio : MonoBehaviour
{
    // ana is parcacigi yazar, ses is parcacigi okur
    private volatile float _rpm = 700f, _load, _speed, _master = 1f, _helm, _horn, _rev, _thudPower, _flank;
    private volatile float _carve, _carvePan, _wind, _windPan, _luff, _surf, _prox, _proxPan, _whine, _slapPower, _slapPan, _gullPan, _gullPitch;
    private volatile int _beepFrames, _thudCount, _clunkCount, _slapCount, _tackCount, _gullCount, _gullN, _bellCount, _kind, _hornDeep;
    private volatile int _beepTotal = 1, _radioFrames, _radioTotal = 1;
    private volatile float _beepFreq = 880f, _hornPitch = 1f;

    private int _rate = 44100;
    private uint _rng = 2463534242u;
    private double _phEng, _phHorn1, _phHorn2, _phBeep, _phWhine, _phTurbo, _phThud, _phClunk, _phHyd, _phBell, _phGull, _phProx, _phFump, _t;
    private float _lpEng, _lpEng2, _lpBurble, _bpWater, _bpWater2, _lpHiss, _hornEnv, _lpCav, _lpCav2, _lpThud;
    private float _lpWind, _lpWind2, _flankS, _lpRadio, _lpRadio2, _lpCarve, _lpCarve2, _lpLuff, _lpSurf, _lpSurf2, _lpHorn, _lpHorn2, _lpFump;
    private float _rpmS = 700f, _loadS, _revS, _jitter = 1f, _thudEnv, _clunkAge = 9f, _slapP, _slapPanS, _bellEnv, _bellGap, _fumpEnv;
    private float _carveS, _windS, _luffS, _surfS, _whineS, _proxT, _proxEnv;
    private float _gullEnv, _gullT, _gullGapT, _gullPanS, _gullPitchS = 1f;
    private int _gullLeft, _bellLeft;
    private int _thudSeen, _clunkSeen, _slapSeen, _tackSeen, _gullSeen, _bellSeen, _lastCycle;
    private float[] _echo;
    private int _echoIdx;

    private AudioSource _src;
    public SeBoat Boat;
    public SeCamera Cam;
    private int _lastGear, _boatTacks, _boatSlams;
    private bool _kindSet, _flankWas;
    private float _lastRudder, _whineT, _stillT, _hornCool, _bellCool, _envT, _gullTimer = 4f;
    private float _slamAge = 9f, _lpSlam, _lpSlam2;
    private volatile float _splashK;
    private volatile int _splashCount;
    private int _splashSeen;
    private float _splashAge = 9f, _splashAmp, _lpSpl, _lpSpl2;
    private double _phSlam;

    public static SeAudio Create(Transform parent)
    {
        GameObject go = new GameObject("SeAudio");
        go.transform.SetParent(parent, false);
        go.AddComponent<AudioSource>();
        return go.AddComponent<SeAudio>();
    }

    private void Awake()
    {
        _rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        _echo = new float[Mathf.Max(256, Mathf.RoundToInt(_rate * 0.43f))];
        _src = GetComponent<AudioSource>();
        AudioClip dc = AudioClip.Create("se_dc", 2048, 1, _rate, false);
        float[] ones = new float[2048];
        for (int i = 0; i < ones.Length; i++) ones[i] = 1f;
        dc.SetData(ones, 0);
        _src.clip = dc;
        _src.loop = true;
        _src.playOnAwake = false;
        _src.spatialBlend = 0f;
        _src.volume = 1f;
        _src.Play();
    }

    public void Beep(float freq, float seconds)
    {
        // her bip biraz farkli: ayni ses tekrar tekrar "makine" gibi duyulmasin
        _beepFreq = freq * Random.Range(0.97f, 1.03f);
        int n = Mathf.RoundToInt(seconds * Random.Range(0.92f, 1.08f) * _rate);
        _beepTotal = n;
        _beepFrames = n;
    }

    /// <summary>Telsiz: mandal tiki + kisa parazit (kule / liman kontrol mesajlari).</summary>
    public void Radio()
    {
        _radioFrames = Mathf.RoundToInt(Random.Range(0.13f, 0.19f) * _rate);
        _radioTotal = _radioFrames;
    }

    /// <summary>Korna: kucuk tekne iki tonlu; buyuk gemi derin dudugu (en az 2.2 sn, yankili).</summary>
    public void Horn(float seconds = 1.1f)
    {
        EnsureKind();
        _horn = _hornDeep > 0 ? Mathf.Max(seconds, _hornDeep == 2 ? 2.6f : 1.8f) : seconds;
        _hornCool = 25f;
        float len = Boat != null ? Boat.Length : 9f;
        _hornPitch = Mathf.Clamp(9f / Mathf.Max(4f, len), 0.55f, 1.25f);
    }

    /// <summary>Yakinda su sicramasi (yunus / balik). k 0..1.</summary>
    public void Splash(float k)
    {
        if (k < 0.03f) return;
        _splashK = Mathf.Clamp01(k);
        _splashCount++;
    }

    /// <summary>Govde darbesi (rihtim, kaya, baska tekne). power 0..1.</summary>
    public void Thud(float power)
    {
        _thudPower = Mathf.Clamp(power, 0.2f, 1f);
        _thudCount++;
    }

    /// <summary>Yakinlik uyarisi (park sensoru): level 0 (yok) .. 1 (degmek uzere), pan -1 sol .. +1 sag.</summary>
    public void Proximity(float level, float pan)
    {
        _prox = Mathf.Clamp01(level);
        _proxPan = Mathf.Clamp(pan, -1f, 1f);
    }

    private void EnsureKind()
    {
        if (_kindSet || Boat == null) return;
        _kindSet = true;
        _kind = Boat.Spec.Big ? 1 : Boat.Spec.Sail ? 2 : 0;
        _hornDeep = Boat.Spec.Big ? (Boat.Length > 40f ? 2 : 1) : 0;
    }

    private void Update()
    {
        float dt = Mathf.Max(1e-4f, Time.unscaledDeltaTime);
        bool sound = GameSettings.Sound && Time.timeScale > 0f;
        _master = sound ? 1f : 0f;
        if (_horn > 0f) _horn = Mathf.Max(0f, _horn - dt);
        _hornCool -= dt;
        _bellCool -= dt;
        if (Boat == null) return;
        EnsureKind();
        _rpm = Boat.Rpm;
        _load = Mathf.Abs(Boat.Throttle);
        _rev = Boat.Throttle < -0.05f ? Mathf.Abs(Boat.Throttle) : 0f;
        float vmax = Boat.Spec.MaxKn / SeBoat.Kn;
        float u = Mathf.Abs(Boat.U);
        _speed = Mathf.Clamp01(u / Mathf.Max(1f, vmax));
        _flank = Boat.Flank * Mathf.Clamp01(_speed / 0.6f);
        _helm = Cam != null && Cam.Current == SeCamera.Mode.Helm ? 1f : 0f;

        // vites: ileri / bos / geri gecisinde "tak"
        int gear = Boat.Throttle > 0.05f ? 1 : Boat.Throttle < -0.05f ? -1 : 0;
        bool flankOn = Boat.Flank > 0.05f;
        if (gear != _lastGear || (flankOn && !_flankWas))
        {
            if (gear != _lastGear && gear != 0) _clunkCount++;
            if (_kind == 1 && _bellCool <= 0f) { _bellCount++; _bellCool = 1.5f; }     // makine telgrafi (buyuk gemi)
            _lastGear = gear;
        }
        _flankWas = flankOn;

        // donus: dis tarafta su yarma sesi; buyuk gemide dumen hidroligi
        _carve = Mathf.Clamp01(Mathf.Abs(Boat.R) * u / 2.2f);
        _carvePan = Boat.R > 0f ? -0.65f : 0.65f;
        float rr = Mathf.Abs(Boat.Rudder - _lastRudder) / dt;
        _lastRudder = Boat.Rudder;
        _whineT = Mathf.Lerp(_whineT, Mathf.Clamp01(rr / 1.6f), dt * 8f);
        _whine = _kind == 1 ? _whineT : 0f;

        // ruzgar: gorunen ruzgar, geldigi taraftan
        _wind = Mathf.Clamp01((Boat.ApparentWind - 2f) / 22f);
        Transform ct = Cam != null && Cam.Cam != null ? Cam.Cam.transform : null;
        if (ct != null)
        {
            Vector2 w = FlSea.Wind * (6f + FlSea.Amp * 8f);
            Vector3 from = Boat.Velocity - new Vector3(w.x, 0f, w.y);
            if (from.sqrMagnitude > 0.01f) _windPan = Mathf.Clamp(Vector3.Dot(from.normalized, ct.right), -1f, 1f) * 0.55f;
        }
        _luff = Boat.Spec.Sail ? Boat.SailLuff : 0f;
        if (Boat.SailTacks != _boatTacks) { _boatTacks = Boat.SailTacks; _tackCount++; }

        // dalgaya carpma: tekne gercekten vurdugunda (SeBoat.Slam) derin vurus + su patlamasi
        if (Boat.Slams != _boatSlams)
        {
            _boatSlams = Boat.Slams;
            _slapPower = Boat.SlamPower;
            _slapPan = Random.Range(-0.25f, 0.25f);
            _slapCount++;
        }

        // buyuk gemi kalkarken kendiliginden uzun dudugunu calar
        if (u < 0.3f && Mathf.Abs(Boat.Throttle) < 0.05f) _stillT += dt; else if (u > 1.5f) _stillT = 0f;
        Vector3 bp = Boat.transform.position;
        if (_kind == 1 && _stillT > 3f && Boat.Throttle > 0.12f && !Boat.Frozen && SeHarbor.Near(bp.x, bp.z, 350f))
        {
            _stillT = 0f;
            if (_horn <= 0f && _hornCool <= 0f) Horn(2.6f);
        }

        // cevre: kiyi dalgalari ve martilar (yarim saniyede bir bakilir)
        _envT -= dt;
        if (_envT <= 0f)
        {
            _envT = 0.5f;
            FlWorld wd = Boat.World;
            Vector3 p0 = Boat.transform.position;
            int shore = 0;
            if (wd != null)
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI * 0.25f;
                    if (wd.TerrainHeight(p0.x + Mathf.Cos(a) * 55f, p0.z + Mathf.Sin(a) * 55f) > -1.2f) shore++;
                }
            bool harbor = SeHarbor.Near(p0.x, p0.z, 150f);
            _surf = harbor ? 0f : Mathf.Clamp01(shore / 3f);
            _gullTimer -= 0.5f;
            if ((shore > 0 || harbor) && _gullTimer <= 0f)
            {
                _gullTimer = Random.Range(7f, 18f);
                _gullN = Random.Range(1, 4);
                _gullPan = Random.Range(-0.8f, 0.8f);
                _gullPitch = Random.Range(0.85f, 1.15f);
                _gullCount++;
            }
        }
    }

    private float Noise()
    {
        _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5;
        return (_rng & 0xFFFFFF) / 8388608f - 1f;
    }

    private static float Coef(float cutHz, float rate) => 1f - Mathf.Exp(-6.2831853f * cutHz / rate);

    private static void Pan(float p, out float l, out float r)
    {
        l = 1f - Mathf.Max(0f, p);
        r = 1f + Mathf.Min(0f, p);
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        if (_echo == null) return;
        float spd = _speed, master = _master, helm = _helm;
        int kind = _kind, deep = _hornDeep;
        bool hornOn = _horn > 0f;
        float hp = _hornPitch;
        float rate = _rate;
        double dt = 1.0 / rate;
        int frames = data.Length / Mathf.Max(1, channels);
        float block = frames / rate;
        _rpmS += (_rpm - _rpmS) * Mathf.Min(1f, block * 16f);
        _loadS += (_load - _loadS) * Mathf.Min(1f, block * 10f);
        _revS += (_rev - _revS) * Mathf.Min(1f, block * 6f);
        _flankS += (_flank - _flankS) * Mathf.Min(1f, block * 3f);
        _carveS += (_carve - _carveS) * Mathf.Min(1f, block * 6f);
        _windS += (_wind - _windS) * Mathf.Min(1f, block * 2f);
        _luffS += (_luff - _luffS) * Mathf.Min(1f, block * 3f);
        _surfS += (_surf - _surfS) * Mathf.Min(1f, block * 0.8f);
        _whineS += (_whine - _whineS) * Mathf.Min(1f, block * 10f);
        float rpm = _rpmS, load = _loadS, rev = _revS;
        float aWind = Coef(500f + 700f * _windS + 900f * _flankS, rate);

        if (_thudCount != _thudSeen) { _thudSeen = _thudCount; _thudEnv = _thudPower; _phThud = 0.0; }
        if (_clunkCount != _clunkSeen) { _clunkSeen = _clunkCount; _clunkAge = 0f; _phClunk = 0.0; }
        if (_slapCount != _slapSeen) { _slapSeen = _slapCount; _slamAge = 0f; _slapP = _slapPower; _slapPanS = _slapPan; _phSlam = 0.0; }
        if (_splashCount != _splashSeen) { _splashSeen = _splashCount; _splashAge = 0f; _splashAmp = _splashK; }
        float aSpl = Coef(1400f, rate), aSpl2 = Coef(260f, rate);
        if (_bellCount != _bellSeen) { _bellSeen = _bellCount; _bellLeft = 2; _bellGap = 0f; }
        if (_tackCount != _tackSeen) { _tackSeen = _tackCount; _fumpEnv = 1f; _phFump = 0.0; }
        if (_gullCount != _gullSeen) { _gullSeen = _gullCount; _gullLeft = Mathf.Max(1, _gullN); _gullGapT = 0f; _gullPanS = _gullPan; _gullPitchS = _gullPitch; }

        // atesleme frekansi: V8 = devir/60*4; agir dizel (6 sil., dusuk devir) ; kucuk dizel (3 sil.)
        float rpmScale = kind == 1 ? 0.42f : kind == 2 ? 0.55f : 1f;
        double fire = rpm * rpmScale / 60.0 * (kind == 1 ? 3.0 : kind == 2 ? 1.5 : 4.0);
        float engCut = kind == 1 ? 110f + 650f * load + rpm * 0.05f : kind == 2 ? 140f + 500f * load + rpm * 0.05f : 160f + 1400f * load + rpm * 0.12f;
        float aEng = Coef(engCut, rate);
        float engAmp = (kind == 1 ? 0.24f + 0.34f * load : kind == 2 ? 0.14f + 0.2f * load : 0.16f + 0.3f * load) * (helm > 0.5f ? 1.15f : 0.85f);
        float rough = (kind == 0 ? 0.25f : 0.45f) * (1f - 0.6f * load);   // silindirden silindire duzensizlik (rolantide belirgin)
        float whineAmp = kind == 0 ? Mathf.Clamp01((rpm - 2200f) / 3400f) * 0.03f : 0f;
        float turboAmp = kind == 1 ? load * load * 0.014f : 0f;
        float aWater = Coef(600f + 2200f * spd, rate);
        float waterAmp = 0.04f + 0.32f * spd * spd;
        float aHiss = Coef(5200f, rate);
        float aBurble = Coef(120f, rate);
        float aCav = Coef(700f, rate), aCav2 = Coef(230f, rate);
        float aThud = Coef(420f, rate);
        float aCarve = Coef(2400f, rate), aCarve2 = Coef(500f, rate);
        float aLuff = Coef(650f, rate), aSurf = Coef(260f, rate), aSurf2 = Coef(60f, rate), aFump = Coef(700f, rate);
        float aSlam = Coef(420f, rate), aSlam2 = Coef(55f, rate);
        float slamDecay = kind == 1 ? 3.2f : 7f;
        double slamF = kind == 1 ? 44.0 : 72.0;
        float aHorn = Coef(deep == 2 ? 650f : deep == 1 ? 1100f : 2600f, rate);
        float thudDecay = Mathf.Exp(-(float)dt * 8f);
        float bellDecay = Mathf.Exp(-(float)dt * 3.2f), fumpDecay = Mathf.Exp(-(float)dt * 9f);
        float hornAtk = 1f - Mathf.Exp(-(float)dt / (deep > 0 ? 0.09f : 0.03f)), hornRel = 1f - Mathf.Exp(-(float)dt / (deep > 0 ? 0.35f : 0.06f));
        int beep = _beepFrames, beepTotal = Mathf.Max(1, _beepTotal), radio = _radioFrames, radioTotal = Mathf.Max(1, _radioTotal);
        float beepF = _beepFreq;
        float prox = _prox;
        float proxPeriod = Mathf.Lerp(0.7f, 0.09f, prox);
        Pan(_carvePan, out float cL, out float cR);
        Pan(_windPan, out float wL, out float wR);
        Pan(_slapPanS, out float sL0, out float sR0);
        Pan(_proxPan * 0.8f, out float pL, out float pR);
        Pan(_gullPanS, out float gL, out float gR);
        const double Tau = 6.283185307;
        int elen = _echo.Length;

        for (int i = 0; i < data.Length; i += channels)
        {
            _t += dt;
            float nz = Noise();
            float l = 0f, r = 0f;                  // yanli (stereo) sesler
            // motor: atesleme darbeleri (yarim kat + temel + katlar), her cevrimde rastgele guc -> "gurul gurul"
            _phEng += fire * (1.0 + 0.012 * System.Math.Sin(_t * 3.1)) * dt;
            int cycle = (int)System.Math.Floor(_phEng);
            if (cycle != _lastCycle) { _lastCycle = cycle; _jitter = 1f - rough * 0.5f + rough * Mathf.Abs(Noise()); }
            double ph = _phEng * Tau;
            float pulses = (float)(System.Math.Sin(ph) * 0.55 + System.Math.Sin(ph * 2.0) * 0.28 + System.Math.Sin(ph * 0.5) * 0.38 + System.Math.Sin(ph * 3.0) * 0.12) * _jitter;
            _lpBurble += (nz - _lpBurble) * aBurble;
            float raw = pulses * (0.75f + _lpBurble * 1.6f) + nz * 0.25f * load;
            _lpEng += (raw - _lpEng) * aEng;
            _lpEng2 += (_lpEng - _lpEng2) * aEng;
            float s = _lpEng2 * engAmp;
            if (whineAmp > 0.0005f)
            {
                _phWhine += fire * 6.3 * dt;
                s += (float)System.Math.Sin(_phWhine * Tau) * whineAmp;
            }
            if (turboAmp > 0.0005f)
            {
                _phTurbo += (2300.0 + 2800.0 * load) * dt;
                s += (float)System.Math.Sin(_phTurbo * Tau) * turboAmp;
            }
            // geri vites: pervane kopurmesi
            if (rev > 0.002f)
            {
                _lpCav += (nz - _lpCav) * aCav;
                _lpCav2 += (_lpCav - _lpCav2) * aCav2;
                float am = 0.6f + 0.4f * (float)System.Math.Sin(ph * 0.75);
                s += (_lpCav - _lpCav2) * 0.54f * rev * am;
            }
            // vites "tak"
            if (_clunkAge < 0.4f)
            {
                // vites: boguk, yumusak "dump" (keskin tik yok)
                _clunkAge += (float)dt;
                _phClunk += 84.0 * dt;
                float env = Mathf.Min(1f, _clunkAge / 0.012f) * Mathf.Exp(-_clunkAge * 18f);
                s += ((float)System.Math.Sin(_phClunk * Tau) * 0.85f + _lpBurble * 0.5f) * env * 0.12f;
            }
            // makine telgrafi zili: iki vurus, celik tinisi
            if (_bellLeft > 0)
            {
                _bellGap -= (float)dt;
                if (_bellGap <= 0f) { _bellEnv = 1f; _bellLeft--; _bellGap = 0.2f; }
            }
            if (_bellEnv > 0.002f)
            {
                _phBell += 1480.0 * dt;
                double bp = _phBell * Tau;
                s += (float)(System.Math.Sin(bp) + 0.5 * System.Math.Sin(bp * 2.76) + 0.25 * System.Math.Sin(bp * 5.4)) * _bellEnv * 0.06f;
                _bellEnv *= bellDecay;
            }
            // dumen hidroligi (buyuk gemi)
            if (_whineS > 0.003f)
            {
                _phHyd += (330.0 + 90.0 * _whineS) * dt;
                double hph = _phHyd * Tau;
                s += (float)(System.Math.Sin(hph) * 0.6 + System.Math.Sin(hph * 2.0) * 0.3) * _whineS * 0.03f;
            }

            // su: govdeye carpan dalga + kopuk hisirtisi; dururken hafif su sesi
            _bpWater += (nz - _bpWater) * aWater;
            _bpWater2 += (_bpWater - _bpWater2) * aWater * 0.35f;
            s += (_bpWater - _bpWater2) * 2.6f * waterAmp;
            _lpHiss += (Noise() - _lpHiss) * aHiss;
            s += (Noise() - _lpHiss) * 0.05f * spd * spd;
            // dalgaya carpma: derin govde vurusu + suyun patlamasi (yumusak atak, keskin tik yok)
            if (_slamAge < 1.6f)
            {
                _slamAge += (float)dt;
                float env = Mathf.Min(1f, _slamAge / 0.012f) * Mathf.Exp(-_slamAge * slamDecay);
                _phSlam += slamF * (1.0 - 0.25 * System.Math.Min(1.0, _slamAge * 3.0)) * dt;
                _lpSlam += (nz - _lpSlam) * aSlam;
                _lpSlam2 += (_lpSlam - _lpSlam2) * aSlam2;
                float wash = Mathf.Min(1f, _slamAge / 0.05f) * Mathf.Exp(-_slamAge * slamDecay * 0.6f);
                float v = ((float)System.Math.Sin(_phSlam * Tau) * env * 0.9f + (_lpSlam - _lpSlam2) * wash * 2.4f) * (0.4f + 0.6f * _slapP) * (kind == 1 ? 0.75f : 0.5f);
                l += v * sL0; r += v * sR0;
            }
            // donus: dis tarafta suyu yaran govde
            if (_carveS > 0.003f)
            {
                _lpCarve += (nz - _lpCarve) * aCarve;
                _lpCarve2 += (_lpCarve - _lpCarve2) * aCarve2;
                float v = (_lpCarve - _lpCarve2) * _carveS * (0.12f + 0.4f * spd);
                l += v * cL; r += v * cR;
            }
            // ruzgar: gorunen ruzgar, geldigi taraftan; FLANK'te sert ve dalgali
            _lpWind += (Noise() - _lpWind) * aWind;
            _lpWind2 += (_lpWind - _lpWind2) * aWind * 0.2f;
            {
                float gust = 0.7f + 0.3f * (float)System.Math.Sin(_t * 0.9 + System.Math.Sin(_t * 2.3));
                float v = (_lpWind - _lpWind2) * (0.02f + 0.14f * _windS * _windS + 0.3f * _flankS) * gust * (helm > 0.5f ? 1.25f : 0.8f);
                l += v * wL; r += v * wR;
            }
            // yelken: kapinca bez cirpinmasi, dolunca "fump"
            if (_luffS > 0.004f)
            {
                _lpLuff += (nz - _lpLuff) * aLuff;
                double fr = 3.2 + 4.5 * _luffS;
                float flap = (float)(0.5 + 0.5 * System.Math.Sin(_t * fr * Tau + System.Math.Sin(_t * 1.7) * 2.0));
                flap = flap * flap;
                float v = _lpLuff * flap * Mathf.Max(0f, _luffS - 0.15f) * 0.4f;
                l += v * wL; r += v * wR;
            }
            if (_fumpEnv > 0.003f)
            {
                _phFump += 62.0 * dt;
                _lpFump += (nz - _lpFump) * aFump;
                s += ((float)System.Math.Sin(_phFump * Tau) * 0.6f + _lpFump * 1.2f) * _fumpEnv * 0.28f;
                _fumpEnv *= fumpDecay;
            }
            // yakinda su sicramasi (yunus / balik): kisa, yumusak "cuss"
            if (_splashAge < 0.6f)
            {
                _splashAge += (float)dt;
                _lpSpl += (nz - _lpSpl) * aSpl;
                _lpSpl2 += (_lpSpl - _lpSpl2) * aSpl2;
                float env = Mathf.Min(1f, _splashAge / 0.008f) * Mathf.Exp(-_splashAge * 7f);
                s += (_lpSpl - _lpSpl2) * env * _splashAmp * 0.9f;
            }
            // kiyi: kirilan dalga (yavas kabarip sonen gurultu)
            if (_surfS > 0.004f)
            {
                _lpSurf += (nz - _lpSurf) * aSurf;
                _lpSurf2 += (_lpSurf - _lpSurf2) * aSurf2;
                float sw = (float)(0.5 + 0.5 * System.Math.Sin(_t * 0.52 + System.Math.Sin(_t * 0.17) * 1.5));
                s += (_lpSurf - _lpSurf2) * sw * sw * _surfS * 0.9f;
            }
            // martilar: "kii-yow" (perde iner, hizli titresim)
            if (_gullLeft > 0 && _gullEnv <= 0.001f)
            {
                _gullGapT -= (float)dt;
                if (_gullGapT <= 0f) { _gullEnv = 1f; _gullT = 0f; _gullLeft--; _gullGapT = 0.41f + Noise() * 0.09f; }
            }
            if (_gullEnv > 0.001f)
            {
                _gullT += (float)dt;
                float k = Mathf.Clamp01(_gullT / 0.34f);
                double f = (2150.0 - 950.0 * k) * _gullPitchS * (1.0 + 0.045 * System.Math.Sin(_gullT * 26.0 * Tau));
                _phGull += f * dt;
                float env = Mathf.Min(1f, _gullT / 0.03f) * (1f - k);
                double gp = _phGull * Tau;
                float v = (float)(System.Math.Sin(gp) + 0.3 * System.Math.Sin(gp * 2.0)) * env * 0.028f;
                l += v * gL; r += v * gR;
                if (k >= 1f) _gullEnv = 0f;
            }

            // carpma darbesi: alcak vurus + boguk catirti
            if (_thudEnv > 0.002f)
            {
                _phThud += (52.0 + 30.0 * _thudEnv) * dt;
                _lpThud += (nz - _lpThud) * aThud;
                s += ((float)System.Math.Sin(_phThud * Tau) * 0.8f + _lpThud * 1.4f) * _thudEnv * 0.6f;
                _thudEnv *= thudDecay;
            }

            // korna: kucuk tekne iki ton; buyuk gemi derin dudugu (yavas acilir, kapaninca liman yanki yapar)
            _hornEnv += ((hornOn ? 1f : 0f) - _hornEnv) * (hornOn ? hornAtk : hornRel);
            float hs = 0f;
            if (_hornEnv > 0.001f)
            {
                double f1, f2;
                if (deep == 2) { f1 = 72.0; f2 = 72.7; }
                else if (deep == 1) { f1 = 118.0; f2 = 148.6; }
                else { f1 = 233.0 * hp; f2 = 277.0 * hp; }
                double bend = 0.965 + 0.035 * _hornEnv;                       // acilirken bir tik pes baslar
                _phHorn1 += f1 * bend * dt;
                _phHorn2 += f2 * bend * dt;
                double a = _phHorn1 - System.Math.Floor(_phHorn1), b2 = _phHorn2 - System.Math.Floor(_phHorn2);
                float saw = (float)((a * 2.0 - 1.0) * 0.5 + (b2 * 2.0 - 1.0) * 0.5);
                _lpHorn += (saw - _lpHorn) * aHorn;
                _lpHorn2 += (_lpHorn - _lpHorn2) * aHorn;
                hs = (deep > 0 ? _lpHorn2 * (deep == 2 ? 1.25f : 0.8f) : saw * 0.22f) * _hornEnv;
            }
            float e = _echo[_echoIdx];
            _echo[_echoIdx] = hs + e * 0.36f;
            _echoIdx = (_echoIdx + 1) % elen;
            s += hs + (deep > 0 ? e * 0.42f : e * 0.15f);

            if (beep > 0)
            {
                beep--;
                _phBeep += beepF * dt;
                float env = Mathf.Min(1f, (beepTotal - beep) / (0.004f * _rate)) * Mathf.Min(1f, beep / (0.03f * _rate));
                double bph = _phBeep * Tau;
                s += (float)(System.Math.Sin(bph) + 0.28 * System.Math.Sin(bph * 2.0)) * 0.14f * env;
            }
            // yakinlik: park sensoru gibi aralikli bip (cok yakinda surekli), engelin oldugu taraftan
            if (prox > 0.02f)
            {
                _proxT += (float)dt;
                if (_proxT >= proxPeriod) _proxT = 0f;
                float on = prox > 0.93f ? 1f : (_proxT < 0.065f ? 1f : 0f);
                _proxEnv += (on - _proxEnv) * 0.02f;
            }
            else _proxEnv *= 0.995f;
            if (_proxEnv > 0.002f)
            {
                _phProx += 1320.0 * dt;
                float v = (float)System.Math.Sin(_phProx * Tau) * _proxEnv * 0.09f;
                l += v * pL; r += v * pR;
            }
            if (radio > 0)
            {
                radio--;
                _lpRadio += (Noise() - _lpRadio) * 0.45f;
                _lpRadio2 += (_lpRadio - _lpRadio2) * 0.06f;
                int radioDone = radioTotal - radio;
                float renv = radioDone < 140 ? 1.6f : Mathf.Min(1f, radio / (0.04f * _rate)) * 0.55f;
                s += (_lpRadio - _lpRadio2) * renv * ((_rng & 0x3F) == 0 ? 2.2f : 1f);
            }
            float outL = s + l, outR = s + r;
            outL = outL / (1f + Mathf.Abs(outL)) * master;
            outR = outR / (1f + Mathf.Abs(outR)) * master;
            if (channels >= 2)
            {
                data[i] = outL;
                data[i + 1] = outR;
                for (int c = 2; c < channels; c++) data[i + c] = (outL + outR) * 0.5f;
            }
            else data[i] = (outL + outR) * 0.5f;
        }
        _beepFrames = beep;
        _radioFrames = radio;
        if (_t > 100000.0) _t = 0.0;
        if (_phEng > 1e6) { _phEng -= 4.0 * System.Math.Floor(_phEng * 0.25); _lastCycle = (int)System.Math.Floor(_phEng); }
        _phWhine -= System.Math.Floor(_phWhine);
        _phTurbo -= System.Math.Floor(_phTurbo);
        _phHorn1 -= System.Math.Floor(_phHorn1);
        _phHorn2 -= System.Math.Floor(_phHorn2);
        _phHyd -= System.Math.Floor(_phHyd);
        _phBell -= System.Math.Floor(_phBell);
        _phGull -= System.Math.Floor(_phGull);
        _phProx -= System.Math.Floor(_phProx);
        _phFump -= System.Math.Floor(_phFump);
        _phClunk -= System.Math.Floor(_phClunk);
        _phThud -= System.Math.Floor(_phThud);
        _phBeep -= System.Math.Floor(_phBeep);
    }

    private void OnDestroy()
    {
        if (_src != null && _src.clip != null) Destroy(_src.clip);
    }
}
