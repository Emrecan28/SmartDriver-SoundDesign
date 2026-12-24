using System.Collections.Generic;
using UnityEngine;

/// <summary>Tekne sinifi verileri (garajdaki tekneler).</summary>
public struct SeSpec
{
    public string Id, Name;
    public float MaxKn, Accel, Handling;
    /// <summary>Kaptan gozu yuksekligi siniri (m); 0 = modelin tepesi. Yelkenli diregi gibi uzun parcalar icin.</summary>
    public float HelmCap;
    /// <summary>Bas / kic itici (pervane): dusuk hizda yerinde donus. Buyuk gemilerde yanasmayi kolaylastirir.</summary>
    public float Thruster;

    /// <summary>Kayan (planing) kucuk surat tekneleri: tam gazda burun havaya kalkar.</summary>
    public bool Planing => Id == "s_rookie" || Id == "s_coral" || Id == "s_lemon" || Id == "s_grape" || Id == "s_orca" || Id == "s_neon";
    /// <summary>Buyuk gemiler (korna, buyuk dumen).</summary>
    public bool Big => Id == "n_container" || Id == "n_carferry" || Id == "n_tug" || Id == "n_superyacht" || Id == "s_bulldog" || Id == "s_titan" || Id == "s_aurora" || Id == "s_empress" || Id == "s_gold";
    public bool Sail => Id == "s_mistral";

    public static SeSpec For(string id)
    {
        switch (id)
        {
            case "s_coral": return new SeSpec { Id = id, Name = "BADEM", MaxKn = 38f, Accel = 3.0f, Handling = 1.05f };
            case "s_lemon": return new SeSpec { Id = id, Name = "ZIPKIN", MaxKn = 42f, Accel = 3.2f, Handling = 1.1f };
            case "s_grape": return new SeSpec { Id = id, Name = "LÜFER", MaxKn = 36f, Accel = 2.6f, Handling = 0.95f };
            case "s_orca": return new SeSpec { Id = id, Name = "YAKAMOZ", MaxKn = 44f, Accel = 3.0f, Handling = 0.9f };
            case "s_neon": return new SeSpec { Id = id, Name = "DELİ DALGA", MaxKn = 60f, Accel = 4.5f, Handling = 1.2f };
            case "s_bulldog": return new SeSpec { Id = id, Name = "KOCA YUSUF", MaxKn = 30f, Accel = 3.4f, Handling = 1.2f };
            case "s_mistral": return new SeSpec { Id = id, Name = "İMBAT", MaxKn = 27f, Accel = 2.1f, Handling = 0.95f, HelmCap = 3.4f };
            case "s_titan": return new SeSpec { Id = id, Name = "BOĞAZİÇİ", MaxKn = 32f, Accel = 2.2f, Handling = 0.8f };
            case "s_aurora": return new SeSpec { Id = id, Name = "MEHTAP", MaxKn = 36f, Accel = 2.3f, Handling = 0.85f };
            case "s_empress": return new SeSpec { Id = id, Name = "PİRİ REİS", MaxKn = 38f, Accel = 2.5f, Handling = 0.85f };
            // kariyer gorev gemileri (gercek olcekli modeller)
            // buyuk gemiler: gercekte cok yavaslar (oyuncuyu sikar); hizlari ~1.7 kat, ivmeleri ~2 kat. Yine de agir hissettirir:
            // yavas hizlanir, genis doner.
            case "n_carferry": return new SeSpec { Id = id, Name = "SULTANAHMET", MaxKn = 36f, Accel = 1.5f, Handling = 0.52f, Thruster = 1f };
            case "n_container": return new SeSpec { Id = id, Name = "MARMARA TRADER", MaxKn = 36f, Accel = 1.3f, Handling = 0.46f, Thruster = 1f };
            case "n_superyacht": return new SeSpec { Id = id, Name = "SAVARONA", MaxKn = 40f, Accel = 2.0f, Handling = 0.66f, Thruster = 1f };
            case "n_tug": return new SeSpec { Id = id, Name = "HARBOR TUG", MaxKn = 26f, Accel = 2.6f, Handling = 1.05f, Thruster = 1f };
            case "s_gold": return new SeSpec { Id = id, Name = "HÜRREM", MaxKn = 48f, Accel = 3.4f, Handling = 1.0f };
            default: return new SeSpec { Id = "s_rookie", Name = "NAZLI", MaxKn = 34f, Accel = 2.6f, Handling = 1.0f };
        }
    }
}

/// <summary>
/// Tekne fizigi (duzlemde 3 serbestlik: ileri, yana kayma, donus) + gorsel dalga sallantisi, kayma (planing)
/// burun kalkmasi, donuste yatma, iz (kopuk serit), karaya oturma ve rihtim / tekne carpismalari.
/// </summary>
public sealed class SeBoat : MonoBehaviour
{
    public const float Kn = 1.943844f;
    private const float StepDt = 1f / 60f;

    public SeSpec Spec;
    public float Length { get; private set; } = 8f;
    public float Beam { get; private set; } = 2.6f;
    public float Draft { get; private set; } = 0.3f;

    // girdiler
    public float Throttle;      // -1 tam geri .. 0 bos .. +1 tam ileri
    public float Rudder;        // -1 sol .. +1 sag

    // durum
    public float U, V, R;       // ileri hiz, yana hiz (m/s), donus hizi (rad/s)
    public float Yaw;           // derece
    public float Rpm { get; private set; }
    public float SpeedKn => Mathf.Abs(U) * Kn;
    public float Heading => Mathf.Repeat(Yaw, 360f);
    public bool Frozen;
    public float WaveHeight = 0.35f;
    /// <summary>Ek direnc (cekme halati, yuk): ileri hizi yavaslatir.</summary>
    public float ExtraDrag;

    // olaylar
    public System.Action<float, string> OnHit;      // carpma hizi (m/s), ne
    public System.Action OnAground;
    public int Hits { get; private set; }
    public float WorstHit { get; private set; }

    private Transform _visual;
    private FlWorld _world;
    private float _acc, _t, _lastHit = -10f, _rpmTarget;
    private SeWake _wake;
    private float _trim, _roll, _rise, _bLift, _bPitch;

    public Transform Visual => _visual;
    public Vector3 Forward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
    public Vector3 Right => Quaternion.Euler(0f, Yaw, 0f) * Vector3.right;
    public Vector3 Velocity => Forward * U + Right * V;
    private Vector3 _helmLocal = new Vector3(0f, 1.9f, -1f);
    /// <summary>Kaptan gozu (dalga sallantisiyla birlikte hareket eder).</summary>
    public Vector3 HelmPoint => (_visual != null ? _visual : transform).TransformPoint(_helmLocal);

    public static SeBoat Create(Transform parent, FlWorld world, string id)
    {
        GameObject go = new GameObject("Boat");
        go.transform.SetParent(parent, false);
        SeBoat b = go.AddComponent<SeBoat>();
        b._world = world;
        b.Spec = SeSpec.For(id);
        b.Build(b.Spec.Id);
        return b;
    }

    private void Build(string id)
    {
        GameObject vis = new GameObject("Model");
        vis.transform.SetParent(transform, false);
        _visual = vis.transform;
        FlModel m = FlModel.Load("Sea/Models/" + id, false);
        if (m == null) m = FlModel.Load("Sea/Models/s_rookie", false);
        if (m != null)
        {
            if (Spec.Sail && SplitSails(m.Mesh)) { }
            else FlEnv.Spawn("Hull", _visual, m.Mesh, FlEnv.LitTwoSided, 3, true);
            Bounds bb = m.Mesh.bounds;
            Length = bb.size.z;
            Beam = bb.size.x;
            float top = Spec.HelmCap > 0f ? Mathf.Min(bb.max.y, Spec.HelmCap) : bb.max.y;
            _helmLocal = new Vector3(0f, top + 0.55f, bb.center.z - Length * 0.16f);
        }
        Draft = Mathf.Clamp(Length * 0.035f, 0.25f, 0.6f);
        _wake = SeWake.Create(transform.parent, this);
        _spray = SeSpray.Create(transform.parent, this);
        SeFunnel.Create(transform.parent, this);
    }

    // ------------------------------------------------------------------ dalgaya carpma
    private float _lastHB, _lastBowRate, _minBowRate, _slamCd, _slamA, _slamV, _hopY, _hopV, _shudder;
    private SeSpray _spray;
    public int Slams { get; private set; }
    public float SlamPower { get; private set; }
    public System.Action<float> OnSlam;

    /// <summary>
    /// Dalgaya carpma: burun dalga cukurundan cikip gelen dalganin yuzune hizla vurunca burun kalkar, salinip oturur,
    /// govde titrer, iki yana su perdesi patlar (ses ve kamera sarsintisi oyunda). Buyuk gemi / yat: agir vurus + titreme;
    /// kucuk surat teknesi: hafif sicrama (abartisiz). Yavasken ya da sakin suda olmaz.
    /// </summary>
    private void Slam(float dt, float hB, float vmax)
    {
        float rate = (hB - _lastHB) / Mathf.Max(1e-3f, dt);
        _lastHB = hB;
        if (rate < _minBowRate) _minBowRate = rate;
        _slamCd -= dt;
        if (_lastBowRate < 0f && rate >= 0f)
        {
            float spdK = U > 0f ? Mathf.Clamp01((U / Mathf.Max(1f, vmax) - 0.28f) / 0.45f) : 0f;
            float imp = -_minBowRate * spdK;
            float thr = Spec.Big ? 0.24f : 0.18f;
            if (imp > thr && _slamCd <= 0f && !Frozen)
            {
                float pw = Mathf.Clamp01((imp - thr) / (Spec.Big ? 0.8f : 0.6f));
                _slamCd = Spec.Big ? 1.5f : 0.55f;
                Slams++;
                SlamPower = pw;
                _slamV += (0.35f + pw) * (Spec.Big ? 3.4f : Spec.Planing ? 8f : 5.6f);
                _shudder = Mathf.Max(_shudder, Spec.Big ? 0.45f + 0.8f * pw : 0.4f * pw);
                if (Spec.Planing) _hopV = Mathf.Max(_hopV, 0.5f + 1.3f * pw);
                if (_spray != null) _spray.Slam(pw);
                OnSlam?.Invoke(pw);
            }
            _minBowRate = 0f;
        }
        _lastBowRate = rate;
        // burun yay gibi: once kalkar, sonra salinip oturur
        float k = Spec.Big ? 5f : 13f, c = Spec.Big ? 3.2f : 5.5f;
        _slamV += (-k * _slamA - c * _slamV) * dt;
        _slamA += _slamV * dt;
        // kucuk tekne: kisa sicrama, suya inince biter
        if (_hopY > 0f || _hopV > 0f)
        {
            _hopV -= 9.81f * dt;
            _hopY += _hopV * dt;
            if (_hopY <= 0f) { _hopY = 0f; _hopV = 0f; }
        }
        _shudder = Mathf.MoveTowards(_shudder, 0f, dt * (Spec.Big ? 0.9f : 2.5f));
    }

    // ------------------------------------------------------------------ yelken
    private Transform _main, _jib;
    private Vector3 _jibAxis = Vector3.up;
    private float _sailAng, _jibAng, _heel;
    private readonly List<Mesh> _ownMeshes = new List<Mesh>();

    private static bool Same(Color32 a, int r, int g, int b) => Mathf.Abs(a.r - r) <= 2 && Mathf.Abs(a.g - g) <= 2 && Mathf.Abs(a.b - b) <= 2;

    /// <summary>
    /// Yelkenli modelini uce ayirir: govde (sabit), ana yelken + bumba (diregin cevresinde doner), flok (on istralya
    /// cevresinde doner). Yelkenler ruzgara gore trim edilir; tekne donunce ruzgarin geldigi taraf degisir ve yelken
    /// oteki tarafa gecer (tramola / kavanço). Ayrim yapilamazsa false (tek parca model kullanilir).
    /// </summary>
    private bool SplitSails(Mesh src)
    {
        Vector3[] v = src.vertices;
        Vector3[] n = src.normals;
        Color32[] c = src.colors32;
        List<Vector4> uv = new List<Vector4>();
        src.GetUVs(0, uv);
        int[] t = src.triangles;
        if (v.Length == 0 || c.Length != v.Length || uv.Count != v.Length) return false;
        // direk: yukarida kalan direk/bumba renkli koseler
        Vector3 mast = Vector3.zero; int mc = 0;
        float mastY = 0f;
        for (int i = 0; i < v.Length; i++)
            if (Same(c[i], 230, 232, 236) && v[i].y > 6f && Mathf.Abs(v[i].x) < 0.3f) { mast += v[i]; mc++; mastY = Mathf.Max(mastY, v[i].y); }
        if (mc < 4) return false;
        mast /= mc;
        _mastTop = new Vector3(mast.x, mastY + 0.02f, mast.z);
        int[] cls = new int[t.Length / 3];       // 0 govde, 1 ana yelken + bumba, 2 flok
        Vector3 tack = new Vector3(0f, 0f, -999f), head = new Vector3(0f, -999f, 0f);
        bool anyMain = false, anyJib = false;
        for (int k = 0; k < cls.Length; k++)
        {
            int a = t[k * 3], b = t[k * 3 + 1], d = t[k * 3 + 2];
            Color32 col = c[a];
            Vector3 cen = (v[a] + v[b] + v[d]) / 3f;
            float maxY = Mathf.Max(v[a].y, Mathf.Max(v[b].y, v[d].y)), minZ = Mathf.Min(v[a].z, Mathf.Min(v[b].z, v[d].z));
            int k2 = 0;
            if (Same(col, 244, 242, 234)) k2 = cen.z < mast.z - 0.05f ? 1 : 2;
            else if (Same(col, 200, 40, 40)) k2 = 1;
            else if (Same(col, 230, 232, 236) && maxY < 2.8f && minZ < mast.z - 0.8f) k2 = 1;          // bumba
            cls[k] = k2;
            if (k2 == 1) anyMain = true;
            if (k2 == 2)
            {
                anyJib = true;
                foreach (int q in new[] { a, b, d })
                {
                    if (v[q].z > tack.z) tack = v[q];
                    if (v[q].y > head.y) head = v[q];
                }
            }
        }
        if (!anyMain) return false;
        Vector3 mainPivot = new Vector3(mast.x, 0f, mast.z);
        Mesh hull = Sub(v, n, c, uv, t, cls, 0, Vector3.zero, "SailHull");
        Mesh main = Sub(v, n, c, uv, t, cls, 1, mainPivot, "MainSail");
        FlEnv.Spawn("Hull", _visual, hull, FlEnv.LitTwoSided, 3, true);
        GameObject gm = new GameObject("MainPivot");
        gm.transform.SetParent(_visual, false);
        gm.transform.localPosition = mainPivot;
        _main = gm.transform;
        FlEnv.Spawn("Main", _main, main, FlEnv.LitTwoSided, 3, true);
        if (anyJib)
        {
            Mesh jib = Sub(v, n, c, uv, t, cls, 2, tack, "Jib");
            GameObject gj = new GameObject("JibPivot");
            gj.transform.SetParent(_visual, false);
            gj.transform.localPosition = tack;
            _jib = gj.transform;
            _jibAxis = (head - tack).sqrMagnitude > 1e-3f ? (head - tack).normalized : Vector3.up;
            FlEnv.Spawn("Jib", _jib, jib, FlEnv.LitTwoSided, 3, true);
        }
        BuildFlag();
        return true;
    }

    private Mesh Sub(Vector3[] v, Vector3[] n, Color32[] c, List<Vector4> uv, int[] t, int[] cls, int want, Vector3 pivot, string name)
    {
        Dictionary<int, int> map = new Dictionary<int, int>();
        List<Vector3> vv = new List<Vector3>(), nn = new List<Vector3>();
        List<Color32> cc = new List<Color32>();
        List<Vector4> uu = new List<Vector4>();
        List<int> tt = new List<int>();
        for (int k = 0; k < cls.Length; k++)
        {
            if (cls[k] != want) continue;
            for (int j = 0; j < 3; j++)
            {
                int o = t[k * 3 + j];
                if (!map.TryGetValue(o, out int ni))
                {
                    ni = vv.Count;
                    map[o] = ni;
                    vv.Add(v[o] - pivot); nn.Add(n.Length == v.Length ? n[o] : Vector3.up); cc.Add(c[o]); uu.Add(uv[o]);
                }
                tt.Add(ni);
            }
        }
        Mesh m = new Mesh { name = name };
        if (vv.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(vv); m.SetNormals(nn); m.SetColors(cc); m.SetUVs(0, uu); m.SetTriangles(tt, 0, true);
        _ownMeshes.Add(m);
        return m;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _ownMeshes.Count; i++) if (_ownMeshes[i] != null) Destroy(_ownMeshes[i]);
    }

    /// <summary>
    /// Yelken trimi: gorunen ruzgarin bastan aciya gore bumba ruzgaraltina acilir (orsa ~6 derece, apaz ~58 derece),
    /// yumusak ve yavas (gercek iskota gibi). Dururken yelkenler ortada, hafifce kapar; tekne yattirmaz. Tam pupada
    /// (ruzgar tam arkadan) yelken bir o yana bir bu yana savrulmaz: once hangi taraftaysa orada kalir.
    /// Direk tepesindeki flama ruzgarin geldigi yonu gosterir (ruzgar gorunur olur), ses icin dolu / kapma oranlari verilir.
    /// </summary>
    private float _sailSide = 1f, _sailVel, _jibVel;
    private Transform _flag;
    private Vector3 _mastTop;
    public float ApparentWind { get; private set; }
    public float SailFill { get; private set; }
    public float SailLuff { get; private set; }
    public int SailTacks { get; private set; }

    private void Sails(float dt)
    {
        Vector2 w = FlSea.Wind * (6f + FlSea.Amp * 8f);                   // gercek ruzgar (m/s, esen yone)
        Vector3 vel = Velocity;
        Vector3 air = new Vector3(w.x - vel.x, 0f, w.y - vel.z);          // tekneye gore hava akisi
        ApparentWind = air.magnitude;
        if (_main == null) { _heel = 0f; return; }
        Vector3 from = -air;
        float beta = Mathf.Atan2(Vector3.Dot(from, Right), Vector3.Dot(from, Forward)) * Mathf.Rad2Deg;   // + sancaktan
        float ab = Mathf.Abs(beta), sg = beta >= 0f ? 1f : -1f;
        float windK = Mathf.Clamp01(ApparentWind / 9f);
        float pw = Mathf.SmoothStep(0f, 1f, (Mathf.Abs(U) - 0.4f) / 2.6f);    // seyirde mi (dururken yelken sakin)
        float fill = Mathf.Clamp01((ab - 30f) / 18f);
        if (sg != _sailSide && ab < 150f && ab > 34f)
        {
            if (pw > 0.3f) SailTacks++;                                     // tramola / kavanco: "fump"
            _sailSide = sg;
        }
        float side = _sailSide;
        float flutter = Mathf.Sin(_t * 4.3f) * 0.6f + Mathf.Sin(_t * 7.1f + 1.3f) * 0.4f;
        float mainRest = side * 5f + flutter * 1.6f * windK, jibRest = side * 4f + flutter * 2.2f * windK;
        float mainSail = Mathf.Lerp(flutter * 2.4f * windK, side * Mathf.Clamp((ab - 20f) * 0.42f, 6f, 58f), fill);
        float jibSail = Mathf.Lerp(flutter * 3.4f * windK, side * Mathf.Clamp((ab - 20f) * 0.32f, 5f, 38f), fill);
        float main = Mathf.Lerp(mainRest, mainSail, pw), jib = Mathf.Lerp(jibRest, jibSail, pw);
        float heel = side * 7f * Mathf.Sin(Mathf.Min(ab, 150f) * Mathf.Deg2Rad) * fill * pw * windK;
        _sailAng = Mathf.SmoothDamp(_sailAng, main, ref _sailVel, 0.7f, 38f, dt);
        _jibAng = Mathf.SmoothDamp(_jibAng, jib, ref _jibVel, 0.5f, 55f, dt);
        _heel = Mathf.Lerp(_heel, heel, dt * 0.8f);
        SailFill = fill * pw;
        SailLuff = (1f - fill) * windK * Mathf.Lerp(0.35f, 1f, pw);
        _main.localRotation = Quaternion.Euler(0f, _sailAng, 0f);
        if (_jib != null) _jib.localRotation = Quaternion.AngleAxis(_jibAng, _jibAxis);
        if (_flag != null)
        {
            // flama hava akisi yonunde dalgalanir (ruzgar arttikca daha hizli)
            float yaw = Mathf.Atan2(Vector3.Dot(air, Right), Vector3.Dot(air, Forward)) * Mathf.Rad2Deg;
            float flap = Mathf.Sin(_t * (7f + 9f * windK)) * (3f + 6f * windK);
            _flag.localRotation = Quaternion.Euler(0f, yaw + flap, 0f);
        }
    }

    /// <summary>Direk tepesi flamasi (ruzgar gostergesi): kirmizi ucgen + ince cubuk.</summary>
    private void BuildFlag()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat red = new FlMat(214, 36, 32, 0.7f), rod = new FlMat(40, 42, 46, 0.5f, 0.6f);
        b.Cylinder(Vector3.zero, Vector3.up * 0.5f, 0.012f, 0.012f, 5, rod, true, false);
        Vector3 a = new Vector3(0f, 0.5f, 0f), c = new Vector3(0f, 0.22f, 0f), tip = new Vector3(0f, 0.38f, 1.05f);
        b.Quad(a, tip, tip, c, red);
        b.Quad(c, tip, tip, a, red);
        Mesh m = b.ToMesh("Pennant");
        _ownMeshes.Add(m);
        GameObject g = new GameObject("Pennant");
        g.transform.SetParent(_visual, false);
        g.transform.localPosition = _mastTop;
        _flag = g.transform;
        FlEnv.Spawn("PennantMesh", _flag, m, FlEnv.LitTwoSided, 3, false);
    }

    public void Place(Vector3 pos, float yaw)
    {
        transform.position = new Vector3(pos.x, 0f, pos.z);
        Yaw = yaw;
        U = V = R = 0f;
        Throttle = 0f;
        transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
        if (_wake != null) _wake.Clear();
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (!Frozen)
        {
            _acc += dt;
            int n = 0;
            while (_acc >= StepDt && n < 6) { Step(StepDt); _acc -= StepDt; n++; }
            if (n == 6) _acc = 0f;
        }
        _t += dt;
        Visuals(dt);
    }

    /// <summary>
    /// Govde cevresindeki noktalarda (bas, kic, iki yan) zemin temasi. hard: kayalik / dik kiyi ya da kuru kara (girilmez);
    /// soft: yumusak kumsal (tekne kuma surtunerek cikar, burnu kalkar, durur). uphill: kumsalin yukari yonu.
    /// </summary>
    private void Contact(Vector3 pos, Vector3 f, Vector3 r, out float hard, out float soft, out Vector3 uphill)
    {
        hard = 0f; soft = 0f; uphill = Vector3.zero;
        float L = Length, B = Beam * 0.5f;
        float best = 0f;
        for (int k = 0; k < 7; k++)
        {
            Vector3 p;
            switch (k)
            {
                case 0: p = pos + f * L * 0.47f; break;
                case 1: p = pos - f * L * 0.45f; break;
                case 2: p = pos + f * L * 0.25f + r * B * 0.85f; break;
                case 3: p = pos + f * L * 0.25f - r * B * 0.85f; break;
                case 4: p = pos - f * L * 0.3f + r * B * 0.95f; break;
                case 5: p = pos - f * L * 0.3f - r * B * 0.95f; break;
                default: p = pos; break;
            }
            float g = _world.TerrainHeight(p.x, p.z);
            float c = g + Draft + 0.15f;                  // omurga ile zemin arasi (pozitif = degiyor)
            if (c <= 0f) continue;
            float gx = (_world.TerrainHeight(p.x + 3f, p.z) - _world.TerrainHeight(p.x - 3f, p.z)) / 6f;
            float gz = (_world.TerrainHeight(p.x, p.z + 3f) - _world.TerrainHeight(p.x, p.z - 3f)) / 6f;
            float slope = Mathf.Sqrt(gx * gx + gz * gz);
            if (slope > 0.2f || g > 1.4f) hard = Mathf.Max(hard, c);
            else
            {
                soft = Mathf.Max(soft, c);
                if (c > best) { best = c; uphill = new Vector3(gx, 0f, gz); }
            }
        }
        if (uphill.sqrMagnitude > 1e-8f) uphill.Normalize();
    }

    /// <summary>Kumsala oturma miktari (m): gorsel olarak burun bu kadar kalkar.</summary>
    public float Beach { get; private set; }
    public System.Action<float> OnBeach;
    private bool _beached;
    public FlWorld World => _world;

    /// <summary>FLANK (tam yolun ustu) orani 0..1.</summary>
    public float Flank => Throttle > 1f ? Mathf.Clamp01((Throttle - 1f) / (SeInput.MaxThr - 1f)) : 0f;

    // ------------------------------------------------------------------ motor isisi (asinma)
    /// <summary>
    /// 0..1. Gaz %80'in ustundeyken (tam yol / FLANK, dalgali denizde daha hizli) motor isinir; asagidayken soguyur.
    /// 1'e ulasinca motor kendini korumaya alir: guc %45'e duser, %35'e soguyunca normale doner.
    /// Gercekte de gemiler surekli tam guc gitmez (servis hizi ~%85); tam yol motoru asindirir.
    /// </summary>
    public float EngineHeat { get; private set; }
    public bool Overheated { get; private set; }
    public System.Action<bool> OnOverheat;

    private void Heat(float dt)
    {
        float load = Mathf.Clamp01((Mathf.Abs(Throttle) - 0.8f) / 0.2f) + Flank * 0.8f;
        float sea = Mathf.Clamp01(WaveHeight / 1.2f);
        if (load > 0f && !Frozen) EngineHeat += dt * load * (0.017f + 0.022f * sea) * (Spec.Big ? 0.8f : 1f);
        else EngineHeat -= dt * (Mathf.Abs(Throttle) < 0.5f ? 0.06f : 0.03f);
        EngineHeat = Mathf.Clamp01(EngineHeat);
        if (!Overheated && EngineHeat >= 1f) { Overheated = true; OnOverheat?.Invoke(true); }
        else if (Overheated && EngineHeat <= 0.35f) { Overheated = false; OnOverheat?.Invoke(false); }
    }

    private void Step(float dt)
    {
        Heat(dt);
        float vmax = Spec.MaxKn / Kn;
        float yaw0 = Yaw;
        float aMax = Spec.Accel * 0.8f;                  // gemi ataleti: hiz daha yavas toplanir
        float L = Mathf.Max(3f, Length);
        float fr = Mathf.Abs(U) / Mathf.Sqrt(9.81f * L);
        float hump = 1f + 0.9f * Mathf.Exp(-Mathf.Pow((fr - 0.42f) / 0.16f, 2f));
        float k2 = aMax / (vmax * vmax);
        float thrIn = Overheated && Throttle > 0.45f ? 0.45f : Throttle;   // asiri isinma: motor korumada
        float thr = thrIn > 1f ? thrIn * thrIn : thrIn;                    // FLANK (1.25): azami hiz %25 fazla
        float thrust = thr >= 0f ? thr * aMax : thr * aMax * 0.55f;
        float uDot = thrust - k2 * U * Mathf.Abs(U) * hump - 0.06f * U - ExtraDrag * U;
        U += uDot * dt;

        // dumen: hiz + pervane akisi ile etkili
        float wash = Mathf.Abs(Throttle) * 1.6f;
        float eff = Mathf.Abs(U) * 0.085f + wash * 0.25f;
        float dir = U >= -0.3f ? 1f : -1f;
        float rDot = Spec.Handling * 0.62f * Rudder * eff * dir - 1.7f * R;
        rDot += Spec.Thruster * 0.2f * Rudder * Mathf.Clamp01(1f - Mathf.Abs(U) / 3f);      // bas itici (yavasken)
        R += rDot * dt;
        R = Mathf.Clamp(R, -0.75f, 0.75f);
        V += (-2.6f * V - U * R * 0.22f) * dt;

        Yaw += R * Mathf.Rad2Deg * dt;
        Vector3 f = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
        Vector3 r = Quaternion.Euler(0f, Yaw, 0f) * Vector3.right;
        Vector3 pos = transform.position + (f * U + r * V) * dt;
        pos.y = 0f;

        // carpismalar
        if (_world != null && _world.Harbor != null)
        {
            int nk = Length > 30f ? 3 : 1;          // uzun gemilerde daha cok carpisma noktasi
            for (int k = -nk; k <= nk; k++)
            {
                Vector3 p = pos + f * (k * Length * 0.36f / nk);
                if (_world.Harbor.Collide(new Vector2(p.x, p.z), Beam * 0.5f, out Vector2 nrm, out float depth, out string what))
                {
                    Vector3 n3 = new Vector3(nrm.x, 0f, nrm.y);
                    pos += n3 * depth;
                    Vector3 vel = f * U + r * V;
                    float into = -Vector3.Dot(vel, n3);
                    if (into > 0f)
                    {
                        vel += n3 * into * 1.35f;              // geri sekme
                        U = Vector3.Dot(vel, f) * 0.7f;
                        V = Vector3.Dot(vel, r) * 0.7f;
                        R += k * into * 0.04f;
                        RegisterHit(into, what);
                    }
                }
            }
            // kiyi: kayalik / dik kiyi ve kuru kara duvar gibidir (her yerde, liman dahil); zaten oradaysa geri cikabilir.
            // Yumusak kumsal: tekne kuma surtunerek yavaslar, burnu kuma cikar ve durur (gercek "kumsala oturma").
            Contact(pos, f, r, out float hard, out float soft, out Vector3 uphill);
            if (hard > 0f)
            {
                Vector3 f0 = Quaternion.Euler(0f, yaw0, 0f) * Vector3.forward, r0 = Quaternion.Euler(0f, yaw0, 0f) * Vector3.right;
                Contact(transform.position, f0, r0, out float hardOld, out _, out _);
                if (hard > hardOld - 0.01f)
                {
                    pos = transform.position;
                    Yaw = yaw0;
                    float sp = Mathf.Abs(U);
                    U *= -0.25f; V *= -0.3f; R *= -0.3f;
                    RegisterHit(sp, "SHORE");
                    if (sp > 3f) OnAground?.Invoke();
                }
            }
            else if (soft > 0f)
            {
                Vector3 vel = f * U + r * V;
                float sp = vel.magnitude;
                float into = Vector3.Dot(vel, uphill);
                float fric = soft * (into > 0f ? 26f : 0.8f);          // yokus yukari cok surtunme, geri cikarken az
                if (sp > 1e-3f) vel -= vel / sp * Mathf.Min(sp, fric * dt);
                U = Vector3.Dot(vel, f);
                V = Vector3.Dot(vel, r) * Mathf.Exp(-6f * soft * dt);
                R *= Mathf.Exp(-5f * soft * dt);
                pos = transform.position + (f * U + r * V) * dt;
                pos.y = 0f;
                if (!_beached)
                {
                    _beached = true;
                    OnBeach?.Invoke(sp);
                    if (sp > 9f) RegisterHit(sp * 0.45f, "SAND");
                    if (sp > 13f) OnAground?.Invoke();
                }
            }
            if (soft <= 0.02f) _beached = false;
            Beach = soft;
        }
        transform.position = pos;

        _rpmTarget = Mathf.Lerp(700f, 5600f, Mathf.Abs(Throttle)) * (0.85f + 0.15f * Mathf.Clamp01(Mathf.Abs(U) / vmax));
        Rpm = Mathf.MoveTowards(Rpm, _rpmTarget, dt * 3200f);
    }

    private void RegisterHit(float speed, string what)
    {
        if (speed < 0.4f || Time.time - _lastHit < 0.6f) return;
        _lastHit = Time.time;
        Hits++;
        WorstHit = Mathf.Max(WorstHit, speed);
        OnHit?.Invoke(speed, what);
    }

    // ------------------------------------------------------------------ gorsel
    /// <summary>Gorunen su yuzeyinin yuksekligi (ekrandaki dalgayla ayni).</summary>
    public float WaveAt(Vector3 p, float t) => FlSea.Height(_world, p.x, p.z);

    private void Visuals(float dt)
    {
        float vmax = Spec.MaxKn / Kn;
        float L = Mathf.Max(3f, Length);
        float fr = Mathf.Abs(U) / Mathf.Sqrt(9.81f * L);
        float trim = 5.5f * Mathf.Exp(-Mathf.Pow((fr - 0.42f) / 0.18f, 2f)) + 2.2f * Mathf.SmoothStep(0f, 1f, (fr - 0.3f) / 0.5f);
        // buyuk gemi (yuk gemisi, feribot, romorkor, mega yat) deplasman teknesidir: tam yolda bile burnu kalkmaz,
        // yalnizca cok hafif trim alir. Yelkenli de kaymaz (az).
        if (Spec.Big) trim = 0.5f * Mathf.SmoothStep(0f, 1f, fr / 0.45f);
        else if (Spec.Sail) trim *= 0.3f;
        if (Spec.Planing && U > 0f)
        {
            // kucuk surat teknesi: gazi acip hiz alinca burun havaya kalkar (jet ski / surat teknesi gibi);
            // kucuk tekne daha cok kalkar. FLANK'te biraz daha.
            float sizeK = Mathf.Clamp01((17f - L) / 8f);
            float spdK = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(U / vmax * 1.15f - 0.2f));
            float thrK = Mathf.Clamp01(Throttle) + Flank * 0.5f;
            trim += (3.5f + 6.5f * sizeK) * spdK * thrK;
        }
        if (U < 0f) trim = (Spec.Big ? -0.3f : -1.5f) * Mathf.Clamp01(-U / 3f);
        trim *= Mathf.Clamp01(Throttle * 1.5f + 0.3f);
        float rise = Spec.Big || Spec.Sail ? 0f : Mathf.SmoothStep(0f, 1f, (fr - 0.35f) / 0.5f) * Draft * 0.9f;
        float roll = Spec.Big ? Mathf.Clamp(R * U * 1.1f, -5f, 5f) : Mathf.Clamp(R * U * 2.4f, -18f, 18f);   // agir gemi donuste az yatar
        if (Spec.Sail) roll *= -0.35f;                             // salmali yelkenli donuste disa doğru hafif yatar
        Sails(dt);
        _trim = Mathf.Lerp(_trim, trim, dt * 2.5f);
        _rise = Mathf.Lerp(_rise, rise, dt * 2f);
        _roll = Mathf.Lerp(_roll, roll, dt * 3f);

        Vector3 p = transform.position;
        Vector3 f = Forward;
        float hB = WaveAt(p + f * L * 0.4f, _t), hS = WaveAt(p - f * L * 0.4f, _t);
        Vector3 r = Right;
        float hP = WaveAt(p - r * Beam * 0.5f, _t), hSb = WaveAt(p + r * Beam * 0.5f, _t);
        // tekne gorunen dalganin ustunde durur (su yuzeyi kameranin yakininda gercekten kabarir); kayan (planing) tekne
        // dalga tepelerinden sekerek gecer, uzun gemi dalgalari ortalar
        float damp = Mathf.Clamp01(1f - fr * 0.45f);
        float wavePitch = Mathf.Atan2(hB - hS, L * 0.8f) * Mathf.Rad2Deg * damp;
        float waveRoll = Mathf.Atan2(hSb - hP, Beam) * Mathf.Rad2Deg * damp;
        float heave = (hB + hS + hP + hSb) * 0.25f;

        // kumsal: omurga kumdan asagi inemez; burun kuma cikar (govde kalkar ve geriye yatar)
        float gB = _world != null ? _world.TerrainHeight(p.x + f.x * L * 0.45f, p.z + f.z * L * 0.45f) : -99f;
        float gS = _world != null ? _world.TerrainHeight(p.x - f.x * L * 0.45f, p.z - f.z * L * 0.45f) : -99f;
        float liftB = Mathf.Max(0f, gB + 0.05f - (hB - Draft));
        float liftS = Mathf.Max(0f, gS + 0.05f - (hS - Draft));
        float lift = (liftB + liftS) * 0.5f;
        float beachPitch = Mathf.Atan2(liftB - liftS, L * 0.9f) * Mathf.Rad2Deg;
        float k = Mathf.Clamp01(1f - lift * 3f);                // kumdayken dalga sallantisi biter
        _bLift = Mathf.Lerp(_bLift, lift, dt * 8f);
        _bPitch = Mathf.Lerp(_bPitch, beachPitch, dt * 8f);
        Slam(dt, hB, vmax);
        float shake = _shudder * Mathf.Sin(_t * 41f) * (Spec.Big ? 0.3f : 0.5f);

        transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
        // burun kalkarken kic suda kalir (donme noktasi kice yakin)
        float sternHold = Mathf.Sin(Mathf.Max(0f, _trim) * Mathf.Deg2Rad) * L * 0.38f;
        _visual.localPosition = new Vector3(0f, -Draft + heave * k + _rise + _bLift + sternHold + _hopY, 0f);
        _visual.localRotation = Quaternion.Euler(-_trim - wavePitch * k - _bPitch - _slamA + shake * 0.6f, 0f, -_roll - waveRoll * k + _heel + shake);
    }
}

/// <summary>Teknenin arkasinda kalan kopuk izi (V seklinde acilan, zamanla kaybolan serit).</summary>
public sealed class SeWake : MonoBehaviour
{
    private struct Pt { public Vector3 P; public Vector3 Side; public float T; public float K; public float S; public float D; }
    private readonly List<Pt> _pts = new List<Pt>();
    private SeBoat _boat;
    private Mesh _mesh;
    private readonly List<Vector3> _v = new List<Vector3>();
    private readonly List<Color32> _c = new List<Color32>();
    private readonly List<Vector4> _u = new List<Vector4>();
    private readonly List<Vector3> _n = new List<Vector3>();
    private readonly List<int> _tri = new List<int>();
    private float Life = 9f;                  // buyuk gemide iz daha uzun yasar
    private float _dist;                      // iz boyunca toplam yol (doku / dalga cizgileri kaymasin)

    public static SeWake Create(Transform parent, SeBoat boat)
    {
        GameObject go = new GameObject("Wake");
        go.transform.SetParent(parent, false);
        SeWake w = go.AddComponent<SeWake>();
        w._boat = boat;
        w._mesh = new Mesh { name = "Wake" };
        w._mesh.MarkDynamic();
        MeshRenderer r = FlEnv.Spawn("WakeMesh", go.transform, w._mesh, FlEnv.Foam, 5, false);
        r.transform.localPosition = Vector3.zero;
        return w;
    }

    public void Clear() => _pts.Clear();

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
    }

    private void LateUpdate()
    {
        if (_boat == null) return;
        float now = Time.time;
        Vector3 stern = _boat.transform.position - _boat.Forward * _boat.Length * 0.45f;
        stern.y = 0.07f;
        float k = Mathf.Clamp01((Mathf.Abs(_boat.U) - 0.6f) / 8f) * 0.85f + Mathf.Clamp01(Mathf.Abs(_boat.Throttle)) * 0.15f;
        k *= 1f + _boat.Flank * 0.35f;                       // FLANK: daha beyaz, daha genis iz
        Life = Mathf.Clamp(5f + _boat.Length * 0.18f, 7f, 22f);
        if (_pts.Count == 0 || (stern - _pts[_pts.Count - 1].P).sqrMagnitude > 2.2f * 2.2f)
        {
            if (_pts.Count > 0) _dist += Vector3.Distance(stern, _pts[_pts.Count - 1].P);
            _pts.Add(new Pt { P = stern, Side = _boat.Right, T = now, K = k, S = Mathf.Abs(_boat.U), D = _dist });
            if (_pts.Count > 260) _pts.RemoveAt(0);
        }
        while (_pts.Count > 0 && now - _pts[0].T > Life) _pts.RemoveAt(0);

        _v.Clear(); _c.Clear(); _u.Clear(); _n.Clear(); _tri.Clear();
        int count = _pts.Count;
        FlWorld world = _boat.World;
        const int cols = 5;                                   // enine 5 kose: iz dalgalarin ustune oturur
        float vmaxS = 14f + 6f * _boat.Flank;
        for (int i = 0; i <= count; i++)
        {
            float dNow = count > 0 ? _dist + Vector3.Distance(stern, _pts[count - 1].P) : _dist;
            Pt p = i < count ? _pts[i] : new Pt { P = stern, Side = _boat.Right, T = now, K = k, S = Mathf.Abs(_boat.U), D = dNow };
            float age = now - p.T;
            // Kelvin acisi (~19.5 derece): yanlara acilma hizi = tekne hizi * tan(19.5)
            float w = _boat.Beam * 0.45f + age * (0.5f + Mathf.Min(p.S, vmaxS) * 0.36f);
            float a = p.K * Mathf.Pow(Mathf.Clamp01(1f - age / Life), 1.4f);
            byte ab = (byte)(Mathf.Clamp01(a) * 255f);
            float along = p.D;
            byte scl = (byte)(Mathf.Clamp01(_boat.Length / 80f) * 255f);        // kirmizi kanal: tekne boyu (kopuk desen olcegi)
            for (int q = 0; q < cols; q++)
            {
                float u = q / (cols - 1f);
                Vector3 v = p.P + p.Side * (w * (u * 2f - 1f));
                v.y = 0.07f + FlSea.Height(world, v.x, v.z);
                _v.Add(v);
                _c.Add(new Color32(scl, 255, 255, ab));
                _u.Add(new Vector4(u, along, age, w));
                _n.Add(Vector3.up);
            }
            if (i > 0)
            {
                int b = (i - 1) * cols;
                for (int q = 0; q < cols - 1; q++)
                {
                    int c0 = b + q, c1 = b + q + 1, n0 = b + cols + q, n1 = b + cols + q + 1;
                    _tri.Add(c0); _tri.Add(n0); _tri.Add(n1);
                    _tri.Add(c0); _tri.Add(n1); _tri.Add(c1);
                }
            }
        }
        _mesh.Clear();
        if (_v.Count >= 4)
        {
            _mesh.SetVertices(_v);
            _mesh.SetNormals(_n);
            _mesh.SetColors(_c);
            _mesh.SetUVs(0, _u);
            _mesh.SetTriangles(_tri, 0, true);
        }
    }
}

/// <summary>
/// Teknenin sicratmalari: hizlandikca burnun iki yanindan su sicrar; FLANK'te (tam yolun ustu) sicrama coklasir ve
/// yukselir, hizli teknelerde kicta "horoz kuyrugu" cikar, ruzgar burundan kopardigi ince su sisini guverteye savurur.
/// Kumsala cikarken burundan kum + su sacilir. Hepsi tek cizimli hafif parcacik sistemi.
/// </summary>
/// <summary>
/// Baca dumani (gemi modelindeki bacanin tam ustunden): rolantide ince gri duman, gaz acildikca koyulasir;
/// kalkista (durgunken gaz acilinca) birkac saniye kalin, koyu duman. Ruzgarla suruklenir, yukselip dagilir.
/// Bacasi olmayan teknelerde (yatlar, surat tekneleri) hic yoktur.
/// </summary>
public sealed class SeFunnel : MonoBehaviour
{
    private SeBoat _b;
    private FlParticles _p;
    private Vector3[] _pts;
    private float _r, _acc, _kick, _lastThr;

    private static Vector3[] Points(string id, out float r)
    {
        r = 0.3f;
        switch (id)
        {
            case "n_container": r = 1.3f; return new[] { new Vector3(0f, 14.7f, -27.5f) };
            case "n_carferry": r = 0.8f; return new[] { new Vector3(-3.5f, 9.2f, -27f), new Vector3(3.5f, 9.2f, -27f) };
            case "n_tug": r = 0.3f; return new[] { new Vector3(-1.1f, 6.6f, -1.5f), new Vector3(1.1f, 6.6f, -1.5f) };
            case "s_bulldog": r = 0.22f; return new[] { new Vector3(-0.85f, 4.05f, -0.8f), new Vector3(0.85f, 4.05f, -0.8f) };
            case "s_titan": r = 0.3f; return new[] { new Vector3(0f, 3.85f, -6.55f) };
            default: return null;
        }
    }

    public static SeFunnel Create(Transform parent, SeBoat boat)
    {
        Vector3[] pts = Points(boat.Spec.Id, out float r);
        if (pts == null) return null;
        GameObject go = new GameObject("FunnelSmoke");
        go.transform.SetParent(parent, false);
        SeFunnel s = go.AddComponent<SeFunnel>();
        s._b = boat;
        s._pts = pts;
        s._r = r;
        s._p = FlParticles.Create(go.transform, "SmokeFx", 260, false);
        return s;
    }

    private void LateUpdate()
    {
        if (_b == null || _p == null || _b.Visual == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        float thr = Mathf.Clamp01(Mathf.Abs(_b.Throttle));
        if (_lastThr < 0.08f && thr >= 0.08f && Mathf.Abs(_b.U) < 1f) _kick = 1f;       // kalkis: kalin duman
        _lastThr = thr;
        _kick = Mathf.Max(0f, _kick - dt * 0.22f);
        float load = Mathf.Max(thr, _kick);
        float rate = (2.5f + 10f * load) * _pts.Length;
        _acc += rate * dt;
        Vector2 w = FlSea.Wind * (3f + FlSea.Amp * 4f);
        Vector3 drift = new Vector3(w.x, 0f, w.y) + _b.Velocity * 0.35f;
        float dark = Mathf.Clamp01(0.25f + 0.55f * thr + 0.6f * _kick);
        Color c0 = Color.Lerp(new Color(0.62f, 0.63f, 0.66f, 0.32f), new Color(0.2f, 0.2f, 0.22f, 0.62f), dark);
        Color c1 = new Color(0.66f, 0.67f, 0.7f, 0f);
        int guard = 0;
        while (_acc >= 1f && guard++ < 12)
        {
            _acc -= 1f;
            Vector3 p = _b.Visual.TransformPoint(_pts[Random.Range(0, _pts.Length)]);
            Vector3 v = drift + Vector3.up * (2.2f + 2.5f * load) + Random.insideUnitSphere * 0.4f;
            _p.Emit(p, v, Random.Range(5f, 8f), _r * 1.5f, _r * (5f + 4f * load) + 1.5f, c0, c1, 0.35f, 0.5f, 0.3f);
        }
    }
}

public sealed class SeSpray : MonoBehaviour
{
    /// <summary>Dalgaya carpma: burnun iki yanindan patlayan su perdesi (buyuk gemide ayrica ince su sisi).</summary>
    public void Slam(float pw)
    {
        if (_b == null || _p == null) return;
        Vector3 f = _b.Forward, r = _b.Right, vel = _b.Velocity;
        float L = _b.Length, B = _b.Beam;
        float sc = Mathf.Clamp(L / 10f, 0.5f, 3.5f), sq = Mathf.Sqrt(sc);
        bool big = _b.Spec.Big;
        Vector3 bow = _b.transform.position + f * L * (big ? 0.38f : 0.3f);
        int n = Mathf.RoundToInt((big ? 58f : 24f) * (0.5f + 0.5f * pw));
        for (int i = 0; i < n; i++)
        {
            float side = (i & 1) == 0 ? 1f : -1f;
            Vector3 p = bow + r * (side * B * Random.Range(0.25f, 0.55f)) + Vector3.up * (Random.Range(0f, 0.4f) * sc) - f * Random.Range(0f, L * 0.08f);
            Vector3 v = vel * 0.55f + r * (side * Random.Range(2f, 5f) * sq) + Vector3.up * (Random.Range(3f, 7f) * (0.6f + 0.6f * pw) * sq) + f * Random.Range(0f, 2f);
            float s0 = Random.Range(0.3f, 0.7f) * sc;
            _p.Emit(p, v, Random.Range(0.9f, 1.6f), s0, s0 * Random.Range(2.2f, 3.4f), new Color(1f, 1f, 1f, 0.6f), new Color(0.92f, 0.95f, 0.98f, 0f), 0.6f, -6.5f, 0.6f);
        }
        if (!big) return;
        for (int i = 0; i < 8; i++)
            _p.Emit(bow + Random.insideUnitSphere * (B * 0.4f) + Vector3.up * (sc * 0.6f), vel * 0.4f + Vector3.up * Random.Range(1f, 2.5f),
                Random.Range(1.8f, 2.6f), sc * 1.2f, sc * 4f, new Color(1f, 1f, 1f, 0.2f), new Color(1f, 1f, 1f, 0f), 0.8f, 0.2f, 0.2f);
    }

    private SeBoat _b;
    private FlParticles _p;
    private float _acc, _accMist, _accTail, _accSand;
    private float _lastBow;
    private int _side = 1;

    public static SeSpray Create(Transform parent, SeBoat boat)
    {
        GameObject go = new GameObject("BoatSpray");
        go.transform.SetParent(parent, false);
        SeSpray s = go.AddComponent<SeSpray>();
        s._b = boat;
        s._p = FlParticles.Create(go.transform, "SprayFx", 900, false);
        return s;
    }

    private void LateUpdate()
    {
        if (_b == null || _p == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f || _b.Frozen) return;
        FlWorld world = _b.World;
        float vmax = _b.Spec.MaxKn / SeBoat.Kn;
        float spd = Mathf.Abs(_b.U);
        float k = Mathf.Clamp01((spd - 2f) / Mathf.Max(3f, vmax - 2f));
        float flank = _b.Flank * Mathf.Clamp01(spd / Mathf.Max(1f, vmax * 0.6f));
        Vector3 f = _b.Forward, r = _b.Right, vel = _b.Velocity, pos = _b.transform.position;
        float L = _b.Length, B = _b.Beam;
        float sc = Mathf.Clamp(L / 10f, 0.5f, 3.5f);
        bool forward = _b.U > 1f;

        // dalgaya vuran burun: ani dusus / kalkis anlarinda ek sicrama
        Vector3 bow = pos + f * L * 0.32f;
        float hb = FlSea.Height(world, bow.x, bow.z);
        float slam = Mathf.Clamp01(Mathf.Abs(hb - _lastBow) / Mathf.Max(1e-3f, dt) * 0.6f);
        _lastBow = hb;

        // tekne boyuna gore ayar: kucuk tekne ince, alcak, hizli kaybolan su perdesi; orta boy daha dolgun sicrama;
        // buyuk gemi ucan sicrama yerine burun onunde kabaran beyaz kopuk (bas dalgasi)
        int cls = L < 11f ? 0 : L < 28f ? 1 : 2;
        // 1) burun sicramasi (iki yandan)
        if (forward)
        {
            float rate = cls == 0 ? k * k * 22f + flank * 34f : cls == 1 ? k * k * 16f + flank * 22f : k * 14f + flank * 8f;
            _acc += (rate + slam * k * (cls == 2 ? 6f : 18f)) * dt;
            while (_acc >= 1f)
            {
                _acc -= 1f;
                _side = -_side;
                float along = (cls == 2 ? Random.Range(0.42f, 0.5f) : Random.Range(0.12f, 0.36f)) * L;
                Vector3 p = pos + f * along + r * (_side * B * (cls == 2 ? 0.3f : 0.5f));
                p.y = FlSea.Height(world, p.x, p.z) + (cls == 2 ? 0.2f : 0.08f * sc);
                float up, outV, life, s0, s1, a0;
                if (cls == 0) { up = Random.Range(1.0f, 2.4f); outV = Random.Range(2.0f, 3.8f); life = Random.Range(0.35f, 0.7f); s0 = 0.12f; s1 = Random.Range(0.4f, 0.8f); a0 = 0.55f; }
                else if (cls == 1) { up = Random.Range(1.2f, 2.8f); outV = Random.Range(1.6f, 3.2f); life = Random.Range(0.5f, 0.9f); s0 = 0.25f; s1 = Random.Range(0.8f, 1.5f); a0 = 0.45f; }
                else { up = Random.Range(0.3f, 0.9f); outV = Random.Range(1.2f, 2.6f); life = Random.Range(0.9f, 1.5f); s0 = 0.8f; s1 = Random.Range(2.2f, 3.6f); a0 = 0.3f; }
                up *= (0.6f + 0.6f * k) * (1f + flank * 0.5f);
                outV *= (0.6f + 0.5f * k) * (1f + flank * 0.4f);
                Vector3 v = vel * 0.8f + r * (_side * outV) + Vector3.up * up;
                _p.Emit(p, v, life, s0, s1 * (1f + flank * 0.3f), new Color(1f, 1f, 1f, a0), new Color(0.95f, 0.98f, 1f, 0f), 1.6f, cls == 2 ? -3f : -9f, 0.6f);
            }
            // 2) ruzgar sisi: FLANK'te burundan kopan ince su tozu geriye savrulur (kucuk / orta teknede)
            if (cls < 2)
            {
                _accMist += flank * 16f * dt;
                while (_accMist >= 1f)
                {
                    _accMist -= 1f;
                    Vector3 p = pos + f * Random.Range(0.25f, 0.45f) * L + r * Random.Range(-0.5f, 0.5f) * B;
                    p.y = FlSea.Height(world, p.x, p.z) + Random.Range(0.5f, 1.6f) * Mathf.Sqrt(sc);
                    Vector3 v = vel * 0.55f + r * Random.Range(-1.2f, 1.2f) + Vector3.up * Random.Range(0.2f, 0.8f);
                    _p.Emit(p, v, Random.Range(0.4f, 0.7f), 0.1f * sc, Random.Range(0.4f, 0.8f) * sc, new Color(1f, 1f, 1f, 0.16f), new Color(1f, 1f, 1f, 0f), 0.4f, -1.5f, 1.2f);
                }
            }
            // 3) horoz kuyrugu: yalnizca yaris teknelerinde (50+ kn), FLANK'te
            if (_b.Spec.MaxKn >= 50f)
            {
                _accTail += flank * 30f * dt;
                while (_accTail >= 1f)
                {
                    _accTail -= 1f;
                    Vector3 p = pos - f * L * 0.5f;
                    p.y = FlSea.Height(world, p.x, p.z) + 0.2f;
                    Vector3 v = vel * 0.6f - f * Random.Range(3f, 6f) + Vector3.up * Random.Range(4f, 7.5f) * flank + r * Random.Range(-1f, 1f);
                    _p.Emit(p, v, Random.Range(0.8f, 1.2f), 0.35f, Random.Range(1.4f, 2.2f), new Color(1f, 1f, 1f, 0.45f), new Color(0.95f, 0.98f, 1f, 0f), 0.8f, -9f, 0.5f);
                }
            }
        }

        // 4) kumsala cikis: burundan kum + su
        if (_b.Beach > 0.02f && spd > 0.6f)
        {
            _accSand += Mathf.Clamp01(spd / 6f) * 90f * dt;
            while (_accSand >= 1f)
            {
                _accSand -= 1f;
                Vector3 p = pos + f * L * 0.45f + r * Random.Range(-0.5f, 0.5f) * B;
                p.y = (world != null ? Mathf.Max(world.TerrainHeight(p.x, p.z), 0f) : 0f) + 0.1f;
                Vector3 v = vel * 0.35f + r * Random.Range(-2.5f, 2.5f) + Vector3.up * Random.Range(1.2f, 3f);
                bool sand = Random.value < 0.6f;
                Color c0 = sand ? new Color(0.78f, 0.69f, 0.52f, 0.75f) : new Color(1f, 1f, 1f, 0.55f);
                _p.Emit(p, v, Random.Range(0.5f, 0.9f), 0.25f * sc, Random.Range(0.8f, 1.5f) * sc, c0, new Color(c0.r, c0.g, c0.b, 0f), 1.4f, -9f, 0.8f);
            }
        }
    }
}
