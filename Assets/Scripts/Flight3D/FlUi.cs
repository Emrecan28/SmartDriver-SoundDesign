using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// =====================================================================================================
//  3D ucus arayuzu: dokunmatik kontroller (yuzen joystick, gaz kolu, flap / takim / fren / kamera),
//  klavye (Editor), ekran gostergeleri (hiz, irtifa, dikey hiz, ufuk gostergesi, uyarilar, hedef oku).
//  Yatay ve dikey ekranda calisir; kisa kenar her zaman 360 birim.
// =====================================================================================================

public static class FlUiKit
{
    public static readonly Color Panel = new Color(0.03f, 0.06f, 0.12f, 0.55f);
    public static readonly Color Cyan = new Color(0.35f, 0.92f, 1f, 1f);
    public static readonly Color Green = new Color(0.35f, 1f, 0.55f, 1f);
    public static readonly Color Amber = new Color(1f, 0.74f, 0.2f, 1f);
    public static readonly Color Red = new Color(1f, 0.25f, 0.2f, 1f);
    public static readonly Color Target = new Color(1f, 0.62f, 0.16f, 1f);

    public static Canvas MakeCanvas(GameObject go, int order)
    {
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;
        CanvasScaler s = go.AddComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        go.AddComponent<GraphicRaycaster>();
        FitScaler(s);
        return c;
    }

    /// <summary>Kisa kenar = 360 birim (yatay: yukseklik, dikey: genislik).</summary>
    public static void FitScaler(CanvasScaler s)
    {
        if (s == null) return;
        bool land = Screen.width >= Screen.height;
        s.referenceResolution = land ? new Vector2(640f, 360f) : new Vector2(360f, 640f);
        s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        s.matchWidthOrHeight = land ? 1f : MobileBootstrap.UiMatch(Screen.width, Screen.height);
    }

    public static Image Box(Transform parent, string name, Color c, bool raycast = false, Sprite sprite = null)
    {
        Image i = UIKit.NewImage(name, parent, sprite != null ? sprite : CareerKit.White, c, raycast);
        return i;
    }

    public static Image Round(Transform parent, string name, Color c, bool raycast = false)
    {
        Image i = UIKit.NewImage(name, parent, UIKit.GetSprite("ui_round"), c, raycast);
        if (i.sprite != null) { i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 2.5f; }
        return i;
    }

    public static TextMeshProUGUI Text(Transform parent, string text, float size, Color c, TextAlignmentOptions a = TextAlignmentOptions.Center, bool shadow = true)
    {
        TextMeshProUGUI t = UIKit.NewText("T", parent, text, size, c, a, shadow);
        t.raycastTarget = false;
        return t;
    }

    public static void Place(Graphic g, Vector2 anchor, Vector2 size, Vector2 pos) => UIKit.Place(g.rectTransform, anchor, anchor, size, pos);
    public static void Place(RectTransform r, Vector2 anchor, Vector2 size, Vector2 pos) => UIKit.Place(r, anchor, anchor, size, pos);
}

/// <summary>Dokunma hedefi: basma / surukleme / birakma olaylarini disari verir.</summary>
public sealed class FlTouch : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public Action<PointerEventData> Down, Drag, Up;
    public bool Held { get; private set; }
    private int _pointer = int.MinValue;

    public void OnPointerDown(PointerEventData e)
    {
        if (Held) return;
        Held = true; _pointer = e.pointerId;
        Down?.Invoke(e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId != _pointer) return;
        Drag?.Invoke(e);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId != _pointer) return;
        Held = false; _pointer = int.MinValue;
        Up?.Invoke(e);
    }

    private void OnDisable()
    {
        if (Held) { Held = false; _pointer = int.MinValue; Up?.Invoke(null); }
    }
}

/// <summary>Dokunmatik + klavye kontrolleri.</summary>
/// <summary>
/// Ucak kontrol yontemi. Stick: sol altta beliren sanal kol. Tilt: telefonu egerek (yoke gibi; ucusun basinda ve
/// duraklattan donunce tutus acisina gore sifirlanir). Aim: ekranda surukle - ucak halkaya dogru kendisi uçar
/// (bilgisayardaki "fare ile nisan" ucusu gibi; kamera halkayi izler).
/// </summary>
public enum FlControlMode { Stick = 0, Tilt = 1, Aim = 2 }

public sealed class FlInput : MonoBehaviour
{
    public float Pitch, Roll, Yaw;
    /// <summary>
    /// Gaz kolu (0..1). Disaridan atanirsa kol oraya gecer; parmakla surulunce agir bir kol gibi yavasca izler
    /// (dokunulan yere ziplamaz). Motor devri ucakta ayrica gecikmeli yetisir.
    /// </summary>
    public float Throttle { get => _thr; set { _thr = Mathf.Clamp01(value); _thrTarget = _thr; } }
    private float _thr, _thrTarget;
    private const float ThrTravel = 214f;          // gaz kolu yolu (uzun kol: daha hassas ayar)
    public bool Brake, Reverse;
    public Vector2 CamDrag;              // kamera dondurme (birim / kare)
    public bool CamTouching;

    public event Action FlapsUp, FlapsDown, GearToggle, CameraNext, PauseRequest, TakeOff;

    public RectTransform Root { get; private set; }
    private RectTransform _stickBase, _stickKnob, _throttleTrack, _throttleHandle;
    private TextMeshProUGUI _throttleText, _flapText, _gearText, _brakeText, _revText;
    private Image _gearImg, _brakeImg, _revImg, _flapImg;
    private Vector2 _stickOrigin, _stickVec, _stickS;
    private bool _stickHeld;
    private Vector2 _stickHome;
    private Canvas _canvas;
    private CanvasScaler _scaler;
    private int _lastW, _lastH;
    private float _kbPitch, _kbRoll, _kbYaw;
    private bool _brakeHeld, _revHeld;
    private float _sb, _st;

    // kumanda: parmagin gidecegi yol (hassasiyet) ile gorsel ayri - kucuk, sade gorunum, ince kontrol
    public const float StickTravel = 62f;
    private CanvasGroup _stickGroup;
    private Image _yokeImg, _gripImg, _column, _ring;
    private readonly Image[] _detents = new Image[4];

    // gaz kolu kademeleri: yolcu ucagi IDLE / CL / FLX / TOGA, savas ucagi IDLE / MIL / MAX (MIL ustu art yakici kapisi)
    private static readonly float[] AirlinerDetents = { 0f, 0.62f, 0.85f, 1f };
    private static readonly string[] AirlinerNames = { "IDLE", "CL", "FLX", "TOGA" };
    private static readonly float[] FighterDetents = { 0f, 0.82f, 1f };
    private static readonly string[] FighterNames = { "IDLE", "MIL", "MAX" };
    private const float AbGate = 0.82f;
    private bool Fighter => Plane != null && Plane.Frame.Fighter;

    // ---- kontrol yontemi
    public static FlControlMode Mode
    {
        get => (FlControlMode)Mathf.Clamp(PlayerPrefs.GetInt("fl_ctrl_mode", 0), 0, 2);
        set { PlayerPrefs.SetInt("fl_ctrl_mode", (int)value); PlayerPrefs.Save(); }
    }
    /// <summary>Yer araci surerken (otobus) her zaman sanal kol.</summary>
    public bool ForceStick;
    public FlAircraft Plane { get; private set; }
    private Camera _cam;
    public bool TiltActive => Mode == FlControlMode.Tilt && !ForceStick && _tiltOk;
    public bool AimActive => Mode == FlControlMode.Aim && !ForceStick && Plane != null;
    public Vector3 AimDir => _aimDir;

    // egim
    private bool _tiltOk, _tiltCal;
    private Vector3 _g0, _gS;
    private Vector2 _tiltVec;
    // hedef
    private Vector3 _aimDir = Vector3.forward;
    private bool _aimInit;
    private RectTransform _aimRet, _noseMark;

    /// <summary>
    /// Lövye yonu. false (PILOT, varsayilan): yukari itince burun asagi, cekince burun yukari - gercek ucak gibi.
    /// true (ARCADE): yukari itince burun yukari. Duraklat menusunden degisir, kalici.
    /// </summary>
    public static bool InvertPitch
    {
        // secilmediyse: KOLAY'da parmak yonu (yukari = tirman), digerlerinde pilot ayari
        get => PlayerPrefs.GetInt("fl_stick_arcade", FlightGame3D.SavedAssist == FlAssist.Easy ? 1 : 0) == 1;
        set { PlayerPrefs.SetInt("fl_stick_arcade", value ? 1 : 0); PlayerPrefs.Save(); }
    }

    /// <summary>Lövye yukari = +1 (her iki ayarda da): otobus gibi yer araclarinda "ileri".</summary>
    public float Forward => InvertPitch ? Pitch : -Pitch;

    public static FlInput Create(Transform parent)
    {
        GameObject go = new GameObject("FlInput");
        go.transform.SetParent(parent, false);
        FlInput i = go.AddComponent<FlInput>();
        i.Build();
        return i;
    }

    private void Build()
    {
        _canvas = FlUiKit.MakeCanvas(gameObject, 60);
        _scaler = GetComponent<CanvasScaler>();
        Root = (RectTransform)transform;
        _lastW = Screen.width; _lastH = Screen.height;

        // kamera surukleme alani (tum ekran, en altta)
        Image cam = FlUiKit.Box(Root, "CamDrag", new Color(0, 0, 0, 0), true);
        UIKit.Stretch(cam.rectTransform);
        FlTouch ct = cam.gameObject.AddComponent<FlTouch>();
        Vector2 lastCam = Vector2.zero;
        ct.Down = e => { CamTouching = true; lastCam = e.position; };
        ct.Drag = e =>
        {
            if (AimActive) AimDrag(ScreenToRoot(e.position) - ScreenToRoot(lastCam));
            else CamDrag += (e.position - lastCam) / Mathf.Max(1f, Screen.dpi > 0 ? Screen.dpi : 160f);
            lastCam = e.position;
        };
        ct.Up = e => { CamTouching = false; };

        // joystick bolgesi (sol yarim, alt %75)
        Image zone = FlUiKit.Box(Root, "StickZone", new Color(0, 0, 0, 0), true);
        RectTransform zr = _zone = zone.rectTransform;
        zr.anchorMin = new Vector2(0f, 0f); zr.anchorMax = new Vector2(0.45f, 0.75f);
        zr.offsetMin = zr.offsetMax = Vector2.zero;
        FlTouch zt = zone.gameObject.AddComponent<FlTouch>();

        Canvas.ForceUpdateCanvases();
        _sb = UIKit.SafeBottom(Root);
        // kumanda: yolcu ucaginda yoke (cevir = yatis, cek / it = burun), savas ucaginda kumanda kolu (her yone).
        // Gorsel sabit yerinde durur; parmak sol tarafta nereye konursa oradan surulur. Acik renk, kucuk, sade.
        // Sekiller kodla cizilir (FlControlArt): resim dosyasi yok.
        Vector2 mid = new Vector2(0.5f, 0.5f);
        _stickHome = new Vector2(96f, 98f + _sb);
        _stickBase = UIKit.NewRect("Control", Root);
        UIKit.Place(_stickBase, Vector2.zero, mid, new Vector2(170f, 150f), _stickHome);
        _stickGroup = _stickBase.gameObject.AddComponent<CanvasGroup>();
        _stickGroup.blocksRaycasts = false;
        _stickGroup.interactable = false;
        _stickGroup.alpha = 0.8f;
        _ring = FlUiKit.Box(_stickBase, "Ring", new Color(1f, 1f, 1f, 0.16f), false, CareerKit.Disc);
        UIKit.Place(_ring.rectTransform, mid, mid, new Vector2(112f, 112f), Vector2.zero);
        _column = FlUiKit.Round(_stickBase, "Column", new Color(0.86f, 0.89f, 0.93f, 0.85f));
        UIKit.Place(_column.rectTransform, mid, new Vector2(0.5f, 1f), new Vector2(18f, 64f), new Vector2(0f, -6f));
        _stickKnob = UIKit.NewRect("Yoke", _stickBase);
        UIKit.Place(_stickKnob, mid, mid, new Vector2(150f, 94f), new Vector2(0f, 6f));
        _yokeImg = FlUiKit.Box(_stickKnob, "YokeImg", Color.white, false, FlControlArt.Yoke);
        UIKit.Stretch(_yokeImg.rectTransform);
        _gripImg = FlUiKit.Box(_stickBase, "Grip", Color.white, false, FlControlArt.Grip);
        UIKit.Place(_gripImg.rectTransform, mid, mid, new Vector2(54f, 74f), Vector2.zero);
        SetControlLook(false);

        Vector2 lastZone = Vector2.zero;
        zt.Down = e =>
        {
            lastZone = e.position;
            if (AimActive || TiltActive) { CamTouching = true; return; }
            _stickHeld = true;
            _stickOrigin = ScreenToRoot(e.position);
            _stickVec = Vector2.zero;
        };
        zt.Drag = e =>
        {
            if (AimActive) { AimDrag(ScreenToRoot(e.position) - ScreenToRoot(lastZone)); lastZone = e.position; return; }
            if (TiltActive) { CamDrag += (e.position - lastZone) / Mathf.Max(1f, Screen.dpi > 0 ? Screen.dpi : 160f); lastZone = e.position; return; }
            Vector2 d = ScreenToRoot(e.position) - _stickOrigin;
            _stickVec = Vector2.ClampMagnitude(d / StickTravel, 1f);
        };
        zt.Up = e => { _stickHeld = false; _stickVec = Vector2.zero; CamTouching = false; };

        // hedef modu: turuncu nisan halkasi (gidilecek yon) + beyaz ucak isareti (burnun baktigi yer)
        BuildSimple();
        _aimRet = Reticle("AimReticle", new Color(1f, 0.72f, 0.2f, 0.95f), 34f, 11f);
        _noseMark = Reticle("NoseMark", new Color(1f, 1f, 1f, 0.8f), 18f, 0f);

        BuildThrottle();
        BuildButtons();
    }

    private Vector2 ScreenToRoot(Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screen, null, out Vector2 lp);
        // Root pivotu ortada; sol-alt koseye gore
        return lp + Root.rect.size * 0.5f;
    }

    private void BuildThrottle()
    {
        Image track = FlUiKit.Round(Root, "ThrTrack", new Color(1f, 1f, 1f, 0.16f), true);
        _throttleTrack = track.rectTransform;
        UIKit.Place(_throttleTrack, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(62f, 250f), new Vector2(-10f, 24f + _sb));
        // detent cizgileri (yazisiz: ekran sade kalsin)
        for (int i = 0; i < _detents.Length; i++)
        {
            _detents[i] = FlUiKit.Box(_throttleTrack, "Det", new Color(1f, 1f, 1f, 0.5f));
            UIKit.Place(_detents[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(44f, 2f), Vector2.zero);
        }
        Image slot = FlUiKit.Box(_throttleTrack, "Slot", new Color(0.05f, 0.08f, 0.12f, 0.35f));
        UIKit.Place(slot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(8f, 220f), new Vector2(0f, 15f));
        LayoutDetents();
        Image handle = FlUiKit.Round(_throttleTrack, "Handle", new Color(0.96f, 0.97f, 0.99f, 0.97f));
        _throttleHandle = handle.rectTransform;
        UIKit.Place(_throttleHandle, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(56f, 30f), new Vector2(0f, 18f));
        Image grip = FlUiKit.Box(_throttleHandle, "Grip", new Color(0.15f, 0.2f, 0.3f, 0.6f));
        UIKit.Place(grip.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40f, 3f), Vector2.zero);
        _throttleText = FlUiKit.Text(_throttleTrack, "IDLE", 10f, Color.white);
        UIKit.Place(_throttleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(80f, 14f), new Vector2(0f, 3f));

        FlTouch tt = track.gameObject.AddComponent<FlTouch>();
        Action<PointerEventData> set = e =>
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_throttleTrack, e.position, null, out Vector2 lp);
            float y = lp.y + _throttleTrack.rect.height * _throttleTrack.pivot.y;
            _thrTarget = SnapThrottle(Mathf.Clamp01((y - 18f) / ThrTravel));
        };
        tt.Down = set;
        tt.Drag = set;
    }

    private void BuildButtons()
    {
        // sag kume: gaz kolunun solunda
        // dikey ekran: gaz kolunun solunda tek sutun (alttan uste: fren, ters itki, takim, flap)
        float x = -111f, b = _sb;
        // Sade duzen: uc buyuk buton. FREN yerde ters itkiyi de calistirir; FLAPS her dokunusta bir kademe degisir
        // (UP -> 1 -> 2 -> 3 -> FULL -> geri). Eskiden alti kucuk buton vardi.
        _brakeText = HoldButton("BRAKE", new Vector2(x, 48f + b), new Vector2(62f, 46f), v => { _brakeHeld = v; _revHeld = v; }, out _brakeImg);
        _revText = HoldButton("REV", new Vector2(x, 48f + b), new Vector2(62f, 36f), v => { }, out _revImg);
        _revImg.gameObject.SetActive(false);
        _gearText = SmallButton("GEAR\nDOWN", new Vector2(x, 102f + b), new Vector2(62f, 46f), () => GearToggle?.Invoke(), out _gearImg);
        _flapText = SmallButton("FLAPS\n1", new Vector2(x, 156f + b), new Vector2(62f, 46f), CycleFlaps, out _flapImg);
        // ust sag: kamera + duraklat (centik payi ile)
        _st = UIKit.SafeTop(Root);
        SmallButton("CAM", Vector2.zero, new Vector2(50f, 34f), () => CameraNext?.Invoke(), out Image camImg);
        UIKit.Place(camImg.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(64f, 34f), new Vector2(-56f, -9f - _st));
        Button pause = UIKit.IconButton(Root, "ui_btn_pause", 40f, () => PauseRequest?.Invoke());
        UIKit.Place((RectTransform)pause.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(40f, 40f), new Vector2(-8f, -6f - _st));
    }

    private string _flapName = "1";
    private int _flapDir = 1;

    // ------------------------------------------------------------------ gorev butonlari

    private bool _wantGear = true, _wantThr = true, _wantBrake = true, _simple, _side;
    private RectTransform _zone;
    private Image _fastImg, _slowImg;
    private TextMeshProUGUI _fastText, _slowText;
    private Button _goBtn;
    private readonly System.Collections.Generic.List<RectTransform> _actions = new System.Collections.Generic.List<RectTransform>();
    /// <summary>Tek parmak duzeni: basili tutulan hiz butonlari.</summary>
    public bool FastHeld { get; private set; }
    public bool SlowHeld { get; private set; }

    /// <summary>Gorev turune gore takim / flap butonlari, gaz kolu ve fren gosterilir / gizlenir.</summary>
    public void SetFlightButtons(bool gearFlaps, bool throttle, bool brake)
    {
        _wantGear = gearFlaps; _wantThr = throttle; _wantBrake = brake;
        ApplyButtons();
    }

    private void ApplyButtons()
    {
        if (_gearImg != null) _gearImg.gameObject.SetActive(_wantGear && !_simple);
        if (_flapImg != null) _flapImg.gameObject.SetActive(_wantGear && !_simple);
        if (_throttleTrack != null) _throttleTrack.gameObject.SetActive(_wantThr && !_simple);
        if (_brakeImg != null) _brakeImg.gameObject.SetActive(_wantBrake && !_simple);
        if (_fastImg != null) _fastImg.gameObject.SetActive(_simple && _wantThr);
        if (_slowImg != null) _slowImg.gameObject.SetActive(_simple && _wantThr);
        if (_simple) PlaceSpeed();
    }

    /// <summary>KOLAY: ekranin her yerinden surulur; gaz kolu, takim ve flap yerine iki buyuk hiz butonu.</summary>
    public void SetSimple(bool on)
    {
        if (_simple == on) return;
        _simple = on;
        if (_zone != null) _zone.anchorMax = on ? new Vector2(1f, 0.78f) : new Vector2(0.45f, 0.75f);
        FastHeld = SlowHeld = false;
        ApplyButtons();
    }

    public void ShowGo(bool on)
    {
        if (_goBtn != null && _goBtn.gameObject.activeSelf != on) _goBtn.gameObject.SetActive(on);
    }

    /// <summary>Yerde "SLOW" yerine "BRAKE" yazar.</summary>
    public void SetSpeedLabels(bool ground)
    {
        string s = Loc.T(ground ? "BRAKE" : "SLOW");
        if (_slowText != null && _slowText.text != s) _slowText.text = s;
    }

    private void BuildSimple()
    {
        _fastText = SpeedButton("FAST", new Color(0.16f, 0.62f, 0.95f, 0.82f), true, v => FastHeld = v, out _fastImg);
        _slowText = SpeedButton("SLOW", new Color(0.06f, 0.12f, 0.22f, 0.66f), false, v => SlowHeld = v, out _slowImg);
        _goBtn = UIKit.PillButton(Root, "ui_btn_green", "TAKE OFF", new Vector2(212f, 62f), 24f, () => TakeOff?.Invoke(), null, false);
        UIKit.Place((RectTransform)_goBtn.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(212f, 62f), new Vector2(0f, 236f + _sb));
        _goBtn.gameObject.SetActive(false);
        PlaceSpeed();
        ApplyButtons();
    }

    private TextMeshProUGUI SpeedButton(string label, Color c, bool up, Action<bool> held, out Image img)
    {
        Vector2 mid = new Vector2(0.5f, 0.5f);
        TextMeshProUGUI t = HoldButton(label, Vector2.zero, new Vector2(86f, 86f), held, out img);
        img.color = c;
        t.enableAutoSizing = true; t.fontSizeMin = 9f; t.fontSizeMax = 15f;
        UIKit.Place(t.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(70f, 20f), new Vector2(0f, 9f));
        for (int i = 0; i < 2; i++)
            for (int s = -1; s <= 1; s += 2)
            {
                Image b = FlUiKit.Round(img.rectTransform, "Chev", new Color(1f, 1f, 1f, i == 0 ? 0.6f : 1f));
                UIKit.Place(b.rectTransform, new Vector2(0.5f, 0.62f), mid, new Vector2(20f, 6f), new Vector2(s * 6.6f, (i - 0.5f) * 13f * (up ? 1f : -1f)));
                b.rectTransform.localRotation = Quaternion.Euler(0f, 0f, s * (up ? -36f : 36f));
            }
        return t;
    }

    /// <summary>Gorev butonu (ates, yuk birak) varsa ana yer onundur; hiz butonlari onun soluna, kucuk.</summary>
    private void PlaceSpeed()
    {
        Vector2 br = new Vector2(1f, 0f), mid = new Vector2(0.5f, 0.5f);
        float k = _side ? 0.72f : 1f, x = _side ? -152f : -60f;
        UIKit.Place(_slowImg.rectTransform, br, mid, new Vector2(86f, 86f), new Vector2(x, (_side ? 52f : 64f) + _sb));
        UIKit.Place(_fastImg.rectTransform, br, mid, new Vector2(86f, 86f), new Vector2(x, (_side ? 124f : 160f) + _sb));
        _slowImg.rectTransform.localScale = _fastImg.rectTransform.localScale = Vector3.one * k;
    }

    /// <summary>Kolay duzende gorev butonlari sag altta, basparmagin altinda buyuk durur.</summary>
    private void PlaceActions()
    {
        bool side = false;
        int n = 0;
        foreach (RectTransform a in _actions)
        {
            if (a == null || !a.gameObject.activeSelf) continue;
            side = true;
            float s = n == 0 ? 96f : 74f, y = n == 0 ? 66f : 74f + n * 84f;
            UIKit.Place(a, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(s, n == 0 ? s : 70f), new Vector2(-62f, y + _sb));
            n++;
        }
        if (side != _side) { _side = side; PlaceSpeed(); }
    }

    /// <summary>Gorev butonu (sag alt koseye gore konum; alt guvenli bosluk eklenir).</summary>
    public Image AddAction(string label, Vector2 posFromBottomRight, Vector2 size, Action click, out TextMeshProUGUI text)
    {
        text = SmallButton(label, posFromBottomRight + new Vector2(0f, _sb), size, click, out Image img);
        text.enableAutoSizing = true;
        text.fontSizeMin = 7f;
        text.fontSizeMax = 14f;
        _actions.Add(img.rectTransform);
        return img;
    }

    /// <summary>Basili tutulan gorev butonu (ates gibi).</summary>
    public Image AddHold(string label, Vector2 posFromBottomRight, Vector2 size, Action<bool> held, out TextMeshProUGUI text)
    {
        text = HoldButton(label, posFromBottomRight + new Vector2(0f, _sb), size, held, out Image img);
        text.enableAutoSizing = true;
        text.fontSizeMin = 7f;
        text.fontSizeMax = 16f;
        _actions.Add(img.rectTransform);
        return img;
    }

    /// <summary>Tek flap butonu: uca gelince yon degistirir.</summary>
    private void CycleFlaps()
    {
        if (_flapName == "FULL") _flapDir = -1;
        else if (_flapName == "UP") _flapDir = 1;
        if (_flapDir > 0) FlapsDown?.Invoke();
        else FlapsUp?.Invoke();
    }

    private TextMeshProUGUI SmallButton(string label, Vector2 posFromBottomRight, Vector2 size, Action click, out Image img)
    {
        img = FlUiKit.Round(Root, label, FlUiKit.Panel, click != null);
        UIKit.Place(img.rectTransform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), size, posFromBottomRight);
        TextMeshProUGUI t = FlUiKit.Text(img.rectTransform, label, 11f, Color.white);
        UIKit.Stretch(t.rectTransform);
        if (click != null)
        {
            Button b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.ColorTint;
            b.onClick.AddListener(() => { UIKit.PlayClick(); click(); });
        }
        return t;
    }

    private TextMeshProUGUI HoldButton(string label, Vector2 posFromBottomRight, Vector2 size, Action<bool> held, out Image img)
    {
        img = FlUiKit.Round(Root, label, FlUiKit.Panel, true);
        UIKit.Place(img.rectTransform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), size, posFromBottomRight);
        TextMeshProUGUI t = FlUiKit.Text(img.rectTransform, label, 11f, Color.white);
        UIKit.Stretch(t.rectTransform);
        FlTouch tt = img.gameObject.AddComponent<FlTouch>();
        tt.Down = e => held(true);
        tt.Up = e => held(false);
        return t;
    }

    /// <summary>Gostergeler (flap / takim / fren / ters itki) - FlightGame3D her kare cagirir.</summary>
    public void ShowState(string flaps, bool gearDown, float gearPos, bool brake, bool reverse, bool showRev, float n1)
    {
        if (_simple)
        {
            PlaceActions();
            float f = FastHeld ? 1.08f : 1f, s = SlowHeld || brake ? 1.08f : 1f, k = _side ? 0.72f : 1f;
            _fastImg.rectTransform.localScale = Vector3.Lerp(_fastImg.rectTransform.localScale, Vector3.one * f * k, 0.3f);
            _slowImg.rectTransform.localScale = Vector3.Lerp(_slowImg.rectTransform.localScale, Vector3.one * (SlowHeld ? 1.08f : 1f) * k, 0.3f);
            _slowImg.color = brake && s > 1f ? new Color(0.85f, 0.25f, 0.1f, 0.8f) : new Color(0.06f, 0.12f, 0.22f, 0.66f);
            return;
        }
        _flapName = flaps;
        _flapText.text = "FLAPS\n" + flaps;
        bool moving = gearPos > 0.02f && gearPos < 0.98f;
        _gearText.text = moving ? "GEAR\nTRANSIT" : (gearDown ? "GEAR\nDOWN" : "GEAR\nUP");
        _gearImg.color = moving ? new Color(0.8f, 0.1f, 0.1f, 0.7f) : (gearDown ? new Color(0.05f, 0.45f, 0.15f, 0.7f) : FlUiKit.Panel);
        _brakeImg.color = brake ? new Color(0.85f, 0.25f, 0.1f, 0.8f) : FlUiKit.Panel;
        _revImg.color = reverse ? new Color(0.85f, 0.6f, 0.1f, 0.85f) : FlUiKit.Panel;
        _throttleText.text = ThrottleLabel();
        _throttleText.color = _thr >= 0.999f || (Fighter && _thr > AbGate + 0.01f) ? FlUiKit.Amber : Color.white;
    }

    // ------------------------------------------------------------------ her kare
    private void Update()
    {
        if (Screen.width != _lastW || Screen.height != _lastH)
        {
            _lastW = Screen.width; _lastH = Screen.height;
            FlUiKit.FitScaler(_scaler);
        }
        float dt = Time.unscaledDeltaTime;
        Keyboard kb = Keyboard.current;
        float kp = 0f, kr = 0f, ky = 0f;
        bool kbBrake = false, kbRev = false;
        if (kb != null)
        {
            if (kb.downArrowKey.isPressed || kb.sKey.isPressed) kp += 1f;
            if (kb.upArrowKey.isPressed || kb.wKey.isPressed) kp -= 1f;
            if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) kr += 1f;
            if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) kr -= 1f;
            if (kb.eKey.isPressed) ky += 1f;
            if (kb.qKey.isPressed) ky -= 1f;
            if (kb.leftShiftKey.isPressed || kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed) Throttle = Mathf.Clamp01(Throttle + dt * 0.6f);
            if (kb.leftCtrlKey.isPressed || kb.minusKey.isPressed || kb.numpadMinusKey.isPressed) Throttle = Mathf.Clamp01(Throttle - dt * 0.6f);
            if (kb.digit1Key.wasPressedThisFrame) Throttle = 0f;
            if (kb.digit9Key.wasPressedThisFrame) Throttle = 0.82f;
            if (kb.digit0Key.wasPressedThisFrame) Throttle = 1f;
            if (kb.fKey.wasPressedThisFrame) FlapsDown?.Invoke();
            if (kb.vKey.wasPressedThisFrame) FlapsUp?.Invoke();
            if (kb.gKey.wasPressedThisFrame) GearToggle?.Invoke();
            if (kb.cKey.wasPressedThisFrame) CameraNext?.Invoke();
            if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame) PauseRequest?.Invoke();
            kbBrake = kb.bKey.isPressed || kb.spaceKey.isPressed;
            kbRev = kb.xKey.isPressed;
        }
        _kbPitch = Mathf.MoveTowards(_kbPitch, kp, dt * (kp == 0f ? 4f : 2f));
        _kbRoll = Mathf.MoveTowards(_kbRoll, kr, dt * (kr == 0f ? 4f : 2.5f));
        _kbYaw = Mathf.MoveTowards(_kbYaw, ky, dt * 3f);

        float pIn, rIn, yIn = 0f;
        if (AimActive)
        {
            AimPilot(out pIn, out rIn, out yIn);
        }
        else if (TiltActive)
        {
            // egim: yatis ±28 derecede tam, burun ±18 derecede tam; titreme suzgeci + merkezde hassas egri
            TiltRead(dt);
            pIn = Curve(InvertPitch ? _tiltVec.y : -_tiltVec.y);
            rIn = Curve(_tiltVec.x);
        }
        else
        {
            // joystick: PILOT ayarinda yukari surukle = burun asagi (ucak lövyesi gibi), ARCADE ayarinda tersi.
            // Parmak titremesi ucaga gecmesin diye hafif suzgec; kucuk olu bolge + merkezde hassas egri.
            _stickS = Vector2.Lerp(_stickS, _stickVec, 1f - Mathf.Exp(-dt * 18f));
            float sy = Curve(_stickS.y);
            pIn = InvertPitch ? sy : -sy;
            rIn = Curve(_stickS.x);
        }
        Pitch = Mathf.Clamp(pIn + _kbPitch, -1f, 1f);
        Roll = Mathf.Clamp(rIn + _kbRoll, -1f, 1f);
        Yaw = Mathf.Clamp(yIn + _kbYaw, -1f, 1f);
        Brake = _brakeHeld || kbBrake;
        Reverse = _revHeld || kbRev;

        // gorseller: egim modunda kol sabit durur ve egimi gosterir; hedef modunda gizli
        bool aim = AimActive, tilt = TiltActive;
        _stickBase.gameObject.SetActive(!aim);
        // kolay: kumanda parmagin oldugu yere gelir, birakinca yerine doner
        Vector2 home = _simple && _stickHeld && !tilt ? new Vector2(Mathf.Clamp(_stickOrigin.x, 80f, Root.rect.width - 80f), Mathf.Max(80f, _stickOrigin.y)) : _stickHome;
        _stickBase.anchoredPosition = Vector2.Lerp(_stickBase.anchoredPosition, home, 1f - Mathf.Exp(-dt * 22f));
        Vector2 kv = tilt ? Vector2.ClampMagnitude(_tiltVec, 1f) : _stickS;
        // yoke: yatay = cevirme (yatis), dikey = itme / cekme (cekince asagi iner ve buyur: pilota yaklasir)
        _stickKnob.anchoredPosition = new Vector2(0f, 6f + kv.y * 16f);
        _stickKnob.localRotation = Quaternion.Euler(0f, 0f, -kv.x * 70f);
        float ys = 1f - kv.y * 0.06f;
        _stickKnob.localScale = new Vector3(ys, ys, 1f);
        // kumanda kolu: her yone
        _gripImg.rectTransform.anchoredPosition = kv * 34f;
        _gripImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -kv.x * 10f);
        _stickGroup.alpha = Mathf.MoveTowards(_stickGroup.alpha, _stickHeld || tilt ? 1f : 0.8f, dt * 4f);
        // gaz kolu: agir kol, parmagi yumusakca izler (tam yol ~1 sn)
        // kol, parmak ne kadar hizli cekerse cekse sabit ve sakin bir hizla ilerler (tam yol ~1.8 sn)
        _thr = Mathf.MoveTowards(_thr, _thrTarget, dt * 0.55f);
        _throttleHandle.anchoredPosition = new Vector2(0f, 18f + Throttle * ThrTravel);
    }

    // ------------------------------------------------------------------ yontemler
    /// <summary>Ucus basinda: ucak ve kamera (hedef modu ve nisan cizimi icin). Egim de o anki tutusa gore sifirlanir.</summary>
    public void Bind(FlAircraft plane, Camera cam)
    {
        Plane = plane;
        _cam = cam;
        SetControlLook(plane != null && plane.Frame.Fighter);
        LayoutDetents();
        ResetAim();
        Calibrate();
    }

    private void SetControlLook(bool fighter)
    {
        _column.gameObject.SetActive(!fighter);
        _stickKnob.gameObject.SetActive(!fighter);
        _gripImg.gameObject.SetActive(fighter);
        _ring.gameObject.SetActive(fighter);
    }

    private void LayoutDetents()
    {
        float[] d = Fighter ? FighterDetents : AirlinerDetents;
        for (int i = 0; i < _detents.Length; i++)
        {
            bool on = i < d.Length;
            _detents[i].gameObject.SetActive(on);
            if (!on) continue;
            _detents[i].rectTransform.anchoredPosition = new Vector2(0f, 18f + d[i] * ThrTravel);
            _detents[i].color = Fighter && i == d.Length - 1 ? new Color(1f, 0.62f, 0.3f, 0.8f) : new Color(1f, 1f, 1f, 0.5f);
        }
    }

    /// <summary>Kademeye yakinsa kademeye oturt; savas ucaginda MIL'den art yakiciya gecmek icin biraz daha itmek gerekir.</summary>
    private float SnapThrottle(float v)
    {
        if (v < 0.04f) return 0f;
        if (Fighter && _thrTarget <= AbGate + 0.005f && v > AbGate && v < AbGate + 0.08f) return AbGate;
        foreach (float d in Fighter ? FighterDetents : AirlinerDetents)
            if (Mathf.Abs(v - d) < 0.035f) return d;
        return v;
    }

    private string ThrottleLabel()
    {
        float[] d = Fighter ? FighterDetents : AirlinerDetents;
        string[] n = Fighter ? FighterNames : AirlinerNames;
        for (int i = 0; i < d.Length; i++)
            if (Mathf.Abs(_thr - d[i]) < 0.012f) return n[i];
        if (Fighter && _thr > AbGate) return "A/B " + Mathf.RoundToInt((_thr - AbGate) / (1f - AbGate) * 100f) + "%";
        return Mathf.RoundToInt(_thr * 100f) + "%";
    }

    /// <summary>Egim modunda "duz" kabul edilen tutus = su anki tutus.</summary>
    public void Calibrate()
    {
        Vector3 g = ReadGravity();
        _tiltOk = g != Vector3.zero;
        if (!_tiltOk) return;
        _g0 = g;
        _gS = g;
        _tiltVec = Vector2.zero;
        _tiltCal = true;
    }

    public void ResetAim()
    {
        if (Plane == null) return;
        Vector3 f = Plane.transform.forward;
        float el = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg, -30f, 30f);
        _aimDir = Quaternion.Euler(-el, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, 0f) * Vector3.forward;
        _aimInit = true;
    }

    /// <summary>Yercekimi yonu (cihaz ekseninde): once yercekimi sensoru, yoksa ivmeolcer. Masaustunde sifir.</summary>
    private static Vector3 ReadGravity()
    {
        try
        {
            GravitySensor gs = GravitySensor.current;
            if (gs != null)
            {
                if (!gs.enabled) InputSystem.EnableDevice(gs);
                Vector3 g = gs.gravity.ReadValue();
                if (g.sqrMagnitude > 0.01f) return g.normalized;
            }
            Accelerometer ac = Accelerometer.current;
            if (ac != null)
            {
                if (!ac.enabled) InputSystem.EnableDevice(ac);
                Vector3 a = ac.acceleration.ReadValue();
                if (a.sqrMagnitude > 0.01f) return a.normalized;
            }
        }
        catch (Exception) { }
        return Vector3.zero;
    }

    private void TiltRead(float dt)
    {
        Vector3 g = ReadGravity();
        if (g == Vector3.zero) return;
        if (!_tiltCal) Calibrate();
        _gS = Vector3.Slerp(_gS, g, 1f - Mathf.Exp(-dt * 14f));
        // yatis: telefonun sag kenari asagi = saga yatis (direksiyon gibi); burun: ust kenar ileri = burun asagi
        float roll = (Mathf.Asin(Mathf.Clamp(_gS.x, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(_g0.x, -1f, 1f))) * Mathf.Rad2Deg;
        float pitch = Mathf.DeltaAngle(Mathf.Atan2(-_g0.z, -_g0.y) * Mathf.Rad2Deg, Mathf.Atan2(-_gS.z, -_gS.y) * Mathf.Rad2Deg);
        _tiltVec = new Vector2(Mathf.Clamp(roll / 28f, -1f, 1f), Mathf.Clamp(pitch / 18f, -1f, 1f));
    }

    /// <summary>Hedef modunda surukleme: halka dunya uzayinda doner (yatay = sag/sol, dikey = yukari/asagi).</summary>
    private void AimDrag(Vector2 delta)
    {
        if (!_aimInit) ResetAim();
        float hd = Mathf.Atan2(_aimDir.x, _aimDir.z) * Mathf.Rad2Deg + delta.x * 0.24f;
        float el = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(_aimDir.y, -1f, 1f)) * Mathf.Rad2Deg + delta.y * 0.2f, -70f, 70f);
        _aimDir = Quaternion.Euler(-el, hd, 0f) * Vector3.forward;
    }

    /// <summary>
    /// Hedef pilotu: halkayi ucagin "yukari" duzlemine getirecek yatisi ister, sonra burnu halkaya ceker.
    /// Halka neredeyse burnun onundeyse kanatlar duz kalir; yerde burun tekerini halkaya dogru cevirir.
    /// </summary>
    private void AimPilot(out float pitch, out float roll, out float yaw)
    {
        Vector3 d = Plane.transform.InverseTransformDirection(_aimDir);
        float off = Vector3.Angle(Vector3.forward, d);
        float side = Mathf.Atan2(d.x, Mathf.Max(0.05f, d.z)) * Mathf.Rad2Deg;
        float up = Mathf.Atan2(d.y, Mathf.Max(0.05f, d.z)) * Mathf.Rad2Deg;
        if (Plane.OnGround)
        {
            roll = Mathf.Clamp(side / 12f, -1f, 1f);
            yaw = roll;
            pitch = Mathf.Clamp(up / 8f, -1f, 1f);
            return;
        }
        bool fighter = Plane.Frame.Fighter;
        float bankMax = fighter ? 78f : 32f;
        float bankWant = Mathf.Atan2(d.x, d.y + (fighter ? 0.5f : 0.9f)) * Mathf.Rad2Deg;
        bankWant = Mathf.Clamp(bankWant, -bankMax, bankMax) * Mathf.Clamp01(off / (fighter ? 9f : 14f));
        if (Plane.Assist == FlAssist.Easy) roll = Mathf.Clamp(bankWant / Mathf.Max(5f, Plane.Frame.BankLimitEasy), -1f, 1f);
        else roll = Mathf.Clamp(Mathf.DeltaAngle(Plane.Bank, bankWant) * 0.05f, -1f, 1f);
        if (d.z < 0f) up = d.y >= -0.2f ? 60f : -20f;            // halka arkada: donus icin cek
        pitch = Mathf.Clamp(up / (fighter ? 10f : 6f), -0.6f, 1f);
        yaw = Mathf.Clamp(side / 6f, -0.35f, 0.35f) * (1f - Mathf.Clamp01(off / 20f));
    }

    private RectTransform Reticle(string name, Color c, float size, float gap)
    {
        RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(Root, false);
        UIKit.Place(r, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(size, size), Vector2.zero);
        Color sh = new Color(0f, 0f, 0f, 0.45f);
        if (gap > 0f)
        {
            // dort kisa cizgi + orta nokta (golgeli)
            for (int k = 0; k < 4; k++)
            {
                Vector2 d = k == 0 ? Vector2.up : k == 1 ? Vector2.down : k == 2 ? Vector2.left : Vector2.right;
                Vector2 sz = k < 2 ? new Vector2(3f, 10f) : new Vector2(10f, 3f);
                Vector2 pos = d * (gap + 5f);
                Image s = FlUiKit.Box(r, "S", sh);
                UIKit.Place(s.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), sz + Vector2.one * 2f, pos + new Vector2(0.8f, -0.8f));
                Image b = FlUiKit.Box(r, "B", c);
                UIKit.Place(b.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), sz, pos);
            }
            Image dot = FlUiKit.Box(r, "Dot", c, false, CareerKit.Disc);
            UIKit.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(6f, 6f), Vector2.zero);
        }
        else
        {
            // ucak sembolu: iki kanat cizgisi + kuyruk
            Image l = FlUiKit.Box(r, "L", c);
            UIKit.Place(l.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(12f, 2.5f), new Vector2(-10f, 0f));
            Image rr = FlUiKit.Box(r, "R", c);
            UIKit.Place(rr.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(12f, 2.5f), new Vector2(10f, 0f));
            Image t = FlUiKit.Box(r, "T", c);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(2.5f, 7f), new Vector2(0f, 3.5f));
        }
        foreach (Graphic g in r.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
        r.gameObject.SetActive(false);
        return r;
    }

    private void LateUpdate()
    {
        bool aim = AimActive && _cam != null;
        if (_aimRet == null) return;
        if (!aim || !Plane.gameObject.activeInHierarchy)
        {
            _aimRet.gameObject.SetActive(false);
            _noseMark.gameObject.SetActive(false);
            return;
        }
        Vector3 o = Plane.transform.position;
        PlaceMark(_aimRet, o + _aimDir * 1500f);
        PlaceMark(_noseMark, o + Plane.transform.forward * 1500f);
    }

    private void PlaceMark(RectTransform r, Vector3 world)
    {
        Vector3 sp = _cam.WorldToScreenPoint(world);
        bool vis = sp.z > 0f;
        r.gameObject.SetActive(vis);
        if (vis) r.anchoredPosition = ScreenToRoot(sp);
    }

    private static float Curve(float v)
    {
        float a = Mathf.Abs(v);
        if (a < 0.07f) return 0f;
        a = Mathf.Clamp01((a - 0.07f) / 0.93f);
        return Mathf.Sign(v) * (0.35f * a + 0.65f * a * a * a);
    }

    public Vector2 ConsumeCamDrag()
    {
        Vector2 d = CamDrag;
        CamDrag = Vector2.zero;
        return d;
    }

    public void SetVisible(bool v)
    {
        if (_canvas != null) _canvas.enabled = v;
    }
}

/// <summary>Ekran gostergeleri.</summary>
public sealed class FlHud : MonoBehaviour
{
    public RectTransform Root { get; private set; }
    private CanvasScaler _scaler;
    private TextMeshProUGUI _spd, _spdLbl, _alt, _vs, _hdg, _status, _warn, _objective, _callout, _toast, _big, _sub, _gs;
    private Image _spdBox, _altBox, _adiBox;
    /// <summary>Savas ucagi gorevlerinde Mach sayisi hiz kutusunun altinda gosterilir.</summary>
    public bool ShowMach;
    private bool _simple;
    private Image _bigBox;
    /// <summary>KOLAY: ufuk gostergesi yok, birimler km/s ve metre, yazilar daha iri.</summary>
    public bool Simple
    {
        get => _simple;
        set
        {
            if (_simple == value) return;
            _simple = value;
            _adiBox.rectTransform.localScale = value ? Vector3.zero : Vector3.one * 0.8f;
            _spdLbl.text = value ? Loc.T("KM/H") : "KT  IAS";
            _spdLbl.fontSize = _vs.fontSize = value ? 12f : 10f;
        }
    }
    private RectTransform _adi, _horizon, _bankPtr, _marker, _markerArrow;
    private TextMeshProUGUI _markerText;
    private Image _fade;
    private float _toastT, _bigT, _calloutT;
    private int _lastW, _lastH;
    private Camera _cam;

    public static FlHud Create(Transform parent, Camera cam)
    {
        GameObject go = new GameObject("FlHud");
        go.transform.SetParent(parent, false);
        FlHud h = go.AddComponent<FlHud>();
        h._cam = cam;
        h.Build();
        return h;
    }

    private void Build()
    {
        FlUiKit.MakeCanvas(gameObject, 55);
        _scaler = GetComponent<CanvasScaler>();
        Root = (RectTransform)transform;
        _lastW = Screen.width; _lastH = Screen.height;
        Canvas.ForceUpdateCanvases();
        float st = UIKit.SafeTop(Root);

        // --- sol ust: hiz kutusu
        Image spdBox = FlUiKit.Round(Root, "Spd", FlUiKit.Panel);
        _spdBox = spdBox;
        FlUiKit.Place(spdBox, new Vector2(0f, 1f), new Vector2(98f, 56f), new Vector2(8f, -50f - st));
        _spd = FlUiKit.Text(spdBox.rectTransform, "0", 26f, Color.white);
        UIKit.Place(_spd.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(96f, 30f), new Vector2(0f, 6f));
        _spdLbl = FlUiKit.Text(spdBox.rectTransform, "KT  IAS", 9f, FlUiKit.Cyan);
        UIKit.Place(_spdLbl.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(96f, 12f), new Vector2(0f, 5f));
        _gs = FlUiKit.Text(Root, "", 9f, new Color(1f, 1f, 1f, 0.75f));
        FlUiKit.Place(_gs, new Vector2(0f, 1f), new Vector2(110f, 12f), new Vector2(2f, -109f - st));
        _gs.gameObject.SetActive(false);                // yer hizi / Mach: gereksiz kalabalik

        // --- sag ust: irtifa + dikey hiz
        Image altBox = FlUiKit.Round(Root, "Alt", FlUiKit.Panel);
        _altBox = altBox;
        FlUiKit.Place(altBox, new Vector2(1f, 1f), new Vector2(100f, 56f), new Vector2(-8f, -50f - st));
        _alt = FlUiKit.Text(altBox.rectTransform, "0", 24f, Color.white);
        UIKit.Place(_alt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(98f, 30f), new Vector2(0f, 6f));
        _vs = FlUiKit.Text(altBox.rectTransform, "", 10f, FlUiKit.Cyan);
        UIKit.Place(_vs.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(98f, 12f), new Vector2(0f, 5f));

        // --- ust orta: ufuk gostergesi (ADI)
        Image adiBg = FlUiKit.Round(Root, "AdiFrame", new Color(0f, 0f, 0f, 0.5f));
        _adiBox = adiBg;
        FlUiKit.Place(adiBg, new Vector2(0.5f, 1f), new Vector2(92f, 92f), new Vector2(0f, -35f - st));
        adiBg.rectTransform.localScale = Vector3.one * 0.8f;     // dikey ekranda daha kucuk
        RectTransform mask = UIKit.NewRect("Mask", adiBg.rectTransform);
        UIKit.Place(mask, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(84f, 84f), Vector2.zero);
        mask.gameObject.AddComponent<RectMask2D>();
        _adi = mask;
        _horizon = UIKit.NewRect("Horizon", mask);
        UIKit.Place(_horizon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(400f, 400f), Vector2.zero);
        Image sky = FlUiKit.Box(_horizon, "Sky", new Color(0.18f, 0.5f, 0.92f, 1f));
        UIKit.Place(sky.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(400f, 200f), Vector2.zero);
        Image gnd = FlUiKit.Box(_horizon, "Ground", new Color(0.55f, 0.36f, 0.18f, 1f));
        UIKit.Place(gnd.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(400f, 200f), Vector2.zero);
        Image hl = FlUiKit.Box(_horizon, "Line", Color.white);
        UIKit.Place(hl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(400f, 1.5f), Vector2.zero);
        for (int k = -3; k <= 3; k++)
        {
            if (k == 0) continue;
            Image pl = FlUiKit.Box(_horizon, "P" + k, new Color(1f, 1f, 1f, 0.8f));
            UIKit.Place(pl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(k % 2 == 0 ? 30f : 16f, 1.2f), new Vector2(0f, k * 5f * PitchScale));
        }
        Image wingL = FlUiKit.Box(adiBg.rectTransform, "WL", FlUiKit.Amber);
        UIKit.Place(wingL.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(22f, 3f), new Vector2(-18f, 0f));
        Image wingR = FlUiKit.Box(adiBg.rectTransform, "WR", FlUiKit.Amber);
        UIKit.Place(wingR.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(22f, 3f), new Vector2(18f, 0f));
        Image dot = FlUiKit.Box(adiBg.rectTransform, "Dot", FlUiKit.Amber, false, CareerKit.Disc);
        UIKit.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(5f, 5f), Vector2.zero);
        _bankPtr = UIKit.NewRect("BankPtr", adiBg.rectTransform);
        UIKit.Place(_bankPtr, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(4f, 88f), Vector2.zero);
        Image bp = FlUiKit.Box(_bankPtr, "Tri", Color.white);
        UIKit.Place(bp.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(4f, 8f), Vector2.zero);

        _hdg = FlUiKit.Text(Root, "000", 12f, Color.white);
        FlUiKit.Place(_hdg, new Vector2(0.5f, 1f), new Vector2(90f, 16f), new Vector2(0f, -142f - st));
        _status = FlUiKit.Text(Root, "", 10f, FlUiKit.Cyan);
        FlUiKit.Place(_status, new Vector2(0.5f, 1f), new Vector2(344f, 14f), new Vector2(0f, -158f - st));
        _hdg.gameObject.SetActive(false);               // pusula yazisi ve durum satiri kaldirildi (butonlar zaten gosteriyor)
        _status.gameObject.SetActive(false);

        // --- uyarilar / anons / gorev
        _warn = FlUiKit.Text(Root, "", 22f, FlUiKit.Red);
        FlUiKit.Place(_warn, new Vector2(0.5f, 0.5f), new Vector2(344f, 30f), new Vector2(0f, 14f));
        _callout = FlUiKit.Text(Root, "", 30f, FlUiKit.Amber);
        FlUiKit.Place(_callout, new Vector2(0.5f, 0.5f), new Vector2(300f, 40f), new Vector2(0f, -26f));
        _bigBox = FlUiKit.Round(Root, "BigBox", new Color(0.03f, 0.06f, 0.12f, 0f));
        FlUiKit.Place(_bigBox, new Vector2(0.5f, 0.5f), new Vector2(340f, 118f), new Vector2(0f, 84f));
        _big = FlUiKit.Text(Root, "", 34f, Color.white);
        _big.enableAutoSizing = true;           // uzun (or. Turkce) baslik iki satira bolunup alt yaziya binmesin
        _big.fontSizeMax = 28f;
        _big.fontSizeMin = 18f;
        _big.textWrappingMode = TextWrappingModes.NoWrap;
        FlUiKit.Place(_big, new Vector2(0.5f, 0.5f), new Vector2(312f, 36f), new Vector2(0f, 120f));
        _sub = FlUiKit.Text(Root, "", 14f, new Color(1f, 0.93f, 0.7f, 1f));
        _sub.enableAutoSizing = true; _sub.fontSizeMin = 11f; _sub.fontSizeMax = 14f;
        FlUiKit.Place(_sub, new Vector2(0.5f, 0.5f), new Vector2(312f, 60f), new Vector2(0f, 65f));
        _toast = FlUiKit.Text(Root, "", 15f, Color.white);
        FlUiKit.Place(_toast, new Vector2(0.5f, 0.5f), new Vector2(344f, 22f), new Vector2(0f, -64f));
        Image objBg = FlUiKit.Round(Root, "ObjBg", FlUiKit.Panel);
        FlUiKit.Place(objBg, new Vector2(0.5f, 1f), new Vector2(344f, 32f), new Vector2(0f, -114f - st));
        _objective = FlUiKit.Text(objBg.rectTransform, "", 14f, Color.white);
        UIKit.Stretch(_objective.rectTransform);
        _objective.enableAutoSizing = true; _objective.fontSizeMin = 9f; _objective.fontSizeMax = 14f;
        _objective.margin = new Vector4(8f, 2f, 8f, 2f);

        // --- hedef isaretcisi
        _marker = UIKit.NewRect("Marker", Root);
        UIKit.Place(_marker, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30f, 30f), Vector2.zero);
        Image mk = FlUiKit.Box(_marker, "Diamond", FlUiKit.Target);
        UIKit.Place(mk.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(14f, 14f), Vector2.zero);
        mk.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        _markerArrow = UIKit.NewRect("Arrow", _marker);
        UIKit.Place(_markerArrow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(4f, 40f), Vector2.zero);
        Image ar = FlUiKit.Box(_markerArrow, "Tip", FlUiKit.Target);
        UIKit.Place(ar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(10f, 10f), Vector2.zero);
        ar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        _markerText = FlUiKit.Text(_marker, "", 13f, Color.white);
        UIKit.Place(_markerText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(120f, 14f), new Vector2(0f, -4f));
        _marker.gameObject.SetActive(false);

        _fade = FlUiKit.Box(Root, "Fade", new Color(0f, 0f, 0f, 1f));
        UIKit.Stretch(_fade.rectTransform);
        _fade.raycastTarget = false;
    }

    private const float PitchScale = 2.2f;   // derece -> birim

    private void Update()
    {
        if (Screen.width != _lastW || Screen.height != _lastH)
        {
            _lastW = Screen.width; _lastH = Screen.height;
            FlUiKit.FitScaler(_scaler);
        }
        float dt = Time.unscaledDeltaTime;
        if (_toastT > 0f) { _toastT -= dt; _toast.alpha = Mathf.Clamp01(_toastT / 0.4f); if (_toastT <= 0f) _toast.text = ""; }
        if (_bigT > 0f)
        {
            _bigT -= dt;
            float a = Mathf.Clamp01(_bigT / 0.5f);
            _big.alpha = a; _sub.alpha = a;
            _bigBox.color = new Color(0.03f, 0.06f, 0.12f, string.IsNullOrEmpty(_sub.text) ? 0f : a * 0.5f);
            if (_bigT <= 0f) { _big.text = ""; _sub.text = ""; }
        }
        if (_calloutT > 0f) { _calloutT -= dt; _callout.alpha = Mathf.Clamp01(_calloutT / 0.3f); if (_calloutT <= 0f) _callout.text = ""; }
    }

    // ------------------------------------------------------------------ API
    public void SetFlight(FlAircraft a)
    {
        int ias = Mathf.RoundToInt(_simple ? a.Ias * 1.852f / 5f : a.Ias) * (_simple ? 5 : 1);
        _spd.text = ias.ToString();
        _spd.color = a.Stalling ? FlUiKit.Red : (a.Ias > a.Frame.Vmo ? FlUiKit.Red : Color.white);
        _gs.text = "GS " + Mathf.RoundToInt(new Vector2(a.Velocity.x, a.Velocity.z).magnitude * FlAircraft.Kt) + "   M" + a.Mach.ToString("0.00");
        float altFt = a.transform.position.y * FlAircraft.Ft;
        _alt.text = _simple ? Mathf.RoundToInt(Mathf.Max(0f, a.RadioAlt)).ToString() : Mathf.RoundToInt(altFt / 10f) * 10 + "";
        int vs = Mathf.RoundToInt(a.VerticalSpeed * 196.85f / 50f) * 50;
        _vs.text = _simple ? Loc.T("METERS") : (vs > 0 ? "+" : "") + Mathf.Abs(vs) + " FPM   FT";
        _vs.color = vs < -1200 && a.RadioAlt < 300f ? FlUiKit.Red : FlUiKit.Cyan;
        _hdg.text = "HDG " + Mathf.RoundToInt(a.Heading).ToString("000");
        bool gs = ShowMach && !_simple;
        if (_gs.gameObject.activeSelf != gs) { _gs.gameObject.SetActive(gs); _gs.fontSize = 14f; }
        if (_simple) _spdLbl.text = ShowMach && a.Mach >= 0.8f ? "MACH " + a.Mach.ToString("0.0") : Loc.T("KM/H");
        if (gs)
        {
            _gs.text = "MACH " + a.Mach.ToString("0.00");
            _gs.color = a.Mach >= 1f ? FlUiKit.Amber : Color.white;
        }

        _horizon.localRotation = Quaternion.Euler(0f, 0f, a.Bank);
        _horizon.anchoredPosition = Quaternion.Euler(0f, 0f, a.Bank) * new Vector3(0f, -a.Pitch * PitchScale, 0f);
        _bankPtr.localRotation = Quaternion.Euler(0f, 0f, a.Bank);
    }

    public void SetStatus(string s) => _status.text = s;

    /// <summary>Ucus gostergeleri (hiz, irtifa, ufuk) acik / kapali - yer araci kullanirken kapanir.</summary>
    public void SetInstruments(bool speed, bool alt, bool adi)
    {
        if (_spdBox != null) _spdBox.gameObject.SetActive(speed);
        if (_altBox != null) _altBox.gameObject.SetActive(alt);
        if (_adiBox != null) _adiBox.gameObject.SetActive(adi);
    }

    /// <summary>Yer araci hizi (km/s) hiz kutusunda.</summary>
    public void SetGroundSpeed(float kmh)
    {
        _spd.text = Mathf.RoundToInt(Mathf.Abs(kmh)).ToString();
        _spd.color = Color.white;
        _spdLbl.text = Loc.T("KM/H");
    }
    public void SetObjective(string s) => _objective.text = s;
    public void SetWarning(string s, Color c)
    {
        _warn.text = s;
        _warn.color = c;
        _warn.alpha = string.IsNullOrEmpty(s) ? 0f : (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)));
    }

    public void Callout(string s, Color c, float hold = 0.9f) { _callout.text = s; _callout.color = c; _calloutT = hold; _callout.alpha = 1f; }
    public void Toast(string s, Color c, float hold = 2.2f) { _toast.text = s; _toast.color = c; _toastT = hold; _toast.alpha = 1f; }
    public void Big(string s, string sub, Color c, float hold = 2.4f)
    {
        _big.text = s; _big.color = c; _sub.text = sub ?? ""; _bigT = hold; _big.alpha = 1f; _sub.alpha = 1f;
    }

    public void SetFade(float a)
    {
        _fade.color = new Color(0f, 0f, 0f, a);
        _fade.enabled = a > 0.001f;
    }

    /// <summary>Dunyadaki hedefi gosterir (ekrandaysa elmas, degilse kenarda ok).</summary>
    public void SetMarker(Vector3? world, string label)
    {
        if (world == null || _cam == null) { _marker.gameObject.SetActive(false); return; }
        _marker.gameObject.SetActive(true);
        Vector3 sp = _cam.WorldToScreenPoint(world.Value);
        bool behind = sp.z < 0f;
        if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; }
        Vector2 size = Root.rect.size;
        Vector2 p = new Vector2(sp.x / Mathf.Max(1, Screen.width) * size.x - size.x * 0.5f, sp.y / Mathf.Max(1, Screen.height) * size.y - size.y * 0.5f);
        Vector2 lim = size * 0.5f - new Vector2(40f, 50f);
        bool off = behind || Mathf.Abs(p.x) > lim.x || Mathf.Abs(p.y) > lim.y;
        if (off)
        {
            if (behind && p.sqrMagnitude < 1f) p = Vector2.down;
            float k = Mathf.Min(lim.x / Mathf.Max(1e-3f, Mathf.Abs(p.x)), lim.y / Mathf.Max(1e-3f, Mathf.Abs(p.y)));
            if (k < 1f || behind) p *= Mathf.Min(1f, k);
            if (behind) { Vector2 dir = p.normalized; p = new Vector2(dir.x * lim.x, dir.y * lim.y); }
            _markerArrow.gameObject.SetActive(true);
            _markerArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-p.x, p.y) * Mathf.Rad2Deg);
        }
        else _markerArrow.gameObject.SetActive(false);
        _marker.anchoredPosition = p;
        _markerText.text = label;
    }
}
