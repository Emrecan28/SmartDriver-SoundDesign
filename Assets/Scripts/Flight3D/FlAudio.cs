using UnityEngine;

/// <summary>
/// Prosedurel ucus sesleri (dosya gerektirmez, uygulama boyutunu artirmaz). Ucagin motor tipine gore:
///  - Turbofan (yolcu jetleri): egzoz ugultusu + alcak gurleme, devire bagli fan vinlamasi, kalkis gucunde "testere" sesi,
///    ince turbin isligi; ters itiste sert, dalgali ugultu.
///  - Askeri jet: daha sert ve kalin ugultu, tam gucte citirtili art yakici.
///  - Turboprop: pervane kanat vurusu (iki motor arasi hafif vuru) + turbin isligi.
///  - Pistonlu: silindir ateslemeleri + pervane.
/// Ortak: hava akisi (hiza bagli), pistte teker gurultusu, fren, tekerlek degme "cik" sesi ve govde darbesi,
/// inis takimi / flap motoru viziltisi, stall ve takim ikazlari, kisa bip'ler.
/// Hepsi gaz kolu (N1), fren, ters itis ve hiza anlik baglidir.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public sealed class FlAudio : MonoBehaviour
{
    public enum Engine { Turbofan, Military, Turboprop, Piston }

    // ana is parcacigindan yazilir, ses is parcacigindan okunur
    private volatile float _n1 = 0.2f, _air, _ground, _master = 1f, _stall, _horn, _cockpit, _rev, _brake, _motor, _tdPower;
    private volatile int _beepFrames, _tdCount, _type, _lightCount;
    private volatile float _mach, _gLoad, _turn, _turnPan;
    private float _turnS, _turnPanS;
    private int _lightSeen;
    private bool _abWas;
    private volatile int _beepTotal = 1, _radioFrames, _radioTotal = 1;
    private float _lpRadio, _lpRadio2;
    private volatile float _beepFreq = 880f;

    private int _rate = 44100;
    private uint _rng = 2463534242u;
    private double _phFan, _phFan2, _phBeep, _phHorn, _phShaft, _phTurb, _phProp, _phProp2, _phFire, _phMotor, _phChirp, _phThump, _t;
    private float _lpRoar, _lpRoar2, _lpLow, _lpLow2, _bpWind, _bpWind2, _lpRumble, _lpSaw, _lpSaw2, _lpMid, _lpMid2, _lpBurble, _lpBrake, _lpBrake2;
    private float _n1S = 0.2f, _revS, _brakeS, _motorS, _chirpEnv, _thumpEnv, _crackle, _crackleHold;
    private int _tdSeen;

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
            case "p_stealth": e = Engine.Military; break;
        }
        _type = (int)e;
    }

    private void Awake()
    {
        _rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        _src = GetComponent<AudioSource>();
        AudioClip dc = AudioClip.Create("fl_dc", 2048, 1, _rate, false);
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

    /// <summary>Kisa uyari bip'i (or. kapidan gecis, otopilot).</summary>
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

    private void OnTouchdown(float fpm, bool mains)
    {
        _tdPower = Mathf.Clamp(fpm / 600f, 0.35f, 1f) * (mains ? 1f : 0.6f);
        _tdCount++;
    }

    private void Update()
    {
        if (Plane == null) return;
        if (!_hooked)
        {
            _hooked = true;
            Plane.OnTouchdown += OnTouchdown;
        }
        bool sound = GameSettings.Sound && Time.timeScale > 0f;
        _master = sound ? 1f : 0f;
        _n1 = Plane.Crashed ? 0f : Plane.N1;
        _air = Mathf.Clamp01(Plane.Airspeed / 160f);
        float gs = Plane.Velocity.magnitude;
        _ground = Plane.OnGround ? Mathf.Clamp01(gs / 60f) : 0f;
        _stall = Plane.Stalling ? 1f : 0f;
        bool gearWarn = !Plane.GearDown && !Plane.OnGround && Plane.RadioAlt < 220f && Plane.Ctl.Throttle < 0.2f && !Plane.Crashed;
        _horn = gearWarn ? 1f : 0f;
        _cockpit = Cam != null && Cam.Current == FlCamera.Mode.Cockpit ? 1f : 0f;
        _rev = Plane.Ctl.Reverse && Plane.OnGround && !Plane.Crashed ? 1f : 0f;
        _brake = Plane.Ctl.Brake && Plane.OnGround && !Plane.Crashed ? Mathf.Clamp01(gs / 35f) : 0f;

        // inis takimi hareket ederken ve flap kademesi degisince elektrik / hidrolik motor viziltisi
        if (_lastFlaps < 0) _lastFlaps = Plane.Flaps;
        if (Plane.Flaps != _lastFlaps) { _lastFlaps = Plane.Flaps; _flapMotor = 1.5f; }
        if (_flapMotor > 0f) _flapMotor -= Time.deltaTime;
        bool gearMoving = Plane.GearPos > 0.02f && Plane.GearPos < 0.98f;
        _motor = !Plane.Crashed && (gearMoving || _flapMotor > 0f) ? (gearMoving ? 1f : 0.7f) : 0f;

        // savas ucagi: Mach (transonik titresim), G yuku (govde gerilmesi), art yakici atesleme "vuf"u
        // donus / yatis: hava akisi guclenir ve donusun dis tarafindan duyulur (stereo)
        Vector3 om = Plane.Omega;
        _turn = Plane.Crashed || Plane.OnGround ? 0f : Mathf.Clamp01((Mathf.Abs(om.y) * 1.6f + Mathf.Abs(om.z) * 0.45f + Mathf.Abs(om.x) * 0.5f) * _air);
        _turnPan = Mathf.Clamp(-om.y * 2.2f, -0.55f, 0.55f);
        _mach = Plane.Crashed ? 0f : Plane.Mach;
        _gLoad = Plane.Crashed ? 1f : Plane.LoadFactor;
        bool ab = _type == (int)Engine.Military && !Plane.Crashed && Plane.N1 > 0.9f;
        if (ab && !_abWas) _lightCount++;
        _abWas = ab;
    }

    private void OnDestroy()
    {
        if (Plane != null && _hooked) Plane.OnTouchdown -= OnTouchdown;
        if (_src != null && _src.clip != null) Destroy(_src.clip);
    }

    private float Noise()
    {
        _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5;
        return (_rng & 0xFFFFFF) / 8388608f - 1f;
    }

    private static float Coef(float cutHz, float rate) => 1f - Mathf.Exp(-6.2831853f * cutHz / rate);

    private void OnAudioFilterRead(float[] data, int channels)
    {
        float master = _master, stall = _stall, horn = _horn, ck = _cockpit, air = _air, gnd = _ground;
        int type = _type;
        float rate = _rate;
        double dt = 1.0 / rate;
        int frames = data.Length / Mathf.Max(1, channels);
        float block = frames / rate;

        // blok basina yumusatma (ani gaz / fren degisiminde "tik" olmasin)
        _n1S += (_n1 - _n1S) * Mathf.Min(1f, block * 14f);
        _turnS += (_turn - _turnS) * Mathf.Min(1f, block * 5f);
        _turnPanS += (_turnPan - _turnPanS) * Mathf.Min(1f, block * 4f);
        float tpL = 1f - Mathf.Max(0f, _turnPanS), tpR = 1f + Mathf.Min(0f, _turnPanS);
        _revS += (_rev - _revS) * Mathf.Min(1f, block * 5f);
        _brakeS += (_brake - _brakeS) * Mathf.Min(1f, block * 8f);
        _motorS += (_motor - _motorS) * Mathf.Min(1f, block * 10f);
        float n1 = _n1S, rev = _revS, brake = _brakeS, motor = _motorS;
        float on = n1 > 0.05f ? 1f : 0f;
        float thr = Mathf.Clamp01((n1 - 0.2f) / 0.8f);
        float inside = ck > 0.5f ? 1f : 0f;
        float outGain = inside > 0.5f ? 0.55f : 1f;      // kokpitte motor boguk, ruzgar belirgin

        if (_tdCount != _tdSeen)
        {
            _tdSeen = _tdCount;
            _chirpEnv = _tdPower;
            _thumpEnv = _tdPower;
            _phChirp = 0.0;
            _phThump = 0.0;
        }

        bool jet = type == (int)Engine.Turbofan || type == (int)Engine.Military;
        bool mil = type == (int)Engine.Military;
        bool tprop = type == (int)Engine.Turboprop;
        bool piston = type == (int)Engine.Piston;

        // --- jet
        float roarCut = (mil ? 260f : 200f) + (mil ? 2300f : 1650f) * thr * thr + 280f * air + 500f * rev;
        float aRoar = Coef(roarCut, rate);
        float roarAmp = (0.10f + (mil ? 0.62f : 0.50f) * Mathf.Pow(thr, 1.4f) + 0.22f * rev * (0.4f + thr)) * on * outGain;
        float aLow = Coef(mil ? 95f : 75f, rate);
        float lowAmp = ((mil ? 0.55f : 0.34f) * thr * thr + 0.05f + 0.25f * rev) * on;
        float fanF = 520f + 2350f * n1;
        float fanAmp = (0.018f + 0.034f * thr) * on * (inside > 0.5f ? 0.6f : 1f) * (mil ? 0.5f : 1f);
        float shaftF = 38f + 64f * n1;
        float sawAmp = Mathf.Clamp01((thr - 0.72f) / 0.28f) * (mil ? 0.05f : 0.11f) * on * outGain;
        float aSaw = Coef(900f, rate), aSaw2 = Coef(240f, rate);
        float turbF = 3100f + 3900f * n1;
        float turbAmp = (0.006f + 0.011f * thr) * on * (inside > 0.5f ? 0.4f : 1f);
        float aMid = Coef(1900f, rate), aMid2 = Coef(520f, rate);
        float burn = mil ? Mathf.Clamp01((thr - 0.8f) / 0.2f) : 0f;       // art yakici
        // art yakicida derin gurleme; ses hizi civarinda (Mach 0.9-1.1) sok titresimi; yuksek G'de govde ugultusu
        float buffet = mil ? Mathf.Clamp01(1f - Mathf.Abs(_mach - 0.99f) / 0.1f) : 0f;
        float gHum = mil ? Mathf.Clamp01((_gLoad - 3f) / 5f) : 0f;
        lowAmp += (burn * 0.34f + buffet * 0.4f + gHum * 0.15f) * on;
        if (_lightCount != _lightSeen)
        {
            _lightSeen = _lightCount;
            _thumpEnv = Mathf.Max(_thumpEnv, 0.85f);
            _phThump = 0.0;
        }

        // --- pervaneli
        float propRpm = tprop ? 900f + 1250f * n1 : 750f + 2050f * n1;
        float bladeF = propRpm / 60f * (tprop ? 4f : 2f);
        float propAmp = (tprop ? 0.16f + 0.3f * thr : 0.10f + 0.2f * thr) * on * outGain;
        float fireF = propRpm / 60f * 3f;                                  // 6 silindir, 4 zamanli
        float fireAmp = (0.2f + 0.34f * thr) * on * outGain;
        float aBurble = Coef(140f, rate);
        float aExh = Coef(260f + 1500f * thr, rate);

        // --- ortak
        float windAmp = air * air * (inside > 0.5f ? 0.34f : 0.22f) + buffet * 0.12f + gHum * 0.06f;
        float aWind = Coef(480f + 1500f * air, rate);
        float aRumble = Coef(90f, rate);
        float aBrake = Coef(760f, rate), aBrake2 = Coef(300f, rate);
        float chirpDecay = Mathf.Exp(-(float)dt * 9f), thumpDecay = Mathf.Exp(-(float)dt * 7f);
        int beep = _beepFrames, beepTotal = Mathf.Max(1, _beepTotal), radio = _radioFrames, radioTotal = Mathf.Max(1, _radioTotal);
        float beepF = _beepFreq;
        const double Tau = 6.283185307;

        for (int i = 0; i < data.Length; i += channels)
        {
            _t += dt;
            float nz = Noise();
            float s = 0f;

            if (jet)
            {
                // egzoz ugultusu: iki kutuplu alcak geciren gurultu; ters itiste 28 Hz dalgalanir
                _lpRoar += (nz - _lpRoar) * aRoar;
                _lpRoar2 += (_lpRoar - _lpRoar2) * aRoar;
                float flutter = 1f + rev * 0.35f * (float)System.Math.Sin(_t * Tau * 28.0);
                s += _lpRoar2 * 2.4f * roarAmp * flutter;
                // alcak gurleme (kalkis gucunde govdeyi titreten kisim)
                _lpLow += (Noise() - _lpLow) * aLow;
                _lpLow2 += (_lpLow - _lpLow2) * aLow;
                s += _lpLow2 * 7f * lowAmp;
                // fan vinlamasi: iki yakin ton (hafif titresim) + bir ust kismi
                _phFan += fanF * (1.0 + 0.004 * System.Math.Sin(_t * 7.0)) * dt;
                _phFan2 += fanF * 1.012 * dt;
                s += (float)(System.Math.Sin(_phFan * Tau) * 0.55 + System.Math.Sin(_phFan2 * Tau) * 0.3 + System.Math.Sin(_phFan * Tau * 2.0) * 0.15) * fanAmp;
                // "testere": yuksek gucte saft frekansinin katlari (bant gecirilmis testere disi dalga)
                if (sawAmp > 0.0005f)
                {
                    _phShaft += shaftF * dt;
                    float saw = (float)((_phShaft - System.Math.Floor(_phShaft)) * 2.0 - 1.0);
                    _lpSaw += (saw - _lpSaw) * aSaw;
                    _lpSaw2 += (_lpSaw - _lpSaw2) * aSaw2;
                    s += (_lpSaw - _lpSaw2) * 2.2f * sawAmp;
                }
                // turbin isligi
                _phTurb += turbF * dt;
                s += (float)System.Math.Sin(_phTurb * Tau) * turbAmp;
                // art yakici: orta bant gurultu, rastgele basamaklarla citirdar
                if (burn > 0.001f)
                {
                    _lpMid += (nz - _lpMid) * aMid;
                    _lpMid2 += (_lpMid - _lpMid2) * aMid2;
                    _crackleHold -= 1f;
                    if (_crackleHold <= 0f) { _crackle = 0.45f + 0.55f * Mathf.Abs(Noise()); _crackleHold = 30f + 220f * Mathf.Abs(Noise()); }
                    s += (_lpMid - _lpMid2) * 1.5f * burn * _crackle * outGain;
                }
            }
            else
            {
                // pervane kanat vurusu: darbeli dalga (5 harmonik); cok motorluda ikinci motor %1.4 farkli -> vuru
                _phProp += bladeF * dt;
                double pp = _phProp * Tau;
                float blade = (float)(System.Math.Sin(pp) * 0.5 + System.Math.Sin(pp * 2.0) * 0.28 + System.Math.Sin(pp * 3.0) * 0.14 + System.Math.Sin(pp * 4.0) * 0.07 + System.Math.Sin(pp * 5.0) * 0.04);
                if (tprop)
                {
                    _phProp2 += bladeF * 1.014 * dt;
                    double p2 = _phProp2 * Tau;
                    blade = blade * 0.6f + (float)(System.Math.Sin(p2) * 0.5 + System.Math.Sin(p2 * 2.0) * 0.28 + System.Math.Sin(p2 * 3.0) * 0.14) * 0.6f;
                }
                s += blade * propAmp;
                if (piston)
                {
                    // silindir ateslemeleri: temel + yarim kat (topuklama) + katlar, egzozdan gecer
                    _phFire += fireF * (1.0 + 0.01 * System.Math.Sin(_t * 3.3)) * dt;
                    double pf = _phFire * Tau;
                    float pulses = (float)(System.Math.Sin(pf) * 0.5 + System.Math.Sin(pf * 0.5) * 0.3 + System.Math.Sin(pf * 2.0) * 0.3 + System.Math.Sin(pf * 3.0) * 0.14);
                    _lpBurble += (nz - _lpBurble) * aBurble;
                    float raw = pulses * (0.8f + _lpBurble * 1.5f) + nz * 0.22f * thr;
                    _lpRoar += (raw - _lpRoar) * aExh;
                    _lpRoar2 += (_lpRoar - _lpRoar2) * aExh;
                    s += _lpRoar2 * fireAmp;
                }
                else
                {
                    // turboprop: turbin isligi + egzoz hisirtisi
                    _phTurb += (2600f + 3000f * n1) * dt;
                    s += (float)System.Math.Sin(_phTurb * Tau) * (0.01f + 0.014f * thr) * on;
                    _lpRoar += (nz - _lpRoar) * aRoar;
                    _lpRoar2 += (_lpRoar - _lpRoar2) * aRoar;
                    s += _lpRoar2 * 2.2f * (0.06f + 0.2f * thr + 0.15f * rev) * on * outGain;
                }
            }

            // hava akisi: bant geciren gurultu
            _bpWind += (nz - _bpWind) * aWind;
            _bpWind2 += (_bpWind - _bpWind2) * aWind * 0.5f;
            float wv = (_bpWind - _bpWind2) * 3f * windAmp * (1f + 0.8f * _turnS);
            // pistte teker gurultusu
            _lpRumble += (Noise() - _lpRumble) * aRumble;
            s += _lpRumble * 6f * gnd * 0.35f;
            // fren: orta-alcak bant surtunme (hiz dustukce azalir)
            if (brake > 0.002f)
            {
                _lpBrake += (nz - _lpBrake) * aBrake;
                _lpBrake2 += (_lpBrake - _lpBrake2) * aBrake2;
                s += (_lpBrake - _lpBrake2) * 1.6f * brake * 0.22f;
            }
            // tekerlek degmesi: lastik "cik" sesi (inen ton + gurultu) ve govde darbesi
            if (_chirpEnv > 0.002f)
            {
                _phChirp += (900.0 + 1500.0 * _chirpEnv) * dt;
                s += ((float)System.Math.Sin(_phChirp * Tau) * 0.35f + nz * 0.65f) * _chirpEnv * 0.3f;
                _chirpEnv *= chirpDecay;
            }
            if (_thumpEnv > 0.002f)
            {
                _phThump += (48.0 + 40.0 * _thumpEnv) * dt;
                s += (float)System.Math.Sin(_phThump * Tau) * _thumpEnv * 0.55f;
                _thumpEnv *= thumpDecay;
            }
            // inis takimi / flap motoru
            if (motor > 0.002f)
            {
                _phMotor += 236.0 * dt;
                double pm = _phMotor * Tau;
                s += (float)(System.Math.Sin(pm) * 0.6 + System.Math.Sin(pm * 2.0) * 0.3 + System.Math.Sin(pm * 3.0) * 0.1) * 0.045f * motor;
            }

            // stall uyarisi: 1.5 kHz kesik bip
            if (stall > 0.5f)
            {
                double cyc = _t * 6.0 - System.Math.Floor(_t * 6.0);
                if (cyc < 0.5) { _phBeep += 1500.0 * dt; s += (System.Math.Sin(_phBeep * Tau) > 0 ? 0.16f : -0.16f); }
            }
            // takim ikazi (surekli korna)
            if (horn > 0.5f)
            {
                _phHorn += 620.0 * dt;
                s += (float)System.Math.Sin(_phHorn * Tau) * 0.1f * (((int)(_t * 2.0) & 1) == 0 ? 1f : 0.4f);
            }
            if (beep > 0)
            {
                beep--;
                _phBeep += beepF * dt;
                // yumusak atak / sonum (tik sesi olmasin) + hafif ust harmonik: elektronik "dit" yerine zil tinisi
                float env = Mathf.Min(1f, (beepTotal - beep) / (0.004f * _rate)) * Mathf.Min(1f, beep / (0.03f * _rate));
                double bph = _phBeep * Tau;
                s += (float)(System.Math.Sin(bph) + 0.28 * System.Math.Sin(bph * 2.0)) * 0.15f * env;
            }
            if (radio > 0)
            {
                radio--;
                _lpRadio += (Noise() - _lpRadio) * 0.45f;
                _lpRadio2 += (_lpRadio - _lpRadio2) * 0.06f;
                int radioDone = radioTotal - radio;
                float renv = radioDone < 140 ? 1.6f : Mathf.Min(1f, radio / (0.04f * _rate)) * 0.55f;   // basta mandal tiki
                s += (_lpRadio - _lpRadio2) * renv * ((_rng & 0x3F) == 0 ? 2.2f : 1f);
            }
            // yumusak sinirlama
            float sl = s + wv * tpL, sr = s + wv * tpR;
            sl = sl / (1f + Mathf.Abs(sl)) * master;
            sr = sr / (1f + Mathf.Abs(sr)) * master;
            if (channels >= 2)
            {
                data[i] = sl;
                data[i + 1] = sr;
                for (int c = 2; c < channels; c++) data[i + c] = (sl + sr) * 0.5f;
            }
            else data[i] = (sl + sr) * 0.5f;
        }
        _beepFrames = beep;
        _radioFrames = radio;
        if (_t > 100000.0) _t = 0.0;
        // fazlar buyuyup hassasiyet kaybetmesin
        _phFan -= System.Math.Floor(_phFan); _phFan2 -= System.Math.Floor(_phFan2); _phTurb -= System.Math.Floor(_phTurb);
        _phShaft -= System.Math.Floor(_phShaft); _phMotor -= System.Math.Floor(_phMotor);
        if (_phProp > 1e6) _phProp -= System.Math.Floor(_phProp);
        if (_phProp2 > 1e6) _phProp2 -= System.Math.Floor(_phProp2);
        if (_phFire > 1e6) _phFire -= 2.0 * System.Math.Floor(_phFire * 0.5);
    }
}
