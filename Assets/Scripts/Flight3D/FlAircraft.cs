using UnityEngine;

/// <summary>Pilotun girdileri (0..1 / -1..1).</summary>
public struct FlControls
{
    public float Pitch;      // +1 = lövye geri (burun yukari)
    public float Roll;       // +1 = saga yatis
    public float Yaw;        // +1 = sag pedal
    public float Throttle;   // 0 rolanti .. 1 TOGA
    public bool Brake;
    public bool Reverse;
}

public enum FlAssist { Easy, Normal, Pro }

/// <summary>
/// Dar govdeli cift motorlu yolcu ucagi (A320 sinifi) icin aerodinamik veriler. Turevler tipik yolcu ucagi
/// degerleridir; hissiyat icin hafifce ayarlanmistir.
/// </summary>
public sealed class FlAirframe
{
    public string Name = "SKY LINER 320";
    public float Mass = 62000f;
    public float WingArea = 122.6f, Span = 34.1f, Chord = 4.2f;
    public Vector3 Inertia = new Vector3(3.1e6f, 4.1e6f, 1.25e6f);   // Unity yerel: x yunuslama, y sapma, z yatis

    public float CL0 = 0.22f, CLa = 5.3f, StallDeg = 14.5f, NegStallDeg = -11f;
    public float CD0 = 0.021f, K = 0.043f;
    public readonly string[] FlapNames = { "UP", "1", "2", "3", "FULL" };
    public readonly float[] FlapCL = { 0f, 0.32f, 0.52f, 0.68f, 0.88f };
    public readonly float[] FlapCD = { 0f, 0.007f, 0.016f, 0.03f, 0.052f };
    public readonly float[] FlapCm = { 0f, -0.012f, -0.022f, -0.032f, -0.045f };
    public readonly float[] FlapStall = { 0f, 2.0f, 1.5f, 1.0f, 0.5f };
    public readonly float[] FlapMaxKt = { 350f, 230f, 215f, 195f, 181f };
    public float GearCD = 0.017f, SpoilerCD = 0.06f, SpoilerCL = -0.5f;
    public float ThrustMax = 2f * 112000f;

    public float Cm0 = 0.045f, Cma = -1.15f, Cmq = -21f, CmDe = 0.62f;
    public float Clb = -0.11f, Clp = -0.46f, Clr = 0.11f, ClDa = 0.04f;
    public float Cnb = 0.14f, Cnr = -0.23f, CnDr = 0.065f, CnDa = -0.004f;
    public float CYb = -0.95f;

    public float V1 = 138f, Vr = 145f, V2 = 152f;           // kt
    public float VrefFull = 135f;
    public float Vmo = 380f;

    // --- sinif farklari (varsayilanlar yolcu ucagi): savas ucagi cevik ve ses ustu, kargo agir
    public bool Fighter, Cargo;
    public float PitchRateEasy = 4.5f, PitchRateNormal = 6.5f;     // derece / sn
    public float RollRateEasy = 11f, RollRateNormal = 15f;          // derece / sn
    public float BankLimitEasy = 45f, BankLimitNormal = 67f;
    public float PitchUpLimit = 28f, PitchDownLimit = -15f;
    public float ThrustLapse = 0.75f, ThrustFadeV = 520f;            // irtifa ile itki kaybi, hizla itki dususu (0 = yok)
    public float WaveMach = 0.78f, WaveK = 0.6f, TransonicBump = 0f;  // dalga suruklemesi
    public Vector3 Eye = new Vector3(0f, 0.6f, 16.2f);               // kokpit gozu (yerel)

    // tekerlekler (Unity yerel, agirlik merkezine gore, teker tabani)
    public Vector3 NoseWheel = new Vector3(0f, -4.42f, 14.8f);
    public Vector3 MainL = new Vector3(-2.6f, -4.42f, -1.05f);
    public Vector3 MainR = new Vector3(2.6f, -4.42f, -1.05f);
    /// <summary>Gorunen boy (govde / kanat acikligi buyugu): kamera uzakligi buna gore.</summary>
    public float ViewSize = 36f;
    /// <summary>Kuyruk tekerlekli ucak yerde burnu yukarida durur (derece).</summary>
    public float TailSit;
    /// <summary>Yerde burun en cok bu kadar kalkar (kuyruk yere surtmesin).</summary>
    public float RotateMax = 12.5f;

    // carpisma noktalari
    public readonly Vector3[] HardPoints =
    {
        new Vector3(0f, -2.0f, 17.5f),     // burun alti
        new Vector3(0f, -2.1f, 2f),        // govde alti
        new Vector3(0f, 0.9f, -18.2f),     // kuyruk (tail strike)
        new Vector3(-6.8f, -2.85f, 4.5f),  // sol motor
        new Vector3(6.8f, -2.85f, 4.5f),   // sag motor
        new Vector3(-18.4f, 0.75f, -4f),   // sol kanat ucu
        new Vector3(18.4f, 0.75f, -4f)     // sag kanat ucu
    };
    public const int TailPoint = 2;

    public float VrefFor(int flaps) => VrefFull + (4 - Mathf.Clamp(flaps, 0, 4)) * 9f;

    /// <summary>
    /// Hangardaki ucaga gore his: ayni guvenli temel uzerinde motor gucu (ACCEL), yatis / yunuslama tepkisi (HANDLING)
    /// ve surat (SPEED) olceklenir. Kalkis / inis hizlari degismez; gorev ipuclari her ucakta gecerli kalir.
    /// </summary>
    public static FlAirframe For(string planeId)
    {
        FlAirframe f = new FlAirframe();
        FlModel model = FlModel.Load("Flight/Models/" + planeId, false) ?? FlModel.Load("Flight/Models/p_rookie", false);
        if (model != null && model.Spec != null) f.Fit(model.Spec, planeId == "p_acro");
        CarDef c = CarCatalog.Get(planeId);
        if (c == null) return f;
        f.Name = c.Name;
        float power = 1f + (c.Accel - 3) * 0.12f;
        float agile = 1f + (c.Handling - 3) * 0.15f;
        f.ThrustMax *= power;
        f.ClDa *= agile;
        f.CmDe *= 1f + (c.Handling - 3) * 0.06f;
        f.CD0 *= 1f - (c.Speed - 2) * 0.06f;
        f.Vmo += (c.Speed - 2) * 35f;
        if (planeId == "p_falcon") Fighterize(f);
        else if (planeId == "p_mach")
        {
            // ses ustu yolcu ucagi: art yakicili guclu motorlar, delta kanat, Mach 2'ye kadar
            f.ThrustMax *= 2.1f;
            f.ThrustLapse = 0.42f; f.ThrustFadeV = 0f;
            f.WaveMach = 1.7f; f.WaveK = 0.2f; f.TransonicBump = 0.012f;
            f.StallDeg = 18f; f.Vmo = 760f;
            f.PitchUpLimit = 35f; f.PitchDownLimit = -25f;
        }
        else if (planeId == "p_atlas")
        {
            // agir kargo: daha agir, daha yavas tepki, ayni guvenli kalkis / inis hizlari
            f.Cargo = true;
            f.Mass *= 1.18f;
            f.Inertia *= 1.2f;
            f.ThrustMax *= 1.12f;
            f.Vmo = 300f;
        }
        return f;
    }

    /// <summary>Tekerlek, carpma noktalari, goz ve kamera olcusu: secili ucagin gercek modelinden.</summary>
    public FlPlaneSpec Spec;
    private void Fit(FlPlaneSpec s, bool tailDragger)
    {
        Spec = s;
        float mz = Mathf.Clamp(s.Main.z, -1.6f, -0.7f);
        MainR = new Vector3(s.Main.x, s.Main.y, mz);
        MainL = new Vector3(-s.Main.x, s.Main.y, mz);
        NoseWheel = new Vector3(0f, s.Nose.y, Mathf.Max(5f, s.Nose.z));
        if (tailDragger) { NoseWheel.y = s.Main.y; TailSit = 9.5f; }
        HardPoints[0] = s.Front; HardPoints[1] = s.Belly; HardPoints[2] = s.Tail;
        HardPoints[3] = new Vector3(-s.Nacelle.x, s.Nacelle.y, s.Nacelle.z); HardPoints[4] = s.Nacelle;
        HardPoints[5] = new Vector3(-s.Tip.x, s.Tip.y, s.Tip.z); HardPoints[6] = s.Tip;
        Eye = s.Eye;
        ViewSize = Mathf.Max(s.Length, s.Span * 2f);
        float clear = Mathf.Atan2(s.Tail.y - s.Main.y, Mathf.Max(1f, mz - s.Tail.z)) * Mathf.Rad2Deg;
        RotateMax = Mathf.Clamp(clear - 1.2f, 7f, 12.5f);
    }

    /// <summary>
    /// Savas ucagi: ~20 m boyunda, art yakicili ~2 x 125 kN itki (itki/agirlik 1.2), ses ustu
    /// (dalga suruklemesi Mach 0.9-1.05 arasinda tumsek, sonra hafif), hizli yatis / yunuslama, genis aci sinirlari.
    /// </summary>
    private static void Fighterize(FlAirframe f)
    {
        f.Fighter = true;
        f.Mass = 21000f; f.WingArea = 62f; f.Span = 13f; f.Chord = 4.8f;
        f.Inertia = new Vector3(2.2e5f, 2.8e5f, 5.5e4f);
        f.CL0 = 0.05f; f.CLa = 3.6f; f.StallDeg = 24f; f.NegStallDeg = -14f;
        f.CD0 = 0.018f; f.K = 0.11f;
        f.ThrustMax = 2f * 140000f;
        f.ThrustLapse = 0.5f; f.ThrustFadeV = 0f;
        f.WaveMach = 1.25f; f.WaveK = 0.12f; f.TransonicBump = 0.022f;
        f.V1 = 130f; f.Vr = 140f; f.V2 = 150f; f.VrefFull = 145f; f.Vmo = 820f;
        // tepkiler: G siniri yuksek hizda yunuslamayi zaten sinirlar; yatis Kolay'da aci komutlu (asagida)
        f.PitchRateEasy = 17f; f.PitchRateNormal = 24f;
        f.RollRateEasy = 75f; f.RollRateNormal = 130f;
        f.BankLimitEasy = 72f; f.BankLimitNormal = 180f;
        f.PitchUpLimit = 80f; f.PitchDownLimit = -75f;
        f.ClDa = 0.06f; f.CmDe = 0.9f;
    }
}

/// <summary>
/// Ucak fizigi: 6 serbestlik dereceli rijit govde, aerodinamik turevler, motor gecikmesi, yer etkisi,
/// yaylı-sonumlu tekerlekler (burun tekerlegi ile yonlendirme, fren, ters itki), ruzgar ve turbulans,
/// carpisma / sert inis tespiti. "Normal law" benzeri fly-by-wire yardimi (Kolay / Normal / Pro).
/// </summary>
public sealed class FlAircraft : MonoBehaviour
{
    public const float Kt = 1.943844f;      // m/s -> knot
    public const float Ft = 3.28084f;       // m -> feet
    public const float G = 9.81f;
    private const float StepDt = 1f / 120f;

    public FlAirframe Frame = new FlAirframe();
    public FlAssist Assist = FlAssist.Easy;
    public FlControls Ctl;

    // durum
    public Vector3 Velocity;
    public Vector3 Omega;                    // Unity yerel acisal hiz (rad/s)
    public float N1 = 0.2f;                  // motor devri (0.2 rolanti .. 1)
    public int Flaps = 1;
    public bool GearDown = true;
    public float GearPos = 1f;               // 0 kalkik .. 1 acik
    public float FlapPos = 0.25f;            // goruntu + aero (gecikmeli)
    public bool Spoilers;
    public bool AutoBrake = true;
    public Vector3 Wind;
    public float Turbulence = 0.15f;
    public bool Frozen;

    // olculenler
    public float Alpha, Beta, Airspeed, Ias, Mach;
    public float Pitch, Bank, Heading;
    public float RadioAlt, VerticalSpeed, LoadFactor = 1f;
    public bool OnGround { get; private set; }
    public float GroundTime { get; private set; }
    public float AirTime { get; private set; }
    public bool Stalling { get; private set; }
    public bool Crashed { get; private set; }
    public string CrashReason { get; private set; } = "";
    public FlSurface Surface { get; private set; }
    public float Elevator, Aileron, Rudder;
    /// <summary>Motor gucu carpani (1 = normal, 0 = iki motor da durdu).</summary>
    public float ThrustScale = 1f;
    /// <summary>Kolay kalkista ek ivme (m/s2): pist kosusu kisa surer. Agirlik merkezinden etkir, burnu oynatmaz.</summary>
    public float Push;
    /// <summary>Kolay modda hedef kovalarken ek donus hizi (derece / sn, + saga).</summary>
    public float TurnBoost;
    public float Buffet;

    // olaylar
    public System.Action<float, bool> OnTouchdown;       // fpm, ana tekerlekler mi
    public System.Action<string> OnCrash;
    public System.Action OnTailStrike;
    public System.Action OnLiftoff;

    private FlWorld _world;
    private Transform _visual;
    private FlPlaneRig _rig;
    private Material _bodyMat;
    private float _sit;
    private float _acc;
    private float _pitchInt, _rollHoldBank;
    private bool _rollHolding;
    private float _lastAirborne = -10f;
    private bool _wasOnGround = true;
    private float _turbT;
    private bool _tailStruck;
    private readonly bool[] _wheelLoaded = new bool[3];

    public Transform Visual => _visual;
    public float ThrustN { get; private set; }
    public bool WheelsLoaded => _wheelLoaded[1] || _wheelLoaded[2];

    // ------------------------------------------------------------------ kurulum
    public static FlAircraft Create(Transform parent, FlWorld world, string planeId)
    {
        GameObject go = new GameObject("Aircraft");
        go.transform.SetParent(parent, false);
        FlAircraft a = go.AddComponent<FlAircraft>();
        a._world = world;
        a.Frame = FlAirframe.For(planeId);
        a.BuildVisual(planeId);
        return a;
    }

    private void BuildVisual(string id)
    {
        GameObject vis = new GameObject("Model");
        vis.transform.SetParent(transform, false);
        _visual = vis.transform;

        FlModel m = FlModel.Load("Flight/Models/" + id, false) ?? FlModel.Load("Flight/Models/p_rookie", false);
        if (m == null) return;
        _bodyMat = FlEnv.NewModelMaterial(m);
        _rig = new FlPlaneRig(_visual, m, _bodyMat, 3);
        if (!FlRender.HighQuality) _rig.Parts[0].T.gameObject.AddComponent<FlShadowCaster>().Init(m.Mesh, this);
    }

    private void OnDestroy()
    {
        _rig?.Dispose();
        if (_bodyMat != null) Destroy(_bodyMat);
    }

    public void Place(Vector3 cgPos, float headingDeg, float speedMs, bool onGround)
    {
        transform.position = cgPos;
        transform.rotation = Quaternion.Euler(0f, headingDeg, 0f);
        Velocity = transform.forward * speedMs;
        Omega = Vector3.zero;
        OnGround = onGround;
        _wasOnGround = onGround;
        AirTime = onGround ? 0f : 5f;
        GroundTime = onGround ? 1f : 0f;
        GearDown = onGround || GearDown;
        GearPos = GearDown ? 1f : 0f;
        _pitchInt = 0f;
        Crashed = false;
        CrashReason = "";
        _tailStruck = false;
        N1 = onGround ? 0.2f : 0.6f;
        if (!onGround) { Ctl.Throttle = 0.55f; }
    }

    /// <summary>Teker tabani yerdeyken agirlik merkezinin yuksekligi.</summary>
    public float RestHeight => -Frame.MainL.y - 0.16f;

    // ------------------------------------------------------------------ dongu
    private void Update()
    {
        if (Frozen || Crashed) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        _acc += dt;
        int steps = 0;
        while (_acc >= StepDt && steps < 8)
        {
            Step(StepDt);
            _acc -= StepDt;
            steps++;
            if (Crashed) break;
        }
        if (steps == 8) _acc = 0f;
        UpdateVisuals(dt);
    }

    private static float Density(float alt) => 1.225f * Mathf.Exp(-Mathf.Max(0f, alt) / 8500f);

    private void Step(float dt)
    {
        Transform t = transform;
        Quaternion rot = t.rotation;
        Quaternion inv = Quaternion.Inverse(rot);
        Vector3 pos = t.position;
        FlAirframe F = Frame;

        // --- ruzgar ve turbulans
        _turbT += dt;
        Vector3 gust = Vector3.zero;
        if (Turbulence > 0f && !OnGround)
        {
            float k = Turbulence * Mathf.Clamp01(RadioAlt / 300f + 0.35f);
            gust = new Vector3(Mathf.PerlinNoise(_turbT * 0.6f, 1.3f) - 0.5f, (Mathf.PerlinNoise(_turbT * 0.9f, 7.1f) - 0.5f) * 0.8f, Mathf.PerlinNoise(_turbT * 0.5f, 3.7f) - 0.5f) * (5f * k);
        }
        Vector3 air = Velocity - (Wind + gust);
        Vector3 vl = inv * air;
        float V = vl.magnitude;
        float rho = Density(pos.y);
        float qbar = 0.5f * rho * V * V;
        Airspeed = V;
        Ias = V * Mathf.Sqrt(rho / 1.225f) * Kt;
        Mach = V / 340f;

        Alpha = V > 3f ? Mathf.Atan2(-vl.y, vl.z) : 0f;
        Beta = V > 3f ? Mathf.Asin(Mathf.Clamp(vl.x / V, -1f, 1f)) : 0f;
        float p = -Omega.z, q = -Omega.x, r = Omega.y;
        float Vs = Mathf.Max(V, 20f);

        // --- yuzeyler (fly-by-wire)
        ComputeSurfaces(dt, V, qbar);

        // --- kanat flaplari ve takim (gecikmeli hareket)
        FlapPos = Mathf.MoveTowards(FlapPos, Flaps / 4f, dt * 0.18f);
        GearPos = Mathf.MoveTowards(GearPos, GearDown ? 1f : 0f, dt / 7f);
        float flapIdx = FlapPos * 4f;
        int fi = Mathf.Clamp(Mathf.FloorToInt(flapIdx), 0, 3);
        float ft = flapIdx - fi;
        float flapCL = Mathf.Lerp(F.FlapCL[fi], F.FlapCL[fi + 1], ft);
        float flapCD = Mathf.Lerp(F.FlapCD[fi], F.FlapCD[fi + 1], ft);
        float flapCm = Mathf.Lerp(F.FlapCm[fi], F.FlapCm[fi + 1], ft);
        float flapSt = Mathf.Lerp(F.FlapStall[fi], F.FlapStall[fi + 1], ft);

        // --- kaldirma katsayisi (stall dahil)
        float aDeg = Alpha * Mathf.Rad2Deg;
        float stall = F.StallDeg + flapSt;
        float clLin = F.CL0 + flapCL + F.CLa * Alpha;
        float clMax = F.CL0 + flapCL + F.CLa * stall * Mathf.Deg2Rad;
        float CL;
        if (aDeg <= stall - 3f && aDeg >= F.NegStallDeg) CL = clLin;
        else if (aDeg > stall - 3f && aDeg <= stall)
        {
            float u = (aDeg - (stall - 3f)) / 3f;
            float c0 = F.CL0 + flapCL + F.CLa * (stall - 3f) * Mathf.Deg2Rad;
            CL = Mathf.Lerp(c0, clMax, 1f - (1f - u) * (1f - u));
        }
        else if (aDeg > stall)
        {
            float drop = Mathf.SmoothStep(0f, 1f, (aDeg - stall) / 7f);
            float post = clMax * (1f - 0.38f * drop);
            float plate = 1.15f * Mathf.Sin(2f * Alpha);
            CL = Mathf.Lerp(post, plate, Mathf.SmoothStep(0f, 1f, (aDeg - stall - 8f) / 15f));
        }
        else
        {
            float neg = F.CL0 + flapCL + F.CLa * F.NegStallDeg * Mathf.Deg2Rad;
            CL = Mathf.Lerp(neg, 1.15f * Mathf.Sin(2f * Alpha), Mathf.SmoothStep(0f, 1f, (F.NegStallDeg - aDeg) / 12f));
        }
        Stalling = aDeg > stall - 0.5f && !OnGround && V > 15f;
        float spoil = Spoilers ? 1f : 0f;
        CL += F.SpoilerCL * spoil * Mathf.Clamp01(V / 30f);

        // yer etkisi
        float hWing = Mathf.Max(0.5f, RadioAlt - 1f);
        float geRatio = Mathf.Clamp01(hWing / F.Span);
        float ge = 1f + 0.06f * (1f - geRatio) * (1f - geRatio);
        float x16 = 16f * hWing / F.Span;
        float induced = (x16 * x16) / (1f + x16 * x16);
        CL *= ge;

        float CD = F.CD0 + flapCD + F.GearCD * GearPos + F.SpoilerCD * spoil + F.K * CL * CL * induced;
        if (aDeg > stall) CD += 1.1f * Mathf.Pow(Mathf.Sin(Alpha), 2f);
        CD += Mathf.Max(0f, Mach - F.WaveMach) * F.WaveK + F.TransonicBump * Mathf.SmoothStep(0f, 1f, (Mach - 0.88f) / 0.17f);   // dalga suruklemesi
        float CY = F.CYb * Beta;

        // --- kuvvetler (yerel)
        Vector3 force = Vector3.zero;
        if (V > 0.5f)
        {
            Vector3 vdir = vl / V;
            Vector3 liftDir = Vector3.Cross(vl, Vector3.right).normalized;
            force += liftDir * (qbar * F.WingArea * CL);
            force += -vdir * (qbar * F.WingArea * CD);
            force += Vector3.right * (qbar * F.WingArea * CY);
        }
        // motor
        float target = 0.2f + 0.8f * Mathf.Clamp01(Ctl.Throttle);
        // motor devri gercekci gecikmeyle yetisir: rolantiden tam guce yolcu ucaginda ~6 sn, savas ucaginda ~3.5 sn
        // (dusuk devirde daha yavas toplar); geri cekince biraz daha hizli duser
        float spoolUp = (F.Fighter ? 0.24f : 0.14f) * (0.55f + 0.6f * N1);
        float spoolDown = F.Fighter ? 0.32f : 0.2f;
        N1 = Mathf.MoveTowards(N1, target, (target > N1 ? spoolUp : spoolDown) * dt);
        float frac = 0.035f + 0.965f * Mathf.Pow(Mathf.Clamp01((N1 - 0.2f) / 0.8f), 1.25f);
        float thrust = F.ThrustMax * frac * Mathf.Pow(rho / 1.225f, F.ThrustLapse) * (F.ThrustFadeV > 0f ? Mathf.Clamp(1f - V / F.ThrustFadeV, 0.2f, 1f) : 1f) * ThrustScale;
        bool reverse = Ctl.Reverse && (OnGround || WheelsLoaded);
        if (reverse) thrust *= -0.42f;
        ThrustN = thrust;
        force += Vector3.forward * (thrust + F.Mass * Push);

        // --- momentler (aero konvansiyonu: L yatis, M yunuslama, N sapma)
        float qn = q * F.Chord / (2f * Vs), pn = p * F.Span / (2f * Vs), rn = r * F.Span / (2f * Vs);
        float Cm = F.Cm0 + flapCm + F.Cma * Mathf.Clamp(Alpha, -0.5f, 0.5f) + F.Cmq * qn + F.CmDe * Elevator;
        if (aDeg > stall) Cm -= 0.08f * Mathf.Clamp01((aDeg - stall) / 6f);
        Cm += thrust * 2.2f / Mathf.Max(1f, qbar * F.WingArea * F.Chord) * 0.6f;   // kanat alti motor: burun yukari
        float Cl = F.Clb * Beta + F.Clp * pn + F.Clr * rn + F.ClDa * Aileron;
        float Cn = F.Cnb * Beta + F.Cnr * rn + F.CnDr * Rudder + F.CnDa * Aileron;
        if (Stalling)
        {
            Cl += (Mathf.PerlinNoise(_turbT * 1.7f, 9.3f) - 0.5f) * 0.05f;   // kanat dusmesi
            Buffet = Mathf.Clamp01((aDeg - stall + 1f) / 4f);
        }
        else Buffet = Mathf.MoveTowards(Buffet, 0f, dt * 2f);
        float qsc = qbar * F.WingArea;
        Vector3 torque = new Vector3(-qsc * F.Chord * Cm, qsc * F.Span * Cn, -qsc * F.Span * Cl);
        // yerde: aerodinamik sonum dusuk hizda kucuk; ek sonum
        torque += -Omega * 2.0e5f * (V < 20f ? 1f : 0.1f);

        // --- dunya kuvvetleri
        Vector3 fWorld = rot * force + Vector3.down * (F.Mass * G);
        Vector3 tWorld = rot * torque;

        // --- tekerlekler / carpisma
        bool anyWheel = false;
        if (_world != null)
            anyWheel = Contacts(dt, pos, rot, ref fWorld, ref tWorld, V);

        // --- integrasyon (yari kapali Euler)
        Vector3 accel = fWorld / F.Mass;
        Velocity += accel * dt;
        Vector3 tLocal = inv * tWorld;
        Omega += new Vector3(tLocal.x / F.Inertia.x, tLocal.y / F.Inertia.y, tLocal.z / F.Inertia.z) * dt;
        Omega = Vector3.ClampMagnitude(Omega, 3f);
        pos += Velocity * dt;
        float ang = Omega.magnitude * dt;
        if (ang > 1e-7f) rot = rot * Quaternion.AngleAxis(ang * Mathf.Rad2Deg, Omega.normalized);
        if (Mathf.Abs(TurnBoost) > 0.01f && !OnGround)
        {
            Quaternion yaw = Quaternion.AngleAxis(TurnBoost * dt, Vector3.up);     // Kolay: takip donusunde ek donus hizi
            rot = yaw * rot;
            Velocity = yaw * Velocity;
        }
        rot.Normalize();
        t.SetPositionAndRotation(pos, rot);

        // --- olcumler
        Vector3 fwd = rot * Vector3.forward, up = rot * Vector3.up;
        Pitch = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
        Vector3 flatRight = Vector3.Cross(Vector3.up, fwd);
        Bank = flatRight.sqrMagnitude > 1e-6f ? Mathf.Atan2(Vector3.Dot(up, flatRight.normalized), Vector3.Dot(up, Vector3.up)) * Mathf.Rad2Deg : 0f;
        Heading = Mathf.Repeat(Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg, 360f);
        float gh = _world != null ? _world.GroundHeight(pos.x, pos.z) : 0f;
        RadioAlt = pos.y - RestHeight - gh;
        VerticalSpeed = Velocity.y;
        LoadFactor = Vector3.Dot(accel + Vector3.up * G, up) / G;

        // --- yerde / havada
        if (anyWheel) { GroundTime += dt; if (GroundTime > 0.15f) OnGround = true; AirTime = 0f; }
        else { AirTime += dt; if (AirTime > 0.25f) { OnGround = false; GroundTime = 0f; } }
        if (_wasOnGround && !OnGround && AirTime > 0.25f)
        {
            _lastAirborne = Time.time;
            OnLiftoff?.Invoke();
        }
        _wasOnGround = OnGround;

        // --- yer spoilerleri / otomatik fren
        if (OnGround && WheelsLoaded && Ctl.Throttle < 0.08f && Ias > 40f) Spoilers = true;
        if (Ctl.Throttle > 0.3f) Spoilers = false;

        if (pos.y < -2f) Crash("DITCHED IN THE SEA");
        if (_world != null && _world.Airport != null)
        {
            var solids = _world.Airport.Solids;
            for (int i = 0; i < solids.Count; i++)
            {
                Bounds b = solids[i];
                b.Expand(new Vector3(8f, 4f, 8f));
                if (b.Contains(pos)) { Crash("HIT A BUILDING"); break; }
            }
        }
    }

    // ------------------------------------------------------------------ tekerlek + zemin temasi
    private bool Contacts(float dt, Vector3 pos, Quaternion rot, ref Vector3 fWorld, ref Vector3 tWorld, float V)
    {
        FlAirframe F = Frame;
        bool any = false;
        Vector3 fwdB = rot * Vector3.forward;
        Vector3 omegaW = rot * Omega;
        float speed = Velocity.magnitude;

        if (GearPos > 0.95f)
        {
            for (int w = 0; w < 3; w++)
            {
                Vector3 local = w == 0 ? F.NoseWheel : (w == 1 ? F.MainL : F.MainR);
                Vector3 arm = rot * local;
                Vector3 wp = pos + arm;
                float gh = _world.GroundHeight(wp.x, wp.z, out FlSurface surf);
                float pen = gh - wp.y;
                _wheelLoaded[w] = false;
                if (pen <= 0f) continue;
                if (surf == FlSurface.Water) { Crash("DITCHED IN THE SEA"); return false; }
                Vector3 vp = Velocity + Vector3.Cross(omegaW, arm);

                // sert inis
                if (w > 0 && !OnGround && AirTime > 0.6f && Time.time - _lastAirborne > 0.5f && !_wheelLoaded[1] && !_wheelLoaded[2])
                {
                    float fpm = -vp.y * 196.85f;
                    _lastAirborne = Time.time + 999f;
                    OnTouchdown?.Invoke(fpm, true);
                    if (fpm > 1100f) { Crash("HARD LANDING, " + Mathf.RoundToInt(fpm) + " FPM"); return false; }
                }
                if (w == 0 && pen > 0.9f && -vp.y > 3f) { Crash("NOSE GEAR COLLAPSED"); return false; }

                bool main = w > 0;
                float k = main ? 1.6e6f : 0.42e6f, c = main ? 2.6e5f : 0.9e5f;
                float fn = k * Mathf.Min(pen, 1.2f) - c * vp.y;
                if (fn <= 0f) continue;
                fn = Mathf.Min(fn, F.Mass * G * 3f);
                _wheelLoaded[w] = true;
                any = true;
                Surface = surf;

                // tekerlek yonu (burun tekerlegi doner)
                Vector3 fw = new Vector3(fwdB.x, 0f, fwdB.z).normalized;
                if (w == 0)
                {
                    float maxSteer = Mathf.Lerp(65f, 5f, Mathf.Clamp01(speed / 28f));
                    float steer = Mathf.Clamp(Ctl.Roll + Ctl.Yaw, -1f, 1f) * maxSteer;
                    fw = Quaternion.AngleAxis(steer, Vector3.up) * fw;
                }
                Vector3 sw = Vector3.Cross(Vector3.up, fw);
                float vLong = Vector3.Dot(vp, fw), vLat = Vector3.Dot(vp, sw);
                bool paved = surf == FlSurface.Runway || surf == FlSurface.Taxi || surf == FlSurface.Apron;
                // pist / apron disi: havalimani duzlugunde cim (agir yuvarlanma); duzlugun disi (arazi, kumsal) ucak icin
                // yol degil: hizliysa pistten cikma kazasi, yavassa tekerlekler cime gomulur ve ucak durur
                if (!paved && FlWorld.AirportMask(wp.x, wp.z) < 0.55f)
                {
                    if (speed > 12f) { Crash("RAN OFF THE AIRFIELD"); return false; }
                }
                float muRoll = paved ? 0.016f : (surf == FlSurface.Sand ? 0.3f : (FlWorld.AirportMask(wp.x, wp.z) < 0.55f ? 0.6f : 0.1f));
                float brake = 0f;
                if (main)
                {
                    if (Ctl.Brake) brake = 1f;
                    else if (AutoBrake && Spoilers && Assist == FlAssist.Easy && Ctl.Throttle < 0.08f) brake = 0.45f;
                }
                float muBrake = (paved ? 0.5f : 0.3f) * brake;
                float muLat = paved ? 0.75f : 0.45f;
                float fLong = -(muRoll + muBrake) * fn * Tanh(vLong / 0.35f);
                float fLat = -muLat * fn * Tanh(vLat / 0.22f);
                Vector3 f = Vector3.up * fn + fw * fLong + sw * fLat;
                fWorld += f;
                tWorld += Vector3.Cross(arm, f);
            }
        }
        else
        {
            for (int w = 0; w < 3; w++) _wheelLoaded[w] = false;
        }

        // carpisma noktalari
        for (int i = 0; i < F.HardPoints.Length; i++)
        {
            Vector3 arm = rot * F.HardPoints[i];
            Vector3 hp = pos + arm;
            float gh = _world.GroundHeight(hp.x, hp.z, out FlSurface surf);
            float pen = gh - hp.y;
            if (pen <= 0f) continue;
            if (surf == FlSurface.Water) { Crash("DITCHED IN THE SEA"); return false; }
            Vector3 vp = Velocity + Vector3.Cross(omegaW, arm);
            if (i == FlAirframe.TailPoint && GearPos > 0.95f && -vp.y < 3f && pen < 0.8f)
            {
                if (!_tailStruck) { _tailStruck = true; OnTailStrike?.Invoke(); }
                Vector3 f = Vector3.up * (2.0e6f * pen - 2.0e5f * vp.y) - new Vector3(vp.x, 0f, vp.z) * 2000f;
                fWorld += f;
                tWorld += Vector3.Cross(arm, f);
                any = true;
                continue;
            }
            if (GearPos < 0.95f && i == 1 && speed < 8f) { any = true; continue; }
            string why = i >= 5 ? "WING TIP HIT THE GROUND" : (i >= 3 ? "ENGINE POD HIT THE GROUND" : (GearPos < 0.95f ? "GEAR WAS UP!" : "CRASHED INTO TERRAIN"));
            Crash(why);
            return false;
        }
        return any;
    }

    private static float Tanh(float x)
    {
        if (x > 9f) return 1f;
        if (x < -9f) return -1f;
        float e = Mathf.Exp(2f * x);
        return (e - 1f) / (e + 1f);
    }

    /// <summary>Dis etkenle dusme (or. fuze isabeti).</summary>
    public void ForceCrash(string reason) => Crash(reason);

    private void Crash(string reason)
    {
        if (Crashed) return;
        Crashed = true;
        CrashReason = reason;
        OnCrash?.Invoke(reason);
    }

    // ------------------------------------------------------------------ fly-by-wire
    private void ComputeSurfaces(float dt, float V, float qbar)
    {
        FlControls c = Ctl;
        float qRef = 0.5f * 1.225f * 125f * 125f;
        float sched = Mathf.Clamp(qRef / Mathf.Max(qbar, 400f), 0.35f, 4f);
        float p = -Omega.z, q = -Omega.x, r = Omega.y;
        float bankRad = Bank * Mathf.Deg2Rad;
        bool flightLaw = !OnGround && AirTime > 0.6f && Assist != FlAssist.Pro;

        // ---- yunuslama
        if (flightLaw)
        {
            float rateMax = (Assist == FlAssist.Easy ? Frame.PitchRateEasy : Frame.PitchRateNormal) * Mathf.Deg2Rad;
            // G siniri: hiz arttikca ayni lövye daha yumusak doner (savas ucagi 300 m/s'de de savrulmaz, yolcu ucagi 2.5 g'yi gecmez)
            float gLim = Frame.Fighter ? (Assist == FlAssist.Easy ? 6.5f : 8.5f) : (Frame.Cargo ? 2.2f : 2.5f);
            rateMax = Mathf.Min(rateMax, (gLim - 1f) * G / Mathf.Max(V, 40f) + 0.02f);
            float cosB = Mathf.Max(0.35f, Mathf.Cos(bankRad));
            float turnQ = G / Mathf.Max(V, 40f) * Mathf.Sin(bankRad) * Mathf.Tan(Mathf.Clamp(bankRad, -1.15f, 1.15f));
            float qCmd = c.Pitch * rateMax * cosB + turnQ;
            // Kolay: lövye birakilinca dik tirmanis / dalis kendiliginden makul bir aciya doner (takla atip kaybolmak yok)
            if (Assist == FlAssist.Easy && Mathf.Abs(c.Pitch) < 0.05f && RadioAlt > 30f && Mathf.Abs(Bank) < 70f)
            {
                float gam = Mathf.Asin(Mathf.Clamp(Velocity.y / Mathf.Max(Velocity.magnitude, 1f), -1f, 1f)) * Mathf.Rad2Deg;
                float band = Frame.Fighter ? 14f : 11f;
                float over = gam - Mathf.Clamp(gam, -band, band);
                qCmd += Mathf.Clamp(-over * Mathf.Deg2Rad * 0.5f, -0.12f, 0.12f) * Mathf.Cos(bankRad);
            }
            // koruma: stall (alfa), asiri burun acilari, asiri hiz
            float aMax = (Frame.StallDeg + Frame.FlapStall[Mathf.Clamp(Flaps, 0, 4)] - (Assist == FlAssist.Easy ? 3.5f : 2f)) * Mathf.Deg2Rad;
            // Kolay: otomatik yumusak "flare" (son 14 m'de alcalma hizini azaltir)
            if (Assist == FlAssist.Easy && GearDown && RadioAlt < 14f && Velocity.y < 0f && Flaps >= 2)
            {
                float vsDesired = -(0.9f + 2.6f * Mathf.Clamp01(RadioAlt / 14f));
                qCmd += Mathf.Max(0f, vsDesired - Velocity.y) * 0.018f;
            }
            if (Alpha > aMax - 0.05f) qCmd = Mathf.Min(qCmd, (aMax - Alpha) * 2.2f);
            if (Pitch > Frame.PitchUpLimit) qCmd = Mathf.Min(qCmd, (Frame.PitchUpLimit - Pitch) * Mathf.Deg2Rad * 0.8f);
            if (Pitch < Frame.PitchDownLimit) qCmd = Mathf.Max(qCmd, (Frame.PitchDownLimit - Pitch) * Mathf.Deg2Rad * 0.8f);
            if (Ias > Frame.Vmo) qCmd = Mathf.Max(qCmd, (Ias - Frame.Vmo) * 0.002f);
            float err = qCmd - q;
            _pitchInt = Mathf.Clamp(_pitchInt + err * 2.4f * sched * dt, -1f, 1f);
            Elevator = Mathf.Clamp(err * 3.2f * sched + _pitchInt, -1f, 1f);
        }
        else if (Assist != FlAssist.Pro && Ias > 70f)
        {
            // yerde kalkis: lövye geri = ~3 derece/sn burun kaldirma (gercekci rotasyon), birakinca acı korunur
            float qCmd = c.Pitch * 3.2f * Mathf.Deg2Rad;
            float top = Frame.RotateMax;
            if (Pitch > top) qCmd = Mathf.Min(qCmd, (top - Pitch) * Mathf.Deg2Rad * 1.5f);
            float err = qCmd - q;
            _pitchInt = Mathf.Clamp(_pitchInt + err * 3f * sched * dt, -1f, 1f);
            float target = Mathf.Clamp(err * 4f * sched + _pitchInt + (c.Pitch > 0.1f ? 0.25f : 0f), -1f, 1f);
            Elevator = Mathf.MoveTowards(Elevator, target, dt * 3f);
        }
        else
        {
            // dogrudan kanun (yerde / Pro)
            float target = c.Pitch;
            if (Assist == FlAssist.Pro && !OnGround) target = c.Pitch * 0.85f + 0.08f;
            Elevator = Mathf.MoveTowards(Elevator, target, dt * 3f);
            _pitchInt = Mathf.Lerp(_pitchInt, Elevator, dt * 2f);
        }

        // ---- yatis
        if (flightLaw)
        {
            float pMax = (Assist == FlAssist.Easy ? Frame.RollRateEasy : Frame.RollRateNormal) * Mathf.Deg2Rad;
            float pCmd;
            float bankLimit = Assist == FlAssist.Easy ? Mathf.Min(Frame.BankLimitEasy, 9f + Mathf.Max(0f, RadioAlt - 5f) * 0.38f) : Frame.BankLimitNormal;   // Kolay: alcakta kanat yere degmez
            if (Assist == FlAssist.Easy)
            {
                // Kolay: lövye yatis ACISI ister (yarim lövye = yarim yatis, tutunca o aciyla donmeye devam eder);
                // birakinca kanatlar kendiliginden duzelir. Dokunmatikte en kolay kontrol budur.
                float target = c.Roll * bankLimit;
                pCmd = (target - Bank) * Mathf.Deg2Rad * (Frame.Fighter ? 2.6f : 1.7f);
                _rollHolding = false;
            }
            else if (Mathf.Abs(c.Roll) > 0.05f)
            {
                pCmd = c.Roll * pMax;
                _rollHolding = false;
            }
            else
            {
                if (!_rollHolding) { _rollHolding = true; _rollHoldBank = Bank; }
                // Kolay: birakinca kanatlar duzelir. Normal: 33 dereceye kadar yatis korunur (Airbus normal law).
                float hold = Assist == FlAssist.Easy ? 0f : (Mathf.Abs(_rollHoldBank) < 3f ? 0f : Mathf.Clamp(_rollHoldBank, -33f, 33f));
                _rollHoldBank = hold;
                pCmd = (hold - Bank) * Mathf.Deg2Rad * (Assist == FlAssist.Easy ? 0.8f : 1.2f);
            }
            if (Bank > bankLimit) pCmd = Mathf.Min(pCmd, (bankLimit - Bank) * Mathf.Deg2Rad * 1.5f);
            if (Bank < -bankLimit) pCmd = Mathf.Max(pCmd, (-bankLimit - Bank) * Mathf.Deg2Rad * 1.5f);
            pCmd = Mathf.Clamp(pCmd, -pMax, pMax);
            Aileron = Mathf.Clamp((pCmd - p) * 2.6f * sched, -1f, 1f);
        }
        else
        {
            Aileron = Mathf.MoveTowards(Aileron, c.Roll * (OnGround ? 0.3f : 1f), dt * 4f);
        }

        // ---- sapma: koordineli donus + yaw damper (+ pedal)
        float coord = Assist == FlAssist.Pro ? 0f : 1f;
        float rTurn = G / Mathf.Max(V, 40f) * Mathf.Sin(bankRad);
        float damper = -(r - rTurn) * 1.6f * Mathf.Clamp01(V / 40f);
        Rudder = Mathf.Clamp(c.Yaw + coord * Beta * 4f * sched + damper, -1f, 1f);
        if (OnGround) Rudder = Mathf.Clamp(c.Roll * 0.6f + c.Yaw, -1f, 1f);
    }

    // ------------------------------------------------------------------ gorsel
    private void UpdateVisuals(float dt)
    {
        _rig?.Update(dt, Elevator, Aileron, Rudder, FlapPos, Spoilers ? 1f : 0f, GearPos, N1 * Mathf.Clamp01(ThrustScale + 0.15f));
        if (Frame.TailSit > 0f)
        {
            float want = OnGround ? Frame.TailSit * (1f - Mathf.Clamp01((Ias - 45f) / 45f)) : 0f;
            _sit = Mathf.MoveTowards(_sit, want, dt * 9f);
            Quaternion q = Quaternion.Euler(-_sit, 0f, 0f);
            Vector3 pv = new Vector3(0f, Frame.MainL.y, 1.2f);
            _visual.localRotation = q;
            _visual.localPosition = pv - q * pv;
        }
    }

    /// <summary>Burun (kokpit) goz noktasi - dunya.</summary>
    public Vector3 EyePoint => transform.TransformPoint(Frame.Eye);
}

/// <summary>Ucagin yere dusen golgesi (ayni mesh, golge golgelendiricisi ile zemine izdusum).</summary>
public sealed class FlShadowCaster : MonoBehaviour
{
    private Material _mat;
    private FlAircraft _plane;
    private MeshRenderer _r;
    private static readonly int ShadowY = Shader.PropertyToID("_ShadowY");
    private static readonly int Alpha = Shader.PropertyToID("_Alpha");

    public void Init(Mesh mesh, FlAircraft plane)
    {
        _plane = plane;
        _mat = FlEnv.NewShadow();
        GameObject go = new GameObject("Shadow");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        _r = go.AddComponent<MeshRenderer>();
        _r.sharedMaterial = _mat;
        _r.sortingOrder = 2;
        _r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _r.receiveShadows = false;
    }

    private void LateUpdate()
    {
        if (_plane == null || _mat == null || FlWorld.Instance == null) return;
        Vector3 p = _plane.transform.position;
        Vector3 L = FlEnv.SunDir;
        float gy = FlWorld.Instance.GroundHeight(p.x, p.z);
        // gunes yonunde izdusum noktasindaki zemin
        float t = (p.y - gy) / Mathf.Max(L.y, 0.15f);
        Vector3 s = p - L * t;
        float gy2 = FlWorld.Instance.GroundHeight(s.x, s.z);
        float alt = p.y - gy2;
        _mat.SetFloat(ShadowY, gy2);
        _mat.SetFloat(Alpha, Mathf.Lerp(0.42f, 0f, Mathf.Clamp01(alt / 450f)));
        _r.enabled = alt < 460f;
    }

    private void OnDestroy()
    {
        if (_mat != null) Destroy(_mat);
    }
}
