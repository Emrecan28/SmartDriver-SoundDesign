using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// KAPTAN KARIYERI 3D - tekne modu (Faz 1). Ucus moduyla ayni 3D dunya (ada, liman, marina, kanal samandiralari),
/// ayni isik / golge / su kalitesi. Gorevler: limandan cikis, kiyi yarisi, marinaya yanasma, gun batimi turu, aksam donusu.
/// Gelistirici paneli (DEV > 3D SEA) uzerinden acilir; mevcut 2D kaptan kariyerine dokunmaz.
/// </summary>
public sealed partial class SeGame : MonoBehaviour
{
    public static SeGame Instance { get; private set; }
    private const string SceneName = "Sea3D";
    private const string MenuSceneName = "Menuscenes";
    private const float HarborLimitKn = 10f;

    // ------------------------------------------------------------------ gorevler
    public enum Kind { Free, Course, Dock, Rescue, Yacht, Container, Ferry, Tow, Charter }

    public sealed class Mission
    {
        public string Code, Title, Brief, Tag;
        public string Boat;                 // gorev gemisi (bos = garajdaki secim)
        public bool Preloaded;
        public int Cars;
        public Kind Kind;
        public FlEnv.TimeOfDay Time = FlEnv.TimeOfDay.Day;
        public Vector3 Start;
        public float StartYaw;
        public Vector3[] Gates = new Vector3[0];
        public float Waves = 0.4f;
    }

    private static Vector3 E(float d) => SeHarbor.Entrance + SeHarbor.ChannelDir * d;
    private static float YawOf(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    private static Vector3 P(float x, float z) => new Vector3(x, 0f, z);

    private static readonly Vector3[] CoastGates = { E(520f), P(-4600f, 800f), P(-4200f, 2600f), P(-3600f, 4400f), P(-2900f, 6200f) };

    public static readonly Mission[] Missions =
    {
        new Mission { Code = "S01", Title = "HARBOR EXIT", Kind = Kind.Course, Waves = 0.3f, Tag = "DAY",
            Start = P(-3035f, -325f), StartYaw = 270f,
            Gates = new[] { P(-3190f, -325f), P(-3600f, -1180f), SeHarbor.Entrance, E(450f), E(1100f) },
            Brief = "Ten knots inside the marina, the harbor master is watching. Once you're past the breakwater, open her up and run the buoys." },
        new Mission { Code = "S02", Title = "MARINA DOCKING", Kind = Kind.Dock, Waves = 0.3f, Tag = "DAY",
            Start = E(380f), StartYaw = YawOf(-SeHarbor.ChannelDir),
            Gates = new[] { SeHarbor.Entrance, P(-3480f, -930f) },
            Brief = "Bring her into the green slip. Dead slow, straight in, under one knot. Nobody likes a dented pontoon." },
        new Mission { Code = "S03", Title = "COASTAL RUN", Kind = Kind.Course, Waves = 0.55f, Tag = "DAY",
            Start = E(150f), StartYaw = YawOf(SeHarbor.ChannelDir), Gates = CoastGates,
            Brief = "Flat out along the west coast. Every pair of buoys, no shortcuts." },
        new Mission { Code = "S04", Title = "SEA RESCUE", Kind = Kind.Rescue, Waves = 0.5f, Tag = "RESCUE",
            Start = E(150f), StartYaw = YawOf(SeHarbor.ChannelDir),
            Brief = "A dinghy flipped off the west point and three people are in the water. Find them, come in slow and throw the ring." },
        new Mission { Code = "S05", Title = "SAVARONA", Kind = Kind.Yacht, Boat = "n_superyacht", Waves = 0.35f, Tag = "YACHT",
            Start = E(420f), StartYaw = YawOf(-SeHarbor.ChannelDir),
            Brief = "Savarona is coming home. Bring her alongside the main quay, tie her up and get her ready for her guests." },
        new Mission { Code = "S06", Title = "CONTAINER LOADING", Kind = Kind.Container, Boat = "n_container", Waves = 0.4f, Tag = "CARGO",
            Start = P(SeHarbor.QuayX - 8f, -1400f), StartYaw = 0f,
            Brief = "Run the quay crane and stack six boxes on Marmara Trader. Then take her across the strait to the Paşalimanı pier." },
        new Mission { Code = "S07", Title = "FERRY CROSSING", Kind = Kind.Ferry, Boat = "n_carferry", Cars = 8, Waves = 0.4f, Tag = "FERRY",
            Start = P(SeHarbor.QuayX - 8.5f, -985f), StartYaw = 180f,
            Brief = "Cars on, trucks spread out, ferry level. Then take Sultanahmet across to Paşalimanı. The horn is yours." },
        new Mission { Code = "S08", Title = "TUG TOW", Kind = Kind.Tow, Boat = "n_tug", Waves = 0.45f, Tag = "TUG",
            Start = P(SeHarbor.QuayX - 25f, -1475f), StartYaw = 270f,
            Brief = "A sailboat's engine died outside the breakwater. Pass her a line and tow her in. Go over eight knots and the line snaps." },
        new Mission { Code = "S09", Title = "SUNSET CRUISE", Kind = Kind.Course, Time = FlEnv.TimeOfDay.Golden, Waves = 0.4f, Tag = "SUNSET",
            Start = E(150f), StartYaw = YawOf(SeHarbor.ChannelDir), Gates = CoastGates,
            Brief = "Same coast, golden light. Enjoy it, but don't miss a buoy." },
        new Mission { Code = "S10", Title = "VIP CHARTER", Kind = Kind.Charter, Boat = "s_aurora", Waves = 0.35f, Tag = "VIP",
            Brief = "Four guests on the pontoon and they are not used to waiting. Smooth ride across to Paşalimanı, and don't bump the pier." },
        new Mission { Code = "S11", Title = "EVENING FERRY", Kind = Kind.Ferry, Boat = "n_carferry", Cars = 10, Time = FlEnv.TimeOfDay.Dusk, Waves = 0.55f, Tag = "FERRY",
            Start = P(SeHarbor.QuayX - 8.5f, -985f), StartYaw = 180f,
            Brief = "Last crossing of the day. Heavier trucks, choppier water. Load her level or you'll feel every wave." },
        new Mission { Code = "S12", Title = "STORM CARGO", Kind = Kind.Container, Boat = "n_container", Preloaded = true, Time = FlEnv.TimeOfDay.Dusk, Waves = 0.95f, Tag = "STORM",
            Start = P(SeHarbor.QuayX - 8f, -1400f), StartYaw = 0f,
            Brief = "Fully loaded and a storm is rolling in. Get the boxes to Paşalimanı before dark." },
        new Mission { Code = "S13", Title = "DUSK RETURN", Kind = Kind.Dock, Time = FlEnv.TimeOfDay.Dusk, Waves = 0.45f, Tag = "DUSK",
            Start = P(-4300f, 2600f), StartYaw = 190f,
            Gates = new[] { P(-4600f, 800f), E(520f), SeHarbor.Entrance, P(-3480f, -930f) },
            Brief = "The sun is going down. Follow the lights home and put her back in your slip." },
        new Mission { Code = "FREE", Title = "FREE CRUISE", Kind = Kind.Free, Waves = 0.45f, Tag = "FREE",
            Start = P(-3035f, -325f), StartYaw = 270f,
            Brief = "No goals. Go where you like." },
    };

    private static int _next;

    public static int FreeIndex => Missions.Length - 1;

    /// <summary>Ana menu SAIL: serbest seyir (garajdaki tekne).</summary>
    public static void LaunchFree() => Launch(FreeIndex);

    public static void LaunchNext() => Launch(NextIndex());

    public static int NextIndex()
    {
        for (int i = 0; i < FreeIndex; i++)
            if (PlayerPrefs.GetInt("se3d_stars_" + Missions[i].Code, 0) <= 0) return i;
        return FreeIndex - 1;
    }

    public static int CompletedCount()
    {
        int n = 0;
        for (int i = 0; i < FreeIndex; i++) if (PlayerPrefs.GetInt("se3d_stars_" + Missions[i].Code, 0) > 0) n++;
        return n;
    }

    public static void UnlockAll()
    {
        for (int i = 0; i < FreeIndex; i++)
            if (PlayerPrefs.GetInt("se3d_stars_" + Missions[i].Code, 0) <= 0) PlayerPrefs.SetInt("se3d_stars_" + Missions[i].Code, 1);
        PlayerPrefs.Save();
    }

    public static void ResetProgress()
    {
        foreach (Mission m in Missions) PlayerPrefs.DeleteKey("se3d_stars_" + m.Code);
        foreach (string old in new[] { "S1", "S2", "S3", "S4", "S5" }) PlayerPrefs.DeleteKey("se3d_stars_" + old);
        PlayerPrefs.Save();
    }

    private static Color TagColor(string tag)
    {
        switch (tag)
        {
            case "FREE": return new Color32(255, 214, 90, 255);
            case "CARGO":
            case "TUG": return new Color32(230, 160, 70, 255);
            case "FERRY": return new Color32(120, 230, 140, 255);
            case "YACHT":
            case "VIP": return new Color32(255, 220, 120, 255);
            case "RESCUE":
            case "STORM": return new Color32(255, 110, 110, 255);
            case "SUNSET":
            case "DUSK": return new Color32(255, 150, 90, 255);
            default: return new Color32(110, 200, 255, 255);
        }
    }

    /// <summary>Gorevi acar. Can yoksa once can penceresi gelir.</summary>
    public static void Launch(int mission)
    {
        mission = Mathf.Clamp(mission, 0, Missions.Length - 1);
        Lives.Gate(SimRun.Level(mission, FreeIndex), () =>
        {
            if (CareerBoard.Current != null) CareerBoard.Current.Close();
            _next = mission;
            if (Instance != null) { Instance.Restart(_next); return; }
            CareerKit.LaunchInNewScene<SeGame>(SceneName);
        }, null, 1020);
    }

    /// <summary>Ana menu SAIL: gorev panosu (sirayla acilir; serbest mod hep acik).</summary>
    public static void ShowBoard()
    {
        List<CareerBoard.Entry> list = new List<CareerBoard.Entry>();
        int unlocked = 1;
        for (int i = 0; i < Missions.Length; i++)
        {
            if (PlayerPrefs.GetInt("se3d_stars_" + Missions[i].Code, 0) > 0) unlocked = i + 2;
            else break;
        }
        for (int i = 0; i < Missions.Length; i++)
        {
            Mission m = Missions[i];
            bool free = m.Kind == Kind.Free;
            string tag = free ? "NO RULES" : m.Tag ?? "DAY";
            Color tc = TagColor(m.Tag ?? "DAY");
            list.Add(new CareerBoard.Entry { Code = m.Code, Title = m.Title, Tag = tag, TagColor = tc, Stars = PlayerPrefs.GetInt("se3d_stars_" + m.Code, 0), Locked = !free && i >= unlocked, Free = free });
        }
        CareerBoard board = null;
        board = CareerBoard.Show("HARBOR MASTER", "PORT & STRAIT  •  " + CompletedCount() + " / " + FreeIndex + " MISSIONS", new Color32(30, 200, 200, 255), list, Mathf.Clamp(unlocked - 1, 0, Missions.Length - 1),
            Launch,
            () => { if (board != null) board.Close(); if (Instance != null) Instance.ExitToMenu(); });
    }

    /// <summary>Android geri tusu.</summary>
    public void HandleBack()
    {
        if (_over) { ExitToMenu(); return; }
        if (_panel != null) Resume(); else Pause();
    }

    // ------------------------------------------------------------------ durum
    private sealed class Gate
    {
        public Vector3 C, N, Side;
        public float HalfW;
        public MeshRenderer R;
        public bool Done;
    }

    private Mission _m;
    private int _index;
    private float _help;                // AdaptiveDifficulty: bu gorevde takildiysa 0..1 ek tolerans
    private SeCamera _cam;
    private FlWorld _world;
    private SeBoat _boat;
    private SeInput _in;
    private SeHud _hud;
    private SeAudio _audio;
    private KitPanel _panel;
    private bool _over, _ready;
    private readonly List<Gate> _gates = new List<Gate>();
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private int _gateIdx, _gatesHit, _gatesMissed;
    private Vector3 _prevPos;
    private string _phaseText = "";
    private Vector3? _markerTarget;
    private string _markerLabel = "";
    private float _hull = 100f;
    private float _time, _par, _speeding;
    private float _wakeLevel, _wakeRadioT;
    private int _wakeHits;
    private bool _docking;
    private int _slip = -1;
    private MeshRenderer _slipMark;
    private float _dockHold, _dockAngle, _dockOffset;
    private bool _warnedLimit;
    private float _slamWarnT;

    // ------------------------------------------------------------------ yasam dongusu
    private void Awake()
    {
        Instance = this;
        _index = _next;
        _m = Missions[_index];
        _help = _index == FreeIndex ? 0f : AdaptiveDifficulty.Help(AdaptiveDifficulty.Sea, _index);
        Time.timeScale = 1f;
        _cam = SeCamera.Create(transform);
        FlRender.SetupCamera(_cam.Cam);
        _hud = SeHud.Create(transform, _cam.Cam);
        _hud.SetFade(1f);
        _hud.Big(_m.Title, "LOADING...", Color.white, 30f);
        StartCoroutine(CareerKit.EnsureSceneServices(transform, _cam.Cam));
        StartCoroutine(Boot());
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Lives.LeaveAttempt();          // yarida birakildiysa can gider
        if (_panel != null) Destroy(_panel.gameObject);
        for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
        FlRender.Release();
        FlEnv.ReleaseMaterials();
    }

    private IEnumerator Boot()
    {
        yield return null;
        yield return null;
        FlEnv.Apply(_m.Time);
        FlRender.SetupScene(transform, _m.Time);
        _cam.Cam.backgroundColor = FlEnv.SkyHorizon;
        _world = FlWorld.Build(transform, _cam.Cam, true);
        yield return null;

        string boatId = !string.IsNullOrEmpty(_m.Boat) ? _m.Boat : Garage.SelectedIdFor(GameWorld.Ship);
        if (string.IsNullOrEmpty(boatId)) boatId = "s_rookie";
        if (!string.IsNullOrEmpty(_m.Boat) && _world.Harbor != null) _world.Harbor.RemoveShip(_m.Boat, out _);
        _boat = SeBoat.Create(transform, _world, boatId);
        _boat.WaveHeight = _m.Waves;
        _boat.OnHit += Hit;
        _boat.OnAground += Aground;
        _boat.OnBeach += Beached;
        _boat.OnSlam += p => { if (_cam != null) _cam.Impulse((0.25f + p) * (_boat.Spec.Big ? 0.34f : 0.22f)); SlamStress(p); };
        _boat.OnOverheat += hot => { if (hot && _audio != null) { _audio.Beep(520f, 0.25f); } };

        _in = SeInput.Create(transform);
        _in.SetHelm(boatId);
        _in.CameraNext += () => { SeCamera.Mode md = _cam.Next(); _hud.Toast(SeCamera.Name(md), Color.white, 1.2f); };
        _in.PauseRequest += () => { if (_panel == null && !_over) Pause(); else if (_panel != null && !_over) Resume(); };
        _in.Horn += () => { if (_audio != null) _audio.Horn(); };

        _audio = SeAudio.Create(transform);
        _audio.Boat = _boat;
        _audio.Cam = _cam;
        SeLife.Create(transform, _boat, _world).Audio = _audio;

        _cam.Target = _boat;
        _cam.In = _in;
        CareerBoot();

        SetupMission();
        _cam.SetMode(SeCamera.Mode.Chase);
        _cam.Snap();
        _prevPos = _boat.transform.position;
        _ready = true;

        float t = 0f;
        while (t < 0.8f)
        {
            t += Time.unscaledDeltaTime;
            _hud.SetFade(1f - t / 0.8f);
            yield return null;
        }
        _hud.SetFade(0f);
        _hud.Big(_m.Code + "  " + _m.Title, _m.Brief, Color.white, 4.5f);
        SimRun.Begin(_index, FreeIndex);
        AdManager.LevelStart(AdMode, _index);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && _ready && !_over && _panel == null) Pause();
    }

    // ------------------------------------------------------------------ gorev kurulumu
    private bool Deep(Vector3 p, float depth) => _world.TerrainHeight(p.x, p.z) < -depth || _world.Harbor.InBasinOrQuay(p);

    /// <summary>Acik deniz kapilarini karadan uzak tutar (gerekirse batiya, acik denize kaydirir).</summary>
    private List<Vector3> SafeRoute(Vector3 start, Vector3[] pts)
    {
        List<Vector3> r = new List<Vector3>(pts);
        for (int i = 0; i < r.Count; i++)
        {
            if (SeHarbor.Near(r[i].x, r[i].z, 250f)) continue;
            int n = 0;
            while (!Deep(r[i], 6f) && n++ < 80) r[i] += Vector3.left * 40f;
        }
        // ardisik kapilar arasindaki dogru karadan gecmesin
        for (int i = 0; i < r.Count; i++)
        {
            if (SeHarbor.Near(r[i].x, r[i].z, 250f)) continue;
            Vector3 a = i == 0 ? start : r[i - 1];
            for (int tries = 0; tries < 30; tries++)
            {
                bool blocked = false;
                float len = Vector3.Distance(a, r[i]);
                for (float s = 40f; s < len - 40f; s += 40f)
                {
                    Vector3 q = Vector3.Lerp(a, r[i], s / len);
                    if (!Deep(q, 3f)) { blocked = true; break; }
                }
                if (!blocked) break;
                r[i] += Vector3.left * 120f;
            }
        }
        return r;
    }

    private void SetupMission()
    {
        _boat.Place(_m.Start, _m.StartYaw);
        _in.Throttle = 0f;
        _par = 0f;
        if (SetupCareer())
        {
            _par += 15f;
            _gateIdx = 0;
            RefreshGates();
            return;
        }
        Vector3 prev = AddRoute(_m.Start, _m.Gates);
        if (_m.Kind == Kind.Dock)
        {
            _slip = _world.Harbor.NearestFreeSlip(P(-3110f, -470f));
            if (_slip >= 0)
            {
                SeHarbor.Slip s = _world.Harbor.Slips[_slip];
                _par += Vector3.Distance(prev, s.Center) / (HarborLimitKn / SeBoat.Kn * 0.7f) + 45f;
                _slipMark = SlipMarker(s);
                _slipMark.gameObject.SetActive(false);
            }
        }
        _par += 15f;
        _gateIdx = 0;
        RefreshGates();
        _phaseText = _m.Kind == Kind.Free ? "Free cruise, push the THROTTLE up" : "Push the THROTTLE up, head for the first buoys";
        if (_m.Kind == Kind.Free) SetupFreeCourses();
    }

    /// <summary>Samandira kapilarini kurar (karadan uzak), tahmini sureyi (par) ekler; son noktayi dondurur.</summary>
    private Vector3 AddRoute(Vector3 start, Vector3[] pts)
    {
        List<Vector3> route = SafeRoute(start, pts);
        Vector3 prev = start;
        float vmax = _boat.Spec.MaxKn / SeBoat.Kn;
        for (int i = 0; i < route.Count; i++)
        {
            Vector3 c = route[i];
            Vector3 dir = c - prev; dir.y = 0f;
            if (dir.sqrMagnitude < 1f) dir = Vector3.forward;
            bool harbor = _world.Harbor.InBasinOrQuay(c) || (c - SeHarbor.Entrance).sqrMagnitude < 1f;
            bool channel = !harbor && SeHarbor.Near(c.x, c.z, 1300f);
            AddGate(c, dir.normalized, harbor ? 28f : channel ? 40f : 65f);
            Vector3 mid = (prev + c) * 0.5f;
            float v = SeHarbor.InMarina(mid) || SeHarbor.InMarina(c) ? HarborLimitKn / SeBoat.Kn * 0.9f : _world.Harbor.InBasinOrQuay(mid) ? vmax * 0.45f : vmax * 0.65f;
            _par += dir.magnitude / Mathf.Max(1f, v);
            prev = c;
        }
        return prev;
    }

    private void AddGate(Vector3 c, Vector3 n, float halfW) => _gates.Add(MakeGate(c, n, halfW));

    private Gate MakeGate(Vector3 c, Vector3 n, float halfW)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat body = new FlMat(255, 255, 255, 0.45f, 0f, 0.35f);
        FlMat dark = new FlMat(34, 36, 40, 0.6f);
        FlMat lamp = new FlMat(255, 255, 255, 0.3f, 0f, 0f, FlMat.Emissive);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 o = new Vector3(s * halfW, 0f, 0f);
            b.Cylinder(o + Vector3.down * 0.7f, o + Vector3.up * 0.9f, 1.25f, 1.1f, 16, body, true);
            b.Torus(o + Vector3.up * 0.25f, Quaternion.Euler(90f, 0f, 0f), 1.28f, 0.1f, 16, 4, dark);
            b.Cylinder(o + Vector3.up * 0.9f, o + Vector3.up * 4.6f, 0.42f, 0.26f, 10, body, true);
            b.Cylinder(o + Vector3.up * 3.4f, o + Vector3.up * 3.9f, 0.36f, 0.33f, 10, dark, false);
            b.Sphere(o + Vector3.up * 5.05f, Vector3.one * 0.5f, 10, 6, lamp);
        }
        // iki samandira arasinda yuzen sinir ipi (kucuk sarilar)
        for (float x = -halfW + 4f; x < halfW - 3f; x += 4.5f)
            b.Sphere(new Vector3(x, 0.05f, 0f), new Vector3(0.38f, 0.3f, 0.38f), 8, 4, body);
        Mesh mesh = b.ToMesh("Gate");
        _meshes.Add(mesh);
        MeshRenderer r = FlEnv.Spawn("Gate", transform, mesh, FlEnv.Lit, 2, true);
        r.transform.SetPositionAndRotation(c, Quaternion.LookRotation(n));
        return new Gate { C = c, N = n, Side = Vector3.Cross(Vector3.up, n).normalized, HalfW = halfW, R = r };
    }

    private MeshRenderer SlipMarker(SeHarbor.Slip s)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat glow = new FlMat(255, 255, 255, 0.3f, 0f, 0f, FlMat.Emissive);
        float w = s.Width * 0.5f - 0.4f, l = s.Length * 0.5f;
        b.Flat(new Vector3(-w, 0.12f, 0f), 0.35f, s.Length, 0f, glow);
        b.Flat(new Vector3(w, 0.12f, 0f), 0.35f, s.Length, 0f, glow);
        b.Flat(new Vector3(0f, 0.12f, -l), w * 2f, 0.35f, 0f, glow);
        // ok isareti (burun yonu)
        for (int k = 0; k < 3; k++)
        {
            float z = -l * 0.5f + k * 2.2f;
            b.Flat(new Vector3(-0.7f, 0.13f, z), 0.3f, 2f, 45f, glow);
            b.Flat(new Vector3(0.7f, 0.13f, z), 0.3f, 2f, -45f, glow);
        }
        Mesh mesh = b.ToMesh("Slip");
        _meshes.Add(mesh);
        MeshRenderer r = FlEnv.Spawn("SlipMark", transform, mesh, FlEnv.Lit, 2, false);
        r.transform.SetPositionAndRotation(s.Center, Quaternion.Euler(0f, s.Yaw, 0f));
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        mpb.SetColor("_Tint", new Color(0.3f, 1f, 0.45f, 1f));
        mpb.SetFloat("_Emission", 1.2f);
        r.SetPropertyBlock(mpb);
        return r;
    }

    private void RefreshGates()
    {
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        for (int i = 0; i < _gates.Count; i++)
        {
            Gate g = _gates[i];
            if (g.R == null) continue;
            g.R.gameObject.SetActive(!g.Done && i <= _gateIdx + 2);
            bool next = i == _gateIdx;
            mpb.SetColor("_Tint", next ? new Color(1f, 0.62f, 0.08f, 1f) : new Color(0.95f, 0.85f, 0.25f, 1f));
            mpb.SetFloat("_Emission", next ? 1.4f : 0.5f);
            g.R.SetPropertyBlock(mpb);
        }
    }

    // ------------------------------------------------------------------ her kare
    private void Update()
    {
        if (!_ready || _boat == null) return;
        float dt = Time.deltaTime;
        if (!_over)
        {
            _boat.Throttle = _in.Throttle;
            _boat.Rudder = _in.Rudder;
            _time += dt;
        }
        else
        {
            _boat.Throttle = Mathf.MoveTowards(_boat.Throttle, 0f, dt);
            _boat.Rudder = 0f;
        }

        Vector3 pos = _boat.transform.position;
        bool inHarbor = _world.Harbor.InBasinOrQuay(pos);
        // marinada hiz siniri ustu: dalga (wake) buyur, bagli tekneleri sallar; iskeleye vurdurursa ceza
        float wake = 0f;
        if (SeHarbor.InMarina(pos) && !_boat.Frozen)
            wake = Mathf.Clamp01((_boat.SpeedKn - (HarborLimitKn + 1.5f)) / 12f) * Mathf.Clamp(_boat.Length / 10f, 0.7f, 2f);
        _wakeLevel = Mathf.MoveTowards(_wakeLevel, Mathf.Clamp01(wake), dt * (wake > _wakeLevel ? 0.6f : 0.08f));
        if (wake > 0f && !_over)
        {
            int hits = _world.Harbor.Wake(pos, wake, dt);
            if (hits > 0) WakeDamage(hits);
        }
        float wantWaves = inHarbor ? 0.1f + 0.5f * _wakeLevel : SeHarbor.Near(pos.x, pos.z, 900f) ? Mathf.Min(_m.Waves, 0.3f) : _m.Waves;
        _boat.WaveHeight = Mathf.MoveTowards(_boat.WaveHeight, wantWaves, dt * (inHarbor && _wakeLevel > 0.01f ? 0.3f : 0.08f));
        // ekrandaki deniz ayni dalgayla: genlik + dalga tepesi kopugu (dalgali denizde artar)
        FlSea.Set(_boat.WaveHeight, Mathf.Clamp01(0.15f + _boat.WaveHeight * 0.8f));

        _hud.SetBoat(_boat);
        _hud.SetHull(_hull);

        if (!_over)
        {
            Remember();
            Limits(dt);
            if (CareerActive) CareerTick(dt);
            else if (_docking) Dock(dt);
            else Gates();
        }
        else if (CareerActive) CareerAfter(dt);
        _hud.SetObjective(_phaseText);
        _hud.SetMarker(_over ? (Vector3?)null : _markerTarget, _markerLabel);
        Proximity();
        _prevPos = pos;
    }

    // ------------------------------------------------------------------ yakinlik uyarisi
    private static readonly Vector2[] ProxPts = { new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(-1f, -1f), new Vector2(1f, -1f) };

    /// <summary>
    /// Kiyiya / iskeleye / baska tekneye cok yaklasinca teknenin o kosesinde (sag on, sol kic...) unlem ve park sensoru
    /// gibi bip (engel hangi taraftaysa o kulaktan). Yalnizca o yone gidiliyorsa ya da cok yakinsa uyarir; dururken susar.
    /// </summary>
    private void Proximity()
    {
        if (_over || _boat == null || _boat.Frozen || _hud == null) { ClearProx(); return; }
        float L = _boat.Length, B = _boat.Beam;
        Vector3 pos = _boat.transform.position, f = _boat.Forward, rt = _boat.Right;
        float u = Mathf.Abs(_boat.U), moveK = Mathf.Clamp01((u + Mathf.Abs(_boat.V) - 0.25f) / 0.8f);
        float look = Mathf.Clamp(3f + u * 1.4f + L * 0.08f, 4f, 26f);
        float best = 0f, bestPan = 0f;
        SeHarbor hb = _world != null ? _world.Harbor : null;
        for (int i = 0; i < ProxPts.Length; i++)
        {
            Vector2 q = ProxPts[i];
            Vector3 hp = pos + f * (q.y * L * 0.42f) + rt * (q.x * B * 0.5f);
            Vector3 outDir = (rt * q.x + f * (q.y * 1.2f)).normalized;
            Vector3 vel = _boat.Velocity + Vector3.Cross(Vector3.up * _boat.R, hp - pos);     // donus dahil yerel hiz
            float closing = Vector3.Dot(vel, outDir);
            float c = 0f;
            if (hb != null && hb.Collide(new Vector2(hp.x, hp.z), look, out Vector2 nrm, out float depth, out _))
            {
                if (Vector3.Dot(new Vector3(nrm.x, 0f, nrm.y), outDir) < 0.2f) c = Mathf.Clamp01(depth / look);
            }
            if (_world != null)
                for (int k = 1; k <= 4 && c < 1f; k++)
                {
                    float d = look * k * 0.25f;
                    Vector3 sp = hp + outDir * d;
                    if (_world.TerrainHeight(sp.x, sp.z) > -(_boat.Draft + 0.5f) && (hb == null || !hb.InBasinOrQuay(sp)))
                    {
                        c = Mathf.Max(c, 1f - (k - 1) * 0.25f);
                        break;
                    }
                }
            float level = c * moveK * Mathf.Clamp01(0.15f + closing / 2f);
            if (c > 0.85f && moveK > 0f) level = Mathf.Max(level, c * 0.6f);
            Vector3 mark = hp + outDir * Mathf.Min(1.5f, B * 0.4f) + Vector3.up * 1.2f;
            _hud.SetProximity(i, mark, level);
            if (level > best) { best = level; bestPan = q.x; }
        }
        if (_audio != null) _audio.Proximity(best >= 0.22f ? best : 0f, bestPan);
    }

    private void ClearProx()
    {
        if (_hud != null) for (int i = 0; i < ProxPts.Length; i++) _hud.SetProximity(i, Vector3.zero, 0f);
        if (_audio != null) _audio.Proximity(0f, 0f);
    }

    /// <summary>Marinada hizli gidip bagli bir tekneyi dalgayla iskeleye vurdurmak: uyari, telsiz, puan cezasi.</summary>
    private void WakeDamage(int n)
    {
        _wakeHits += n;
        _hud.Toast("WAKE DAMAGE: a moored boat hit the pontoon", FlUiKit.Red, 2.2f);
        if (_audio != null) _audio.Thud(0.3f);
        if (Time.time > _wakeRadioT)
        {
            _wakeRadioT = Time.time + 15f;
            Radio("MARINA", "Slow down! Your wake is throwing the boats against the pontoons.", FlUiKit.Red);
        }
    }

    /// <summary>
    /// Tam yolda dalgaya sert vurmak govdeyi yorar: guclu vuruslar govde durumundan duser (yavaslayinca olmaz).
    /// </summary>
    private void SlamStress(float p)
    {
        if (_over || _boat == null) return;
        float fast = Mathf.Clamp01((_boat.SpeedKn / Mathf.Max(1f, _boat.Spec.MaxKn) - 0.7f) / 0.3f);
        float dmg = Mathf.Max(0f, p - 0.3f) * fast * (_boat.Spec.Big ? 7f : 5f) * (1f - 0.35f * _help);
        if (dmg <= 0.05f) return;
        _hull = Mathf.Max(1f, _hull - dmg);   // dalga tek basina batirmaz, ama sonraki carpmalar agirlasir
        _slamWarnT = 2.5f;
    }

    /// <summary>Motor ve govde uyarisi (yoksa null).</summary>
    private string StressWarning(out Color col)
    {
        col = FlUiKit.Amber;
        if (_boat.Overheated) { col = FlUiKit.Red; return "ENGINE OVERHEATED, SLOW DOWN"; }
        if (_boat.EngineHeat > 0.75f) return "ENGINE HOT, EASE THE THROTTLE";
        if (_slamWarnT > 0f) return "HULL STRESS, SLOW DOWN IN WAVES";
        return null;
    }

    private void Limits(float dt)
    {
        _slamWarnT -= dt;
        string stress = StressWarning(out Color stressCol);
        if (_m.Kind == Kind.Free) { _hud.SetWarning(stress ?? "", stressCol); return; }
        if (SeHarbor.InMarina(_boat.transform.position) && _boat.SpeedKn > HarborLimitKn + 1.5f)
        {
            _speeding += dt;
            _hud.SetWarning("SLOW, MARINA " + Mathf.RoundToInt(HarborLimitKn) + " KN", FlUiKit.Amber);
            if (!_warnedLimit) { _warnedLimit = true; _audio.Beep(660f, 0.15f); }
        }
        else
        {
            _warnedLimit = false;
            if (stress != null) _hud.SetWarning(stress, stressCol);
            else _hud.SetWarning(_hull < 30f ? "HULL DAMAGE" : "", FlUiKit.Red);
        }
    }

    private void Gates()
    {
        _markerTarget = null;
        if (_m.Kind == Kind.Free) { FreeTick(); return; }
        if (_gateIdx >= _gates.Count) return;
        Gate g = _gates[_gateIdx];
        Vector3 pos = _boat.transform.position;
        float s0 = Vector3.Dot(_prevPos - g.C, g.N), s1 = Vector3.Dot(pos - g.C, g.N);
        float dist = Vector3.Distance(pos, g.C);
        if (s0 < 0f && s1 >= 0f && dist < g.HalfW * 4f)
        {
            float lat = Mathf.Abs(Vector3.Dot(pos - g.C, g.Side));
            g.Done = true;
            if (lat <= g.HalfW + 0.5f + 2.5f * _help)
            {
                _gatesHit++;
                Praise.Combo(++_combo, "GATES IN A ROW");
                _hud.Toast("GATE " + (_gateIdx + 1) + " / " + _gates.Count, FlUiKit.Green, 1.2f);
                _audio.Beep(1100f, 0.08f);
            }
            else
            {
                _gatesMissed++;
                _combo = 0;
                _hud.Toast("MISSED GATE", FlUiKit.Red, 1.4f);
                _audio.Beep(320f, 0.25f);
            }
            _gateIdx++;
            RefreshGates();
            if (_gateIdx >= _gates.Count)
            {
                if (_m.Kind == Kind.Dock && _slip >= 0) StartDocking();
                else if (!CareerGatesDone()) Finish(true, "COURSE COMPLETE");
                return;
            }
            g = _gates[_gateIdx];
            dist = Vector3.Distance(pos, g.C);
        }
        _markerTarget = g.C + Vector3.up * 5f;
        _markerLabel = dist > 1000f ? (dist / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(dist) + " m";
        _phaseText = "BUOYS " + (_gateIdx + 1) + " / " + _gates.Count + "  •  pass between the orange markers";
    }

    // ------------------------------------------------------------------ serbest seyir: parkurlar
    // Serbest seyirde liman cikisinda parkur baslangic samandiralari durur. Birinden gecince sure baslar; samandiralari
    // sirayla gec, bitiste sure ve en iyi derece (kayitli), kucuk coin odulu. Kacirilan kapi +5 sn.
    private sealed class FreeCourse
    {
        public string Name, Key;
        public Vector3[] Pts;
        public Gate Start;
    }

    private readonly List<FreeCourse> _courses = new List<FreeCourse>();
    private int _course = -1;
    private float _courseT;
    private int _courseMiss;

    private void SetupFreeCourses()
    {
        Vector3 cd = SeHarbor.ChannelDir;
        cd.y = 0f;
        cd = cd.sqrMagnitude > 0.01f ? cd.normalized : Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, cd);

        // 1) SLALOM: liman agzinin hemen disinda, sola saga dizilmis kapilar (kisa, ~2 km)
        List<Vector3> sl = new List<Vector3>();
        for (int i = 0; i < 7; i++) sl.Add(E(1050f + i * 250f) + side * ((i % 2 == 0 ? 1f : -1f) * 130f));
        sl.Add(E(1050f + 7 * 250f + 250f));
        AddFreeCourse("SLALOM", "se_free_slalom", E(780f), cd, sl.ToArray());

        // 2) COAST RUN: bati kiyisi boyunca (uzun)
        Vector3 cs = E(520f) - side * 160f;
        Vector3 cdir = CoastGates[1] - cs; cdir.y = 0f;
        AddFreeCourse("COAST RUN", "se_free_coast", cs, cdir.normalized, new[] { CoastGates[1], CoastGates[2], CoastGates[3], CoastGates[2] + side * 300f, E(1300f) });

        // 3) SPEED TRIAL: acik denizde duz bir mil, genis kapilar
        Vector3 ts = E(2900f) + side * 350f;
        AddFreeCourse("SPEED TRIAL", "se_free_speed", ts, cd, new[] { ts + cd * 600f, ts + cd * 1200f, ts + cd * 1850f });
    }

    private void AddFreeCourse(string name, string key, Vector3 start, Vector3 dir, Vector3[] pts)
    {
        if (!Deep(start, 4f)) return;
        Gate g = MakeGate(start, dir, 45f);
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        mpb.SetColor("_Tint", new Color(0.35f, 0.9f, 0.45f, 1f));
        mpb.SetFloat("_Emission", 1.2f);
        g.R.SetPropertyBlock(mpb);
        _courses.Add(new FreeCourse { Name = name, Key = key, Pts = pts, Start = g });
    }

    private bool Crossed(Gate g, Vector3 pos)
    {
        float s0 = Vector3.Dot(_prevPos - g.C, g.N), s1 = Vector3.Dot(pos - g.C, g.N);
        return s0 < 0f && s1 >= 0f && Vector3.Distance(pos, g.C) < g.HalfW * 4f;
    }

    private static string CourseClock(float t) => Mathf.FloorToInt(t / 60f) + ":" + (t % 60f).ToString("00.0");

    private void FreeTick()
    {
        Vector3 pos = _boat.transform.position;
        if (_course < 0)
        {
            _phaseText = "Free cruise  •  " + Mathf.RoundToInt(_boat.SpeedKn) + " kn";
            FreeCourse near = null;
            float best = float.MaxValue;
            for (int i = 0; i < _courses.Count; i++)
            {
                FreeCourse c = _courses[i];
                if (Crossed(c.Start, pos)) { StartCourse(i); return; }
                float d = Vector3.Distance(pos, c.Start.C);
                if (d < best) { best = d; near = c; }
            }
            _markerTarget = near != null && best < 4000f ? near.Start.C + Vector3.up * 5f : (Vector3?)null;
            if (near != null) _markerLabel = near.Name + "  " + (best > 1000f ? (best / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(best) + " m");
            return;
        }
        _courseT += Time.deltaTime;
        if (_gateIdx >= _gates.Count) { FinishCourse(); return; }
        Gate g = _gates[_gateIdx];
        if (Crossed(g, pos))
        {
            float lat = Mathf.Abs(Vector3.Dot(pos - g.C, g.Side));
            g.Done = true;
            if (lat <= g.HalfW + 0.5f) { _audio.Beep(1100f, 0.08f); _hud.Toast("GATE " + (_gateIdx + 1) + " / " + _gates.Count, FlUiKit.Green, 1f); }
            else { _courseMiss++; _courseT += 5f; _audio.Beep(320f, 0.25f); _hud.Toast("MISSED GATE  +5 s", FlUiKit.Red, 1.4f); }
            _gateIdx++;
            RefreshGates();
            if (_gateIdx >= _gates.Count) { FinishCourse(); return; }
            g = _gates[_gateIdx];
        }
        float dist = Vector3.Distance(pos, g.C);
        if (dist > 3500f) { EndCourse(); _hud.Toast("COURSE ABANDONED", FlUiKit.Amber, 2f); return; }
        _markerTarget = g.C + Vector3.up * 5f;
        _markerLabel = dist > 1000f ? (dist / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(dist) + " m";
        _phaseText = _courses[_course].Name + "  " + CourseClock(_courseT) + "  •  BUOYS " + (_gateIdx + 1) + " / " + _gates.Count;
    }

    private void StartCourse(int i)
    {
        _course = i;
        _courseT = 0f;
        _courseMiss = 0;
        ClearCourseGates();
        FreeCourse c = _courses[i];
        AddRoute(c.Start.C, c.Pts);
        _gateIdx = 0;
        RefreshGates();
        for (int k = 0; k < _courses.Count; k++) if (_courses[k].Start.R != null) _courses[k].Start.R.gameObject.SetActive(false);
        float best = PlayerPrefs.GetFloat(c.Key, 0f);
        _hud.Big(c.Name, best > 0f ? "GO!  Best " + CourseClock(best) : "GO!", FlUiKit.Green, 2f);
        _audio.Beep(880f, 0.2f);
    }

    private void FinishCourse()
    {
        FreeCourse c = _courses[_course];
        float best = PlayerPrefs.GetFloat(c.Key, 0f);
        bool first = best <= 0f, nb = first || _courseT < best;
        if (nb) { PlayerPrefs.SetFloat(c.Key, _courseT); PlayerPrefs.Save(); }
        int coins = Economy.Arcade(first ? 40 : nb ? 15 : 5);
        Wallet.Add(coins, "sea");
        _hud.Big(nb ? "NEW BEST!" : "COURSE COMPLETE", CourseClock(_courseT) + (nb ? "" : "   Best " + CourseClock(best)) + "   +" + coins + " coins", FlUiKit.Green, 3.5f);
        _audio.Beep(1320f, 0.15f);
        EndCourse();
    }

    private void EndCourse()
    {
        _course = -1;
        ClearCourseGates();
        for (int k = 0; k < _courses.Count; k++) if (_courses[k].Start.R != null) _courses[k].Start.R.gameObject.SetActive(true);
    }

    private void ClearCourseGates()
    {
        for (int k = 0; k < _gates.Count; k++) if (_gates[k].R != null) Destroy(_gates[k].R.gameObject);
        _gates.Clear();
        _gateIdx = 0;
    }

    private void StartDocking()
    {
        _docking = true;
        if (_slipMark != null) _slipMark.gameObject.SetActive(true);
        _hud.Big("DOCK", "Park in the green slip, under 1 kn", FlUiKit.Green, 2.6f);
    }

    private void Dock(float dt)
    {
        SeHarbor.Slip s = _world.Harbor.Slips[_slip];
        Vector3 pos = _boat.transform.position;
        Vector3 local = Quaternion.Euler(0f, -s.Yaw, 0f) * (pos - s.Center);
        float ang = Mathf.Abs(Mathf.DeltaAngle(_boat.Yaw, s.Yaw));
        ang = Mathf.Min(ang, Mathf.Abs(Mathf.DeltaAngle(_boat.Yaw, s.Yaw + 180f)));     // kic uzerinden de olur
        bool inside = Mathf.Abs(local.x) < s.Width * 0.5f - _boat.Beam * (0.35f - 0.2f * _help) && Mathf.Abs(local.z) < s.Length * 0.5f + 1.5f + 1.5f * _help;
        float spd = _boat.Velocity.magnitude;
        float dist = Vector3.Distance(pos, s.Center);
        _markerTarget = s.Center + Vector3.up * 2f;
        _markerLabel = Mathf.RoundToInt(dist) + " m";
        if (inside && ang < 15f + 8f * _help && spd < 0.55f + 0.3f * _help)
        {
            _dockHold += dt;
            _phaseText = "HOLD STILL ...  " + Mathf.Max(0f, 2f - _dockHold).ToString("0.0");
            if (_dockHold >= 2f)
            {
                _dockAngle = ang;
                _dockOffset = Mathf.Abs(local.x);
                _boat.Throttle = 0f;
                Finish(true, "DOCKED");
            }
        }
        else
        {
            _dockHold = 0f;
            if (!inside) _phaseText = dist < 40f ? "Line up with the slip, slowly" : "Head for the green slip  •  " + Mathf.RoundToInt(dist) + " m";
            else if (ang >= 15f + 8f * _help) _phaseText = "Straighten up  (" + Mathf.RoundToInt(ang) + " deg)";
            else _phaseText = "Too fast, stop the boat  (" + (spd * SeBoat.Kn).ToString("0.0") + " kn)";
        }
    }

    // ------------------------------------------------------------------ carpismalar
    private void Hit(float speed, string what)
    {
        if (_over) return;
        float dmg = (speed < 1f ? 2f : speed * 7f) * (1f - 0.35f * _help);
        _hull -= dmg;
        _cam.Impulse(Mathf.Clamp(speed * 0.15f, 0.15f, 1.2f));
        if (_audio != null) _audio.Thud(Mathf.Clamp01(speed / 6f));
        if (speed > 1.2f) GameSettings.Vibrate();
        string name = what == "QUAY" ? "QUAY WALL" : what == "SHORE" ? "ROCKS" : what == "SAND" ? "SAND BANK" : what;
        _hud.Toast(speed > 1.2f ? "HIT " + name + "!  -" + Mathf.RoundToInt(dmg) + "%" : "BUMP", speed > 1.2f ? FlUiKit.Red : FlUiKit.Amber, 1.3f);
        if (_hull <= 0f) { _hull = 0f; Fail("BOAT WRECKED", "Too many hard hits. Slow down near quays, boats and rocks."); }
    }

    /// <summary>Kumsala oturma: yavassa yumusak (hasar yok), hizliysa Hit / Aground ayrica gelir.</summary>
    private void Beached(float speed)
    {
        if (_over) return;
        if (_audio != null) _audio.Thud(Mathf.Clamp(speed / 10f, 0.2f, 0.6f));
        if (speed > 1.5f) _cam.Impulse(Mathf.Clamp(speed * 0.06f, 0.1f, 0.5f));
        if (speed <= 9f) _hud.Toast("ON THE BEACH, REVERSE TO BACK OFF", FlUiKit.Amber, 1.8f);
    }

    private void Aground()
    {
        if (_over) return;
        _hull -= 25f * (1f - 0.35f * _help);
        if (_audio != null) _audio.Thud(0.85f);
        _hud.Big("AGROUND!", "Shallow water, watch the coast", FlUiKit.Red, 1.6f);
        if (_hull <= 0f) { _hull = 0f; Fail("RAN AGROUND", "Stay in deep (dark blue) water and inside the buoy channel."); }
    }

    // ------------------------------------------------------------------ kaldigi yerden devam
    private struct Snap { public float T, Yaw; public Vector3 Pos; }

    private readonly List<Snap> _safe = new List<Snap>();
    private int _combo, _hitsSeen;

    /// <summary>Saniyede bir guvenli konum saklanir: tekne harap olursa devam edilince buraya donulur.</summary>
    private void Remember()
    {
        SimRun.Tick(Time.deltaTime);
        if (_boat.Frozen || (_safe.Count > 0 && Time.time - _safe[_safe.Count - 1].T < 1f)) return;
        bool hit = _boat.Hits != _hitsSeen;
        _hitsSeen = _boat.Hits;
        if (hit || _boat.Beach > 0f || !Deep(_boat.transform.position, 2f)) return;
        _safe.Add(new Snap { T = Time.time, Yaw = _boat.Yaw, Pos = _boat.transform.position });
        if (_safe.Count > 15) _safe.RemoveAt(0);
    }

    private void Rewind()
    {
        Snap s = _safe[0];
        for (int i = _safe.Count - 1; i >= 0; i--)
            if (Time.time - _safe[i].T > 9f) { s = _safe[i]; break; }
        _boat.Place(s.Pos, s.Yaw);
        _in.Throttle = 0f;
        _hull = 60f;
        _prevPos = _boat.transform.position;
        _safe.Clear();
        _cam.Snap();
        _hud.Big("GO!", "", FlUiKit.Green, 1.2f);
    }

    /// <param name="fix">Kaldigi yerden devam edilirse yapilacak is. null: tekne onarilip guvenli yere alinir.</param>
    private void Fail(string title, string tip, System.Action fix = null, string gain = null)
    {
        if (_over) return;
        _over = true;
        _cam.Impulse(1.5f);
        // tekne harap oldu / karaya oturdu: patlama + su sutunu
        if (_boat != null && _hull <= 0f) SimBoom.Explode(transform, _boat.transform.position + Vector3.up * 1.2f, 1f, true);
        StartCoroutine(FailRoutine(title, tip, fix, gain));
    }

    private IEnumerator FailRoutine(string title, string tip, System.Action fix, string gain)
    {
        _hud.Big(title, "", FlUiKit.Red, 2.5f);
        float t = 0f;
        while (t < 2f) { t += Time.unscaledDeltaTime; yield return null; }
        bool wreck = fix == null;
        if ((!wreck || _safe.Count > 0) && SimRun.Continue(wreck, title + "!", gain ?? "BOAT REPAIRED", wreck ? "CARRY ON FROM JUST BEFORE THE CRASH" : "CARRY ON RIGHT WHERE YOU ARE",
            AdaptiveDifficulty.LevelFails(AdaptiveDifficulty.Sea, _index), () => { if (wreck) Rewind(); else fix(); _over = false; }, () => ShowResult(false, title, tip))) yield break;
        ShowResult(false, title, tip);
    }

    // ------------------------------------------------------------------ bitis / puan
    private void Finish(bool success, string title)
    {
        if (_over) return;
        _over = true;
        _markerTarget = null;
        StartCoroutine(FinishRoutine(success, title));
    }

    private IEnumerator FinishRoutine(bool success, string title)
    {
        Sfx.Celebrate();
        _audio.Horn(0.8f);
        _hud.Big("", "", FlUiKit.Green, 0.1f);
        bool first = PlayerPrefs.GetInt("se3d_stars_" + _m.Code, 0) <= 0;
        if (_index != FreeIndex)
            Praise.Finish(SimRun.Judge(_index, FreeIndex, first, AdaptiveDifficulty.LevelFails(AdaptiveDifficulty.Sea, _index), Score(out _), Special()));
        float t = 0f;
        while (t < 2f) { t += Time.unscaledDeltaTime; yield return null; }
        ShowResult(success, title, null);
    }

    /// <summary>Bu gorevin kendine ozgu basarisi (kutlama sozu).</summary>
    private WinFeat Special()
    {
        bool clean = _boat.Hits == 0;
        if (_m.Kind == Kind.Rescue) return SimRun.Feat(3, "HERO!", "EVERYONE IS SAFE");
        if (_m.Waves > 0.9f) return SimRun.Feat(3, "SEA WOLF!", "YOU BEAT THE STORM");
        if (_m.Kind == Kind.Dock && _dockAngle < 4f && _dockOffset < 1f) return SimRun.Feat(3, "MASTERFUL!", "PERFECT DOCKING");
        if (_time < _par * 0.8f && _par > 0f) return SimRun.Feat(3, "LIGHTNING FAST!", "WELL AHEAD OF TIME");
        if (clean && _gates.Count > 0 && _gatesMissed == 0) return SimRun.Feat(2, "FLAWLESS!", "EVERY GATE, NOT A SCRATCH");
        return clean ? SimRun.Feat(2, "SMOOTH SAILING!", "NOT A SINGLE SCRATCH") : default;
    }

    private static string Clock(float s) => Mathf.FloorToInt(s / 60f) + ":" + Mathf.FloorToInt(s % 60f).ToString("00");

    private int Score(out List<string> lines)
    {
        lines = new List<string>();
        float s = 0f, max = 0f;
        if (_gates.Count > 0)
        {
            s += _gatesHit / (float)_gates.Count * 40f; max += 40f;
            lines.Add("Buoy gates  " + _gatesHit + " / " + _gates.Count);
        }
        float hull = Mathf.Clamp01(_hull / 100f);
        s += hull * 25f; max += 25f;
        lines.Add("Hull  " + Mathf.RoundToInt(_hull) + "%" + (_boat.Hits > 0 ? "   (" + _boat.Hits + " hits)" : "   (no hits)"));
        float timeK = Mathf.Clamp01(_par / Mathf.Max(1f, _time));
        s += timeK * 20f; max += 20f;
        lines.Add("Time  " + Clock(_time) + "   (par " + Clock(_par) + ")");
        if (_speeding > 0.5f)
        {
            s -= Mathf.Min(15f, _speeding * 0.5f);
            lines.Add("Harbor speeding  " + Mathf.RoundToInt(_speeding) + " s");
        }
        if (_wakeHits > 0)
        {
            s -= Mathf.Min(20f, _wakeHits * 6f);
            lines.Add("Wake damage  " + _wakeHits);
        }
        if (_m.Kind == Kind.Dock)
        {
            float k = Mathf.Clamp01(1f - _dockAngle / 15f) * 0.5f + Mathf.Clamp01(1f - _dockOffset / 4f) * 0.5f;
            s += k * 15f; max += 15f;
            lines.Add("Docking  " + _dockAngle.ToString("0") + " deg,  " + _dockOffset.ToString("0.0") + " m off center");
        }
        CareerScore(lines, ref s, ref max);
        if (max <= 0f) return 1;
        return CareerKit.StarsFrom(Mathf.Clamp01(s / max));
    }

    private void ShowResult(bool success, string title, string tip)
    {
        if (_panel != null) Destroy(_panel.gameObject);
        Time.timeScale = success ? 1f : 0f;
        int stars = 0;
        List<string> lines = null;
        int coins = 0;
        bool first = false;
        GiftTrack.Result gift = default;
        if (success)
        {
            stars = Score(out lines);
            string key = "se3d_stars_" + _m.Code;
            int best = PlayerPrefs.GetInt(key, 0);
            first = best <= 0 && _index != FreeIndex;
            if (first) gift = GiftTrack.Advance();
            if (stars > best) { PlayerPrefs.SetInt(key, stars); PlayerPrefs.Save(); }
            coins = Economy.Arcade(10 + _gatesHit * 5) + Mathf.Max(0, stars - best) * 20;
            Wallet.Add(coins, "sea");
        }
        _in.SetVisible(false);
        CareerEnded();
        if (success) AdManager.LevelComplete(AdMode, _index, stars, coins);
        else AdManager.LevelFail(AdMode, _index, string.IsNullOrEmpty(title) ? "failed" : title);
        bool career = _index != FreeIndex;
        bool lifeLost = false;
        if (success) Lives.WinAttempt(); else lifeLost = Lives.FailAttempt();
        if (career) AdaptiveDifficulty.Record(AdaptiveDifficulty.Sea, _index, success);
        int fails = career ? AdaptiveDifficulty.LevelFails(AdaptiveDifficulty.Sea, _index) : 0;

        _panel = SimRun.Show(new SimRun.Result
        {
            Success = success, Index = _index, Free = FreeIndex, Stars = stars, Coins = coins, Lines = lines, First = first, Gift = gift,
            Fails = fails, LifeLost = lifeLost, Help = !success && career && AdaptiveDifficulty.Help(AdaptiveDifficulty.Sea, _index) > 0f,
            Reason = title, Tip = tip, NextTitle = success && _index + 1 < FreeIndex ? Missions[_index + 1].Title : null,
            Launch = Launch, Exit = ExitToMenu, Skip = career && _index + 1 < FreeIndex ? SkipMission : (System.Action)null
        });
    }

    private void SkipMission()
    {
        string key = "se3d_stars_" + Missions[_index].Code;
        if (PlayerPrefs.GetInt(key, 0) <= 0) { PlayerPrefs.SetInt(key, 1); PlayerPrefs.Save(); }
        Launch(_index + 1);
    }

    private string AdMode => _index == FreeIndex ? "sea_free" : AdaptiveDifficulty.Sea;

    // ------------------------------------------------------------------ duraklatma
    public void Pause()
    {
        if (_panel != null || _over) return;
        Time.timeScale = 0f;
        _panel = KitPanel.Create("SePause", 1000, "PAUSED", true, true, Resume);
        FlUiKit.FitScaler(_panel.GetComponent<CanvasScaler>());
        RectTransform v = _panel.NewView("Main");
        _panel.Y = KitPanel.TopPad + 4f;
        _panel.AddLabel(v, _m.Code + "  " + _m.Title + "  •  " + _boat.Spec.Name, 13f, 18f, new Color(1f, 1f, 1f, 0.8f));
        RectTransform opt = _panel.NewView("Options");
        PauseKit.AddButtons(_panel, v, Resume, () => SimRun.Leave(() => Launch(_index)), () => ShowView(v, opt), () => SimRun.Leave(ExitToMenu), () => SimRun.Leave(PauseKit.GoCareer));
        float mainH = _panel.Y + 12f;
        // ayarlar: bu moda ozel secenekler + genel oyun ayarlari
        _panel.Y = KitPanel.TopPad + 4f;
        _panel.AddButton(opt, "ui_btn_blue", "CAMERA: " + SeCamera.Name(_cam.Current), PauseKit.Width, 0f, () => { _cam.Next(); Resume(); }, null, 40f, 14f);
        _panel.AddButton(opt, "ui_btn_blue", "GAME SETTINGS", PauseKit.Width, 0f, () => SettingsPanel.Show(true), "ui_g_gear", 40f, 15f);
        _panel.AddLabel(opt, "Keys: A/D steer | W/S throttle | X stop\nC camera | H horn | Esc pause", 9f, 26f, new Color(1f, 1f, 1f, 0.6f));
        _panel.AddButton(opt, "ui_btn_green", "BACK", PauseKit.Width, 0f, () => ShowView(opt, v, mainH), null, 40f, 15f);
        _optH = _panel.Y + 12f;
        opt.gameObject.SetActive(false);
        _panel.SetHeight(mainH);
        _panel.Closed = () => { _panel = null; if (!_over) Time.timeScale = 1f; };
    }

    private float _optH;

    private void ShowView(RectTransform hide, RectTransform show, float height = -1f)
    {
        if (_panel == null) return;
        hide.gameObject.SetActive(false);
        show.gameObject.SetActive(true);
        _panel.SetHeight(height > 0f ? height : _optH);
    }

    public void Resume()
    {
        if (_panel != null && !_over)
        {
            KitPanel p = _panel;
            _panel = null;
            p.Close();
        }
        Time.timeScale = 1f;
    }

    public void ExitToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(MenuSceneName, LoadSceneMode.Single);
    }

    private void Restart(int mission)
    {
        Time.timeScale = 1f;
        _next = mission;
        if (_panel != null) Destroy(_panel.gameObject);
        GameObject root = gameObject;
        Instance = null;
        new GameObject("SeGame").AddComponent<SeGame>();
        Destroy(root);
    }
}
