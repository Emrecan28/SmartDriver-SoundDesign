using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// TAKSI modu: sehirde yolcu al, gidecegi yere birak, sure bitmeden en cok parayi kazan.
/// Kontrol tek parmak: basili tut = gaz, birak = fren, kaydir = serit degistir (en distaki seritte kavsaga yakin
/// kaydirmak donus sectirir). Rota yoldaki oklarla gosterilir ve taksi kavsakta kendisi doner.
/// Kurallar: kirmizida gecmek para ve memnuniyet goturur, carpmak sure goturur, yakin gecis bahsis kazandirir.
/// Arayuz ve paneller TaxiGame.Ui.cs icinde. Sehir: TaxiCity, trafik: TaxiTraffic, kayit: TaxiProgress.
/// </summary>
[DisallowMultipleComponent]
public sealed partial class TaxiGame : MonoBehaviour
{
    public static TaxiGame Instance { get; private set; }
    public const string Mode = "taxi";
    private const string SceneName = "TaxiGame", MenuSceneName = "Menuscenes";

    private enum State { Ready, Driving, Boarding, Leaving, Offer, Over }
    private State _state = State.Ready;

    private sealed class Fare
    {
        public TaxiCity.Spot From;
        public HumanFigure Who;
        public Transform Ring;
        public bool Vip;
        public float Walk;
    }

    private const int Hailers = 3;
    private const float StopRange = 7.5f, CarLen = 4.6f;

    private Camera _cam;
    private TaxiCity _city;
    private TaxiTraffic _traffic;
    private TaxiWalkers _walkers;
    private System.Random _rng;
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private readonly List<Fare> _waiting = new List<Fare>();
    private Mesh _ringMesh, _ringVipMesh;
    private Transform _destRing;
    private readonly List<Transform> _arrows = new List<Transform>(), _arrowsGo = new List<Transform>();

    // taksi
    private Transform _car, _body;
    private GameObject _brakeLamp;
    private EngineSynth _engine;
    private int _node, _dir, _turn, _manual = -1;
    private float _s, _u, _off, _lane, _speed, _travel, _lean, _yaw;
    private bool _inJunction, _gas, _wasGas, _ranRed;
    private Vector3 _pos, _fwd;
    private float _maxSpeed, _accel, _brake;

    // vardiya
    private float _time, _run, _ghost, _shakeT;
    private int _earned, _fares, _combo;
    private float _comboT;
    private bool _extended, _tickTock;
    private float _tickAt;

    // yolcu
    private Fare _target, _rider;
    private TaxiCity.Spot _to;
    private List<int> _route = new List<int>();
    private float _mood, _expect, _ride, _rideLen;
    private Vector3 _walkFrom, _walkTo;

    // giris
    private Vector2 _press;
    private bool _down, _ignore;

    // ------------------------------------------------------------------ yasam
    /// <summary>Menuden cagrilir: kendi sahnesinde acilir.</summary>
    public static void Launch()
    {
        if (!Supported()) return;
        CareerKit.LaunchInNewScene<TaxiGame>(SceneName);
    }

    /// <summary>Cihaz 3D gorunumu destekliyor mu (desteklemiyorsa mod kartinda gosterilmez).</summary>
    public static bool Supported() => Car3DSettings.Available;

    private void Awake()
    {
        Instance = this;
        _rng = new System.Random(System.Environment.TickCount);
        SetupCamera();
        _city = new TaxiCity(transform, 20261);
        _traffic = new TaxiTraffic(transform, _city, 77);
        _walkers = new TaxiWalkers(transform, 31);
        BuildArt();
        BuildCar();
        BuildHud();
        StartCoroutine(CareerKit.EnsureSceneServices(transform, _cam));
        ResetShift();
        ShowGarage();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_panel != null) Destroy(_panel.gameObject);
        Guide.Hide();
        if (_city != null) _city.Dispose();
        foreach (Mesh m in _meshes) if (m != null) Destroy(m);
        FlRender.Release();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && Running) Pause();
    }

    private bool Running => _state == State.Driving || _state == State.Boarding || _state == State.Leaving;

    private void SetupCamera()
    {
        GameObject cg = new GameObject("TaxiCamera");
        cg.transform.SetParent(transform, false);
        cg.tag = "MainCamera";
        _cam = cg.AddComponent<Camera>();
        _cam.nearClipPlane = 0.3f;
        _cam.farClipPlane = 700f;
        _cam.clearFlags = CameraClearFlags.SolidColor;
        FlRender.SetupCamera(_cam);
        UniversalAdditionalCameraData d = _cam.GetUniversalAdditionalCameraData();
        if (d != null) d.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null) { urp.shadowDistance = 80f; urp.shadowCascadeCount = 2; urp.cascade2Split = 0.25f; }

        FlEnv.Apply(FlEnv.TimeOfDay.Day);
        Shader.SetGlobalVector(FlEnv.StudioId, new Vector4(2f, 1f, 0f, 0f));
        FlRender.SetupScene(transform, FlEnv.TimeOfDay.Day);
        Vector3 sun = new Vector3(0.42f, 0.78f, -0.38f).normalized;
        Shader.SetGlobalVector("_FlSunDir", sun);
        Shader.SetGlobalVector("_FlFogParams", new Vector4(0.0032f, 0.002f, 60f, 0.85f));
        if (RenderSettings.sun != null)
        {
            RenderSettings.sun.transform.rotation = Quaternion.LookRotation(-sun);
            RenderSettings.sun.shadowBias = 0.1f;
            RenderSettings.sun.shadowNormalBias = 0.4f;
        }
        _cam.backgroundColor = FlEnv.SkyHorizon;
        FlMeshBuilder b = new FlMeshBuilder();
        b.Sphere(Vector3.zero, Vector3.one * 600f, 24, 12, new FlMat(255, 255, 255, 1f));
        Transform sky = Spawn("Sky", b, FlEnv.Sky, false, transform);
        sky.gameObject.AddComponent<SkyFollow>().Cam = () => _cam;
    }

    private Transform Spawn(string name, FlMeshBuilder b, Material m, bool cast, Transform parent)
    {
        Mesh mesh = b.ToMesh(name);
        _meshes.Add(mesh);
        return FlEnv.Spawn(name, parent, mesh, m, 0, cast).transform;
    }

    private void BuildArt()
    {
        _ringMesh = RingMesh(new Color32(255, 206, 40, 255));
        _ringVipMesh = RingMesh(new Color32(190, 110, 255, 255));
        _destRing = new GameObject("Destination").transform;
        _destRing.SetParent(transform, false);
        Mesh go = RingMesh(new Color32(70, 230, 120, 255));
        FlEnv.Spawn("Ring", _destRing, go, FlEnv.Lit, 0, false);
        _destRing.gameObject.SetActive(false);

        FlMeshBuilder y = new FlMeshBuilder(), g = new FlMeshBuilder();
        Chevron(y, new FlMat(255, 206, 40, 0.5f, 0f, 0f, FlMat.Emissive));
        Chevron(g, new FlMat(60, 220, 110, 0.5f, 0f, 0f, FlMat.Emissive));
        Mesh ym = y.ToMesh("ArrowPick"), gm = g.ToMesh("ArrowGo");
        _meshes.Add(ym); _meshes.Add(gm);
        for (int i = 0; i < 12; i++)
        {
            _arrows.Add(FlEnv.Spawn("Arrow", transform, ym, FlEnv.Overlay, 1, false).transform);
            _arrowsGo.Add(FlEnv.Spawn("ArrowGo", transform, gm, FlEnv.Overlay, 1, false).transform);
        }
    }

    private static void Chevron(FlMeshBuilder b, FlMat m)
    {
        const float w = 0.95f, l = 0.9f, t = 0.62f;
        b.Quad(new Vector3(-w, 0f, -l), new Vector3(-w, 0f, -l + t), new Vector3(0f, 0f, t), new Vector3(0f, 0f, 0f), m);
        b.Quad(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, t), new Vector3(w, 0f, -l + t), new Vector3(w, 0f, -l), m);
    }

    /// <summary>Yol kenarindaki durak alani: dikdortgen cerceve + havada asili ok.</summary>
    private Mesh RingMesh(Color32 c)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat m = new FlMat(c, 0.5f, 0f, 0f, FlMat.Emissive);
        const float w = 1.75f, l = StopRange, t = 0.28f, h = 0.03f;
        b.Box(new Vector3(-w, 0f, 0f), new Vector3(t, h, l * 2f), m);
        b.Box(new Vector3(w, 0f, 0f), new Vector3(t, h, l * 2f), m);
        b.Box(new Vector3(0f, 0f, -l), new Vector3(w * 2f, h, t), m);
        b.Box(new Vector3(0f, 0f, l), new Vector3(w * 2f, h, t), m);
        b.Cylinder(new Vector3(0f, 5.2f, 0f), new Vector3(0f, 6.6f, 0f), 0.03f, 0.85f, 16, m, true, true);
        Mesh mesh = b.ToMesh("StopZone");
        _meshes.Add(mesh);
        return mesh;
    }

    /// <summary>Oyuncunun araci: klasik taksi ya da garajdaki kendi arabasi (catida taksi tabelasi).</summary>
    private void BuildCar()
    {
        if (_car == null)
        {
            _car = new GameObject("Taxi").transform;
            _car.SetParent(transform, false);
        }
        if (_body != null) Destroy(_body.gameObject);
        if (_engine != null) Destroy(_engine.gameObject);
        _body = new GameObject("Body").transform;
        _body.SetParent(_car, false);

        bool own = TaxiProgress.OwnCar;
        string id = Garage.Selected != null ? Garage.Selected.Id : CarCatalog.DefaultId;
        FlModel m = own ? FlModel.Load("Car3D/Models/c_" + id, false) ?? FlModel.Load("Car3D/Models/t_taxi", false) : FlModel.Load("Car3D/Models/t_taxi", false);
        Bounds bb = new Bounds(new Vector3(0f, 0.75f, 0f), new Vector3(1.9f, 1.5f, CarLen));
        if (m != null)
        {
            TaxiTraffic.Fit(_body, m.Mesh, CarLen);
            float s = CarLen / Mathf.Max(0.1f, m.Mesh.bounds.size.z);
            bb = new Bounds(new Vector3(0f, m.Mesh.bounds.size.y * s * 0.5f, 0f), m.Mesh.bounds.size * s);
        }
        if (own)
        {
            FlMeshBuilder sign = new FlMeshBuilder();
            float top = bb.size.y;
            sign.Box(new Vector3(0f, top - 0.04f, -0.15f), new Vector3(0.62f, 0.07f, 0.24f), new FlMat(30, 32, 38, 0.6f));
            sign.Box(new Vector3(0f, top + 0.03f, -0.15f), new Vector3(0.54f, 0.17f, 0.18f), new FlMat(255, 200, 40, 0.4f, 0f, 0f, FlMat.Emissive));
            Spawn("TaxiSign", sign, FlEnv.Lit, true, _body);
        }
        FlMeshBuilder lamps = new FlMeshBuilder();
        FlMat red = new FlMat(255, 40, 30, 0.4f, 0f, 0f, FlMat.Emissive);
        foreach (float x in new[] { -0.27f, 0.27f })
            lamps.Box(new Vector3(bb.size.x * x, bb.size.y * 0.5f, -CarLen * 0.5f + 0.04f), new Vector3(0.3f, 0.11f, 0.1f), red);
        _brakeLamp = Spawn("Brake", lamps, FlEnv.Lit, false, _body).gameObject;
        _brakeLamp.SetActive(false);

        _engine = EngineSynth.Create(_car, own ? id : "rookie");
        ApplyUpgrades();
    }

    private void ApplyUpgrades()
    {
        _maxSpeed = 14.5f + TaxiProgress.Level(TaxiProgress.Upgrade.Engine) * 0.9f;
        _accel = 5.5f + TaxiProgress.Level(TaxiProgress.Upgrade.Engine) * 0.6f;
        _brake = 9.5f + TaxiProgress.Level(TaxiProgress.Upgrade.Brakes) * 1.3f;
    }

    // ------------------------------------------------------------------ vardiya
    private void ResetShift()
    {
        Time.timeScale = 1f;
        _node = 2 * TaxiCity.N + 2; _dir = 0; _s = TaxiCity.B + 18f; _u = 0f; _inJunction = false; _manual = -1;
        _off = _lane = TaxiCity.Outer; _speed = 0f; _travel = 0f; _gas = false; _down = false; _ranRed = false;
        _time = TaxiProgress.StartSeconds(TaxiProgress.Shift);
        _run = 0f; _earned = 0; _fares = 0; _combo = 0; _ghost = 0f; _extended = false; _rider = null; _target = null;
        _route.Clear();
        foreach (Fare f in _waiting) Remove(f);
        _waiting.Clear();
        _destRing.gameObject.SetActive(false);
        PoseCar();
        _yaw = _dir * 90f;
        _traffic.Scatter(_pos, _fwd);
        AddHailer(60f, 130f);        // ilk yolcu hemen ileride: oyun bekletmeden baslar
        while (_waiting.Count < Hailers) AddHailer(NearPick, FarPick);
        Retarget();
        RefreshHud(true);
    }

    private void StartShift(float bonus)
    {
        ClosePanel();
        _time += bonus;
        _state = State.Driving;
        ShowHud(true);
        AdManager.LevelStart(Mode, TaxiProgress.Shift);
        Sfx.Clip(Sfx.BeepGoClip, 0.5f);
        TaxiProgress.Runs++;
        Say("PICK UP A PASSENGER!", Gold, 2.2f);
        if (TaxiProgress.Runs <= 2) Teach();
    }

    private const float NearPick = 70f, FarPick = 240f;

    /// <summary>
    /// Surus mesafesi (kus ucusu degil, gercek rota) min..max arasinda olan bir durak secer; tam uyan cikmazsa araliga
    /// en yakin olani. Boylece yolun ters tarafindaki bir yolcu icin blok dolasmak gerekmez.
    /// </summary>
    private TaxiCity.Spot PickSpot(float min, float max, bool named, string not)
    {
        int n = _node, d = _inJunction ? _turn : _dir;
        float s = _inJunction ? TaxiCity.B : _s, bestMiss = float.MaxValue;
        TaxiCity.Spot best = default;
        for (int k = 0; k < 24 && bestMiss > 0f; k++)
        {
            TaxiCity.Spot c = _city.RandomSpot(_rng, _node, 0, 6, named, not);
            bool clash = false;
            foreach (Fare o in _waiting) if (o.From.Node == c.Node && o.From.Dir == c.Dir) clash = true;
            if (clash) continue;
            float len = Length(TaxiCity.Route(n, d, s, c), s, c), miss = len < min ? (min - len) * 3f : Mathf.Max(0f, len - max);
            if (miss < bestMiss) { bestMiss = miss; best = c; }
        }
        return best;
    }

    private void AddHailer(float min, float max)
    {
        TaxiCity.Spot spot = PickSpot(min, max, false, null);
        // VIP: ucuncu yolcudan sonra, her bes kisiden biri
        bool vip = _fares >= 2 && _rng.Next(5) == 0;
        HumanFigure.Look look = vip ? HumanFigure.Look.Business : (HumanFigure.Look)_rng.Next(HumanFigure.LookCount);
        if (look == HumanFigure.Look.Child) look = HumanFigure.Look.Tourist;      // cocuk tek basina taksiye binmez
        Fare f = new Fare { From = spot, Vip = vip, Who = HumanFigure.Create(transform, look, _rng.Next(1000)) };
        f.Who.Root.SetPositionAndRotation(Curb(spot), Quaternion.LookRotation(-TaxiCity.Right(spot.Dir)));
        f.Ring = new GameObject("PickUp").transform;
        f.Ring.SetParent(transform, false);
        FlEnv.Spawn("Ring", f.Ring, vip ? _ringVipMesh : _ringMesh, FlEnv.Lit, 0, false);
        PlaceRing(f.Ring, spot);
        _waiting.Add(f);
    }

    private static Vector3 Curb(TaxiCity.Spot s) => TaxiCity.OnEdge(s.Node, s.Dir, s.At, TaxiCity.SideWalk) + Vector3.up * 0.16f;

    private static void PlaceRing(Transform r, TaxiCity.Spot s) =>
        r.SetPositionAndRotation(TaxiCity.OnEdge(s.Node, s.Dir, s.At, TaxiCity.Outer) + Vector3.up * 0.02f, Quaternion.Euler(0f, s.Dir * 90f, 0f));

    private static void Remove(Fare f)
    {
        if (f.Who != null && f.Who.Root != null) Destroy(f.Who.Root.gameObject);
        if (f.Ring != null) Destroy(f.Ring.gameObject);
    }

    // ------------------------------------------------------------------ rota
    private TaxiCity.Spot Goal => _rider != null ? _to : _target != null ? _target.From : default;
    private bool HasGoal => _rider != null || _target != null;

    /// <summary>Bosken en yakin yolcuya, doluyken varisa yeni rota cizer.</summary>
    private void Retarget()
    {
        int n = _node, d = _inJunction ? _turn : _dir;
        float s = _inJunction ? TaxiCity.B : _s;
        if (_rider == null)
        {
            float best = float.MaxValue;
            _target = null;
            foreach (Fare f in _waiting)
            {
                List<int> r = TaxiCity.Route(n, d, s, f.From);
                float len = Length(r, s, f.From);
                if (len < best) { best = len; _target = f; _route = r; }
            }
        }
        else _route = TaxiCity.Route(n, d, s, _to);
    }

    private static float Length(List<int> r, float s, TaxiCity.Spot to)
    {
        if (r.Count == 0) return Mathf.Max(0f, to.At - s);
        return TaxiCity.S - s + (r.Count - 1) * TaxiCity.S + to.At;
    }

    private float GoalDistance => HasGoal ? Length(_route, _inJunction ? 0f : _s, Goal) : 0f;

    /// <summary>Siradaki kavsakta alinacak yon: once oyuncunun secimi, sonra rota, yoksa duz.</summary>
    private int PlannedTurn()
    {
        int next = TaxiCity.Next(_node, _dir);
        if (_manual >= 0 && TaxiCity.Next(next, _manual) >= 0) return _manual;
        if (_route.Count > 0 && TaxiCity.Next(next, _route[0]) >= 0 && _route[0] != ((_dir + 2) & 3)) return _route[0];
        if (TaxiCity.Next(next, _dir) >= 0) return _dir;
        int right = (_dir + 1) & 3;
        return TaxiCity.Next(next, right) >= 0 ? right : (_dir + 3) & 3;
    }

    private static float TurnLength(int d, int d2, float off)
    {
        if (d == d2) return TaxiCity.B * 2f;
        return (d2 == ((d + 1) & 3) ? TaxiCity.B - off : TaxiCity.B + off) * 1.62f;
    }

    /// <summary>Rota uzerinde ileride bir nokta (yoldaki oklar icin).</summary>
    private bool Ahead(float dist, out Vector3 p, out Vector3 f)
    {
        int n = _node, d = _dir, k = 0, t;
        float off = _off;
        if (_inJunction)
        {
            t = _turn;
            float left = TurnLength(d, t, off) * (1f - _u);
            if (dist < left)
            {
                TaxiCity.Junction(n, d, t, off, _u + dist / TurnLength(d, t, off), out p, out f);
                f.Normalize();
                return true;
            }
            dist -= left; d = t;
        }
        float s = _inJunction ? TaxiCity.B : _s;
        for (int guard = 0; guard < 8; guard++)
        {
            float left = TaxiCity.S - TaxiCity.B - s;
            if (dist < left || k >= _route.Count)
            {
                s += dist;
                p = TaxiCity.OnEdge(n, d, s, off); f = TaxiCity.Dir(d);
                return s < TaxiCity.S - TaxiCity.B && (k < _route.Count || s < Goal.At - StopRange);
            }
            dist -= left;
            t = _route[k++];
            n = TaxiCity.Next(n, d);
            if (n < 0) break;
            float len = TurnLength(d, t, off);
            if (dist < len)
            {
                TaxiCity.Junction(n, d, t, off, dist / len, out p, out f);
                f.Normalize();
                return true;
            }
            dist -= len; d = t; s = TaxiCity.B;
        }
        p = f = Vector3.forward;
        return false;
    }

    // ------------------------------------------------------------------ her kare
    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        bool paused = Time.timeScale == 0f;
        if (Running && !paused)
        {
            ReadInput();
            TickTime(dt);
            if (_state == State.Driving) Drive(dt);
            else if (Running) Walk(dt);
        }
        else _gas = false;

        if (!paused)
        {
            _city.Tick(dt);
            _traffic.Tick(dt, _pos, _fwd, HoldNode());
            _walkers.Tick(dt, _pos);
            if (_state == State.Driving) Contacts(dt);
            Waiting();
        }
        if (_engine != null)
        {
            float vol = !GameSettings.Sound || paused || _state == State.Over || _state == State.Offer ? 0f : _state == State.Ready ? 0.12f : 0.34f;
            _engine.Drive(dt, Mathf.Clamp01(_speed / 22f), _gas ? 0.85f : 0f, Running && _speed > 0.4f, !_gas, vol);
        }
        if (_brakeLamp != null) _brakeLamp.SetActive(Running && !_gas && _state == State.Driving || _state == State.Boarding || _state == State.Leaving);
        Arrows();
        TickHud(Time.unscaledDeltaTime);
    }

    /// <summary>Oyuncu sola donuyorsa karsidan gelenler bekler.</summary>
    private int HoldNode()
    {
        if (_inJunction) return _turn == ((_dir + 3) & 3) ? _node : -1;
        return TaxiCity.S - _s < 30f && PlannedTurn() == ((_dir + 3) & 3) && _city.LampFor(TaxiCity.Next(_node, _dir), _dir) == TaxiCity.Lamp.Green ? TaxiCity.Next(_node, _dir) : -1;
    }

    private void ReadInput()
    {
        bool press = false;
        Vector2 pos = Vector2.zero;
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
        {
            press = true; pos = Touchscreen.current.primaryTouch.position.ReadValue();
        }
        else if (Mouse.current != null && Mouse.current.leftButton.isPressed)
        {
            press = true; pos = Mouse.current.position.ReadValue();
        }
        if (press && !_down) { _press = pos; _ignore = OverButton(pos); }
        _down = press;
        bool gas = press && !_ignore;
        if (gas)
        {
            float th = Screen.width * 0.09f, dx = pos.x - _press.x, dy = pos.y - _press.y;
            if (Mathf.Abs(dx) > th && Mathf.Abs(dx) > Mathf.Abs(dy) * 1.2f) { Swipe(dx > 0f ? 1 : -1); _press = pos; }
            else if (Mathf.Abs(dy) > th) _press = pos;
        }
        Keyboard k = Keyboard.current;
        if (k != null)
        {
            if (k.upArrowKey.isPressed || k.wKey.isPressed) gas = true;
            if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) Swipe(-1);
            if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) Swipe(1);
            if (k.spaceKey.wasPressedThisFrame) Horn();
        }
        if (_state != State.Driving) gas = false;
        if (!gas && _wasGas && _speed > 9f) Sfx.Clip(Sfx.BrakeClip, 0.16f, Random.Range(0.95f, 1.05f));
        _gas = _wasGas = gas;
    }

    /// <summary>Kaydirma: serit degistirir; zaten o yandaki seritteyse siradaki kavsakta donus secer.</summary>
    public void Swipe(int dir)
    {
        if (_state != State.Driving) return;
        float want = dir > 0 ? TaxiCity.Outer : TaxiCity.Inner;
        if (!Mathf.Approximately(_lane, want))
        {
            if (_manual >= 0) { _manual = -1; return; }          // ters yone kaydirmak donusu iptal eder
            if (!SideClear(want)) { Sfx.Blocked(); Say("CAR BESIDE YOU!", Red, 0.9f); return; }
            _lane = want;
            Sfx.Whoosh();
            return;
        }
        if (_inJunction) return;
        int next = TaxiCity.Next(_node, _dir), side = (_dir + (dir > 0 ? 1 : 3)) & 3;
        if (TaxiCity.S - _s > 50f || TaxiCity.Next(next, side) < 0) return;
        _manual = side;
        Sfx.Chirp();
        Say(dir > 0 ? "TURNING RIGHT" : "TURNING LEFT", Color.white, 1f);
    }

    private bool SideClear(float want)
    {
        foreach (TaxiTraffic.Car c in _traffic.Cars)
        {
            Vector3 d = c.Pos - _pos;
            float along = Vector3.Dot(d, _fwd), side = d.x * _fwd.z - d.z * _fwd.x;
            if (Vector3.Dot(c.Fwd, _fwd) > 0.7f && Mathf.Abs(along) < (c.Len + CarLen) * 0.5f + 0.6f && Mathf.Abs(side - (want - _off)) < 1.6f) return false;
        }
        return true;
    }

    public void Horn()
    {
        if (_state != State.Driving) return;
        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayHorn();
        // ondeki yavas arac kornaya hizlanarak karsilik verir (kirmizida bekliyorsa beklemeye devam eder)
        foreach (TaxiTraffic.Car c in _traffic.Cars)
        {
            Vector3 d = c.Pos - _pos;
            float along = Vector3.Dot(d, _fwd);
            if (along < 2f || along > 20f || Mathf.Abs(d.x * _fwd.z - d.z * _fwd.x) > 1.8f || Vector3.Dot(c.Fwd, _fwd) < 0.7f || c.Speed < 1.5f) continue;
            c.Kick = 1.4f;
        }
    }

    private void Drive(float dt)
    {
        _run += dt;
        int turn = _inJunction ? _turn : PlannedTurn();
        float max = _maxSpeed;
        if (_inJunction && _turn != _dir) max = 8f;
        else if (!_inJunction && turn != _dir) max = Mathf.Min(max, Mathf.Sqrt(64f + 2f * 7f * Mathf.Max(0f, TaxiCity.S - TaxiCity.B - _s)));
        _speed = _gas ? Mathf.MoveTowards(_speed, max, (_speed > max ? 9f : _accel) * dt) : Mathf.MoveTowards(_speed, 0f, _brake * dt);

        // duraga yakinken gaz kesilirse taksi kendisi saga yanasir
        if (!_gas && NearGoal(30f) && _lane < TaxiCity.Outer - 0.1f && SideClear(TaxiCity.Outer)) _lane = TaxiCity.Outer;
        float before = _off;
        _off = Mathf.MoveTowards(_off, _lane, Mathf.Min(6.5f, 1f + _speed * 0.6f) * dt);
        _lean = Mathf.Lerp(_lean, (_off - before) / Mathf.Max(dt, 1e-4f), 1f - Mathf.Exp(-dt * 8f));

        Advance(_speed * dt);
        PoseCar();

        if (_rider != null)
        {
            _ride += dt;
            if (_ride > _expect) _mood = Mathf.Max(0f, _mood - 3.2f * Patience() * dt);
        }
        if (HasGoal && _route.Count == 0 && !_inJunction && _s > Goal.At + StopRange + 2f) Retarget();     // durak kacti: blogu dolas
        if (_speed < 0.7f && !_gas) TryStop();
    }

    private float Patience() => 1f - 0.13f * TaxiProgress.Level(TaxiProgress.Upgrade.Comfort);

    private bool NearGoal(float range) => HasGoal && _route.Count == 0 && !_inJunction && Goal.At - _s < range && Goal.At - _s > -StopRange;

    private void Advance(float dist)
    {
        _travel += dist;
        if (_inJunction)
        {
            TaxiCity.Junction(_node, _dir, _turn, _off, _u, out _, out Vector3 v);
            _u += dist / Mathf.Max(1f, v.magnitude);
            if (_u < 1f) return;
            _inJunction = false;
            _dir = _turn;
            _s = TaxiCity.B;
            return;
        }
        float was = _s;
        _s += dist;
        int next = TaxiCity.Next(_node, _dir);
        const float line = TaxiCity.StopLine + 1.6f;
        if (was < line && _s >= line && _city.LampFor(next, _dir) == TaxiCity.Lamp.Red) RedLight();
        if (_s < TaxiCity.S - TaxiCity.B) return;
        _turn = PlannedTurn();
        _node = next;
        _inJunction = true;
        _u = 0f;
        _manual = -1;
        if (_route.Count > 0 && _route[0] == _turn) _route.RemoveAt(0);
        else Retarget();
    }

    private void PoseCar()
    {
        if (_inJunction)
        {
            TaxiCity.Junction(_node, _dir, _turn, _off, _u, out _pos, out Vector3 v);
            _fwd = v.normalized;
        }
        else { _pos = TaxiCity.OnEdge(_node, _dir, _s, _off); _fwd = TaxiCity.Dir(_dir); }
        _car.SetPositionAndRotation(_pos, Quaternion.LookRotation(_fwd) * Quaternion.Euler(0f, Mathf.Clamp(_lean * 3f, -14f, 14f), 0f));
        _body.localRotation = Quaternion.Euler(_gas ? -0.8f : _speed > 2f ? 1.4f : 0f, 0f, Mathf.Clamp(_lean * 0.7f, -4f, 4f));
        _body.gameObject.SetActive(_ghost <= 0f || Mathf.Repeat(_ghost, 0.24f) < 0.16f);
    }

    // ------------------------------------------------------------------ olaylar
    private void RedLight()
    {
        int fine = Mathf.Min(_earned, 4);
        _earned -= fine;
        _mood = Mathf.Max(0f, _mood - 18f * Patience());
        _combo = 0;
        Say(fine > 0 ? "RED LIGHT!  -" + fine : "RED LIGHT!", Red, 1.6f);
        Flash(new Color(1f, 0.1f, 0.1f, 0.3f));
        Sfx.Siren();
        GameSettings.Vibrate();
    }

    /// <summary>Carpma ve yakin gecis.</summary>
    private void Contacts(float dt)
    {
        if (_ghost > 0f) _ghost -= dt;
        if (_comboT > 0f && (_comboT -= dt) <= 0f) _combo = 0;
        foreach (TaxiTraffic.Car c in _traffic.Cars)
        {
            Vector3 d = c.Pos - _pos;
            if (d.sqrMagnitude > 90f) continue;
            float along = Vector3.Dot(d, _fwd), side = Mathf.Abs(d.x * _fwd.z - d.z * _fwd.x), face = Vector3.Dot(c.Fwd, _fwd);
            bool cross = Mathf.Abs(face) < 0.6f;
            float hl = (CarLen + (cross ? 1.8f : c.Len)) * 0.5f - 0.35f, hw = (1.8f + (cross ? c.Len : 1.8f)) * 0.5f - 0.2f;
            if (_ghost <= 0f && Mathf.Abs(along) < hl && side < hw)
            {
                // arkadan yaslanan arac oyuncunun sucu degil: o yavaslar
                if (along < 0f && !cross && c.Speed > _speed) { c.Speed = 0f; continue; }
                Crash(c);
                return;
            }
            if (!c.Passed && face > 0.7f && along < 0f && along > -4f && side > 1.9f && side < 4.4f && _speed > 7f && _speed - c.Speed > 2.5f)
            {
                c.Passed = true;
                ClosePass();
            }
        }
    }

    private void ClosePass()
    {
        _combo = Mathf.Min(_combo + 1, 5);
        _comboT = 7f;
        _earned += _combo;
        if (_rider != null) _mood = Mathf.Min(100f, _mood + 3f);
        Sfx.Clip(Sfx.PassClip, 0.5f, Random.Range(0.9f, 1.1f));
        Say((_combo > 1 ? "CLOSE PASS x" + _combo : "CLOSE PASS") + "  +" + _combo, Blue, 1f);
    }

    private void Crash(TaxiTraffic.Car c)
    {
        TaxiTraffic.Bump(c);
        _speed *= 0.15f;
        _ghost = 1.8f;
        _combo = 0;
        _shakeT = 0.35f;
        _time = Mathf.Max(1f, _time - 4f);
        _mood = Mathf.Max(0f, _mood - 25f * Patience());
        Sfx.Clip(Sfx.CrashClip, 0.55f, Random.Range(0.95f, 1.05f));
        Flash(new Color(1f, 0.35f, 0.1f, 0.25f));
        Say("CRASH!  -4 SEC", Red, 1.4f);
        GameSettings.Vibrate();
    }

    private void TryStop()
    {
        if (_inJunction || _off < TaxiCity.Outer - 0.9f) return;
        if (_rider != null)
        {
            if (_node == _to.Node && _dir == _to.Dir && Mathf.Abs(_s - _to.At) < StopRange) DropOff();
            return;
        }
        foreach (Fare f in _waiting)
        {
            if (f.From.Node != _node || f.From.Dir != _dir || Mathf.Abs(_s - f.From.At) >= StopRange) continue;
            _target = f;
            _speed = 0f;
            _state = State.Boarding;
            _walkFrom = f.Who.Root.position;
            _walkTo = Door();
            f.Walk = 0f;
            Destroy(f.Ring.gameObject);
            f.Ring = null;
            return;
        }
    }

    private Vector3 Door() => _pos + TaxiCity.Right(_dir) * 1.15f - _fwd * 0.4f;

    private void DropOff()
    {
        _speed = 0f;
        _state = State.Leaving;
        _walkFrom = Door();
        _walkTo = TaxiCity.OnEdge(_node, _dir, _s - 0.4f, TaxiCity.SideWalk + 1.5f) + Vector3.up * 0.16f;
        _rider.Walk = 0f;
        _rider.Who.Root.gameObject.SetActive(true);
        _destRing.gameObject.SetActive(false);
        DoorSound();

        float bonus = Mathf.Clamp01((_mood - 35f) / 65f);
        int fare = Mathf.RoundToInt((3f + _rideLen / 45f) * (_rider.Vip ? 2f : 1f) * TaxiProgress.FareBonus());
        int tip = Mathf.RoundToInt(fare * 0.6f * bonus);
        float secs = Mathf.Round(5f + _rideLen / 15f);
        _earned += fare + tip;
        _fares++;
        _time += secs;
        Sfx.Clip(Sfx.CoinClip, 0.5f);
        Sfx.Celebrate();
        string line = "+" + (fare + tip) + " COINS   +" + secs.ToString("0") + " SEC";
        Say(tip > 0 ? line + "\n<size=70%>TIP +" + tip + "</size>" : line, Green, 2.2f);
        RefreshHud(true);
        if (_earned >= TaxiProgress.Goal(TaxiProgress.Shift) && _earned - fare - tip < TaxiProgress.Goal(TaxiProgress.Shift)) GoalReached();
    }

    private void Walk(float dt)
    {
        Fare f = _state == State.Boarding ? _target : _rider;
        float len = Vector3.Distance(_walkFrom, _walkTo);
        f.Walk += 3.1f * dt;
        float u = Mathf.Clamp01(f.Walk / Mathf.Max(0.1f, len));
        Vector3 d = _walkTo - _walkFrom;
        d.y = 0f;
        f.Who.Root.SetPositionAndRotation(Vector3.Lerp(_walkFrom, _walkTo, u), Quaternion.LookRotation(d));
        f.Who.Walk(f.Walk);
        if (u < 1f) return;
        if (_state == State.Boarding) Boarded(f); else Left(f);
        _state = State.Driving;
    }

    private void Boarded(Fare f)
    {
        f.Who.Root.gameObject.SetActive(false);
        _waiting.Remove(f);
        _rider = f;
        _target = null;
        DoorSound();
        _to = PickSpot(110f, _fares < 1 ? 200f : Mathf.Min(420f, 260f + _fares * 25f), true, _city.PlaceAt(_node, _dir));
        Retarget();
        PlaceRing(_destRing, _to);
        _destRing.gameObject.SetActive(true);
        _rideLen = GoalDistance;
        _expect = (_rideLen / 8.5f + 9f) * (f.Vip ? 0.85f : 1f);
        _ride = 0f;
        _mood = 100f;
        _time += 3f;
        Say(f.Vip ? "VIP PASSENGER!  x2 FARE" : "LET'S GO!", f.Vip ? Purple : Gold, 1.6f);
        AddHailer(NearPick, FarPick);
        RefreshHud(true);
    }

    private void Left(Fare f)
    {
        _rider = null;
        _leavers.Add(new Leaver { Fig = f, Until = Time.time + 5f });
        while (_waiting.Count < Hailers) AddHailer(NearPick, FarPick);
        Retarget();
        RefreshHud(true);
    }

    private struct Leaver { public Fare Fig; public float Until; }
    private readonly List<Leaver> _leavers = new List<Leaver>();

    /// <summary>Bekleyen yolcular el sallar; cok uzakta kalan bir yolcunun yerine yakinda yenisi cikar.</summary>
    private void Waiting()
    {
        float t = Time.time;
        for (int i = _waiting.Count - 1; i >= 0; i--)
        {
            Fare f = _waiting[i];
            if (_state == State.Boarding && f == _target) continue;
            float d = (f.Who.Root.position - _pos).magnitude;
            if (d < 60f) f.Who.Hail(t);
            if (d > 240f)
            {
                Remove(f);
                _waiting.RemoveAt(i);
                AddHailer(NearPick, FarPick);
                if (_rider == null) Retarget();
            }
        }
        for (int i = _leavers.Count - 1; i >= 0; i--)
        {
            if (t < _leavers[i].Until) { _leavers[i].Fig.Who.Stand(t); continue; }
            Remove(_leavers[i].Fig);
            _leavers.RemoveAt(i);
        }
    }

    private void TickTime(float dt)
    {
        _time -= dt;
        if (_time < 10f && Time.time > _tickAt)
        {
            _tickAt = Time.time + (_time < 4f ? 0.5f : 1f);
            _tickTock = !_tickTock;
            Sfx.ClockTick(_tickTock, 0.5f);
        }
        if (_time > 0f) return;
        _time = 0f;
        if (_state == State.Driving) EndShift();      // yolcu inip binerken sure biterse once o tamamlanir (son saniye teslimi sayilir)
    }

    private static void DoorSound() => Sfx.PlatformLock();

    // ------------------------------------------------------------------ yoldaki oklar ve kamera
    private void Arrows()
    {
        const float gap = 5.5f;
        bool on = Running && HasGoal;
        List<Transform> use = _rider != null ? _arrowsGo : _arrows, hide = _rider != null ? _arrows : _arrowsGo;
        float first = 6f + gap - Mathf.Repeat(_travel, gap);
        for (int i = 0; i < use.Count; i++)
        {
            Vector3 p = Vector3.zero, f = Vector3.forward;
            bool show = on && Ahead(first + i * gap, out p, out f);
            if (use[i].gameObject.activeSelf != show) use[i].gameObject.SetActive(show);
            if (hide[i].gameObject.activeSelf) hide[i].gameObject.SetActive(false);
            if (show) use[i].SetPositionAndRotation(p + Vector3.up * 0.03f, Quaternion.LookRotation(f));
        }
    }

    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float aspect = Screen.width / Mathf.Max(1f, (float)Screen.height);
        float portrait = Mathf.Clamp01((1f - aspect) / 0.55f);
        _cam.fieldOfView = Mathf.Lerp(56f, 68f, portrait) + _speed * 0.25f;
        if (_state == State.Ready)
        {
            // taksinin onunde yavas donen vitrin gorunumu
            float a = (_yaw + 150f + Mathf.Sin(Time.unscaledTime * 0.25f) * 22f) * Mathf.Deg2Rad;
            Vector3 eye = _pos + new Vector3(Mathf.Sin(a) * 9f, 2.6f, Mathf.Cos(a) * 9f);
            // panel ekranin ortasini kaplar: araba panelin ustunde kalan bosluga gelsin diye kamera asagi egilir
            _cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(_pos + Vector3.up * 0.7f - eye) * Quaternion.Euler(26f, 0f, 0f));
            return;
        }
        float want = Mathf.Atan2(_fwd.x, _fwd.z) * Mathf.Rad2Deg;
        _yaw = Mathf.LerpAngle(_yaw, want, 1f - Mathf.Exp(-dt * 3.4f));
        Quaternion q = Quaternion.Euler(0f, _yaw, 0f);
        float back = Mathf.Lerp(9.5f, 12f, portrait), h = Mathf.Lerp(5f, 8.2f, portrait);
        Vector3 at = _pos;
        Vector3 pos = at + q * new Vector3(-1.2f, h, -back);
        Vector3 look = at + q * new Vector3(-0.8f, 0f, Mathf.Lerp(9f, 11f, portrait));
        if (_shakeT > 0f)
        {
            _shakeT -= dt;
            pos += new Vector3(Mathf.PerlinNoise(Time.time * 40f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 40f) - 0.5f, 0f) * _shakeT * 2.2f;
        }
        _cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
    }

    public void ExitToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(MenuSceneName, LoadSceneMode.Single);
    }
}
