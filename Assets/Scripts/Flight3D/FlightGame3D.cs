using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// SKY CAREER 3D - ucus modu (Faz 1: 3D cekirdek + Pilot Akademisi ilk dersleri).
/// Sahne dosyasi kullanmaz: kendi sahnesini kodla kurar (kamera, ada, havalimani, ucak, arayuz, ses).
/// Gelistirici paneli (DEV > 3D FLIGHT) uzerinden acilir; mevcut 2D pilot kariyerine dokunmaz.
/// </summary>
public sealed partial class FlightGame3D : MonoBehaviour
{
    public static FlightGame3D Instance { get; private set; }
    private const string SceneName = "Flight3D";
    private const string MenuSceneName = "Menuscenes";
    private const string AssistKey = "fl3d_assist";

    // ------------------------------------------------------------------ gorevler
    public enum Kind { Free, Takeoff, Landing, Circuit, Taxi, Bus, Supersonic, Airdrop, Dogfight, Deadstick, Intercept }

    public sealed class Mission
    {
        public string Code, Title, Brief, Tag;
        public string Plane;               // gorev ucagi (bos = garajdaki secim)
        public Kind Kind;
        public FlEnv.TimeOfDay Time = FlEnv.TimeOfDay.Day;
        public Vector3 Wind;
        public float Turbulence = 0.12f;
        public int Runway;                 // 0 = pist 36 (kuzeye), 1 = pist 18 (guneye)
    }

    public static readonly Mission[] Missions =
    {
        new Mission { Code = "P01", Title = "FIRST TAKEOFF", Kind = Kind.Takeoff, Tag = "DAY",
            Brief = "Your first day in the left seat. Throttle up, rotate when you hear the call, gear up and thread the rings." },
        new Mission { Code = "P02", Title = "PUSHBACK & TAXI", Kind = Kind.Taxi, Tag = "GROUND",
            Brief = "The tug pushes you off the gate. Follow the yellow arrows to runway 36, stop at the red one and wait for the tower." },
        new Mission { Code = "P03", Title = "PASSENGER BUS", Kind = Kind.Bus, Tag = "BUS",
            Brief = "Your flight is boarding at a remote stand. Fill the bus at the terminal and get everyone to the stairs. Mind the engines." },
        new Mission { Code = "P04", Title = "FINAL APPROACH", Kind = Kind.Landing, Tag = "DAY",
            Brief = "Ten miles out, runway 36 dead ahead. Ride the rings down the 3\u00b0 slope, flare and stop on the centerline." },
        new Mission { Code = "P05", Title = "ISLAND CIRCUIT", Kind = Kind.Circuit, Tag = "DAY",
            Brief = "One lap of the island. Take off, fly downwind past the cliffs, turn in and land back on 36." },
        new Mission { Code = "P06", Title = "SOUND BARRIER", Kind = Kind.Supersonic, Plane = "p_falcon", Tag = "JET",
            Brief = "Clean jet, empty sky, ten thousand feet. Full burner and push through Mach 1. The gold gates only count when you're supersonic." },
        new Mission { Code = "P07", Title = "CARGO AIRDROP", Kind = Kind.Airdrop, Plane = "p_atlas", Tag = "CARGO",
            Brief = "Three drop zones west of the runway. Low, slow, ramp open. Let the pallet go a little before the target." },
        new Mission { Code = "P08", Title = "SUNSET CROSSWIND", Kind = Kind.Landing, Time = FlEnv.TimeOfDay.Golden, Tag = "SUNSET",
            Wind = new Vector3(-5.5f, 0f, -2f), Turbulence = 0.35f,
            Brief = "Wind from the right and the sun in your eyes. Point the nose into the wind on final and straighten up just before touchdown." },
        new Mission { Code = "P09", Title = "DOGFIGHT TRAINING", Kind = Kind.Dogfight, Plane = "p_falcon", Tag = "JET",
            Brief = "Five orange drones over the bay. Get behind one, put it on the green cross and squeeze the trigger." },
        new Mission { Code = "P10", Title = "DUSK ARRIVAL RWY 18", Kind = Kind.Landing, Time = FlEnv.TimeOfDay.Dusk, Runway = 1, Tag = "DUSK",
            Wind = new Vector3(0f, 0f, 3.5f), Turbulence = 0.2f,
            Brief = "Coming in from the north as the runway lights come on. Runway 18 tonight, so everything is the other way round." },
        new Mission { Code = "P11", Title = "DEADSTICK LANDING", Kind = Kind.Deadstick, Tag = "EMERGENCY",
            Brief = "Both engines just went quiet. You have height and speed and nothing else. Make the runway." },
        new Mission { Code = "P12", Title = "INTERCEPT", Kind = Kind.Intercept, Plane = "p_stealth", Time = FlEnv.TimeOfDay.Golden, Tag = "JET",
            Brief = "Three unknown jets inbound from the north. Lock on and fire. If the warning goes off: flares first, questions later." },
        new Mission { Code = "P13", Title = "STORM CIRCUIT", Kind = Kind.Circuit, Time = FlEnv.TimeOfDay.Dusk, Tag = "STORM",
            Wind = new Vector3(4f, 0f, -4.5f), Turbulence = 0.62f,
            Brief = "Gusts up to thirty knots and the light is going. Small inputs on the stick, fly the circuit and land on 36." },
        new Mission { Code = "FREE", Title = "FREE FLIGHT", Kind = Kind.Free, Tag = "FREE",
            Brief = "No rules. Explore the island." },
    };

    private static int _next;

    public static int FreeIndex => Missions.Length - 1;

    /// <summary>Ana menu FLY: serbest ucus (garajdaki ucak).</summary>
    public static void LaunchFree() => Launch(FreeIndex);

    /// <summary>Siradaki acik kariyer gorevi.</summary>
    public static void LaunchNext() => Launch(NextIndex());

    public static int NextIndex()
    {
        for (int i = 0; i < FreeIndex; i++)
            if (PlayerPrefs.GetInt("fl3d_stars_" + Missions[i].Code, 0) <= 0) return i;
        return FreeIndex - 1;
    }

    public static int CompletedCount()
    {
        int n = 0;
        for (int i = 0; i < FreeIndex; i++) if (PlayerPrefs.GetInt("fl3d_stars_" + Missions[i].Code, 0) > 0) n++;
        return n;
    }

    public static void UnlockAll()
    {
        for (int i = 0; i < FreeIndex; i++)
            if (PlayerPrefs.GetInt("fl3d_stars_" + Missions[i].Code, 0) <= 0) PlayerPrefs.SetInt("fl3d_stars_" + Missions[i].Code, 1);
        PlayerPrefs.Save();
    }

    public static void ResetProgress()
    {
        foreach (Mission m in Missions) PlayerPrefs.DeleteKey("fl3d_stars_" + m.Code);
        foreach (string old in new[] { "A1", "A2", "A3", "A4", "A5", "A6" }) PlayerPrefs.DeleteKey("fl3d_stars_" + old);
        PlayerPrefs.Save();
    }

    public static void Launch(int mission)
    {
        _next = Mathf.Clamp(mission, 0, Missions.Length - 1);
        if (Instance != null) { Instance.Restart(_next); return; }
        CareerKit.LaunchInNewScene<FlightGame3D>(SceneName);
    }

    /// <summary>Ana menu FLY: gorev panosu (sirayla acilir; serbest mod hep acik).</summary>
    public static void ShowBoard()
    {
        List<CareerBoard.Entry> list = new List<CareerBoard.Entry>();
        int unlocked = 1;
        for (int i = 0; i < Missions.Length; i++)
        {
            if (PlayerPrefs.GetInt("fl3d_stars_" + Missions[i].Code, 0) > 0) unlocked = i + 2;
            else break;
        }
        for (int i = 0; i < Missions.Length; i++)
        {
            Mission m = Missions[i];
            bool free = m.Kind == Kind.Free;
            string tag = m.Tag ?? "DAY";
            Color tc = TagColor(tag);
            list.Add(new CareerBoard.Entry { Code = m.Code, Title = m.Title, Tag = tag, TagColor = tc, Stars = PlayerPrefs.GetInt("fl3d_stars_" + m.Code, 0), Locked = !free && i >= unlocked });
        }
        CareerBoard board = null;
        board = CareerBoard.Show("SKY CAREER", "AIRPORT & AIR FORCE  -  " + CompletedCount() + " / " + FreeIndex + " MISSIONS", new Color32(80, 170, 255, 255), list, Mathf.Clamp(unlocked - 1, 0, Missions.Length - 1),
            idx => { if (board != null) board.Close(); Launch(idx); },
            () => { if (board != null) board.Close(); if (Instance != null) Instance.ExitToMenu(); });
    }

    private static Color TagColor(string tag)
    {
        switch (tag)
        {
            case "FREE": return new Color32(255, 214, 90, 255);
            case "JET": return new Color32(255, 90, 80, 255);
            case "CARGO": return new Color32(190, 170, 110, 255);
            case "BUS":
            case "GROUND": return new Color32(120, 230, 140, 255);
            case "EMERGENCY":
            case "STORM": return new Color32(255, 120, 200, 255);
            case "SUNSET":
            case "DUSK": return new Color32(255, 150, 90, 255);
            default: return new Color32(110, 200, 255, 255);
        }
    }

    /// <summary>Android geri tusu.</summary>
    public void HandleBack()
    {
        if (_over) { ExitToMenu(); return; }
        if (_panel != null) Resume(); else Pause();
    }

    public static FlAssist SavedAssist
    {
        get => (FlAssist)Mathf.Clamp(PlayerPrefs.GetInt(AssistKey, 0), 0, 2);
        set { PlayerPrefs.SetInt(AssistKey, (int)value); PlayerPrefs.Save(); }
    }

    // ------------------------------------------------------------------ durum
    private Mission _m;
    private int _index;
    private float _help;                // AdaptiveDifficulty: bu gorevde takildiysa 0..1 ek tolerans
    private FlCamera _cam;
    private FlWorld _world;
    private FlAircraft _plane;
    private FlInput _in;
    private FlHud _hud;
    private FlAudio _audio;
    private FlFx _fx;
    private KitPanel _panel;
    private bool _over, _ready;

    private readonly List<Gate> _gates = new List<Gate>();
    private int _gateIdx;
    private int _gatesHit, _gatesMissed;
    private Vector3 _prevPos;
    private string _phaseText = "";
    private Vector3? _markerTarget;
    private string _markerLabel = "";

    // inis olcumleri
    private bool _touched;
    private float _tdFpm, _tdCenter, _tdDist;
    private bool _tdOnRunway;
    private bool _tailStrike;
    private int _bounces;
    private float _lastCallout = 99999f;
    private bool _v1Called, _vrCalled;
    private float _maxG = 1f;

    private sealed class Gate
    {
        public Vector3 Pos, Normal;
        public float Radius;
        public MeshRenderer R;
        public bool Done;
    }

    // ------------------------------------------------------------------ yasam dongusu
    private void Awake()
    {
        Instance = this;
        _index = _next;
        _m = Missions[_index];
        _help = _index == FreeIndex ? 0f : AdaptiveDifficulty.Help(AdaptiveDifficulty.Flight, _index);
        Time.timeScale = 1f;
        _cam = FlCamera.Create(transform);
        FlRender.SetupCamera(_cam.Cam);
        _hud = FlHud.Create(transform, _cam.Cam);
        _hud.SetFade(1f);
        _hud.Big(_m.Title, "LOADING...", Color.white, 30f);
        StartCoroutine(CareerKit.EnsureSceneServices(transform, _cam.Cam));
        StartCoroutine(Boot());
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_panel != null) Destroy(_panel.gameObject);
        FlEnv.ReleaseMaterials();
        FlRender.Release();
    }

    private IEnumerator Boot()
    {
        yield return null;
        yield return null;
        FlEnv.Apply(_m.Time);
        FlRender.SetupScene(transform, _m.Time);
        _cam.Cam.backgroundColor = FlEnv.SkyHorizon;
        _world = FlWorld.Build(transform, _cam.Cam);
        yield return null;

        string planeId = !string.IsNullOrEmpty(_m.Plane) ? _m.Plane : Garage.SelectedIdFor(GameWorld.Plane);
        if (string.IsNullOrEmpty(planeId)) planeId = "p_rookie";
        if ((_m.Kind == Kind.Bus || _m.Kind == Kind.Taxi || _m.Kind == Kind.Deadstick) && (planeId == "p_falcon" || planeId == "p_stealth" || planeId == "p_acro")) planeId = "p_rookie";
        _plane = FlAircraft.Create(transform, _world, planeId);
        _plane.Assist = SavedAssist;
        _plane.Wind = _m.Wind;
        _plane.Turbulence = _m.Turbulence;
        _plane.OnTouchdown += Touchdown;
        _plane.OnCrash += Crashed;
        _plane.OnTailStrike += () => { _tailStrike = true; _hud.Toast("TAIL STRIKE!", FlUiKit.Red); _cam.Impulse(0.5f); };
        _plane.OnLiftoff += Liftoff;
        _world.Airport.SetWind(_m.Wind);

        _in = FlInput.Create(transform);
        _in.FlapsUp += () => SetFlaps(_plane.Flaps - 1);
        _in.FlapsDown += () => SetFlaps(_plane.Flaps + 1);
        _in.GearToggle += ToggleGear;
        _in.CameraNext += () => { FlCamera.Mode md = _cam.Next(); _hud.Toast(FlCamera.Name(md), Color.white, 1.2f); };
        _in.PauseRequest += () => { if (_panel == null && !_over) Pause(); else if (_panel != null && !_over) Resume(); };

        _fx = FlFx.Create(transform);
        _audio = FlAudio.Create(transform);
        _audio.Plane = _plane;
        _audio.Cam = _cam;
        _audio.SetPlane(planeId);

        _cam.Target = _plane;
        _cam.In = _in;
        _in.Bind(_plane, _cam.Cam);
        CareerBoot();

        SetupMission();
        _cam.SetMode(FlCamera.Mode.Chase);
        _cam.Snap();
        _prevPos = _plane.transform.position;
        _ready = true;

        float t = 0f;
        while (t < 0.8f)
        {
            t += Time.unscaledDeltaTime;
            _hud.SetFade(1f - t / 0.8f);
            yield return null;
        }
        _hud.SetFade(0f);
        _hud.Big(_m.Code + "  " + _m.Title, _m.Brief, Color.white, 4f);
        CareerStarted();
        AdManager.LevelStart(AdMode, _index);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && _ready && !_over && _panel == null) Pause();
    }

    // ------------------------------------------------------------------ gorev kurulumu
    private void SetupMission()
    {
        if (SetupCareer()) { _gateIdx = 0; RefreshGates(); return; }
        Vector3 th = FlAirport.Threshold(0);
        switch (_m.Kind)
        {
            case Kind.Landing:
            {
                float d = 7200f;
                int rwy = _m.Runway;
                Vector3 dir = FlAirport.RunwayDir(rwy);
                float hdg = rwy == 0 ? 0f : 180f;
                Vector3 aim = FlAirport.AimPoint(rwy);
                float alt = d * Mathf.Tan(FlAirport.GlideDeg * Mathf.Deg2Rad);
                Vector3 p = aim - dir * d + Vector3.up * (alt + _plane.RestHeight);
                p.x += _m.Wind.x != 0f ? -120f : 0f;
                _plane.Flaps = 3; _plane.FlapPos = 0.75f;
                _plane.GearDown = true;
                _plane.Place(p, hdg, 150f / FlAircraft.Kt, false);
                _plane.transform.rotation = Quaternion.Euler(-1.5f, hdg, 0f);
                _plane.Velocity = Quaternion.Euler(FlAirport.GlideDeg, hdg, 0f) * Vector3.forward * (150f / FlAircraft.Kt) + _m.Wind;
                _plane.Ctl.Throttle = 0.42f;
                _plane.N1 = 0.2f + 0.8f * 0.42f;
                _in.Throttle = 0.42f;
                foreach (float gd in new[] { 6000f, 4600f, 3300f, 2100f, 1100f })
                    AddGate(aim - dir * gd + Vector3.up * (gd * Mathf.Tan(FlAirport.GlideDeg * Mathf.Deg2Rad) + 8f), dir, 70f);
                _phaseText = "Follow the rings - PAPI 2 white 2 red = on path";
                break;
            }
            default:
            {
                Vector3 p = th + Vector3.forward * 45f + Vector3.up * _plane.RestHeight;
                _plane.Flaps = 1; _plane.FlapPos = 0.25f;
                _plane.GearDown = true;
                _plane.Place(p, 0f, 0f, true);
                _plane.Ctl.Throttle = 0f;
                _in.Throttle = 0f;
                if (_m.Kind == Kind.Takeoff)
                {
                    AddGate(new Vector3(0f, 380f, 2800f), Vector3.forward, 90f);
                    AddGate(new Vector3(-300f, 610f, 4900f), new Vector3(-0.15f, 0f, 1f), 90f);
                    AddGate(new Vector3(-1400f, 760f, 6700f), new Vector3(-0.7f, 0f, 0.7f), 95f);
                }
                else if (_m.Kind == Kind.Circuit)
                {
                    // sol trafik paterni (1500 ft): kalkis -> crosswind -> downwind -> base -> final (donus yaricapi ~1500 m)
                    AddGate(new Vector3(0f, 350f, 2700f), Vector3.forward, 95f);
                    AddGate(new Vector3(-1500f, 457f, 4800f), Vector3.left, 105f);
                    AddGate(new Vector3(-3000f, 457f, 3300f), Vector3.back, 105f);
                    AddGate(new Vector3(-3000f, 457f, -2600f), Vector3.back, 105f);
                    AddGate(new Vector3(-1500f, 360f, -6950f), Vector3.right, 105f);
                    Vector3 aim = FlAirport.AimPoint(0);
                    foreach (float gd in new[] { 4300f, 3200f, 2100f, 1100f })
                        AddGate(aim - Vector3.forward * gd + Vector3.up * (gd * Mathf.Tan(FlAirport.GlideDeg * Mathf.Deg2Rad) + 8f), Vector3.forward, 70f);
                }
                _phaseText = _m.Kind == Kind.Free ? "Free flight - THROTTLE up to take off" : "Push the THROTTLE all the way up (TOGA)";
                break;
            }
        }
        _gateIdx = 0;
        RefreshGates();
    }

    private void AddGate(Vector3 pos, Vector3 normal, float radius)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        b.Torus(Vector3.zero, Quaternion.identity, radius, radius * 0.06f, 40, 8, new FlMat(255, 255, 255, 0.3f, 0f, 0f, FlMat.Emissive));
        // ust isaret ucgenleri (uzaktan okunabilirlik)
        Mesh mesh = b.ToMesh("Gate");
        MeshRenderer r = FlEnv.Spawn("Gate", transform, mesh, FlEnv.Lit, 4, false);
        r.transform.position = pos;
        r.transform.rotation = Quaternion.LookRotation(normal.normalized);
        _gates.Add(new Gate { Pos = pos, Normal = normal.normalized, Radius = radius, R = r });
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
            mpb.SetColor("_Tint", next ? new Color(1f, 0.78f, 0.15f, 1f) : new Color(0.55f, 0.75f, 1f, 1f));
            mpb.SetFloat("_Emission", next ? 1f : 0.45f);
            g.R.SetPropertyBlock(mpb);
        }
    }

    // ------------------------------------------------------------------ kontroller
    private void SetFlaps(int f)
    {
        if (_plane == null || _over) return;
        int nf = Mathf.Clamp(f, 0, 4);
        if (nf == _plane.Flaps) return;
        _plane.Flaps = nf;
        _hud.Toast("FLAPS " + _plane.Frame.FlapNames[nf], FlUiKit.Cyan, 1.2f);
        _audio.Beep(1200f, 0.06f);
    }

    private void ToggleGear()
    {
        if (_plane == null || _over) return;
        if (_plane.OnGround && _plane.GearDown) { _hud.Toast("GEAR CAN'T RETRACT ON THE GROUND", FlUiKit.Amber, 1.4f); return; }
        _plane.GearDown = !_plane.GearDown;
        _hud.Toast(_plane.GearDown ? "GEAR DOWN" : "GEAR UP", FlUiKit.Cyan, 1.2f);
        _audio.Beep(700f, 0.08f);
    }

    // ------------------------------------------------------------------ her kare
    private void Update()
    {
        if (!_ready || _plane == null) return;

        // girdiler -> ucak
        FlControls c = _plane.Ctl;
        c.Pitch = _in.Pitch;
        c.Roll = _in.Roll;
        c.Yaw = _in.Yaw;
        c.Throttle = _in.Throttle;
        c.Brake = _in.Brake;
        c.Reverse = _in.Reverse && _plane.OnGround;
        if (c.Reverse) c.Throttle = Mathf.Max(c.Throttle, 0.7f);
        CareerControls(ref c);
        _plane.Ctl = c;

        _in.ShowState(_plane.Frame.FlapNames[_plane.Flaps], _plane.GearDown, _plane.GearPos, c.Brake || (_plane.Spoilers && _plane.OnGround && _plane.AutoBrake && _plane.Assist == FlAssist.Easy && _plane.Ias > 5f),
            c.Reverse, _plane.OnGround, _plane.N1);
        _hud.SetFlight(_plane);
        _maxG = Mathf.Max(_maxG, _plane.LoadFactor);
        CareerTick();

        if (_world != null && _world.Airport != null) _world.Airport.UpdateLights(_plane.EyePoint, _cam.transform.position);

        if (!_over)
        {
            Warnings();
            Callouts();
            Gates();
            Phase();
        }
        _hud.SetObjective(_phaseText);
        _hud.SetMarker(_over ? (Vector3?)null : _markerTarget, _markerLabel);
        _hud.SetStatus(StatusLine());
        _prevPos = _plane.transform.position;
    }

    private string StatusLine()
    {
        string cs = CareerStatus();
        if (cs != null) return cs;
        string s = "FLAPS " + _plane.Frame.FlapNames[_plane.Flaps];
        s += "  |  GEAR " + (_plane.GearPos > 0.98f ? "DN" : _plane.GearPos < 0.02f ? "UP" : "--");
        if (_plane.Spoilers) s += "  |  SPLR";
        s += "  |  " + (_plane.Assist == FlAssist.Easy ? "EASY" : _plane.Assist == FlAssist.Normal ? "NORMAL" : "PRO");
        if (_plane.RadioAlt < 750f && !_plane.OnGround) s += "  |  RA " + Mathf.RoundToInt(_plane.RadioAlt * FlAircraft.Ft);
        return s;
    }

    private void Warnings()
    {
        FlAircraft p = _plane;
        string w = "";
        Color col = FlUiKit.Red;
        float vsFpm = p.VerticalSpeed * 196.85f;
        if (p.Stalling) w = "STALL  STALL";
        else if (!p.OnGround && p.RadioAlt < 260f && vsFpm < -1800f) w = "PULL UP";
        else if (!p.OnGround && p.RadioAlt < 300f && vsFpm < -1300f) { w = "SINK RATE"; col = FlUiKit.Amber; }
        else if (!p.OnGround && !p.GearDown && p.RadioAlt < 230f && vsFpm < -200f) w = "GEAR NOT DOWN";
        else if (p.Ias > p.Frame.Vmo) w = "OVERSPEED";
        else if (p.Flaps > 0 && p.Ias > p.Frame.FlapMaxKt[p.Flaps] + 5f) { w = "FLAPS OVERSPEED - RETRACT"; col = FlUiKit.Amber; }
        else if (!p.OnGround && p.Ias < p.Frame.VrefFor(p.Flaps) - 12f && p.AirTime > 3f) { w = "SPEED LOW - ADD THRUST"; col = FlUiKit.Amber; }
        _hud.SetWarning(w, col);
        if (p.Stalling) GameSettings.Vibrate();
    }

    private void Callouts()
    {
        FlAircraft p = _plane;
        // kalkis: V1 / ROTATE
        if (p.OnGround && p.Ctl.Throttle > 0.6f)
        {
            if (!_v1Called && p.Ias >= p.Frame.V1) { _v1Called = true; _hud.Callout("V1", FlUiKit.Green); _audio.Beep(900f, 0.08f); }
            if (!_vrCalled && p.Ias >= p.Frame.Vr) { _vrCalled = true; _hud.Callout("ROTATE", FlUiKit.Green, 1.4f); _audio.Beep(900f, 0.12f); }
        }
        // inis: radyo irtifa anonslari
        if (!p.OnGround && p.GearDown && p.VerticalSpeed < -0.5f)
        {
            float ft = p.RadioAlt * FlAircraft.Ft;
            int[] calls = { 500, 100, 50, 40, 30, 20, 10 };
            foreach (int cft in calls)
            {
                if (_lastCallout > cft && ft <= cft)
                {
                    string txt = cft == 500 ? "FIVE HUNDRED" : cft == 100 ? "ONE HUNDRED" : cft.ToString();
                    if (cft == 20 && p.Ctl.Throttle > 0.05f) txt = "RETARD";
                    if (cft == 30 && _plane.Assist != FlAssist.Easy) txt = "30 - FLARE";
                    _hud.Callout(txt, cft <= 30 ? FlUiKit.Amber : Color.white, 0.8f);
                    _audio.Beep(cft <= 50 ? 1000f : 760f, 0.05f);
                    break;
                }
            }
            _lastCallout = ft;
        }
        else if (p.OnGround || p.VerticalSpeed > 1f) _lastCallout = Mathf.Max(_lastCallout, p.RadioAlt * FlAircraft.Ft);
    }

    private void Gates()
    {
        _markerTarget = null;
        if (_gateIdx >= _gates.Count) return;
        Gate g = _gates[_gateIdx];
        Vector3 cur = _plane.transform.position;
        float a = Vector3.Dot(_prevPos - g.Pos, g.Normal), b = Vector3.Dot(cur - g.Pos, g.Normal);
        if (a < 0f && b >= 0f)
        {
            float t = a / (a - b);
            Vector3 hit = Vector3.Lerp(_prevPos, cur, t);
            g.Done = true;
            if (Vector3.Distance(hit, g.Pos) <= g.Radius * (1.15f + 0.35f * _help))
            {
                _gatesHit++;
                _hud.Toast("RING " + (_gateIdx + 1) + "/" + _gates.Count + "", FlUiKit.Green, 1.2f);
                _audio.Beep(1320f, 0.09f);
                Sfx.Chirp();
            }
            else
            {
                _gatesMissed++;
                _hud.Toast("RING MISSED", FlUiKit.Amber, 1.2f);
            }
            _gateIdx++;
            RefreshGates();
        }
        else if (b > 300f)
        {
            // cok gerisinde kaldiysa kacirildi say
            g.Done = true; _gatesMissed++; _gateIdx++;
            _hud.Toast("RING MISSED", FlUiKit.Amber, 1.2f);
            RefreshGates();
        }
        if (_gateIdx < _gates.Count)
        {
            Gate n = _gates[_gateIdx];
            _markerTarget = n.Pos;
            _markerLabel = Mathf.RoundToInt(Vector3.Distance(cur, n.Pos) / 1852f * 10f) / 10f + " NM";
        }
    }

    private void Phase()
    {
        FlAircraft p = _plane;
        bool allGates = _gateIdx >= _gates.Count;
        switch (_m.Kind)
        {
            case Kind.Takeoff:
                if (p.OnGround && p.Ctl.Throttle < 0.95f && p.Ias < 30f) _phaseText = "Push the THROTTLE all the way up (TOGA)";
                else if (p.OnGround && p.Ias < p.Frame.Vr) _phaseText = "Keep it straight... rotate at " + Mathf.RoundToInt(p.Frame.Vr) + " kt";
                else if (p.OnGround) _phaseText = "ROTATE - pull the stick back gently";
                else if (p.GearDown) _phaseText = "Positive climb - GEAR UP";
                else if (p.Flaps > 0 && p.Ias > 190f) _phaseText = "FLAPS UP above 190 kt";
                else _phaseText = "Fly through the rings";
                if (allGates && !p.OnGround) Finish(true, "TAKEOFF COMPLETE");
                break;
            case Kind.Landing:
            case Kind.Deadstick:
            case Kind.Circuit:
                if (_m.Kind == Kind.Deadstick && !_touched && DeadstickText()) { }
                else if (_m.Kind == Kind.Circuit && !_touched && (p.OnGround || p.RadioAlt < 30f) && _gateIdx < 2)
                {
                    if (p.OnGround && p.Ctl.Throttle < 0.95f && p.Ias < 30f) _phaseText = "Push the THROTTLE all the way up (TOGA)";
                    else if (p.OnGround) _phaseText = "Rotate at " + Mathf.RoundToInt(p.Frame.Vr) + " kt";
                    else _phaseText = "Gear up, follow the rings around the island";
                }
                else if (!_touched)
                {
                    if (!allGates && _m.Kind == Kind.Circuit && _gateIdx < 5) _phaseText = p.GearDown && _gateIdx > 0 ? "GEAR UP for the pattern" : "Follow the traffic pattern rings";
                    else if (p.Flaps < 4 && p.RadioAlt < 700f) _phaseText = "Set FLAPS FULL and GEAR DOWN";
                    else if (!p.GearDown) _phaseText = "GEAR DOWN!";
                    else if (p.RadioAlt > 15f) _phaseText = "Aim for the white blocks - target " + Mathf.RoundToInt(p.Frame.VrefFor(p.Flaps)) + " kt";
                    else _phaseText = p.Assist == FlAssist.Easy ? "Idle thrust - the plane flares itself" : "FLARE - gently pull back, throttle IDLE";
                    if (allGates) { _markerTarget = FlAirport.AimPoint(_m.Runway); _markerLabel = "RWY " + FlAirport.RunwayName(_m.Runway); }
                }
                else
                {
                    _phaseText = p.Ias > 40f ? "Throttle IDLE, hold BRAKE to stop" : "Almost stopped...";
                    if (p.OnGround && p.Ias < 3f && p.Velocity.magnitude < 1.5f) Finish(true, "LANDED");
                    if (!p.OnGround && p.RadioAlt > 60f && p.AirTime > 4f)
                    {
                        // pas gecti (go-around)
                        _touched = false;
                        _hud.Big("GO-AROUND", "Climb, then come back to the runway", FlUiKit.Amber, 2.5f);
                    }
                }
                break;
            default:
                if (CareerPhase()) break;
                _phaseText = p.OnGround ? (p.Ias < 30f ? "THROTTLE up to take off - or taxi around" : "Rotate at " + Mathf.RoundToInt(p.Frame.Vr) + " kt")
                    : "Free flight  |  " + Mathf.RoundToInt(p.Ias) + " kt  |  " + Mathf.RoundToInt(p.transform.position.y * FlAircraft.Ft) + " ft";
                break;
        }
    }

    // ------------------------------------------------------------------ olaylar
    private void Liftoff()
    {
        if (_over) return;
        if (!_touched) { _hud.Callout("LIFT OFF", FlUiKit.Green, 1.2f); return; }
        _bounces++;
    }

    private void Touchdown(float fpm, bool main)
    {
        if (_over) return;
        _cam.Impulse(Mathf.Clamp01(fpm / 900f) * 0.9f + 0.1f);
        if (_fx != null) _fx.TouchdownSmoke(_plane, fpm);
        Vector3 p = _plane.transform.position;
        if (_touched) return;          // sekme: ilk temas sayilir
        if (!_plane.OnGround && _plane.AirTime < 2f) return;
        _touched = true;
        _tdFpm = fpm;
        _tdCenter = Mathf.Abs(p.x);
        _tdDist = Vector3.Dot(p - FlAirport.Threshold(_m.Runway), FlAirport.RunwayDir(_m.Runway));
        _tdOnRunway = _world.Airport.OnRunway(p);
        string grade = Grade(fpm);
        _hud.Big(grade, Mathf.RoundToInt(fpm) + " FPM", fpm < 240f ? FlUiKit.Green : fpm < 500f ? Color.white : FlUiKit.Amber, 2.6f);
        if (fpm > 600f) GameSettings.Vibrate();
    }

    private static string Grade(float fpm)
    {
        if (fpm < 120f) return "BUTTER!";
        if (fpm < 240f) return "SMOOTH";
        if (fpm < 380f) return "GOOD";
        if (fpm < 600f) return "FIRM";
        return "HARD";
    }

    private void Crashed(string reason)
    {
        if (_over) return;
        _over = true;
        _cam.Impulse(2f);
        GameSettings.Vibrate();
        StartCoroutine(CrashRoutine(reason));
    }

    private IEnumerator CrashRoutine(string reason)
    {
        SimBoom.Explode(transform, _plane.transform.position, 2f, false);      // gorsel + ses
        if (_plane.Visual != null) _plane.Visual.gameObject.SetActive(false);
        _hud.Big("CRASH", reason, FlUiKit.Red, 3f);
        float t = 0f;
        while (t < 2.2f) { t += Time.unscaledDeltaTime; yield return null; }
        ShowResult(false, reason, 0);
    }

    // ------------------------------------------------------------------ bitis / puan
    private void Finish(bool success, string title)
    {
        if (_over) return;
        _over = true;
        StartCoroutine(FinishRoutine(success, title));
    }

    private IEnumerator FinishRoutine(bool success, string title)
    {
        Sfx.Celebrate();
        _hud.Big(title, "", FlUiKit.Green, 2f);
        float t = 0f;
        while (t < 1.6f) { t += Time.unscaledDeltaTime; yield return null; }
        _plane.Frozen = _plane.Frozen || !_plane.OnGround || _m.Kind == Kind.Taxi;
        ShowResult(success, title, Score(out _));
    }

    private int Score(out List<string> lines)
    {
        lines = new List<string>();
        float s = 0f, max = 0f;
        if (_gates.Count > 0)
        {
            float g = _gatesHit / (float)_gates.Count;
            s += g * 40f; max += 40f;
            lines.Add("Rings  " + _gatesHit + " / " + _gates.Count);
        }
        if (_m.Kind == Kind.Landing || _m.Kind == Kind.Circuit || _m.Kind == Kind.Deadstick)
        {
            float fpmScore = Mathf.Clamp01(1f - (_tdFpm - 100f) / 600f);
            float center = Mathf.Clamp01(1f - _tdCenter / 15f);
            float zone = _tdDist >= 150f && _tdDist <= 900f ? 1f : (_tdDist > 0f && _tdDist < 1400f ? 0.5f : 0f);
            if (!_tdOnRunway) { center = 0f; zone = 0f; }
            s += fpmScore * 35f + center * 15f + zone * 10f - _bounces * 5f - (_tailStrike ? 10f : 0f);
            max += 60f;
            lines.Add("Touchdown  " + Mathf.RoundToInt(_tdFpm) + " fpm  (" + Grade(_tdFpm) + ")");
            lines.Add("Centerline  " + _tdCenter.ToString("0.0") + " m");
            lines.Add("Touchdown point  " + Mathf.RoundToInt(_tdDist) + " m from threshold");
            if (_bounces > 0) lines.Add("Bounces  " + _bounces);
            if (_tailStrike) lines.Add("Tail strike!");
        }
        else if (_m.Kind == Kind.Takeoff)
        {
            s += _tailStrike ? 0f : 40f; max += 40f;
            float g = Mathf.Clamp01(1f - (_maxG - 1.5f) / 1f);
            s += g * 20f; max += 20f;
            lines.Add("Max load  " + _maxG.ToString("0.0") + " g");
            lines.Add(_tailStrike ? "Tail strike on rotation" : "Clean rotation");
        }
        CareerScore(lines, ref s, ref max);
        if (max <= 0f) return 1;
        return CareerKit.StarsFrom(Mathf.Clamp01(s / max));
    }

    private void ShowResult(bool success, string title, int stars)
    {
        if (_panel != null) Destroy(_panel.gameObject);
        Time.timeScale = success ? 1f : 0f;
        List<string> lines = null;
        if (success) stars = Score(out lines);
        string key = "fl3d_stars_" + _m.Code;
        int coins = 0;
        if (success)
        {
            int best = PlayerPrefs.GetInt(key, 0);
            if (stars > best) { PlayerPrefs.SetInt(key, stars); PlayerPrefs.Save(); }
            coins = stars * 40 + _gatesHit * 5;
            Wallet.Add(coins);
        }
        _in.SetVisible(false);
        CareerEnded();
        if (success) AdManager.LevelComplete(AdMode, _index, stars, coins);
        else AdManager.LevelFail(AdMode, _index, _plane != null && !string.IsNullOrEmpty(_plane.CrashReason) ? _plane.CrashReason : "failed");
        bool career = _index != FreeIndex;
        if (career) AdaptiveDifficulty.Record(AdaptiveDifficulty.Flight, _index, success);
        int fails = career ? AdaptiveDifficulty.LevelFails(AdaptiveDifficulty.Flight, _index) : 0;

        _panel = KitPanel.Create("FlResult", 1000, success ? title : (string.IsNullOrEmpty(_failTitle) ? "CRASHED" : _failTitle), false, false);
        FlUiKit.FitScaler(_panel.GetComponent<CanvasScaler>());
        RectTransform v = _panel.NewView("Main");
        _panel.Y = KitPanel.TopPad + 4f;
        if (success)
        {
            RectTransform row = _panel.AddRow(v, 44f, new Color(0f, 0f, 0f, 0f));
            for (int i = 0; i < 3; i++)
            {
                Image st = UIKit.NewIcon("Star", row, "ui_icon_star", 38f);
                UIKit.Place(st.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(38f, 38f), new Vector2((i - 1) * 46f, 0f));
                st.color = i < stars ? Color.white : new Color(0.2f, 0.2f, 0.25f, 0.6f);
            }
            if (lines != null) foreach (string l in lines) _panel.AddLabel(v, l, 13f, 18f, Color.white);
            TMP_Text coinLbl = _panel.AddLabel(v, "+" + coins + " COINS", 16f, 24f, new Color(1f, 0.9f, 0.4f, 1f));
            RewardedAdController.AddDoubleCoinsButton(_panel, v, coins, coinLbl);
        }
        else
        {
            _panel.AddLabel(v, CrashText(), 14f, 40f, Color.white);
            if (career && AdaptiveDifficulty.Help(AdaptiveDifficulty.Flight, _index) > 0f)
                _panel.AddLabel(v, "Next try: a little more leeway.", 11f, 18f, new Color(0.55f, 1f, 0.6f, 1f));
        }
        bool hasNext = success && _index + 1 < Missions.Length;
        bool afterFail = !success;
        if (hasNext) _panel.AddButton(v, "ui_btn_green", "NEXT: " + Missions[_index + 1].Title, 250f, 0f, () => AdManager.BreakPoint(AdPlacements.LevelEnd, false, () => Launch(_index + 1)), null, 42f, 14f);
        // ayni gorevde 2. kayiptan sonra kolay asistan onerilir (reklamsiz, oyuncunun secimi)
        if (!success && fails >= 2 && _plane != null && _plane.Assist != FlAssist.Easy)
            _panel.AddButton(v, "ui_btn_purple", "RETRY WITH EASY ASSIST", 250f, 0f, () => { SavedAssist = FlAssist.Easy; AdManager.BreakPoint(AdPlacements.LevelEnd, true, () => Launch(_index)); }, null, 40f, 13f);
        _panel.AddButton(v, success ? "ui_btn_blue" : "ui_btn_green", "RETRY", 250f, 0f, () => AdManager.BreakPoint(AdPlacements.LevelEnd, afterFail, () => Launch(_index)), null, 42f, 15f);
        _panel.AddButton(v, "ui_btn_red", "EXIT", 250f, 0f, () => AdManager.BreakPoint(AdPlacements.LevelEnd, afterFail, ExitToMenu), null, 40f, 14f);
        _panel.SetHeight(_panel.Y + 14f);
    }

    private string AdMode => _index == FreeIndex ? "flight_free" : AdaptiveDifficulty.Flight;

    private string CrashText()
    {
        if (!string.IsNullOrEmpty(_failText)) return _failText;
        string r = _plane != null ? _plane.CrashReason : "";
        string tip = "Tip: keep the speed up and the descent below 700 fpm.";
        if (r.Contains("GEAR")) tip = "Tip: lower the GEAR before landing.";
        else if (r.Contains("SEA")) tip = "Tip: watch your altitude over the water.";
        else if (r.Contains("WING")) tip = "Tip: keep the wings level close to the ground.";
        else if (r.Contains("HARD")) tip = "Tip: idle thrust and a gentle pull at 30 ft.";
        return r + "\n<size=80%>" + tip + "</size>";
    }

    // ------------------------------------------------------------------ duraklatma
    public void Pause()
    {
        if (_panel != null || _over) return;
        Time.timeScale = 0f;
        _panel = KitPanel.Create("FlPause", 1000, "PAUSED", true, true, Resume);
        FlUiKit.FitScaler(_panel.GetComponent<CanvasScaler>());
        RectTransform v = _panel.NewView("Main");
        _panel.Y = KitPanel.TopPad + 4f;
        _panel.AddLabel(v, _m.Code + "  " + _m.Title, 13f, 18f, new Color(1f, 1f, 1f, 0.8f));
        _panel.AddButton(v, "ui_btn_green", "RESUME", 240f, 0f, Resume, null, 42f, 15f);
        TextMeshProUGUI assistLbl = null;
        Button ab = _panel.AddButton(v, "ui_btn_purple", AssistLabel(), 240f, 0f, null, null, 40f, 13f);
        assistLbl = ab.GetComponentInChildren<TextMeshProUGUI>();
        ab.onClick.AddListener(() =>
        {
            FlAssist next = (FlAssist)(((int)_plane.Assist + 1) % 3);
            _plane.Assist = next;
            SavedAssist = next;
            if (assistLbl != null) assistLbl.text = AssistLabel();
        });
        TextMeshProUGUI modeLbl = null;
        Button mb = _panel.AddButton(v, "ui_btn_purple", ControlLabel(), 240f, 0f, null, null, 38f, 12f);
        modeLbl = mb.GetComponentInChildren<TextMeshProUGUI>();
        mb.onClick.AddListener(() =>
        {
            FlInput.Mode = (FlControlMode)(((int)FlInput.Mode + 1) % 3);
            if (modeLbl != null) modeLbl.text = ControlLabel();
            _modeChanged = true;
        });
        TextMeshProUGUI stickLbl = null;
        Button sb = _panel.AddButton(v, "ui_btn_purple", StickLabel(), 240f, 0f, null, null, 38f, 12f);
        stickLbl = sb.GetComponentInChildren<TextMeshProUGUI>();
        sb.onClick.AddListener(() =>
        {
            FlInput.InvertPitch = !FlInput.InvertPitch;
            if (stickLbl != null) stickLbl.text = StickLabel();
        });
        _panel.AddButton(v, "ui_btn_blue", "CAMERA: " + FlCamera.Name(_cam.Current), 240f, 0f, () => { _cam.Next(); Resume(); }, null, 38f, 13f);
        _panel.AddButton(v, "ui_btn_blue", "RESTART", 240f, 0f, () => Launch(_index), null, 38f, 13f);
        _panel.AddButton(v, "ui_btn_red", "EXIT", 240f, 0f, ExitToMenu, null, 38f, 13f);
        _panel.AddLabel(v, "Keys: W/S pitch | A/D roll | Q/E rudder | Shift/Ctrl thrust\nF/V flaps | G gear | B brake | X reverse | C camera", 9f, 26f, new Color(1f, 1f, 1f, 0.6f));
        _panel.SetHeight(_panel.Y + 12f);
        _panel.Closed = () => { _panel = null; if (!_over) Time.timeScale = 1f; };
    }

    private bool _modeChanged;

    private static string ControlLabel()
    {
        switch (FlInput.Mode)
        {
            case FlControlMode.Tilt: return "CONTROLS: TILT PHONE";
            case FlControlMode.Aim: return "CONTROLS: TOUCH AIM";
            default: return "CONTROLS: JOYSTICK";
        }
    }

    private static string ControlHint()
    {
        switch (FlInput.Mode)
        {
            case FlControlMode.Tilt: return "Tilt the phone like a steering wheel";
            case FlControlMode.Aim: return "Drag anywhere - the plane flies to the orange ring";
            default: return "Put your thumb anywhere on the left side";
        }
    }

    private static string StickLabel() => FlInput.InvertPitch ? "STICK: ARCADE (push up = climb)" : "STICK: PILOT (pull down = climb)";

    private string AssistLabel()
    {
        FlAssist a = _plane != null ? _plane.Assist : SavedAssist;
        return "ASSIST: " + (a == FlAssist.Easy ? "EASY (auto-level, auto-flare)" : a == FlAssist.Normal ? "NORMAL (fly-by-wire)" : "PRO (direct)");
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
        if (_in != null && !_over)
        {
            _in.Calibrate();                    // egim: duraklattan donunce o anki tutus "duz" sayilir
            if (_modeChanged)
            {
                _modeChanged = false;
                _in.ResetAim();
                _hud.Toast(ControlHint(), Color.white, 2.6f);
            }
        }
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
        new GameObject("FlightGame3D").AddComponent<FlightGame3D>();
        Destroy(root);
    }
}
