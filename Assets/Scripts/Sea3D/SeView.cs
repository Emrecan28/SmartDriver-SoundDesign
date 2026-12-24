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
/// Gemi sesleri. Motor, su, ruzgar, yelken ve kiyi BoatVoice ile surekli uretilir; duduk, makine telgrafi, vites, dalgaya
/// carpma, sicrama, marti, yanasma sensoru ve telsiz Sfx kliplerinden calar.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public sealed class SeAudio : MonoBehaviour
{
    private BoatVoice _voice;
    private AudioSource _hyd;                 // dumen hidroligi (buyuk gemi)
    private int _kind, _hornDeep;             // _kind: 0 surat teknesi, 1 buyuk gemi, 2 yelkenli
    private float _hornT, _hornF1 = 233f, _hornF2 = 277f, _hornMin = 0.6f, _prox, _proxPan, _proxT;

    private AudioSource _src;
    public SeBoat Boat;
    public SeCamera Cam;
    private int _lastGear, _boatTacks, _boatSlams;
    private bool _kindSet, _flankWas;
    private float _lastRudder, _whineT, _stillT, _hornCool, _bellCool, _envT, _gullTimer = 4f;

    public static SeAudio Create(Transform parent)
    {
        GameObject go = new GameObject("SeAudio");
        go.transform.SetParent(parent, false);
        go.AddComponent<AudioSource>();
        return go.AddComponent<SeAudio>();
    }

    private void Awake()
    {
        _src = GetComponent<AudioSource>();
        AudioClip dc = AudioClip.Create("se_dc", 2048, 1, Rate, false);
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

    private static int Rate => AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;

    public void Beep(float freq, float seconds) => Sfx.SimBeep(freq);

    /// <summary>Telsiz mandali (kule / liman kontrol mesajlari).</summary>
    public void Radio() => Sfx.RadioClick();

    /// <summary>Korna: kucuk tekne iki tonlu; buyuk gemi derin dudugu (yankili).</summary>
    public void Horn(float seconds = 1.1f)
    {
        EnsureKind();
        if (Boat == null || _hornT > 0f) return;
        float len = Mathf.Max(seconds, _hornMin);
        _hornT = len;
        _hornCool = 25f;
        Sfx.ShipHorn(Boat.Spec.Id, _hornDeep, _hornF1, _hornF2, len);
    }

    /// <summary>Yakinda su sicramasi (yunus / balik). k 0..1.</summary>
    public void Splash(float k)
    {
        if (k >= 0.03f) Sfx.Splash(Mathf.Clamp01(k));
    }

    /// <summary>Govde darbesi (rihtim, kaya, baska tekne). power 0..1.</summary>
    public void Thud(float power) => Sfx.HullThud(Mathf.Clamp(power, 0.2f, 1f));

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
        HornProfile(Boat.Spec.Id, out int deep, out float f1, out float f2, out float min);
        _hornDeep = deep;
        _hornF1 = f1;
        _hornF2 = f2;
        _hornMin = min;
        if (_kind == 1)
        {
            _hyd = new GameObject("Hydraulics").AddComponent<AudioSource>();
            _hyd.transform.SetParent(transform, false);
            _hyd.playOnAwake = false; _hyd.loop = true; _hyd.spatialBlend = 0f; _hyd.volume = 0f; _hyd.pitch = 1.3f;
            _hyd.clip = Sfx.GearMotorLoop;
        }
        _voice = new BoatVoice(Rate, _kind);
        Sfx.PrepareBoat(Boat.Spec.Id, deep, f1, f2, Mathf.Max(_kind == 1 ? 2.6f : 1.1f, min));
    }

    /// <summary>
    /// Her teknenin kendi kornasi: deep 2 = okyanus gemisi / feribot dudugu (cok pes, uzun), 1 = yat / romorkor
    /// (pes, pirincsi), 0 = kucuk tekne elektrikli kornasi (tiz, iki ton). f1 / f2 Hz.
    /// </summary>
    public static void HornProfile(string id, out int deep, out float f1, out float f2, out float min)
    {
        switch (id)
        {
            case "n_container":  deep = 2; f1 = 68f;  f2 = 68.6f; min = 3.0f; break;   // tek, derin dudu
            case "n_carferry":   deep = 2; f1 = 92f;  f2 = 110f;  min = 2.4f; break;   // iki tonlu feribot
            case "n_superyacht": deep = 1; f1 = 128f; f2 = 161f;  min = 1.9f; break;   // yumusak akor
            case "n_tug":        deep = 1; f1 = 150f; f2 = 151.5f; min = 1.4f; break;  // sert, tek ton
            case "s_titan":      deep = 1; f1 = 142f; f2 = 179f;  min = 1.6f; break;
            case "s_aurora":     deep = 1; f1 = 165f; f2 = 208f;  min = 1.5f; break;
            case "s_empress":    deep = 1; f1 = 136f; f2 = 171f;  min = 1.7f; break;
            case "s_bulldog":    deep = 1; f1 = 182f; f2 = 183f;  min = 1.2f; break;   // is teknesi
            case "s_mistral":    deep = 0; f1 = 415f; f2 = 418f;  min = 0.8f; break;   // yelkenli: hava kornasi
            case "s_coral":      deep = 0; f1 = 262f; f2 = 311f;  min = 0.6f; break;
            case "s_lemon":      deep = 0; f1 = 294f; f2 = 349f;  min = 0.5f; break;
            case "s_grape":      deep = 0; f1 = 220f; f2 = 262f;  min = 0.7f; break;
            case "s_orca":       deep = 0; f1 = 277f; f2 = 330f;  min = 0.6f; break;
            case "s_neon":       deep = 0; f1 = 330f; f2 = 392f;  min = 0.45f; break;
            case "s_gold":       deep = 1; f1 = 123f; f2 = 155f;  min = 1.8f; break;
            default:             deep = 0; f1 = 233f; f2 = 277f;  min = 0.6f; break;   // DOLCE
        }
    }

    private void Update()
    {
        float dt = Mathf.Max(1e-4f, Time.unscaledDeltaTime);
        bool sound = GameSettings.Sound && Time.timeScale > 0f;
        if (_hornT > 0f) _hornT -= dt;
        _hornCool -= dt;
        _bellCool -= dt;
        if (Boat == null) return;
        EnsureKind();
        BoatVoice v = _voice;
        v.Master = sound ? 1f : 0f;
        v.Rpm = Boat.Rpm;
        v.Load = Mathf.Abs(Boat.Throttle);
        v.Rev = Boat.Throttle < -0.05f ? Mathf.Abs(Boat.Throttle) : 0f;
        float vmax = Boat.Spec.MaxKn / SeBoat.Kn;
        float u = Mathf.Abs(Boat.U);
        float speed = Mathf.Clamp01(u / Mathf.Max(1f, vmax));
        v.Speed = speed;
        v.Flank = Boat.Flank * Mathf.Clamp01(speed / 0.6f);
        v.Helm = Cam != null && Cam.Current == SeCamera.Mode.Helm ? 1f : 0f;

        // vites: ileri / bos / geri gecisinde "tak"
        int gear = Boat.Throttle > 0.05f ? 1 : Boat.Throttle < -0.05f ? -1 : 0;
        bool flankOn = Boat.Flank > 0.05f;
        if (gear != _lastGear || (flankOn && !_flankWas))
        {
            if (gear != _lastGear && gear != 0) Sfx.Clunk();
            if (_kind == 1 && _bellCool <= 0f) { Sfx.ShipBell(); _bellCool = 1.5f; }     // makine telgrafi (buyuk gemi)
            _lastGear = gear;
        }
        _flankWas = flankOn;

        // donus: dis tarafta su yarma sesi; buyuk gemide dumen hidroligi
        v.Carve = Mathf.Clamp01(Mathf.Abs(Boat.R) * u / 2.2f);
        v.CarvePan = Boat.R > 0f ? -0.65f : 0.65f;
        float rr = Mathf.Abs(Boat.Rudder - _lastRudder) / dt;
        _lastRudder = Boat.Rudder;
        _whineT = Mathf.Lerp(_whineT, Mathf.Clamp01(rr / 1.6f), dt * 8f);
        if (_hyd != null)
        {
            _hyd.volume = sound ? _whineT * 0.14f : 0f;
            if (_hyd.volume > 0.004f) { if (!_hyd.isPlaying) _hyd.Play(); } else if (_hyd.isPlaying) _hyd.Stop();
        }

        // ruzgar: gorunen ruzgar, geldigi taraftan
        v.Wind = Mathf.Clamp01((Boat.ApparentWind - 2f) / 22f);
        Transform ct = Cam != null && Cam.Cam != null ? Cam.Cam.transform : null;
        if (ct != null)
        {
            Vector2 w = FlSea.Wind * (6f + FlSea.Amp * 8f);
            Vector3 from = Boat.Velocity - new Vector3(w.x, 0f, w.y);
            if (from.sqrMagnitude > 0.01f) v.WindPan = Mathf.Clamp(Vector3.Dot(from.normalized, ct.right), -1f, 1f) * 0.55f;
        }
        v.Luff = Boat.Spec.Sail ? Boat.SailLuff : 0f;
        if (Boat.SailTacks != _boatTacks) { _boatTacks = Boat.SailTacks; Sfx.SailFill(); }

        // dalgaya carpma: tekne gercekten vurdugunda (SeBoat.Slam) derin vurus + su patlamasi
        if (Boat.Slams != _boatSlams)
        {
            _boatSlams = Boat.Slams;
            Sfx.Slam(Boat.SlamPower, Random.Range(-0.25f, 0.25f), _kind == 1);
        }

        // buyuk gemi kalkarken kendiliginden uzun dudugunu calar
        if (u < 0.3f && Mathf.Abs(Boat.Throttle) < 0.05f) _stillT += dt; else if (u > 1.5f) _stillT = 0f;
        Vector3 bp = Boat.transform.position;
        if (_kind == 1 && _stillT > 3f && Boat.Throttle > 0.12f && !Boat.Frozen && SeHarbor.Near(bp.x, bp.z, 350f))
        {
            _stillT = 0f;
            if (_hornCool <= 0f) Horn(2.6f);
        }

        // yanasma sensoru: yaklastikca siklasan kisa bip, engelin oldugu taraftan
        if (_prox > 0.02f && sound)
        {
            _proxT -= dt;
            if (_proxT <= 0f) { _proxT = Mathf.Lerp(0.7f, 0.1f, _prox); Sfx.ProxPip(_proxPan, _prox > 0.93f); }
        }
        else _proxT = 0f;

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
            v.Surf = harbor ? 0f : Mathf.Clamp01(shore / 3f);
            _gullTimer -= 0.5f;
            if ((shore > 0 || harbor) && _gullTimer <= 0f)
            {
                _gullTimer = Random.Range(7f, 18f);
                Sfx.Gull(Random.Range(-0.8f, 0.8f), Random.Range(0.85f, 1.15f));
            }
        }
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        if (_voice != null) _voice.Render(data, channels);
        else System.Array.Clear(data, 0, data.Length);
    }

    private void OnDestroy()
    {
        if (_src != null && _src.clip != null) Destroy(_src.clip);
    }
}
