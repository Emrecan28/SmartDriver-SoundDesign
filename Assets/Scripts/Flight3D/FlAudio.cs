using UnityEngine;

/// <summary>
/// Ucak sesleri. Motor, ruzgar ve pist PlaneVoice ile surekli uretilir (gaz, hiz, fren ve ters itise anlik bagli);
/// tekerlek degmesi, takim motoru, stall ve takim ikazlari, telsiz ve bilgi sesleri Sfx kliplerinden calar.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public sealed class FlAudio : MonoBehaviour
{
    public enum Engine { Turbofan, Military, Turboprop, Piston }

    private PlaneVoice _voice;
    private AudioSource _gear, _stall, _horn;        // takim / flap motoru, stall ve takim ikazlari (dongu)
    private bool _abWas;

    private AudioSource _src;
    public FlAircraft Plane;
    public FlCamera Cam;

    private bool _hooked;
    private int _lastFlaps = -1;
    private float _flapMotor;

    public static FlAudio Create(Transform parent)
    {
        GameObject go = new GameObject("FlAudio");
        go.transform.SetParent(parent, false);
        go.AddComponent<AudioSource>();
        return go.AddComponent<FlAudio>();
    }

    /// <summary>Secili ucagin motor karakteri.</summary>
    public void SetPlane(string planeId)
    {
        Engine e = Engine.Turbofan;
        switch (planeId)
        {
            case "p_acro": e = Engine.Piston; break;
            case "p_jungle":
            case "p_atlas": e = Engine.Turboprop; break;
            case "p_falcon":
            case "p_mach": e = Engine.Military; break;
        }
        _voice.Type = (int)e;
    }

    private void Awake()
    {
        int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        _voice = new PlaneVoice(rate);
        _gear = Loop("Gear", Sfx.GearMotorLoop);
        _stall = Loop("Stall", Sfx.StallLoop);
        _horn = Loop("GearHorn", Sfx.GearHornLoop);
        Sfx.PreparePlane();
        _src = GetComponent<AudioSource>();
        AudioClip dc = AudioClip.Create("fl_dc", 2048, 1, rate, false);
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

    private AudioSource Loop(string name, AudioClip clip)
    {
        AudioSource s = new GameObject(name).AddComponent<AudioSource>();
        s.transform.SetParent(transform, false);
        s.playOnAwake = false; s.loop = true; s.spatialBlend = 0f; s.volume = 0f; s.clip = clip;
        return s;
    }

    /// <summary>Donguyu yumusakca acip kapatir; tamamen susunca durdurur.</summary>
    private static void Level(AudioSource s, float target)
    {
        s.volume = Mathf.MoveTowards(s.volume, target, Time.unscaledDeltaTime * 6f);
        if (s.volume > 0f) { if (!s.isPlaying) s.Play(); }
        else if (s.isPlaying) s.Stop();
    }

    /// <summary>Kisa bilgi sesi (or. kapidan gecis, otopilot).</summary>
    public void Beep(float freq, float seconds) => Sfx.SimBeep(freq);

    /// <summary>Telsiz mandali (kule / liman kontrol mesajlari).</summary>
    public void Radio() => Sfx.RadioClick();

    private void OnTouchdown(float fpm, bool mains) => Sfx.Touchdown(Mathf.Clamp(fpm / 600f, 0.35f, 1f) * (mains ? 1f : 0.6f));

    private void Update()
    {
        if (Plane == null) return;
        if (!_hooked)
        {
            _hooked = true;
            Plane.OnTouchdown += OnTouchdown;
        }
        bool sound = GameSettings.Sound && Time.timeScale > 0f, alive = !Plane.Crashed;
        PlaneVoice v = _voice;
        v.Master = sound ? 1f : 0f;
        v.N1 = alive ? Plane.N1 : 0f;
        v.Air = Mathf.Clamp01(Plane.Airspeed / 160f);
        float gs = Plane.Velocity.magnitude;
        v.Ground = Plane.OnGround ? Mathf.Clamp01(gs / 60f) : 0f;
        v.Cockpit = Cam != null && Cam.Current == FlCamera.Mode.Cockpit ? 1f : 0f;
        v.Rev = Plane.Ctl.Reverse && Plane.OnGround && alive ? 1f : 0f;
        v.Brake = Plane.Ctl.Brake && Plane.OnGround && alive ? Mathf.Clamp01(gs / 35f) : 0f;
        bool gearWarn = !Plane.GearDown && !Plane.OnGround && Plane.RadioAlt < 220f && Plane.Ctl.Throttle < 0.2f && alive;
        Level(_stall, sound && Plane.Stalling ? 0.55f : 0f);
        Level(_horn, sound && gearWarn ? 0.45f : 0f);

        // inis takimi hareket ederken ve flap kademesi degisince hidrolik motor
        if (_lastFlaps < 0) _lastFlaps = Plane.Flaps;
        if (Plane.Flaps != _lastFlaps) { _lastFlaps = Plane.Flaps; _flapMotor = 1.5f; }
        if (_flapMotor > 0f) _flapMotor -= Time.deltaTime;
        bool gearMoving = Plane.GearPos > 0.02f && Plane.GearPos < 0.98f;
        _gear.pitch = gearMoving ? 1f : 1.18f;
        Level(_gear, sound && alive && (gearMoving || _flapMotor > 0f) ? (gearMoving ? 0.3f : 0.2f) : 0f);

        // donus / yatis: hava akisi guclenir ve donusun dis tarafindan duyulur
        Vector3 om = Plane.Omega;
        v.Turn = !alive || Plane.OnGround ? 0f : Mathf.Clamp01((Mathf.Abs(om.y) * 1.6f + Mathf.Abs(om.z) * 0.45f + Mathf.Abs(om.x) * 0.5f) * v.Air);
        v.TurnPan = Mathf.Clamp(-om.y * 2.2f, -0.55f, 0.55f);
        v.Mach = alive ? Plane.Mach : 0f;
        v.Load = alive ? Plane.LoadFactor : 1f;
        bool ab = v.Type == (int)Engine.Military && alive && Plane.N1 > 0.9f;
        if (ab && !_abWas) Sfx.AfterburnerLight();
        _abWas = ab;
    }

    private void OnDestroy()
    {
        if (Plane != null && _hooked) Plane.OnTouchdown -= OnTouchdown;
        if (_src != null && _src.clip != null) Destroy(_src.clip);
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        if (_voice != null) _voice.Render(data, channels);
    }
}
