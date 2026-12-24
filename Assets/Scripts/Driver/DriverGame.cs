using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// DRIVE modu (Traffic Rider tarzi).
/// - Modlar: TEK YON (sonsuz), CIFT YON (karsi trafik; karsi seritte gitmek x2 puan + coin), ZAMANA KARSI
///   (checkpoint sure ekler, carpisma sure kaybettirir), GOREVLER (sirayla acilir). Bkz. DriveModes.
/// - Kontrol (varsayilan TEK BASPARMAK, dikey tek elle; Lane Rush / Crashy Racing gibi): saga / sola kisa kaydirma =
///   bir serit gec (her kaydirma tek serit; araba seride kendisi oturur), basili tut = gaz, sol tarafa basili tut = fren. Menuden BUTONLAR (iki basparmak:
///   sol altta oklar, sag altta fren / gaz) veya EGME (telefonu egerek direksiyon) secilebilir.
/// - Puan hizla artar (100 km/s ustu carpanli); 100 km/s ustunde trafige yakin gecis bonus verir, arka arkaya
///   yakin gecisler KOMBO yapar. Donen coinler toplanir. Garajda secilen arac kullanilir.
/// Ayri bir sahne dosyasi gerekmez: Launch() calisma aninda yeni bir sahne kurar.
/// </summary>
[DisallowMultipleComponent]
public sealed class DriverGame : MonoBehaviour
{
    public static DriverGame Instance { get; private set; }

    private const string SceneName = "DriverMode";
    private const string MenuSceneName = "Menuscenes";
    private const string BestKey = "driver_best";
    private const string RunsKey = "driver_runs";

    private static readonly string[] Themes = { "park", "city", "desert", "snow" };
    private static readonly Color[] ThemeBg = { new Color32(64, 120, 46, 255), new Color32(170, 166, 158, 255), new Color32(214, 176, 118, 255), new Color32(226, 234, 244, 255) };
    private static readonly string[] TrafficNames = { "Car", "Audi", "Black_viper", "Police", "taxi", "Mini_van", "Mini_truck", "Ambulance" };

    // dunya olculeri (yol karolariyla ayni)
    private const float RoadHalf = 1.8f;
    private static readonly float[] Lanes = { -1.35f, -0.45f, 0.45f, 1.35f };
    private const float PlayerLength = 1.25f;
    private const float TrafficLength = 1.22f;
    private const float TrafficSpeed = 2.8f;        // trafik hep ayni hizda -> siralar arasi bosluk korunur
    private const float MinSpeed = TrafficSpeed + 0.5f;   // frenle inilebilecek en dusuk hiz (arkadan trafik yetismesin)
    private const float BrakeDecel = 7f;
    private const float MetersPerUnit = 5.5f;       // ekrandaki mesafe / hiz gostergesi
    private const float GaugeMaxKmh = 240f;
    private const float ViewWidth = 6.0f;           // ekranda gorunen genislik (yol + kenarlar)
    private const float PlayerFromBottom = 2.9f;
    private const float CoinSize = 0.44f;
    private const float OncomingSpeed = 3.4f;       // karsi trafik (asagi dogru)
    private const float ClosePassKmh = 100f;        // Traffic Rider: yakin gecis bonusu 100 km/s ustunde
    private const float ComboWindow = 3f;           // bu sure icinde yeni yakin gecis kombo devam ettirir
    private const float CheckpointMeters = 1800f;
    private const float TimeTrialStart = 45f;
    private const float CheckpointBonus = 30f;
    private const float CrashTimePenalty = 5f;
    private const float SwipeUnits = 40f;           // bir serit gecmek icin yana kaydirma (kanvas birimi, ~ekranin %11'i)
    private const float BrakeZone = 0.33f;          // ekranin solunda baslayip kipirdamayan dokunus = fren
    private const float BrakeDelay = 0.09f;         // soldan baslayan kaydirma fren sayilmasin diye kisa bekleme
    private const float CloseGap = 0.38f;           // yakin gecis: yan bosluk bundan azsa (komsu seritten gecis dahil)

    private enum State { Select, Countdown, Running, Crashed, Over }

    private sealed class Traffic
    {
        public Transform T;
        public SpriteRenderer Sr;
        public float HalfW, HalfH;
        public float Speed;         // + ayni yon, - karsi yon
        public bool Passed;
    }

    private sealed class Coin
    {
        public Transform T;
        public SpriteRenderer Sr;
        public SpriteRenderer Glow;
        public float Phase;
    }

    private sealed class Mark
    {
        public SpriteRenderer Sr;
        public float Born;
    }

    private State _state;
    private Camera _cam;
    private float _baseOrtho;
    private Transform _world;
    private Transform _player;
    private SpriteRenderer _playerSr;
    private float _playerHalfW, _playerHalfH;
    private DriverAudio _audio;

    private CarDef _car;
    private float _maxSpeed, _accel, _latMax, _latAccel;
    private float _speed, _vx, _distance, _runTime;
    private bool _gas, _brake;
    private float _gasAmt, _brakeAmt;
    private int _coins;

    // mod / puan (Traffic Rider)
    private DriveModes.Mode _mode = DriveModes.Mode.OneWay;
    private int _missionIdx = -1;
    private DriveModes.Mission _mission;
    private bool _twoWay, _checkpoints, _timed;
    private float _points;
    private int _closePasses, _combo, _bestCombo;
    private float _lastClose = -99f;
    private float _oppMeters, _topKmh, _timeLeft;
    private int _cpCount;
    private float _nextCpY;
    private float _nextOncomingY;
    private bool _inOpposite;
    private bool _missionDone;
    private bool _leftDown, _rightDown;
    private bool _tiltCal;
    private float _tiltZero;
    private SpriteRenderer _cpLine;
    private int _hudBest;

    // tek basparmak kontrolu
    private int _thumbId = -1;
    private bool _mouseThumb, _thumbBrake;
    private Vector2 _thumbOrigin;
    private bool _thumbLeft, _thumbMoved;
    private int _swipeDir;                          // bu dokunusta son serit degisiminin yonu
    private float _thumbStart;
    private int _laneTarget = -1;
    private CanvasGroup _gasGroup, _brakeGroup;   // tek basparmakta pedallar silik gosterge
    private RectTransform _gaugeRoot;
    private TMP_Text _hintText1, _hintText2;
    private bool _revived;          // odullu reklamla bir kez devam edildi
    private float _ghostUntil;      // devam sonrasi kisa dokunulmazlik

    private readonly List<SpriteRenderer> _tiles = new List<SpriteRenderer>();
    private float _tileH;
    private readonly List<Traffic> _traffic = new List<Traffic>();
    private readonly List<Coin> _coinList = new List<Coin>();
    private readonly List<Sprite> _trafficSprites = new List<Sprite>();
    private readonly List<Mark> _marks = new List<Mark>();
    private readonly List<SpriteRenderer> _lines = new List<SpriteRenderer>();
    private Sprite[] _coinSpin;
    private Sprite _coinFace;
    private Sprite _soft, _white, _sparkle;
    private SpriteRenderer _brakeL, _brakeR;
    private float _nextMark, _nextSmoke;
    private float _nextRowY;
    private float _lastRowY;
    private int _safeLane = 1;

    // arayuz
    private RectTransform _hud;
    private TMP_Text _distText;
    private TMP_Text _subText;
    private TMP_Text _timeText;
    private TMP_Text _missionText;
    private TMP_Text _comboText;
    private TMP_Text _oppText;
    private float _comboShow;
    private RectTransform _leftBtn, _rightBtn;
    private TMP_Text _centerText;
    private CoinCounter _coinCounter;
    private RectTransform _gasPedal, _brakePedal;
    private Image _gasImg, _brakeImg;
    private Image _gaugeArc;
    private RectTransform _needle;
    private TMP_Text _gaugeText;
    private CanvasGroup _hint;
    private KitPanel _panel;
    private bool _steeredOnce;
    private Driver3D _v3;           // 3D otoyol gorunumu (yoksa 2D)

    // ------------------------------------------------------------------ giris / cikis
    /// <summary>Menuden cagrilir: yeni bir sahne kurar ve oyunu baslatir.</summary>
    public static void Launch()
    {
        _ = UIKit.Font; // menu sahnesindeki fontu sakla (yeni sahnede yazi yok)
        Time.timeScale = 1f;
        Scene prev = SceneManager.GetActiveScene();
        Scene s = SceneManager.GetSceneByName(SceneName);
        if (!s.IsValid()) s = SceneManager.CreateScene(SceneName);
        SceneManager.SetActiveScene(s);
        new GameObject("DriverGame").AddComponent<DriverGame>();
        if (prev.IsValid() && prev != s && prev.isLoaded) SceneManager.UnloadSceneAsync(prev);
    }

    public void Restart()
    {
        DriveModes.SkipMenuOnce = true;     // ayni mod / gorev ile tekrar
        Time.timeScale = 1f;
        GameObject root = gameObject;
        Instance = null;
        new GameObject("DriverGame").AddComponent<DriverGame>();
        Destroy(root);
    }

    public void ExitToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(MenuSceneName, LoadSceneMode.Single);
    }

    /// <summary>Android geri tusu (MobileBackButton).</summary>
    public void HandleBack()
    {
        if (_state == State.Over || _state == State.Crashed || _state == State.Select) { ExitToMenu(); return; }
        if (_panel != null) { Resume(); return; }
        Pause();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_panel != null) Destroy(_panel.gameObject);
        Guide.Hide();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && _state == State.Running && _panel == null) Pause();
    }

    // ------------------------------------------------------------------ kurulum
    private void Awake()
    {
        Instance = this;
        _car = Garage.Selected;

        // arac ozellikleri (2..5) -> surus
        _maxSpeed = 7.4f + _car.Speed * 0.35f;
        _accel = 1.8f + _car.Accel * 0.4f;
        _latMax = 2.6f + _car.Handling * 0.35f;
        _latAccel = 14f + _car.Handling * 3f;

        _soft = MakeSoftSprite();
        _white = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
        _sparkle = Resources.Load<Sprite>("Driver/sparkle");
        _coinSpin = Resources.LoadAll<Sprite>("Driver/CoinSpin");
        System.Array.Sort(_coinSpin, (a, b) => string.CompareOrdinal(a.name, b.name));
        _coinFace = _coinSpin.Length > 0 ? _coinSpin[0] : Resources.Load<Sprite>("Driver/coin");

        string theme = Themes[Random.Range(0, Themes.Length)];

        // kamera
        GameObject camGo = new GameObject("Camera");
        camGo.transform.SetParent(transform, false);
        camGo.tag = "MainCamera";
        _cam = camGo.AddComponent<Camera>();
        _cam.orthographic = true;
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _cam.backgroundColor = ThemeBg[System.Array.IndexOf(Themes, theme)];
        _cam.transform.position = new Vector3(0f, 0f, -10f);
        FitCamera();

        _world = new GameObject("World").transform;
        _world.SetParent(transform, false);

        // yol karolari
        Sprite road = Resources.Load<Sprite>("Driver/road_" + theme);
        if (road != null)
        {
            _tileH = road.bounds.size.y;
            for (int i = 0; i < 3; i++)
            {
                SpriteRenderer sr = NewSprite("Road" + i, road, -10);
                sr.transform.position = new Vector3(0f, -_cam.orthographicSize + _tileH * (i + 0.5f) - 1f, 0f);
                _tiles.Add(sr);
            }
        }

        foreach (string n in TrafficNames)
        {
            Sprite sp = Resources.Load<Sprite>("Driver/traffic_" + n);
            if (sp != null) _trafficSprites.Add(sp);
        }

        // oyuncu
        Sprite carSprite = CarCatalog.GetSprite(_car);
        _playerSr = NewSprite("Player", carSprite, 20);
        _player = _playerSr.transform;
        float k = PlayerLength / CarCatalog.BodyLength;
        _player.localScale = new Vector3(k, k, 1f);
        _playerHalfW = CarCatalog.BodyWidth * k * 0.5f;
        _playerHalfH = PlayerLength * 0.5f;
        _player.position = new Vector3(Lanes[1], 0f, 0f);
        _safeLane = 1;
        _brakeL = BrakeLight(-1f, k);
        _brakeR = BrakeLight(1f, k);

        // hiz cizgileri (hizlaninca kenarlarda belirir)
        for (int i = 0; i < 7; i++)
        {
            SpriteRenderer l = NewSprite("SpeedLine", _soft, 40);
            l.color = new Color(1f, 1f, 1f, 0f);
            l.transform.localScale = new Vector3(0.05f, Random.Range(1.2f, 2.2f), 1f);
            l.transform.position = new Vector3(RandomLineX(), Random.Range(-6f, 6f), 0f);
            _lines.Add(l);
        }

        _nextRowY = _cam.orthographicSize + 4f;
        _lastRowY = 0f;

        _audio = gameObject.AddComponent<DriverAudio>();
        _audio.Follow(_player);
        _v3 = Driver3D.TryCreate(transform, _cam, theme, _player, _playerSr, _car.Id);

        BuildHud();
        UpdateCamera(0f);
        StartCoroutine(SetupAfterSceneSwitch());
        _state = State.Select;
        if (_v3 != null) _v3.HoldIntro = true;
        if (DriveModes.SkipMenuOnce)
        {
            DriveModes.SkipMenuOnce = false;
            StartRun(DriveModes.Selected, DriveModes.SelectedMission);
        }
        else ShowModeMenu();
    }

    // ------------------------------------------------------------------ mod secimi
    private void StartRun(DriveModes.Mode mode, int mission)
    {
        _mode = mode;
        _missionIdx = mode == DriveModes.Mode.Mission ? Mathf.Clamp(mission, 0, DriveModes.Missions.Length - 1) : -1;
        _mission = _missionIdx >= 0 ? DriveModes.Missions[_missionIdx] : null;
        DriveModes.Selected = mode;
        DriveModes.SelectedMission = Mathf.Max(0, _missionIdx);
        if (mode != DriveModes.Mode.Mission) DriveModes.LastMode = mode;

        _twoWay = DriveModes.IsTwoWay(mode, _missionIdx);
        _checkpoints = DriveModes.HasCheckpoints(mode, _missionIdx);
        _timed = mode == DriveModes.Mode.TimeTrial || (_mission != null && _mission.TimeLimit > 0f);
        _timeLeft = mode == DriveModes.Mode.TimeTrial ? TimeTrialStart : _mission != null ? _mission.TimeLimit : 0f;
        _tiltCal = false;
        _laneTarget = -1;
        _hudBest = PlayerPrefs.GetInt(DriveModes.BestKey(mode), 0);

        if (_twoWay)
        {
            _safeLane = 2;
            _player.position = new Vector3(Lanes[2], _player.position.y, 0f);
        }
        _nextOncomingY = _player.position.y + 16f;
        if (_checkpoints) PlaceCheckpoint(_player.position.y + CheckpointMeters / MetersPerUnit);
        if (_v3 != null) { _v3.SetRoadMode(_twoWay); _v3.HoldIntro = false; }

        ApplyHudMode();
        StartCoroutine(Countdown());
    }

    private void ShowModeMenu()
    {
        _state = State.Select;
        if (_panel != null) { _panel.Closed = null; _panel.Close(); _panel = null; }
        _panel = KitPanel.Create("DriveModes", 900, "DRIVE", true, false, ExitToMenu);
        _panel.Closed = () => _panel = null;
        RectTransform v = _panel.NewView("Main");
        _panel.Y = KitPanel.TopPad + 2f;
        // resimli kare kartlar (2 x 2): her modun kendi sahnesi
        const float cw = 134f, gap = 12f;
        float x = (cw + gap) * 0.5f, y = _panel.Y;
        int done = DriveModes.MissionsDone;
        if (TaxiGame.Supported())
        {
            const float th = 104f;
            ModeCard(v, 0f, y, cw * 2f + gap, "Driver/UI/mode_taxi", "TAXI", "Pick up passengers, beat the clock", DriveModes.Mode.OneWay, TaxiGame.Launch, th);
            y += th + gap;
        }
        ModeCard(v, -x, y, cw, "Driver/UI/mode_oneway", "ONE-WAY", "Endless highway", DriveModes.Mode.OneWay, null);
        ModeCard(v, x, y, cw, "Driver/UI/mode_twoway", "TWO-WAY", "Oncoming traffic", DriveModes.Mode.TwoWay, null);
        y += cw + gap;
        ModeCard(v, -x, y, cw, "Driver/UI/mode_trial", "TIME TRIAL", "Beat the clock", DriveModes.Mode.TimeTrial, null);
        ModeCard(v, x, y, cw, "Driver/UI/mode_missions", "MISSIONS", done + " / " + DriveModes.Missions.Length, DriveModes.Mode.Mission, ShowMissions);
        _panel.Y = y + cw + gap;
        ControlRow(v);
        _panel.SetHeight(_panel.Y + 10f);
    }

    /// <summary>Kontrol secimi: dokundukca TEK BASPARMAK -> BUTONLAR -> EGME.</summary>
    private void ControlRow(RectTransform v)
    {
        RectTransform row = _panel.AddRow(v, 42f, UIKit.RowTint);
        TMP_Text l = UIKit.NewText("Label", row, "CONTROLS", 13f, Color.white, TextAlignmentOptions.MidlineLeft, true);
        UIKit.Stretch(l.rectTransform);
        l.rectTransform.offsetMin = new Vector2(14f, 0f);
        TMP_Text val = UIKit.NewText("Value", row, "", 13f, new Color32(255, 214, 90, 255), TextAlignmentOptions.MidlineRight, true);
        UIKit.Stretch(val.rectTransform);
        val.rectTransform.offsetMax = new Vector2(-14f, 0f);
        TMP_Text desc = _panel.AddLabel(v, "", 9.5f, 24f, new Color(1f, 1f, 1f, 0.85f));
        System.Action refresh = () =>
        {
            DriveModes.Control c = DriveModes.Controls;
            val.text = DriveModes.ControlTitle(c) + "  >";
            desc.text = c == DriveModes.Control.Buttons ? "Two thumbs: arrows on the left, brake & gas on the right"
                : c == DriveModes.Control.Tilt ? "Tilt the phone to steer. Hold = gas, hold left side = brake"
                : "One hand: swipe = change lane, hold = gas, hold left side = brake";
        };
        refresh();
        Image bg = row.GetComponent<Image>();
        if (bg != null) bg.raycastTarget = true;
        Button b = row.gameObject.AddComponent<Button>();
        b.onClick.AddListener(() =>
        {
            UIKit.PlayClick();
            DriveModes.Controls = (DriveModes.Control)(((int)DriveModes.Controls + 1) % 3);
            _tiltCal = false;
            refresh();
            ApplyHudMode();
        });
    }

    /// <summary>Mod karti: resim + altta baslik ve kisa aciklama (rekor varsa rekor).</summary>
    private void ModeCard(RectTransform v, float x, float y, float size, string sprite, string title, string sub, DriveModes.Mode mode, System.Action custom, float height = 0f)
    {
        Sprite sp = Resources.Load<Sprite>(sprite);
        Image img = UIKit.NewImage("Mode_" + title, v, sp != null ? sp : UIKit.GetSprite("ui_round"), sp != null ? Color.white : new Color(0.12f, 0.16f, 0.26f, 1f), true);
        if (sp == null) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 2.5f; }
        UIKit.Place(img.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(size, height > 0f ? height : size), new Vector2(x, -y));
        Button b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.transition = Selectable.Transition.None;
        img.gameObject.AddComponent<KitPress>();
        b.onClick.AddListener(() =>
        {
            UIKit.PlayClick();
            if (custom != null) custom(); else ChooseMode(mode, 0);
        });
        // yazi resimde kaybolmasin: altta koyu serit
        Image band = UIKit.NewImage("Band", img.rectTransform, UIKit.GetSprite("ui_round"), new Color(0.04f, 0.06f, 0.12f, 0.78f));
        band.type = Image.Type.Sliced;
        band.pixelsPerUnitMultiplier = 2.4f;
        band.rectTransform.anchorMin = Vector2.zero;
        band.rectTransform.anchorMax = new Vector2(height > 0f ? 0.6f : 1f, 0f);      // genis kartta resmin sagi acik kalir
        band.rectTransform.pivot = new Vector2(0.5f, 0f);
        band.rectTransform.offsetMin = new Vector2(3f, 3f);
        band.rectTransform.offsetMax = new Vector2(-3f, 42f);
        TMP_Text t = UIKit.NewText("Title", img.rectTransform, title, 15f, Color.white, TextAlignmentOptions.BottomLeft, true);
        UIKit.Stretch(t.rectTransform);
        t.rectTransform.offsetMin = new Vector2(10f, 21f);
        t.rectTransform.offsetMax = new Vector2(height > 0f ? -size * 0.4f - 4f : -8f, -8f);
        t.enableAutoSizing = true;
        t.fontSizeMin = 9f;
        t.fontSizeMax = 15f;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        int best = custom == null ? PlayerPrefs.GetInt(DriveModes.BestKey(mode), 0) : 0;
        TMP_Text s = UIKit.NewText("Sub", img.rectTransform, best > 0 ? "BEST " + best.ToString("N0") : sub, 9f,
            best > 0 ? (Color)new Color32(255, 205, 60, 255) : new Color(1f, 1f, 1f, 0.88f), TextAlignmentOptions.BottomLeft, true);
        UIKit.Stretch(s.rectTransform);
        s.rectTransform.offsetMin = new Vector2(10f, 8f);
        s.rectTransform.offsetMax = new Vector2(height > 0f ? -size * 0.4f - 4f : -8f, -8f);
        s.enableAutoSizing = true;
        s.fontSizeMin = 6.5f;
        s.fontSizeMax = 9f;
        s.textWrappingMode = TextWrappingModes.NoWrap;
        s.raycastTarget = false;
    }

    private void ShowMissions()
    {
        if (_panel != null) { _panel.Closed = null; _panel.Close(); _panel = null; }
        _panel = KitPanel.Create("DriveMissions", 900, "MISSIONS", true, false, ShowModeMenu);
        _panel.Closed = () => _panel = null;
        RectTransform v = _panel.NewView("Main");
        _panel.Y = KitPanel.TopPad;
        int done = DriveModes.MissionsDone;
        int total = DriveModes.Missions.Length;
        int start = Mathf.Clamp(done - 2, 0, Mathf.Max(0, total - 7));
        for (int i = start; i < Mathf.Min(total, start + 7); i++)
        {
            DriveModes.Mission m = DriveModes.Missions[i];
            bool complete = i < done, open = i <= done;
            RectTransform row = _panel.AddRow(v, 40f, complete ? new Color(0.2f, 0.75f, 0.35f, 0.35f) : open ? new Color(1f, 0.8f, 0.2f, 0.32f) : UIKit.RowTint);
            string label = (i + 1) + ". " + m.Title + (m.TwoWay ? "  <size=70%><color=#FFD65A>TWO-WAY</color></size>" : "") +
                (m.TimeLimit > 0f ? "  <size=70%><color=#FF9C6E>" + Mathf.RoundToInt(m.TimeLimit) + " S</color></size>" : "");
            TMP_Text t = UIKit.NewText("Text", row, label, 11f, open ? Color.white : new Color(1f, 1f, 1f, 0.45f), TextAlignmentOptions.MidlineLeft, true);
            UIKit.Stretch(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(10f, 0f);
            t.rectTransform.offsetMax = new Vector2(-64f, 0f);
            string right = complete ? "<color=#8CFF9C>DONE</color>" : open ? "+" + m.Reward : "LOCKED";
            TMP_Text r = UIKit.NewText("State", row, right, 12f, Color.white, TextAlignmentOptions.MidlineRight, true);
            UIKit.Stretch(r.rectTransform);
            r.rectTransform.offsetMax = new Vector2(-10f, 0f);
            if (open)
            {
                Image bg = row.GetComponent<Image>();
                if (bg != null) bg.raycastTarget = true;
                Button b = row.gameObject.AddComponent<Button>();
                int idx = i;
                b.onClick.AddListener(() => { UIKit.PlayClick(); ChooseMode(DriveModes.Mode.Mission, idx); });
            }
        }
        _panel.AddLabel(v, done >= total ? "ALL MISSIONS COMPLETE!" : "Tap a mission to start", 11f, 20f, new Color(1f, 1f, 1f, 0.8f));
        _panel.SetHeight(_panel.Y + 10f);
    }

    private void ChooseMode(DriveModes.Mode mode, int mission)
    {
        if (_state != State.Select) return;
        if (_panel != null) { _panel.Closed = null; _panel.Close(); _panel = null; }
        StartRun(mode, mission);
    }

    private void FitCamera()
    {
        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 0.5f;
        _baseOrtho = Mathf.Max(4.6f, ViewWidth * 0.5f / Mathf.Max(0.3f, aspect));
        _cam.orthographicSize = _baseOrtho;
    }

    /// <summary>Onceki sahne kapaninca: ses dinleyicisi ve arayuz olay sistemi.</summary>
    private IEnumerator SetupAfterSceneSwitch()
    {
        yield return null; // yeniden baslatmada eski kok obje bu karenin sonunda yok olur
        float t = 0f;
        while (SceneManager.sceneCount > 1 && t < 1f)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        // the 3D car sounds need the listener on the driving camera, not on the spare one of the music player
        if (_cam.GetComponent<AudioListener>() == null) _cam.gameObject.AddComponent<AudioListener>();
        if (EventSystem.current == null)
        {
            GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(transform, false);
        }
    }

    private SpriteRenderer NewSprite(string name, Sprite sprite, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(_world != null ? _world : transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        return sr;
    }

    private SpriteRenderer BrakeLight(float side, float carScale)
    {
        GameObject go = new GameObject("BrakeLight");
        go.transform.SetParent(_player, false);
        go.transform.localPosition = new Vector3(side * _playerHalfW * 0.62f / carScale, -_playerHalfH * 0.93f / carScale, 0f);
        float s = 0.42f / carScale;
        go.transform.localScale = new Vector3(s, s * 0.8f, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _soft;
        sr.sortingOrder = 21;
        sr.color = new Color(1f, 0.15f, 0.1f, 0f);
        return sr;
    }

    private static Sprite MakeSoftSprite()
    {
        const int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n);
    }

    // ------------------------------------------------------------------ dongu
    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (_state == State.Running)
        {
            _runTime += dt;
            ReadInput(out float steer, out bool gas, out bool brake);
            Steer(steer, dt);
            Pedals(gas, brake);
            Drive(dt);

            Vector3 p = _player.position;
            p.y += _speed * dt;
            p.x = Mathf.Clamp(p.x + _vx * dt, -RoadHalf + _playerHalfW + 0.05f, RoadHalf - _playerHalfW - 0.05f);
            _player.position = p;
            _player.rotation = Quaternion.Euler(0f, 0f, -_vx * 3.2f);
            _distance += _speed * dt;
            Score(dt);

            SpawnAhead();
            if (_twoWay) SpawnOncoming();
            MoveTraffic(dt);
            CheckCoins();
            CheckCrash();
            if (_state == State.Running) UpdateCheckpoints();
            if (_state == State.Running) TickTimer(dt);
            if (_state == State.Running) CheckMission();
            BrakeEffects(dt);
            UpdateHud();
            GhostBlink();
        }
        else if (_state == State.Countdown)
        {
            MoveTraffic(dt);
        }

        float speed01 = _speed / Mathf.Max(1f, _maxSpeed);
        if (_audio != null) _audio.SetState(speed01, _gasAmt, _brakeAmt, _state == State.Running);
        if (_v3 != null) _v3.SetDrive(Mathf.Min(speed01, 1.6f), Mathf.Max(_brakeAmt, _brake ? 0.55f : 0f), _state == State.Running);
        AnimateCoins();
        UpdateLines(dt);
        UpdateMarks();
        UpdateCamera(dt);
        UpdateThumbVisual(dt);
        RecycleTiles();
    }

    /// <summary>Tum dokunuslar (coklu parmak): pedallar ayri, kalanlar ekranin hangi yarisinda.</summary>
    private void ReadInput(out float steer, out bool gas, out bool brake)
    {
        steer = 0f;
        gas = false;
        brake = false;
        _leftDown = _rightDown = false;
        float topLimit = Screen.height * 0.86f;   // ust bardaki butonlar

        if (DriveModes.Thumb) ReadThumb(topLimit, ref steer, ref gas, ref brake);
        else
        {
            Touchscreen ts = Touchscreen.current;
            bool anyTouch = false;
            if (ts != null)
            {
                foreach (TouchControl touch in ts.touches)
                {
                    if (!touch.press.isPressed) continue;
                    anyTouch = true;
                    Classify(touch.position.ReadValue(), topLimit, ref steer, ref gas, ref brake);
                }
            }
            if (!anyTouch)
            {
                Mouse m = Mouse.current;
                if (m != null && m.leftButton.isPressed) Classify(m.position.ReadValue(), topLimit, ref steer, ref gas, ref brake);
            }
        }

        Keyboard kb = Keyboard.current;
        bool laneMode = DriveModes.Thumb && !DriveModes.Tilt;
        if (kb != null)
        {
            if (laneMode)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) ShiftLane(-1);
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) ShiftLane(1);
            }
            else
            {
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) steer -= 1f;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) steer += 1f;
            }
            if (kb.upArrowKey.isPressed || kb.wKey.isPressed) gas = true;
            if (kb.downArrowKey.isPressed || kb.sKey.isPressed || kb.spaceKey.isPressed) brake = true;
        }

        if (laneMode) steer += LaneSteer();
        else _laneTarget = -1;

        // telefonu egerek surus (ayar acikken; ilk okunan aci "duz" kabul edilir)
        if (DriveModes.Tilt)
        {
            Accelerometer acc = Accelerometer.current;
            if (acc != null)
            {
                if (!acc.enabled) InputSystem.EnableDevice(acc);
                float x = acc.acceleration.ReadValue().x;
                if (!_tiltCal) { _tiltZero = x; _tiltCal = true; }
                float v = x - _tiltZero;
                if (Mathf.Abs(v) < 0.05f) v = 0f;
                steer += Mathf.Clamp(v * 3.2f, -1f, 1f);
            }
        }
        steer = Mathf.Clamp(steer, -1f, 1f);
        SetArrowVisual(_leftBtn, _leftDown || (kb != null && (kb.leftArrowKey.isPressed || kb.aKey.isPressed)));
        SetArrowVisual(_rightBtn, _rightDown || (kb != null && (kb.rightArrowKey.isPressed || kb.dKey.isPressed)));
    }

    /// <summary>
    /// Tek basparmak (dikey oyunlardaki gibi): saga / sola kisa kaydirma = bir serit (basili tutup kaydirmaya devam
    /// edersen bir serit daha). Basili tutmak = gaz. Ekranin solunda baslayip kipirdamayan dokunus = fren;
    /// soldan baslayan kaydirma yine serit degistirir. Egme modunda serit yerine telefon direksiyon olur.
    /// </summary>
    private void ReadThumb(float topLimit, ref float steer, ref bool gas, ref bool brake)
    {
        float brakeX = Screen.width * BrakeZone;
        bool down = false, extraBrake = false;
        Vector2 pos = default;

        Touchscreen ts = Touchscreen.current;
        if (ts != null)
        {
            bool found = false;
            foreach (TouchControl t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                Vector2 start = t.startPosition.ReadValue();
                if (start.y > topLimit) continue;
                int id = t.touchId.ReadValue();
                if (id == _thumbId) { found = true; down = true; pos = t.position.ReadValue(); continue; }
                if (_thumbId < 0 && !found)
                {
                    _thumbId = id;
                    found = down = true;
                    pos = t.position.ReadValue();
                    BeginThumb(pos, brakeX);
                    continue;
                }
                if (start.x < brakeX) extraBrake = true;    // ikinci parmakla solda fren
            }
            if (!found) _thumbId = -1;
        }
        if (!down)
        {
            Mouse m = Mouse.current;
            if (m != null && m.leftButton.isPressed)
            {
                Vector2 p = m.position.ReadValue();
                bool fresh = !_mouseThumb || m.leftButton.wasPressedThisFrame;
                if (fresh)
                {
                    _mouseThumb = p.y <= topLimit;
                    if (_mouseThumb) BeginThumb(p, brakeX);
                }
                if (_mouseThumb) { down = true; pos = p; }
            }
            else _mouseThumb = false;
        }

        if (down)
        {
            float u = _hud != null ? Mathf.Max(0.01f, _hud.lossyScale.x) : 1f;     // ekran pikseli / kanvas birimi
            float dx = pos.x - _thumbOrigin.x, dy = pos.y - _thumbOrigin.y;
            float th = Mathf.Max(SwipeUnits * u, Screen.width * 0.08f);
            if (!DriveModes.Tilt && Mathf.Abs(dx) > th && Mathf.Abs(dx) > Mathf.Abs(dy) * 1.2f)
            {
                // bir kaydirma = bir serit; ayni yone bir serit daha icin parmak kaldirilir (geri yone hemen olur)
                int dir = dx > 0f ? 1 : -1;
                if (dir != _swipeDir) { ShiftLane(dir); _swipeDir = dir; }
                _thumbOrigin = pos;
                _thumbMoved = true;
            }
            else if (Mathf.Abs(dx) > th * 0.5f) _thumbMoved = true;
        }

        bool brakeHold = down && _thumbLeft && !_thumbMoved && Time.time - _thumbStart > BrakeDelay;
        _thumbBrake = brakeHold || extraBrake;
        if (_thumbBrake) brake = true;
        else if (down && (!_thumbLeft || _thumbMoved)) gas = true;
    }

    private void BeginThumb(Vector2 p, float brakeX)
    {
        _thumbOrigin = p;
        _thumbLeft = p.x < brakeX;
        _thumbMoved = false;
        _swipeDir = 0;
        _thumbStart = Time.time;
    }

    private int NearestLane(float x)
    {
        int best = 0;
        for (int i = 1; i < Lanes.Length; i++)
            if (Mathf.Abs(Lanes[i] - x) < Mathf.Abs(Lanes[best] - x)) best = i;
        return best;
    }

    private void ShiftLane(int dir)
    {
        if (_laneTarget < 0) _laneTarget = NearestLane(_player.position.x);
        int next = Mathf.Clamp(_laneTarget + dir, 0, Lanes.Length - 1);
        if (next == _laneTarget) return;
        _laneTarget = next;
    }

    /// <summary>Serit modunda araba hedef seride kendisi oturur (yumusak, savrulmadan).</summary>
    private float LaneSteer()
    {
        if (_laneTarget < 0) _laneTarget = NearestLane(_player.position.x);
        float diff = Lanes[_laneTarget] - _player.position.x;
        if (Mathf.Abs(diff) < 0.012f) return 0f;
        return Mathf.Clamp(diff / 0.25f, -0.85f, 0.85f);
    }

    private void UpdateThumbVisual(float dt)
    {
        if (_state != State.Running) { _thumbId = -1; _mouseThumb = false; _thumbBrake = false; }
        if (_gasGroup == null || _brakeGroup == null) return;
        // tek basparmak: pedallar sadece gosterge (silik), basilan belirginlesir; butonlarda tam gorunur
        bool thumb = DriveModes.Thumb;
        float k = 1f - Mathf.Exp(-dt * 12f);
        _gasGroup.alpha = Mathf.Lerp(_gasGroup.alpha, !thumb ? 1f : _gas && !_brake ? 0.85f : 0.32f, k);
        _brakeGroup.alpha = Mathf.Lerp(_brakeGroup.alpha, !thumb ? 1f : _brake ? 0.9f : 0.32f, k);
    }

    private void Classify(Vector2 pos, float topLimit, ref float steer, ref bool gas, ref bool brake)
    {
        if (_gasPedal != null && RectTransformUtility.RectangleContainsScreenPoint(_gasPedal, pos, null)) { gas = true; return; }
        if (_brakePedal != null && RectTransformUtility.RectangleContainsScreenPoint(_brakePedal, pos, null)) { brake = true; return; }
        if (pos.y > topLimit || DriveModes.Tilt) return;
        // Traffic Rider: sol altta iki ok; parmak oklarin biraz disina kaysa da sayilir
        if (_leftBtn != null && Near(_leftBtn, pos, 14f)) { steer -= 1f; _leftDown = true; return; }
        if (_rightBtn != null && Near(_rightBtn, pos, 14f)) { steer += 1f; _rightDown = true; }
    }

    private bool Near(RectTransform r, Vector2 screen, float padUnits)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(r, screen, null, out Vector2 l)) return false;
        Rect rr = r.rect;
        rr.xMin -= padUnits; rr.xMax += padUnits; rr.yMin -= padUnits; rr.yMax += padUnits;
        return rr.Contains(l);
    }

    private static void SetArrowVisual(RectTransform r, bool down)
    {
        if (r == null) return;
        float s = Mathf.Lerp(r.localScale.x, down ? 0.88f : 1f, 0.5f);
        r.localScale = new Vector3(s, s, 1f);
        Image img = r.GetComponent<Image>();
        if (img != null) img.color = down ? new Color(1f, 0.8f, 0.25f, 0.85f) : new Color(0.05f, 0.08f, 0.16f, 0.55f);
    }

    private void Steer(float steer, float dt)
    {
        if (steer != 0f && !_steeredOnce)
        {
            _steeredOnce = true;
            if (_hint != null) StartCoroutine(FadeOut(_hint, 0.4f));
        }

        float targetVx = steer * _latMax;
        float acc = steer == 0f ? _latAccel * 1.4f : _latAccel;
        _vx = Mathf.MoveTowards(_vx, targetVx, acc * dt);
    }

    private void Pedals(bool gas, bool brake)
    {
        if (brake) gas = false;   // ikisi birden: fren kazanir
        if (gas && !_gas && _audio != null) _audio.GasDown();
        if (!gas && _gas && _audio != null && _speed > Cruise + 0.6f) _audio.GasUp();
        if (brake && !_brake && _audio != null && _speed > MinSpeed + 0.5f) _audio.BrakeDown();
        _gas = gas;
        _brake = brake;

        float k = 1f - Mathf.Exp(-Time.deltaTime * 10f);
        _gasAmt = Mathf.Lerp(_gasAmt, gas ? 1f : 0f, k);
        bool decel = brake && _speed > MinSpeed + 0.05f;
        _brakeAmt = Mathf.Lerp(_brakeAmt, decel ? 1f : 0f, k);

        SetPedalVisual(_gasPedal, _gasImg, gas);
        SetPedalVisual(_brakePedal, _brakeImg, brake);
    }

    private static void SetPedalVisual(RectTransform r, Image img, bool down)
    {
        if (r == null) return;
        float s = Mathf.Lerp(r.localScale.x, down ? 0.9f : 1f, 0.5f);
        r.localScale = new Vector3(s, s, 1f);
        r.localRotation = Quaternion.Euler(down ? 8f : 0f, 0f, 0f);
        if (img != null) img.color = down ? new Color(0.82f, 0.82f, 0.82f, 1f) : Color.white;
    }

    /// <summary>Seyir hizi: yol boyunca yavasca artar (ama azami hizi gecmez).</summary>
    private float Cruise => Mathf.Min(_maxSpeed - 1.2f, Mathf.Lerp(4.8f, 6.2f, 1f - Mathf.Exp(-_distance / 700f)));

    private void Drive(float dt)
    {
        if (_brake) _speed = Mathf.MoveTowards(_speed, MinSpeed, BrakeDecel * dt);
        else if (_gas)
        {
            // hiz limitsiz: azami hiza kadar arabanin hizlanmasiyla, sonrasinda gaz basili kaldikca yavas yavas artmaya devam eder
            if (_speed < _maxSpeed) _speed = Mathf.MoveTowards(_speed, _maxSpeed, _accel * dt);
            else _speed += _accel * 0.14f * dt / (1f + (_speed / _maxSpeed - 1f) * 1.2f);
        }
        else
        {
            float c = Cruise;
            float rate = _speed > c ? 2.2f : _accel * 0.8f;
            _speed = Mathf.MoveTowards(_speed, c, rate * dt);
        }
    }

    private void UpdateCamera(float dt)
    {
        if (_cam == null || _player == null) return;
        // hizlaninca hafif uzaklasir (hiz hissi), yavaslayinca geri gelir
        float over = Mathf.Clamp01((_speed - 5f) / Mathf.Max(0.5f, _maxSpeed - 5f));
        float targetOrtho = _baseOrtho * (1f + 0.07f * over);
        _cam.orthographicSize = dt > 0f ? Mathf.Lerp(_cam.orthographicSize, targetOrtho, 1f - Mathf.Exp(-dt * 2.5f)) : targetOrtho;
        Vector3 c = _cam.transform.position;
        float y = _player.position.y + _cam.orthographicSize - PlayerFromBottom;
        _cam.transform.position = new Vector3(0f, y, c.z);
    }

    private void RecycleTiles()
    {
        if (_tiles.Count == 0) return;
        float bottom = _cam.transform.position.y - _cam.orthographicSize;
        for (int i = 0; i < _tiles.Count; i++)
        {
            Transform t = _tiles[i].transform;
            if (t.position.y + _tileH * 0.5f < bottom - 0.5f)
            {
                float top = float.MinValue;
                for (int j = 0; j < _tiles.Count; j++) top = Mathf.Max(top, _tiles[j].transform.position.y);
                t.position = new Vector3(0f, top + _tileH, 0f);
            }
        }
    }

    // ------------------------------------------------------------------ efektler
    private float RandomLineX()
    {
        float half = ViewWidth * 0.5f;
        float x = Random.Range(RoadHalf - 0.2f, half);
        return Random.value < 0.5f ? -x : x;
    }

    private void UpdateLines(float dt)
    {
        if (_cam == null) return;
        float strength = Mathf.Clamp01((_speed - (_maxSpeed - 1.6f)) / 1.4f);
        if (_state != State.Running) strength = 0f;
        float camY = _cam.transform.position.y;
        float h = _cam.orthographicSize;
        for (int i = 0; i < _lines.Count; i++)
        {
            SpriteRenderer l = _lines[i];
            Transform t = l.transform;
            // kameraya gore asagi dogru hizla akar
            float rel = t.position.y - camY - _speed * 1.6f * dt;
            if (rel < -h - 1.5f)
            {
                rel = h + Random.Range(0.5f, 3f);
                t.position = new Vector3(RandomLineX(), camY + rel, 0f);
            }
            else
            {
                t.position = new Vector3(t.position.x, camY + rel, 0f);
            }
            float a = Mathf.MoveTowards(l.color.a, strength * 0.28f, dt * 1.5f);
            l.color = new Color(1f, 1f, 1f, a);
        }
    }

    private void BrakeEffects(float dt)
    {
        float lights = Mathf.Max(_brakeAmt, _brake ? 0.55f : 0f);
        if (_brakeL != null) _brakeL.color = new Color(1f, 0.12f, 0.08f, lights * 0.9f);
        if (_brakeR != null) _brakeR.color = new Color(1f, 0.12f, 0.08f, lights * 0.9f);

        bool skidding = _brakeAmt > 0.5f && _speed > MinSpeed + 0.4f;
        if (!skidding) return;
        float now = Time.time;
        Vector3 back = _player.position - _player.up * (_playerHalfH * 0.72f);
        Vector3 side = _player.right * (_playerHalfW * 0.68f);
        if (now >= _nextMark)
        {
            _nextMark = now + 0.035f;
            AddMark(back - side);
            AddMark(back + side);
        }
        if (now >= _nextSmoke)
        {
            _nextSmoke = now + 0.09f;
            Fx.Puff(back + side * (Random.value < 0.5f ? -1f : 1f), Vector2.up, 1, 0.32f);
        }
    }

    private void AddMark(Vector3 pos)
    {
        if (_v3 != null) { _v3.SkidMark(pos, _player.eulerAngles.z); return; }
        Mark m = null;
        for (int i = 0; i < _marks.Count; i++)
            if (!_marks[i].Sr.gameObject.activeSelf) { m = _marks[i]; break; }
        if (m == null)
        {
            SpriteRenderer sr = NewSprite("Skid", _white, -9);
            m = new Mark { Sr = sr };
            _marks.Add(m);
        }
        m.Born = Time.time;
        m.Sr.transform.position = new Vector3(pos.x, pos.y, 0f);
        m.Sr.transform.rotation = _player.rotation;
        m.Sr.transform.localScale = new Vector3(0.085f, 0.2f, 1f);
        m.Sr.color = new Color(0.08f, 0.08f, 0.09f, 0.42f);
        m.Sr.gameObject.SetActive(true);
    }

    private void UpdateMarks()
    {
        if (_cam == null) return;
        float bottom = _cam.transform.position.y - _cam.orthographicSize - 1f;
        float now = Time.time;
        for (int i = 0; i < _marks.Count; i++)
        {
            Mark m = _marks[i];
            if (!m.Sr.gameObject.activeSelf) continue;
            float age = now - m.Born;
            if (m.Sr.transform.position.y < bottom || age > 4f) { m.Sr.gameObject.SetActive(false); continue; }
            float a = 0.42f * Mathf.Clamp01(1f - (age - 2.5f) / 1.5f);
            m.Sr.color = new Color(0.08f, 0.08f, 0.09f, a);
        }
    }

    private void SparkleBurst(Vector3 pos, Color col, int count, float spread)
    {
        if (_v3 != null) { _v3.Sparkle(pos, col, count); return; }
        if (_sparkle == null) return;
        for (int i = 0; i < count; i++)
        {
            SpriteRenderer sr = NewSprite("Sparkle", _sparkle, 45);
            sr.color = col;
            float a = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
            StartCoroutine(SparkleRoutine(sr, pos, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * spread * Random.Range(0.6f, 1f)));
        }
    }

    private IEnumerator SparkleRoutine(SpriteRenderer sr, Vector3 pos, Vector3 offset)
    {
        float t = 0f;
        const float dur = 0.4f;
        float size = Random.Range(0.28f, 0.42f) / Mathf.Max(0.01f, _sparkle.bounds.size.x);
        float rot = Random.Range(-160f, 160f);
        Color c = sr.color;
        while (t < dur && sr != null)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / dur);
            float e = 1f - (1f - u) * (1f - u);
            sr.transform.position = pos + offset * e + new Vector3(0f, _speed * t, 0f);   // arabayla birlikte akar
            float s = size * Mathf.Sin(u * Mathf.PI);
            sr.transform.localScale = new Vector3(s, s, 1f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, rot * u);
            sr.color = new Color(c.r, c.g, c.b, 1f - u * u);
            yield return null;
        }
        if (sr != null) Destroy(sr.gameObject);
    }

    // ------------------------------------------------------------------ trafik / coin uretimi
    private void SpawnAhead()
    {
        float top = _cam.transform.position.y + _cam.orthographicSize;
        while (_nextRowY < top + (_v3 != null ? 32f : 5f))     // 3D'de ufuk uzak: trafik erken uretilir
        {
            SpawnRow(_nextRowY);
            _lastRowY = _nextRowY;
            // siralar arasi bosluk: en kotu durumda (tam gaz) bir serit kaymaya yetecek kadar
            float rel = Mathf.Max(1.5f, Mathf.Max(_maxSpeed, _speed) - TrafficSpeed);
            float laneTime = 0.9f / _latMax + 0.12f;
            float difficulty = Mathf.Clamp01(_distance / 900f);
            float extra = Mathf.Lerp(2.6f, 0.9f, difficulty) + Random.Range(0f, 1.4f);
            _nextRowY += TrafficLength + rel * laneTime + extra;
        }
    }

    private void SpawnRow(float y)
    {
        if (_trafficSprites.Count == 0) return;
        // guvenli serit en fazla bir serit kayar (cift yonde sadece bizim yondeki iki seritte)
        int lo = _twoWay ? 2 : 0;
        _safeLane = Mathf.Clamp(_safeLane + Random.Range(-1, 2), lo, Lanes.Length - 1);

        float difficulty = Mathf.Clamp01(_distance / 900f);
        int maxCars = _twoWay ? 1 : difficulty < 0.15f ? 1 : difficulty < 0.5f ? 2 : 3;
        int count = Random.Range(1, maxCars + 1);

        List<int> free = new List<int>();
        for (int i = lo; i < Lanes.Length; i++) if (i != _safeLane) free.Add(i);
        for (int c = 0; c < count && free.Count > 0; c++)
        {
            int pick = Random.Range(0, free.Count);
            int lane = free[pick];
            free.RemoveAt(pick);
            SpawnTraffic(Lanes[lane], y + Random.Range(-0.35f, 0.35f));
        }

        // coin dizisi: onceki sira ile bu sira arasinda, guvenli seritte
        if (_coinFace != null && Random.value < 0.5f && y - _lastRowY > 3.2f)
        {
            float a = _lastRowY + 1.3f, b = y - 1.3f;
            int n = Mathf.Clamp(Mathf.FloorToInt((b - a) / 0.6f), 2, 6);
            for (int i = 0; i < n; i++) SpawnCoin(new Vector3(Lanes[_safeLane], a + i * 0.6f, 0f), i);
        }
    }

    /// <summary>Cift yonlu yol: sol iki seritten karsi trafik.</summary>
    private void SpawnOncoming()
    {
        if (_trafficSprites.Count == 0) return;
        float top = _cam.transform.position.y + _cam.orthographicSize;
        float ahead = top + (_v3 != null ? 40f : 8f);
        while (_nextOncomingY < ahead)
        {
            float difficulty = Mathf.Clamp01(_distance / 1200f);
            int lane = Random.value < 0.5f ? 0 : 1;
            SpawnTraffic(Lanes[lane], _nextOncomingY, -OncomingSpeed);
            if (difficulty > 0.5f && Random.value < 0.3f) SpawnTraffic(Lanes[1 - lane], _nextOncomingY + Random.Range(3f, 4.5f), -OncomingSpeed);
            _nextOncomingY += Mathf.Lerp(10f, 5f, difficulty) + Random.Range(0f, 4f);
        }
    }

    private void SpawnTraffic(float x, float y, float speed = TrafficSpeed)
    {
        Traffic t = null;
        for (int i = 0; i < _traffic.Count; i++)
            if (!_traffic[i].T.gameObject.activeSelf) { t = _traffic[i]; break; }
        if (t == null)
        {
            SpriteRenderer sr = NewSprite("Traffic", null, 10);
            t = new Traffic { T = sr.transform, Sr = sr };
            _traffic.Add(t);
            if (_v3 != null) _v3.AddTraffic(sr);
        }
        Sprite sp = _trafficSprites[Random.Range(0, _trafficSprites.Count)];
        t.Sr.sprite = sp;
        // trafik sprite'lari 200 PPU; govde boyu ~2.2 (ambulans 2.14) dunya birimi
        float bodyLen = sp.name.Contains("Ambulance") ? 2.14f : 2.2f;
        float k = TrafficLength / bodyLen;
        t.T.localScale = new Vector3(k, k, 1f);
        t.HalfW = (sp.name.Contains("Ambulance") ? 0.96f : 0.92f) * k * 0.5f;
        t.HalfH = TrafficLength * 0.5f;
        t.T.position = new Vector3(x, y, 0f);
        t.Speed = speed;
        t.T.rotation = speed < 0f ? Quaternion.Euler(0f, 0f, 180f) : Quaternion.identity;
        t.Passed = false;
        t.T.gameObject.SetActive(true);
    }

    private void SpawnCoin(Vector3 pos, int index)
    {
        Coin c = null;
        for (int i = 0; i < _coinList.Count; i++)
            if (!_coinList[i].T.gameObject.activeSelf) { c = _coinList[i]; break; }
        if (c == null)
        {
            SpriteRenderer sr = NewSprite("Coin", _coinFace, 5);
            SpriteRenderer glow = NewSprite("Glow", _soft, 4);
            glow.transform.SetParent(sr.transform, false);
            c = new Coin { T = sr.transform, Sr = sr, Glow = glow };
            _coinList.Add(c);
            if (_v3 != null) _v3.AddCoin(sr.transform);
        }
        float baseScale = CoinSize / Mathf.Max(0.01f, _coinFace.bounds.size.x);
        c.T.localScale = new Vector3(baseScale, baseScale, 1f);
        float g = 0.95f / baseScale;   // parilti dunya boyutu ~0.95
        c.Glow.transform.localScale = new Vector3(g, g, 1f);
        c.Glow.color = new Color(1f, 0.85f, 0.3f, 0.38f);
        c.Phase = index * 1.3f + pos.y;      // dizide dalga gibi donsun
        c.T.position = pos;
        c.T.gameObject.SetActive(true);
    }

    private void MoveTraffic(float dt)
    {
        float bottom = _cam.transform.position.y - _cam.orthographicSize - 2f;
        for (int i = 0; i < _traffic.Count; i++)
        {
            Traffic t = _traffic[i];
            if (!t.T.gameObject.activeSelf) continue;
            t.T.position += new Vector3(0f, t.Speed * dt, 0f);
            if (t.T.position.y < bottom) t.T.gameObject.SetActive(false);
        }
    }

    private void AnimateCoins()
    {
        float bottom = _cam != null ? _cam.transform.position.y - _cam.orthographicSize - 1f : float.MinValue;
        int frames = _coinSpin != null ? _coinSpin.Length : 0;
        float time = Time.time;
        for (int i = 0; i < _coinList.Count; i++)
        {
            Coin c = _coinList[i];
            if (!c.T.gameObject.activeSelf) continue;
            if (c.T.position.y < bottom) { c.T.gameObject.SetActive(false); continue; }
            if (frames > 0)
            {
                int f = Mathf.FloorToInt(time * 18f + c.Phase * 3f);
                c.Sr.sprite = _coinSpin[((f % frames) + frames) % frames];
            }
            float pulse = 0.3f + 0.12f * Mathf.Sin(time * 5f + c.Phase);
            c.Glow.color = new Color(1f, 0.85f, 0.3f, pulse);
        }
    }

    // ------------------------------------------------------------------ carpisma / toplama
    private void CheckCoins()
    {
        Vector3 p = _player.position;
        for (int i = 0; i < _coinList.Count; i++)
        {
            Coin c = _coinList[i];
            if (!c.T.gameObject.activeSelf) continue;
            Vector3 d = c.T.position - p;
            if (Mathf.Abs(d.x) < _playerHalfW + 0.14f && Mathf.Abs(d.y) < _playerHalfH + 0.12f)
            {
                c.T.gameObject.SetActive(false);
                _coins++;
                if (_audio != null) _audio.Coin();
                SparkleBurst(c.T.position, new Color(1f, 0.93f, 0.55f, 1f), 5, 0.45f);
                FlyCoin(c.T.position);
            }
        }
    }

    /// <summary>Toplanan coin ekranda donerek sol ustteki sayaca ucar.</summary>
    private void FlyCoin(Vector3 world)
    {
        if (_hud == null || _cam == null || _coinCounter == null)
        {
            if (_coinCounter != null) _coinCounter.SetValue(_coins, false);
            return;
        }
        Vector2 sp = ScreenOf(world);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_hud, sp, null, out Vector2 from))
        {
            _coinCounter.SetValue(_coins, false);
            return;
        }
        Image img = UIKit.NewImage("FlyCoin", _hud, _coinFace, Color.white);
        img.preserveAspect = true;
        RectTransform r = img.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(30f, 30f);
        r.anchoredPosition = from;
        StartCoroutine(FlyRoutine(img, from, _coins));
    }

    private IEnumerator FlyRoutine(Image img, Vector2 from, int value)
    {
        RectTransform r = img.rectTransform;
        RectTransform target = _coinCounter.IconRect;
        float t = 0f;
        const float dur = 0.5f;
        Vector2 side = new Vector2(Random.Range(40f, 80f) * (from.x > 0f ? 1f : -1f), Random.Range(10f, 50f));
        int frames = _coinSpin != null ? _coinSpin.Length : 0;
        while (t < dur && img != null)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / dur);
            Vector2 to = target != null ? (Vector2)_hud.InverseTransformPoint(target.position) : from;
            float e = u * u * (3f - 2f * u);
            // hafif yay cizerek gider
            Vector2 mid = Vector2.Lerp(from, to, 0.35f) + side;
            Vector2 a = Vector2.Lerp(from, mid, e), b = Vector2.Lerp(mid, to, e);
            r.anchoredPosition = Vector2.Lerp(a, b, e);
            float s = Mathf.Lerp(1.15f, 0.8f, u);
            r.localScale = new Vector3(s, s, 1f);
            if (frames > 0) img.sprite = _coinSpin[Mathf.FloorToInt(t * 30f) % frames];
            yield return null;
        }
        if (img != null) Destroy(img.gameObject);
        if (_coinCounter != null)
        {
            _coinCounter.SetValue(value, false);
            _coinCounter.Bump();
        }
    }

    private void CheckCrash()
    {
        Vector3 p = _player.position;
        float pw = _playerHalfW * 0.9f, ph = _playerHalfH * 0.9f;
        for (int i = 0; i < _traffic.Count; i++)
        {
            Traffic t = _traffic[i];
            if (!t.T.gameObject.activeSelf) continue;
            Vector3 d = t.T.position - p;
            float tw = t.HalfW * 0.92f, th = t.HalfH * 0.9f;
            if (Mathf.Abs(d.x) < pw + tw && Mathf.Abs(d.y) < ph + th && Time.time >= _ghostUntil)
            {
                if (_mode == DriveModes.Mode.TimeTrial) SoftCrash(t);
                else StartCoroutine(CrashRoutine(t));
                return;
            }

            // yakin gecis: arabanin tamamen arkada kaldigi an, yan bosluk azsa ve 100 km/s ustundeysek bonus
            if (!t.Passed && t.T.position.y + t.HalfH < p.y - _playerHalfH)
            {
                t.Passed = true;
                float gapX = Mathf.Abs(d.x) - (_playerHalfW + t.HalfW);
                if (gapX < CloseGap && Kmh >= ClosePassKmh && Time.time >= _ghostUntil) ClosePass(p, t.Speed < 0f, Mathf.Sign(d.x));
            }
        }
    }

    private void ClosePass(Vector3 p, bool oncoming, float side)
    {
        _closePasses++;
        _combo = Time.time - _lastClose < ComboWindow ? _combo + 1 : 1;
        _lastClose = Time.time;
        _bestCombo = Mathf.Max(_bestCombo, _combo);
        int mult = Mathf.Min(_combo, 5);
        int pts = (oncoming ? 60 : 40) * mult;
        _points += pts;
        if (_mode == DriveModes.Mode.TimeTrial) _timeLeft += 0.2f;
        if (_audio != null) _audio.NearMiss(side);
        string txt = (_combo > 1 ? "CLOSE PASS x" + _combo : "CLOSE PASS") + "  +" + pts;
        Popup(p + new Vector3(0f, 0.9f, 0f), txt, oncoming ? new Color32(255, 196, 90, 255) : new Color32(120, 220, 255, 255), _combo > 1 ? 18f : 16f);
        if (_combo > 1 && _comboText != null)
        {
            _comboText.text = "COMBO x" + _combo;
            _comboShow = ComboWindow;
            _comboText.rectTransform.localScale = Vector3.one * 1.35f;
        }
    }

    /// <summary>Zamana karsi: carpisma kosuyu bitirmez, sure kaybettirir.</summary>
    private void SoftCrash(Traffic hit)
    {
        if (_audio != null) _audio.Crash();
        GameSettings.Vibrate();
        Fx.Shake(0.22f, 0.4f);
        Fx.Flash(new Color(1f, 0.2f, 0.1f, 0.3f), 0.3f);
        Vector3 hitPos = (_player.position + hit.T.position) * 0.5f;
        SparkleBurst(hitPos, new Color(1f, 0.75f, 0.35f, 1f), 7, 0.8f);
        Debris(hitPos);
        hit.T.gameObject.SetActive(false);
        _speed = Mathf.Max(MinSpeed, Cruise * 0.55f);
        _combo = 0;
        _timeLeft = Mathf.Max(0f, _timeLeft - CrashTimePenalty);
        _ghostUntil = Time.time + 1.8f;
        Popup(_player.position + new Vector3(0f, 1f, 0f), "-" + Mathf.RoundToInt(CrashTimePenalty) + " S", new Color32(255, 110, 90, 255), 20f);
    }

    private IEnumerator CrashRoutine(Traffic hit)
    {
        _state = State.Crashed;
        _gas = _brake = false;
        _gasAmt = 0f;
        _brakeAmt = 0f;
        if (_audio != null) _audio.Crash();
        GameSettings.Vibrate();
        Fx.Shake(0.28f, 0.5f);
        Fx.Flash(new Color(1f, 0.2f, 0.1f, 0.35f), 0.35f);
        StartCoroutine(Fx.SlowMo(0.35f, 0.45f));

        Vector3 hitPos = (_player.position + hit.T.position) * 0.5f;
        SparkleBurst(hitPos, new Color(1f, 0.75f, 0.35f, 1f), 7, 0.8f);
        for (int i = 0; i < 4; i++) Fx.Puff(hitPos, Random.insideUnitCircle.normalized, 1, 0.45f);
        Debris(hitPos);

        float side = Mathf.Sign(_player.position.x - hit.T.position.x);
        if (side == 0f) side = 1f;
        float t = 0f;
        float spin = side * Random.Range(160f, 260f);
        while (t < 0.7f)
        {
            float dt = Time.deltaTime;
            t += dt;
            float k = 1f - t / 0.7f;
            _player.position += new Vector3(side * 1.6f * k * dt, _speed * 0.25f * k * dt, 0f);
            _player.rotation *= Quaternion.Euler(0f, 0f, spin * k * dt);
            hit.T.position += new Vector3(-side * 0.5f * k * dt, 0f, 0f);
            hit.T.rotation *= Quaternion.Euler(0f, 0f, -spin * 0.25f * k * dt);
            yield return null;
        }
        _speed = 0f;
        yield return new WaitForSeconds(0.3f);
        GameOver();
    }

    /// <summary>Carpismada etrafa sacilan kucuk parcalar (cam + kaporta).</summary>
    private void Debris(Vector3 pos)
    {
        if (_v3 != null) { _v3.Debris(pos); return; }
        Color[] cols = { new Color(0.72f, 0.86f, 1f, 0.95f), new Color(0.2f, 0.2f, 0.22f, 1f), _playerSr != null ? new Color(0.9f, 0.9f, 0.9f, 1f) : Color.white };
        for (int i = 0; i < 12; i++)
        {
            SpriteRenderer sr = NewSprite("Debris", _white, 30);
            sr.color = cols[i % cols.Length];
            float s = Random.Range(0.05f, 0.11f);
            sr.transform.localScale = new Vector3(s, s * Random.Range(0.5f, 1.4f), 1f);
            sr.transform.position = pos;
            Vector2 v = Random.insideUnitCircle.normalized * Random.Range(1.4f, 3.2f);
            StartCoroutine(DebrisRoutine(sr, v, Random.Range(-720f, 720f)));
        }
    }

    private static IEnumerator DebrisRoutine(SpriteRenderer sr, Vector2 v, float spin)
    {
        float t = 0f;
        const float life = 0.9f;
        Color c = sr.color;
        while (t < life && sr != null)
        {
            float dt = Time.deltaTime;
            t += dt;
            v *= 1f - Mathf.Min(1f, dt * 3.5f);
            sr.transform.position += (Vector3)(v * dt);
            sr.transform.rotation *= Quaternion.Euler(0f, 0f, spin * dt);
            sr.color = new Color(c.r, c.g, c.b, c.a * (1f - Mathf.Clamp01((t - 0.5f) / 0.4f)));
            yield return null;
        }
        if (sr != null) Destroy(sr.gameObject);
    }

    // ------------------------------------------------------------------ arayuz
    private void BuildHud()
    {
        GameObject go = new GameObject("DriverHud");
        go.transform.SetParent(transform, false);
        UIKit.CreateCanvas(go, 50);
        _hud = (RectTransform)go.transform;
        Canvas.ForceUpdateCanvases();
        float safeTop = UIKit.SafeTop(_hud);
        float safeBottom = UIKit.SafeBottom(_hud);

        // sol ust: bu turda toplanan coin (menudeki ile ayni kapsul)
        _coinCounter = CoinCounter.Create(_hud, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -14f - safeTop), 23f, null, false);      // kucuk: yolu kapatmasin

        // orta ust: puan + mesafe / en iyi, sure, gorev
        _distText = UIKit.NewText("Score", _hud, "0", 30f, Color.white, TextAlignmentOptions.Center, false);
        _distText.outlineWidth = 0.22f;
        _distText.outlineColor = new Color32(10, 18, 44, 255);
        UIKit.Place(_distText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(190f, 36f), new Vector2(0f, -10f - safeTop));
        _subText = UIKit.NewText("Sub", _hud, "", 11f, new Color(1f, 0.86f, 0.4f, 0.95f), TextAlignmentOptions.Center, true);
        UIKit.Place(_subText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(220f, 16f), new Vector2(0f, -44f - safeTop));
        _timeText = UIKit.NewText("Time", _hud, "", 22f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Place(_timeText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(160f, 28f), new Vector2(0f, -62f - safeTop));
        _missionText = UIKit.NewText("Mission", _hud, "", 11f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Place(_missionText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(300f, 32f), new Vector2(0f, -92f - safeTop));
        _comboText = UIKit.NewText("Combo", _hud, "", 24f, new Color32(255, 214, 90, 255), TextAlignmentOptions.Center, true);
        UIKit.Place(_comboText.rectTransform, new Vector2(0.5f, 0.74f), new Vector2(0.5f, 0.5f), new Vector2(240f, 34f), Vector2.zero);
        _oppText = UIKit.NewText("Opposite", _hud, "OPPOSITE LANE  x2", 13f, new Color32(255, 150, 90, 255), TextAlignmentOptions.Center, true);
        UIKit.Place(_oppText.rectTransform, new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.5f), new Vector2(240f, 20f), Vector2.zero);
        _oppText.gameObject.SetActive(false);

        // sag ust: pause
        Button pause = UIKit.IconButton(_hud, "ui_btn_pause", 42f, Pause);
        UIKit.Place((RectTransform)pause.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(42f, 42f), new Vector2(-10f, -10f - safeTop));

        // alt (Traffic Rider): sol = sola / saga oklari, orta = hiz gostergesi, sag = fren + gaz
        float by = 14f + safeBottom;
        _leftBtn = ArrowButton("Left", new Vector2(12f + 28f, by + 30f), true);
        _rightBtn = ArrowButton("Right", new Vector2(12f + 56f + 8f + 28f, by + 30f), false);

        _gasImg = UIKit.NewImage("Gas", _hud, Resources.Load<Sprite>("Driver/UI/pedal_gas"), Color.white);
        _gasImg.preserveAspect = true;
        _gasPedal = _gasImg.rectTransform;
        UIKit.Place(_gasPedal, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(54f, 88f), new Vector2(-12f - 27f, by + 44f));
        PedalLabel(_gasPedal, "GAS", new Color32(120, 235, 130, 255));

        _brakeImg = UIKit.NewImage("Brake", _hud, Resources.Load<Sprite>("Driver/UI/pedal_brake"), Color.white);
        _brakeImg.preserveAspect = true;
        _brakePedal = _brakeImg.rectTransform;
        UIKit.Place(_brakePedal, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(56f, 50f), new Vector2(-12f - 54f - 8f - 28f, by + 25f));
        PedalLabel(_brakePedal, "BRAKE", new Color32(255, 120, 110, 255));

        BuildGauge(by);

        // ortada buyuk yazi (geri sayim)
        _centerText = UIKit.NewText("Center", _hud, "", 64f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Place(_centerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(300f, 90f), new Vector2(0f, 60f));

        // ilk birkac oyunda kontrol ipucu
        int runs = PlayerPrefs.GetInt(RunsKey, 0);
        if (runs < 3)
        {
            RectTransform hint = UIKit.NewRect("Hint", _hud);
            UIKit.Stretch(hint);
            _hint = hint.gameObject.AddComponent<CanvasGroup>();
            _hint.blocksRaycasts = false;
            _hint.interactable = false;
            _hintText1 = UIKit.NewText("Text", hint, "", 15f, Color.white, TextAlignmentOptions.Center, true);
            UIKit.Place(_hintText1.rectTransform, new Vector2(0.5f, 0.42f), new Vector2(0.5f, 0.5f), new Vector2(320f, 24f), Vector2.zero);
            _hintText2 = UIKit.NewText("Text2", hint, "", 10f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Center, true);
            UIKit.Place(_hintText2.rectTransform, new Vector2(0.5f, 0.42f), new Vector2(0.5f, 0.5f), new Vector2(340f, 18f), new Vector2(0f, -20f));
        }

        _gasGroup = _gasPedal.gameObject.AddComponent<CanvasGroup>();
        _brakeGroup = _brakePedal.gameObject.AddComponent<CanvasGroup>();
        _gasGroup.blocksRaycasts = _brakeGroup.blocksRaycasts = false;
        _gasGroup.interactable = _brakeGroup.interactable = false;
    }

    private RectTransform ArrowButton(string name, Vector2 pos, bool left)
    {
        Image plate = UIKit.NewImage(name, _hud, UIKit.GetSprite("ui_round"), new Color(0.05f, 0.08f, 0.16f, 0.55f));
        plate.type = Image.Type.Sliced;
        plate.pixelsPerUnitMultiplier = 2.5f;
        RectTransform r = plate.rectTransform;
        UIKit.Place(r, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(56f, 60f), pos);
        Image g = UIKit.NewIcon("Arrow", r, "ui_g_next", 34f);
        UIKit.Place(g.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(34f, 34f), Vector2.zero);
        if (left) g.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        return r;
    }

    /// <summary>Moda gore HUD: sure / gorev satiri, egme modunda oklar gizli.</summary>
    private void ApplyHudMode()
    {
        if (_timeText != null) _timeText.gameObject.SetActive(_timed);
        if (_missionText != null) _missionText.gameObject.SetActive(_mission != null);
        bool buttons = !DriveModes.Thumb;
        if (_leftBtn != null) _leftBtn.gameObject.SetActive(buttons);
        if (_rightBtn != null) _rightBtn.gameObject.SetActive(buttons);
        float safeTop = UIKit.SafeTop(_hud), safeBottom = UIKit.SafeBottom(_hud);
        float by = 14f + safeBottom;
        if (_gasPedal != null && _brakePedal != null)
        {
            if (buttons)
            {
                UIKit.Place(_gasPedal, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(54f, 88f), new Vector2(-12f - 27f, by + 44f));
                UIKit.Place(_brakePedal, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(56f, 50f), new Vector2(-12f - 54f - 8f - 28f, by + 25f));
            }
            else
            {
                // tek basparmak: fren solda (fren bolgesinin ortasi), gaz sagda; orta boy, silik
                UIKit.Place(_brakePedal, new Vector2(BrakeZone * 0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(50f, 44f), new Vector2(0f, by + 22f));
                UIKit.Place(_gasPedal, new Vector2(1f - BrakeZone * 0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(42f, 68f), new Vector2(0f, by + 34f));
            }
            if (_gasGroup != null) _gasGroup.alpha = buttons ? 1f : 0.32f;
            if (_brakeGroup != null) _brakeGroup.alpha = buttons ? 1f : 0.32f;
        }
        if (_gaugeRoot != null)
        {
            // butonlarda alt orta (iki basparmak arasi); tek elde sag ust (parmagin altinda kalmasin)
            if (buttons)
            {
                UIKit.Place(_gaugeRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(84f, 84f), new Vector2(0f, 14f + safeBottom - 4f));
                _gaugeRoot.localScale = Vector3.one;
            }
            else
            {
                UIKit.Place(_gaugeRoot, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(84f, 84f), new Vector2(-6f, -56f - safeTop));
                _gaugeRoot.localScale = Vector3.one * 0.74f;
            }
        }
        if (_missionText != null)
        {
            _missionText.enableAutoSizing = true;
            _missionText.fontSizeMin = 8f;
            _missionText.fontSizeMax = 11f;
            UIKit.Place(_missionText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(buttons ? 300f : 210f, 40f),
                new Vector2(0f, (_timed ? -92f : -62f) - safeTop));
        }
        if (_hintText1 != null)
        {
            DriveModes.Control c = DriveModes.Controls;
            _hintText1.text = c == DriveModes.Control.Buttons ? "ARROWS = STEER" : c == DriveModes.Control.Tilt ? "HOLD = GAS   ·   TILT = STEER" : "SWIPE = CHANGE LANE   ·   HOLD = GAS";
            _hintText2.text = c == DriveModes.Control.Buttons ? "PASS CARS CLOSELY ABOVE 100 KM/H FOR BONUS" : "HOLD THE LEFT SIDE = BRAKE";
        }
        UpdateHud();
    }

    private static void PedalLabel(RectTransform pedal, string text, Color col)
    {
        TMP_Text t = UIKit.NewText("Label", pedal, text, 9f, col, TextAlignmentOptions.Center, true);
        UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(80f, 12f), new Vector2(0f, 1f));
    }

    private void BuildGauge(float bottomY)
    {
        const float size = 84f;
        Image bg = UIKit.NewImage("Gauge", _hud, Resources.Load<Sprite>("Driver/UI/gauge_bg"), Color.white);
        bg.preserveAspect = true;
        UIKit.Place(bg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(size, size), new Vector2(0f, bottomY - 4f));
        _gaugeRoot = bg.rectTransform;

        _gaugeArc = UIKit.NewImage("Arc", bg.rectTransform, Resources.Load<Sprite>("Driver/UI/gauge_arc"), Color.white);
        UIKit.Stretch(_gaugeArc.rectTransform);
        _gaugeArc.type = Image.Type.Filled;
        _gaugeArc.fillMethod = Image.FillMethod.Radial360;
        _gaugeArc.fillOrigin = (int)Image.Origin360.Bottom;
        _gaugeArc.fillClockwise = true;
        _gaugeArc.fillAmount = 0.125f;

        Image needle = UIKit.NewImage("Needle", bg.rectTransform, Resources.Load<Sprite>("Driver/UI/gauge_needle"), Color.white);
        needle.preserveAspect = true;
        _needle = needle.rectTransform;
        UIKit.Place(_needle, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(size * 40f / 300f, size), Vector2.zero);
        _needle.localRotation = Quaternion.Euler(0f, 0f, 135f);

        _gaugeText = UIKit.NewText("Kmh", bg.rectTransform, "0", 17f, Color.white, TextAlignmentOptions.Center, false);
        UIKit.Place(_gaugeText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(60f, 20f), new Vector2(0f, size * 0.11f));
        TMP_Text unit = UIKit.NewText("Unit", bg.rectTransform, "KM/H", 7f, new Color(0.75f, 0.82f, 0.95f, 0.9f), TextAlignmentOptions.Center, false);
        UIKit.Place(unit.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(60f, 10f), new Vector2(0f, size * 0.05f));
    }

    private void UpdateHud()
    {
        _distText.text = ScoreValue.ToString("N0");
        float km = Meters / 1000f;
        int best = _hudBest;
        if (_subText != null)
            _subText.text = DriveModes.ModeTitle(_mode) + "   " + km.ToString("0.00") + " KM" + (best > 0 && _mode != DriveModes.Mode.Mission ? "   BEST " + best.ToString("N0") : "");
        if (_timeText != null && _timed)
        {
            int sec = Mathf.CeilToInt(Mathf.Max(0f, _timeLeft));
            _timeText.text = "<size=60%>TIME</size> " + sec;
            _timeText.color = _timeLeft <= 10f && Mathf.Repeat(Time.time * 2f, 1f) < 0.5f ? new Color(1f, 0.35f, 0.31f, 1f) : Color.white;
        }
        if (_missionText != null && _mission != null)
        {
            int val = Mathf.Min(_mission.Target, Mathf.FloorToInt(MissionValue));
            _missionText.text = "<color=#FFD65A>MISSION " + (_missionIdx + 1) + "</color>  " + _mission.Title + "\n<size=120%>" + val.ToString("N0") + " / " + _mission.Target.ToString("N0") + DriveModes.GoalUnit(_mission.Goal) + "</size>";
        }
        if (_comboText != null)
        {
            _comboShow -= Time.deltaTime;
            float a = Mathf.Clamp01(_comboShow / 0.6f);
            _comboText.alpha = a;
            float s = Mathf.Lerp(_comboText.rectTransform.localScale.x, 1f, 1f - Mathf.Exp(-Time.deltaTime * 10f));
            _comboText.rectTransform.localScale = new Vector3(s, s, 1f);
        }
        if (_oppText != null)
        {
            bool on = _inOpposite && _state == State.Running;
            if (_oppText.gameObject.activeSelf != on) _oppText.gameObject.SetActive(on);
            if (on) _oppText.alpha = 0.65f + 0.35f * Mathf.Sin(Time.time * 9f);
        }
        float kmh = _speed * MetersPerUnit * 3.6f;
        float f = Mathf.Clamp01(kmh / GaugeMaxKmh);
        if (_gaugeArc != null) _gaugeArc.fillAmount = 0.125f + f * 0.75f;
        if (_needle != null) _needle.localRotation = Quaternion.Euler(0f, 0f, 135f - 270f * f);
        if (_gaugeText != null) _gaugeText.text = Mathf.RoundToInt(kmh).ToString();
    }

    private int Meters => Mathf.FloorToInt(_distance * MetersPerUnit);
    private int ScoreValue => Mathf.RoundToInt(_points);
    private float Kmh => _speed * MetersPerUnit * 3.6f;

    /// <summary>Traffic Rider puani: mesafe x hiz carpani; karsi seritte (100 km/s ustu) x2.</summary>
    private void Score(float dt)
    {
        float meters = _speed * dt * MetersPerUnit;
        float kmh = Kmh;
        if (kmh > _topKmh) _topKmh = kmh;
        float mul = 1f + Mathf.Max(0f, kmh - ClosePassKmh) / 100f;
        _inOpposite = _twoWay && _player.position.x < 0f && kmh >= ClosePassKmh;
        if (_inOpposite)
        {
            mul += 1f;
            _oppMeters += meters;
        }
        _points += meters * mul;
    }

    private float MissionValue
    {
        get
        {
            if (_mission == null) return 0f;
            switch (_mission.Goal)
            {
                case DriveModes.Goal.Distance: return Meters;
                case DriveModes.Goal.ClosePasses: return _closePasses;
                case DriveModes.Goal.OppositeMeters: return _oppMeters;
                case DriveModes.Goal.TopSpeed: return _topKmh;
                case DriveModes.Goal.Coins: return _coins;
                case DriveModes.Goal.Checkpoints: return _cpCount;
                case DriveModes.Goal.Combo: return _bestCombo;
                default: return 0f;
            }
        }
    }

    // ------------------------------------------------------------------ checkpoint / sure / gorev
    private void PlaceCheckpoint(float y)
    {
        _nextCpY = y;
        if (_v3 != null) { _v3.ShowCheckpoint(y); return; }
        if (_cpLine == null)
        {
            _cpLine = NewSprite("Checkpoint", _white, -8);
            _cpLine.color = new Color(0.3f, 1f, 0.45f, 0.75f);
        }
        _cpLine.transform.position = new Vector3(0f, y, 0f);
        _cpLine.transform.localScale = new Vector3(RoadHalf * 2f * 4f / 4f, 0.25f, 1f);
        _cpLine.gameObject.SetActive(true);
    }

    private void UpdateCheckpoints()
    {
        if (!_checkpoints || _player.position.y < _nextCpY) return;
        _cpCount++;
        string txt = "CHECKPOINT!";
        if (_timed)
        {
            _timeLeft += CheckpointBonus;
            txt += "  +" + Mathf.RoundToInt(CheckpointBonus) + " S";
        }
        _points += 500f;
        if (_audio != null) _audio.Revive();
        Popup(_player.position + new Vector3(0f, 1.2f, 0f), txt, new Color32(120, 255, 140, 255), 20f);
        PlaceCheckpoint(_nextCpY + CheckpointMeters / MetersPerUnit);
    }

    private void TickTimer(float dt)
    {
        if (!_timed) return;
        _timeLeft -= dt;
        if (_timeLeft > 0f) return;
        _timeLeft = 0f;
        if (_mission != null && MissionValue >= _mission.Target) return;
        TimeUp();
    }

    private void TimeUp()
    {
        _state = State.Over;
        _gas = _brake = false;
        _speed = 0f;
        if (_audio != null) _audio.StopAll();
        GuideIdle.End();
        Guide.Hide();
        MonetizationConfig cfg = AdManager.Config;
        if (!_revived && cfg != null && _runTime >= cfg.reviveMinRunSec &&
            RewardedAdController.ShowOfferPanel(AdPlacements.Revive, "TIME'S UP!",
                "Watch a short ad for <color=#FFD246>+" + ReviveSeconds + " SECONDS</color>", "+" + ReviveSeconds + " SEC", 900,
                () => { _timeLeft = ReviveSeconds; Revive(); }, FinishGameOver))
            return;
        FinishGameOver();
    }

    private const int ReviveSeconds = 15;       // sure bitince reklamla kazanilan ek sure

    private void CheckMission()
    {
        if (_mission == null || _missionDone) return;
        if (MissionValue < _mission.Target) return;
        _missionDone = true;
        StartCoroutine(MissionCompleteRoutine());
    }

    private IEnumerator MissionCompleteRoutine()
    {
        _state = State.Over;
        _gas = false;
        Popup(_player.position + new Vector3(0f, 1.2f, 0f), "MISSION COMPLETE!", new Color32(255, 214, 90, 255), 22f);
        float t = 0f;
        while (t < 1.1f)
        {
            t += Time.deltaTime;
            _speed = Mathf.MoveTowards(_speed, 0f, 6f * Time.deltaTime);
            Vector3 p = _player.position;
            _player.position = new Vector3(p.x, p.y + _speed * Time.deltaTime, p.z);
            yield return null;
        }
        if (_audio != null) _audio.StopAll();
        GuideIdle.End();
        Guide.Hide();
        FinishGameOver();
    }

    /// <summary>Dunya noktasinin ekran pikseli (3D gorunumde 3D kameradan).</summary>
    private Vector2 ScreenOf(Vector3 world)
    {
        if (_v3 != null)
        {
            Vector2? s = _v3.BoardToScreen(world, 1.2f);
            if (s.HasValue) return s.Value;
        }
        return _cam.WorldToScreenPoint(world);
    }

    private void Popup(Vector3 world, string text, Color col, float size)
    {
        if (_hud == null || _cam == null) return;
        Vector2 sp = ScreenOf(world);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_hud, sp, null, out Vector2 local)) return;
        TMP_Text t = UIKit.NewText("Popup", _hud, text, size, col, TextAlignmentOptions.Center, true);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        t.rectTransform.sizeDelta = new Vector2(220f, 30f);
        t.rectTransform.anchoredPosition = local;
        StartCoroutine(PopupRoutine(t));
    }

    private static IEnumerator PopupRoutine(TMP_Text t)
    {
        RectTransform r = t.rectTransform;
        Vector2 start = r.anchoredPosition;
        Color c = t.color;
        float time = 0f;
        while (time < 0.7f && t != null)
        {
            time += Time.unscaledDeltaTime;
            float u = time / 0.7f;
            r.anchoredPosition = start + new Vector2(0f, 40f * u);
            float s = u < 0.15f ? Mathf.Lerp(0.6f, 1.15f, u / 0.15f) : Mathf.Lerp(1.15f, 1f, (u - 0.15f) / 0.85f);
            r.localScale = new Vector3(s, s, 1f);
            t.color = new Color(c.r, c.g, c.b, u < 0.6f ? 1f : 1f - (u - 0.6f) / 0.4f);
            yield return null;
        }
        if (t != null) Destroy(t.gameObject);
    }

    private IEnumerator Countdown()
    {
        _state = State.Countdown;
        UpdateHud();
        string[] steps = { "3", "2", "1", "GO!" };
        for (int i = 0; i < steps.Length; i++)
        {
            _centerText.text = steps[i];
            _centerText.color = i == 3 ? new Color32(120, 230, 120, 255) : Color.white;
            if (_audio != null) _audio.Countdown(i == 3);
            float t = 0f;
            while (t < 0.6f)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / 0.6f);
                float s = Mathf.LerpUnclamped(1.6f, 1f, UIPanelUtil.EaseOutBack(Mathf.Clamp01(u * 2f)));
                _centerText.rectTransform.localScale = new Vector3(s, s, 1f);
                _centerText.alpha = u < 0.75f ? 1f : 1f - (u - 0.75f) / 0.25f;
                yield return null;
            }
            if (i == 2)
            {
                _state = State.Running;
                _speed = Cruise * 0.6f;
                AdManager.LevelStart("driver_" + _mode.ToString().ToLowerInvariant(), Mathf.Max(0, _missionIdx));
                StartCoach();
            }
        }
        _centerText.text = "";
    }

    private static IEnumerator FadeOut(CanvasGroup g, float dur)
    {
        float t = 0f;
        while (t < dur && g != null)
        {
            t += Time.unscaledDeltaTime;
            g.alpha = 1f - t / dur;
            yield return null;
        }
        if (g != null) Destroy(g.gameObject);
    }

    // ------------------------------------------------------------------ paneller
    private void Pause()
    {
        if (_panel != null || _state == State.Over || _state == State.Crashed || _state == State.Select) return;
        Time.timeScale = 0f;
        _panel = KitPanel.Create("DriverPause", 900, "PAUSED", true, true, Resume);
        _panel.Closed = () => _panel = null;
        RectTransform v = _panel.NewView("Main");
        _panel.Y = KitPanel.TopPad + 6f;
        PauseKit.AddButtons(_panel, v, Resume, Restart, () => SettingsPanel.Show(true), ExitToMenu, PauseKit.GoCareer);
        _panel.SetHeight(_panel.Y + 14f);
    }

    private void Resume()
    {
        if (_panel != null) _panel.Close();
        Time.timeScale = 1f;
    }

    private void GameOver()
    {
        _state = State.Over;
        if (_audio != null) _audio.StopAll();
        GuideIdle.End();
        Guide.Hide();

        // odullu "devam": kosu basina en fazla bir kez, cok kisa kosularda teklif yok
        MonetizationConfig cfg = AdManager.Config;
        if (!_revived && cfg != null && _runTime >= cfg.reviveMinRunSec &&
            RewardedAdController.ShowOfferPanel(AdPlacements.Revive, "CRASHED!",
                "Watch a short ad to keep driving\nfrom right here - " + ScoreValue.ToString("N0") + " points so far!",
                "CONTINUE", 900, Revive, FinishGameOver))
            return;
        FinishGameOver();
    }

    /// <summary>Reklam izlendi: yolu temizle, seride ortala, kisa dokunulmazlikla devam et.</summary>
    private void Revive()
    {
        if (this == null || _player == null) return;
        _revived = true;
        Time.timeScale = 1f;
        Vector3 p = _player.position;
        for (int i = 0; i < _traffic.Count; i++)
        {
            Traffic t = _traffic[i];
            if (!t.T.gameObject.activeSelf) continue;
            float dy = t.T.position.y - p.y;
            if (dy > -3f && dy < (t.Speed < 0f ? 26f : 9f)) t.T.gameObject.SetActive(false);
        }
        int lane = _twoWay ? 2 : 0;
        for (int i = lane + 1; i < Lanes.Length; i++)
            if (Mathf.Abs(Lanes[i] - p.x) < Mathf.Abs(Lanes[lane] - p.x)) lane = i;
        _player.position = new Vector3(Lanes[lane], p.y, p.z);
        _player.rotation = Quaternion.identity;
        _laneTarget = lane;
        _vx = 0f;
        _speed = Cruise;
        _gas = _brake = false;
        _ghostUntil = Time.time + 2.2f;
        if (_audio != null) _audio.Revive();
        Popup(_player.position + new Vector3(0f, 1f, 0f), "KEEP GOING!", new Color32(120, 255, 140, 255), 18f);
        _state = State.Running;
        StartIdle();
    }

    // ------------------------------------------------------------------ kilavuz
    /// <summary>Ilk iki kosuda kontrolleri el ile anlatir; her kosuda bosta tepkileri baslatir.</summary>
    private void StartCoach()
    {
        // Yalnizca ilk kosuda, tek ipucu: serit degistirme. (Eskiden 4-5 balon arka arkaya cikiyor, yol akarken
        // okunmuyordu; gaz / fren zaten alttaki silik yazida ve pedal isaretlerinde duruyor.)
        if (GuideProgress.Enabled && (PlayerPrefs.GetInt(RunsKey, 0) < 1 || GuideProgress.Force))
        {
            GuideTarget pad = GuideTarget.Screen01(0.62f, 0.26f);
            GuideStep step;
            if (!DriveModes.Thumb)
                step = new GuideStep { Target = GuideTarget.Rect(_rightBtn), Gesture = GuideGesture.Hold, Text = "USE THE ARROWS\nTO CHANGE LANES!" };
            else if (DriveModes.Tilt)
                step = new GuideStep { Target = GuideTarget.Screen01(0.5f, 0.45f), Gesture = GuideGesture.None, Text = "TILT YOUR PHONE\nTO CHANGE LANES!" };
            else
                step = new GuideStep { Target = pad, Gesture = GuideGesture.Swipe, SwipeDir = Vector2.right, SwipeBothWays = true, SwipeLength = 70f, Text = "SWIPE LEFT OR RIGHT\nTO CHANGE LANES!" };
            Guide.Sequence(this, new[] { step }, 2.6f);
            _ghostUntil = Mathf.Max(_ghostUntil, Time.time + 3.2f);     // ipucu okunurken carpma sayilmaz
        }
        StartIdle();
    }

    private void StartIdle()
    {
        GuideIdle.Begin(new IdleProfile
        {
            HintAfter = 12f,
            FunAfter = 45f,
            FunRepeat = 60f,
            Active = () => _state == State.Running && _panel == null && Time.timeScale > 0f,
            Hint = () => Guide.Show(new GuideStep
            {
                Target = DriveModes.Tilt ? GuideTarget.Screen01(0.5f, 0.45f) : DriveModes.Thumb || _rightBtn == null ? GuideTarget.Screen01(0.62f, 0.26f) : GuideTarget.Rect(_rightBtn),
                Gesture = DriveModes.Tilt ? GuideGesture.None : DriveModes.Thumb ? GuideGesture.Swipe : GuideGesture.Tap,
                SwipeDir = Vector2.right,
                SwipeBothWays = true,
                SwipeLength = 70f,
                Text = DriveModes.Tilt ? "TILT YOUR PHONE\nTO CHANGE LANES!" : DriveModes.Thumb ? "SWIPE LEFT OR RIGHT\nTO CHANGE LANES!" : "USE THE ARROWS\nTO CHANGE LANES!",
                DismissOn = GuideDismiss.AnyPress,
                AutoHideAfter = 4f
            }, "idle"),
            Fun = () =>
            {
                GuideFun.Honk(this);
                Guide.Say(GuideTarget.World(_player), GuideFun.Pick(GuideFun.DriveLines));
            }
        }, this);
    }

    private void GhostBlink()
    {
        if (_ghostUntil <= 0f || _playerSr == null) return;
        bool ghost = Time.time < _ghostUntil;
        _playerSr.color = ghost && Mathf.Repeat(Time.time * 8f, 1f) < 0.5f ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
        if (!ghost) _ghostUntil = 0f;
    }

    private void FinishGameOver()
    {
        if (this == null) return;
        _state = State.Over;
        PlayerPrefs.SetInt(RunsKey, PlayerPrefs.GetInt(RunsKey, 0) + 1);

        int score = ScoreValue;
        bool missionRun = _mission != null;
        string bestKey = DriveModes.BestKey(_mode);
        int best = missionRun ? 0 : PlayerPrefs.GetInt(bestKey, 0);
        bool newBest = !missionRun && score > best;
        if (newBest) PlayerPrefs.SetInt(bestKey, score);

        // Traffic Rider gibi: mesafe + yakin gecis + karsi serit + toplanan coin; cift yon daha cok kazandirir
        int earned = _coins + Meters / 350 + _closePasses + Mathf.FloorToInt(_oppMeters / 150f);
        if (_twoWay) earned = Mathf.RoundToInt(earned * 1.5f);
        int raw = earned;
        earned = Economy.Arcade(raw);
        int reward = 0;
        if (missionRun && _missionDone && _missionIdx == DriveModes.MissionsDone)
        {
            reward = _mission.Reward;
            DriveModes.MissionsDone = _missionIdx + 1;
        }
        Wallet.Add(earned + reward, "drive");
        PlayerPrefs.Save();
        AdManager.LevelComplete("driver_" + _mode.ToString().ToLowerInvariant(), Mathf.Max(0, _missionIdx), 0, earned + reward);

        if (UIAudioManager.Instance != null)
        {
            if (missionRun && _missionDone) UIAudioManager.Instance.PlayWin();
            else UIAudioManager.Instance.PlayLose();
        }

        string title = missionRun ? (_missionDone ? "MISSION COMPLETE" : "MISSION FAILED") : _mode == DriveModes.Mode.TimeTrial ? "TIME'S UP" : "GAME OVER";
        _panel = KitPanel.Create("DriverOver", 900, title, false, false);
        _panel.Closed = () => _panel = null;
        RectTransform v = _panel.NewView("Main");
        _panel.Y = KitPanel.TopPad + 4f;

        TMP_Text big;
        TMP_Text bestLine;
        if (missionRun)
        {
            big = _panel.AddLabel(v, (_missionIdx + 1) + ". " + _mission.Title, 16f, 40f, Color.white);
            int val = Mathf.Min(_mission.Target, Mathf.FloorToInt(MissionValue));
            bestLine = _panel.AddLabel(v, _missionDone ? (reward > 0 ? "<color=#FFCD3C>REWARD +" + reward + "</color>" : "<color=#8CFF9C>DONE</color>")
                : val.ToString("N0") + " / " + _mission.Target.ToString("N0") + DriveModes.GoalUnit(_mission.Goal), 14f, 18f, new Color(1f, 1f, 1f, 0.85f));
            if (_missionDone) { Sfx.Celebrate(); Fx.Confetti(50); }
        }
        else
        {
            big = _panel.AddLabel(v, score.ToString("N0"), 34f, 40f, Color.white);
            bestLine = _panel.AddLabel(v, newBest ? "<color=#FFCD3C>NEW BEST!</color>" : "BEST  " + Mathf.Max(best, score).ToString("N0"),
                14f, 18f, new Color(1f, 1f, 1f, 0.85f));
        }
        _panel.StartCoroutine(KitPanel.PopElement(big.rectTransform, 0.1f, 0.3f));
        _panel.AddLabel(v, (Meters / 1000f).ToString("0.00") + " KM   ·   TOP " + Mathf.RoundToInt(_topKmh) + " KM/H" +
            (_closePasses > 0 ? "   ·   <color=#78DCFF>" + _closePasses + " CLOSE</color>" : "") +
            (_bestCombo > 1 ? "  <color=#FFD65A>x" + _bestCombo + "</color>" : "") +
            (_oppMeters >= 1f ? "\n<color=#FF9C6E>OPPOSITE LANE " + Mathf.RoundToInt(_oppMeters).ToString("N0") + " M</color>" : "") +
            (_cpCount > 0 ? "\n<color=#8CFF9C>" + _cpCount + " CHECKPOINTS</color>" : ""), 10f, _oppMeters >= 1f || _cpCount > 0 ? 28f : 14f, new Color(1f, 1f, 1f, 0.8f));
        if (newBest)
        {
            Sfx.Celebrate();
            Fx.Confetti(50);
            _panel.StartCoroutine(KitPanel.PopElement(bestLine.rectTransform, 0.4f, 0.35f));
        }

        // kazanilan coinler
        RectTransform row = _panel.AddRow(v, 40f, UIKit.DarkTint, 230f);
        Image ic = UIKit.NewIcon("Coin", row, "ui_icon_coin", 32f);
        UIKit.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(32f, 32f), new Vector2(10f, 0f));
        string detail = "+" + (earned + reward) + " COINS";
        TMP_Text ct = UIKit.NewText("Text", row, detail, 17f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Stretch(ct.rectTransform);
        ct.rectTransform.offsetMin = new Vector2(30f, 0f);
        Economy.AddCutNote(_panel, v, raw, earned);

        _panel.Y += 4f;
        RewardedAdController.AddDoubleCoinsButton(_panel, v, earned, null,
            bonus => { if (ct != null) ct.text = "+" + (earned + reward + bonus) + " COINS"; });   // ekrandaki yazi cevrilmis olabilir: okuyup degistirme
        bool next = missionRun && _missionDone && _missionIdx + 1 < DriveModes.Missions.Length;
        if (next)
            _panel.AddButton(v, "ui_btn_green", "NEXT MISSION", 230f, 0f, () => AdManager.BreakPoint(AdPlacements.RunEnd, false, () =>
            {
                DriveModes.SelectedMission = _missionIdx + 1;
                Restart();
            }), "ui_g_play", 50f, 18f);
        else
            _panel.AddButton(v, "ui_btn_green", missionRun ? "RETRY" : "PLAY AGAIN", 230f, 0f, () => AdManager.BreakPoint(AdPlacements.RunEnd, false, Restart), "ui_g_restart", 50f, 20f);
        _panel.AddButton(v, "ui_btn_yellow", "CHANGE MODE", 230f, 0f, () => AdManager.BreakPoint(AdPlacements.RunEnd, false, () =>
        {
            DriveModes.SkipMenuOnce = false;
            Time.timeScale = 1f;
            GameObject root = gameObject;
            Instance = null;
            new GameObject("DriverGame").AddComponent<DriverGame>();
            Destroy(root);
        }), null, 40f, 15f);
        _panel.AddButton(v, "ui_btn_blue", "GARAGE", 110f, -60f, () => GarageScreen.Show(), null, 42f, 15f, false);
        _panel.AddButton(v, "ui_btn_red", "MENU", 110f, 60f, () => AdManager.BreakPoint(AdPlacements.RunEnd, false, ExitToMenu), null, 42f, 15f);
        _panel.SetHeight(_panel.Y + 14f);
    }
}
