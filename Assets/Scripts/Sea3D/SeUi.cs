using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Tekne kontrolleri (dikey ekran): solda kaptan dumeni (tutup direksiyon gibi cevir; birakinca ortalanir),
/// sagda makine telgrafi kolu (STOP ortada, yukari ileri, asagi geri; FULL ustunde FLANK = %25 daha hizli).
/// Ustte kamera / korna / duraklat. Editor'de klavye: A/D dumen, W/S gaz, X bos, C kamera, H korna.
/// </summary>
public sealed class SeInput : MonoBehaviour
{
    public float Rudder;          // -1..1
    /// <summary>-1 tam geri .. 0 STOP .. 1 FULL .. 1.25 FLANK. Disaridan atanirsa kol oraya gecer; parmakla agir kol gibi izler.</summary>
    public float Throttle { get => _thr; set { _thr = Mathf.Clamp(value, -1f, MaxThr); _thrTarget = _thr; } }
    private float _thr, _thrTarget;
    public const float MaxThr = 1.25f;
    private float WheelLock = 270f;                // tam dumen icin cevirme acisi (3/4 tur; yaris yoke'unda daha az)
    public Vector2 CamDrag;
    public bool CamTouching;
    public event Action CameraNext, PauseRequest, Horn;

    public RectTransform Root { get; private set; }
    private CanvasScaler _scaler;
    private Canvas _canvas;
    private RectTransform _wheel, _lever, _track;
    private TextMeshProUGUI _gearText;
    private bool _steerHeld;
    private float _wheelAng, _wheelPrev;
    private float _feel = 1f;

    /// <summary>
    /// Tekneye gore dumen: kucuk spor teknelerde kucuk spor direksiyon, klasik teknede krom/fildisi direksiyon, yaris
    /// teknesinde karbon yoke (az cevrilir), romorkorde celik dumen, yelkenlide buyuk deri dumen; yuk gemisi ve yatlarda
    /// ahsap kaptan dumeni. Hareket hepsinde ayni: tutup cevir, birakinca ortalanir.
    /// </summary>
    public void SetHelm(string boatId)
    {
        FlControlArt.HelmStyle s = FlControlArt.StyleFor(boatId);
        // korna yalnizca buyuk gemilerde (kucuk teknede ekranda gereksiz yer kaplar)
        if (_horn != null) _horn.SetActive(true);   // her teknenin kendi kornasi var
        Image img = _wheel != null ? _wheel.GetComponent<Image>() : null;
        if (img != null) img.sprite = FlControlArt.HelmFor(s);
        switch (s)
        {
            case FlControlArt.HelmStyle.Race: WheelLock = 110f; _feel = 0.8f; break;      // yoke: kisa yol, hassas
            case FlControlArt.HelmStyle.Sport: case FlControlArt.HelmStyle.Runabout: WheelLock = 220f; _feel = 1f; break;
            default: WheelLock = 270f; _feel = 1f; break;
        }
        if (_wheel != null)
        {
            float size = s == FlControlArt.HelmStyle.Classic || s == FlControlArt.HelmStyle.Sail ? 156f : s == FlControlArt.HelmStyle.Race ? 168f : 146f;
            _wheel.sizeDelta = new Vector2(size, size);
        }
        _wheelAng = 0f;
    }
    private Vector2 _wheelCenter;
    private float _sb, _st;
    private int _lastW, _lastH;
    private float _kbRudder;
    private const float TrackH = 270f;             // uzun kol: daha hassas ayar

    public static SeInput Create(Transform parent)
    {
        GameObject go = new GameObject("SeInput");
        go.transform.SetParent(parent, false);
        SeInput i = go.AddComponent<SeInput>();
        i.Build();
        return i;
    }

    private void Build()
    {
        _canvas = FlUiKit.MakeCanvas(gameObject, 60);
        _scaler = GetComponent<CanvasScaler>();
        Root = (RectTransform)transform;
        _lastW = Screen.width; _lastH = Screen.height;
        Canvas.ForceUpdateCanvases();
        _sb = UIKit.SafeBottom(Root);
        _st = UIKit.SafeTop(Root);

        Image cam = FlUiKit.Box(Root, "CamDrag", new Color(0, 0, 0, 0), true);
        UIKit.Stretch(cam.rectTransform);
        FlTouch ct = cam.gameObject.AddComponent<FlTouch>();
        Vector2 last = Vector2.zero;
        ct.Down = e => { CamTouching = true; last = e.position; };
        ct.Drag = e => { CamDrag += (e.position - last) / Mathf.Max(1f, Screen.dpi > 0 ? Screen.dpi : 160f); last = e.position; };
        ct.Up = e => { CamTouching = false; };

        // --- kaptan dumeni (sol alt): tutup cevir. Parmak dumenin merkezi etrafinda donduruldukce dumen o kadar doner
        // (3/4 tur = tam dumen); merkeze cok yakin dokunuslarda yatay surukleme. Birakinca direksiyon gibi ortalanir.
        Image zone = FlUiKit.Box(Root, "SteerZone", new Color(0, 0, 0, 0), true);
        RectTransform zr = zone.rectTransform;
        zr.anchorMin = new Vector2(0f, 0f); zr.anchorMax = new Vector2(0.55f, 0.42f);
        zr.offsetMin = zr.offsetMax = Vector2.zero;
        FlTouch zt = zone.gameObject.AddComponent<FlTouch>();
        _wheelCenter = new Vector2(100f, 112f + _sb);
        Image helm = FlUiKit.Box(Root, "Helm", Color.white, false, FlControlArt.Helm);
        _wheel = helm.rectTransform;
        UIKit.Place(_wheel, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(156f, 156f), _wheelCenter);

        zt.Down = e => { _steerHeld = true; _wheelPrev = WheelAngle(e.position, out _); };
        zt.Drag = e =>
        {
            float a = WheelAngle(e.position, out float r);
            float d = r > 26f ? -Mathf.DeltaAngle(_wheelPrev, a) : 0f;
            if (r <= 26f) d = (e.delta.x / Mathf.Max(0.01f, Root.lossyScale.x)) * 1.4f;
            _wheelAng = Mathf.Clamp(_wheelAng + d * _feel, -WheelLock, WheelLock);
            _wheelPrev = a;
        };
        zt.Up = e => { _steerHeld = false; };

        // --- gaz kolu (sag): orta bos
        Image track = FlUiKit.Round(Root, "Track", new Color(1f, 1f, 1f, 0.16f), true);
        _track = track.rectTransform;
        UIKit.Place(_track, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(66f, TrackH + 30f), new Vector2(-12f, 24f + _sb));
        string[] labels = { "FASTEST", "FAST", "SLOW", "STOP", "REVERSE" };
        float[] at = { MaxThr, 1f, 0.5f, 0f, -0.6f };
        for (int i = 0; i < labels.Length; i++)
        {
            float y = 15f + LeverPos(at[i]) * TrackH;
            Image line = FlUiKit.Box(_track, "Det", i == 0 ? new Color(1f, 0.62f, 0.3f, 0.8f) : new Color(1f, 1f, 1f, i == 3 ? 0.7f : 0.45f));
            UIKit.Place(line.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(i == 3 ? 50f : 40f, 2f), new Vector2(0f, y));
            TextMeshProUGUI t = FlUiKit.Text(_track, labels[i], 10f, new Color(1f, 1f, 1f, 0.95f), TextAlignmentOptions.Right);
            UIKit.Place(t.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(66f, 14f), new Vector2(-4f, y));
        }
        Image lever = FlUiKit.Round(_track, "Lever", new Color(0.87f, 0.75f, 0.45f, 0.97f));
        _lever = lever.rectTransform;
        UIKit.Place(_lever, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(58f, 30f), Vector2.zero);
        _gearText = FlUiKit.Text(_track, "STOP", 12f, FlUiKit.Amber);
        UIKit.Place(_gearText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(90f, 16f), new Vector2(0f, 4f));
        FlTouch tt = track.gameObject.AddComponent<FlTouch>();
        Action<PointerEventData> set = e =>
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_track, e.position, null, out Vector2 lp);
            float v = Mathf.Clamp01((lp.y - 15f) / TrackH) * (MaxThr + 1f) - 1f;
            if (Mathf.Abs(v) < 0.07f) v = 0f;                 // STOP kilidi
            else if (_thrTarget <= 1.005f && v > 1f && v < 1.1f) v = 1f;     // FLANK'e gecmek icin biraz daha it
            else if (Mathf.Abs(v - 1f) < 0.04f) v = 1f;
            _thrTarget = v;
        };
        tt.Down = set;
        tt.Drag = set;

        // --- ust sag: kamera, korna, duraklat
        Button pause = UIKit.IconButton(Root, "ui_btn_pause", 40f, () => PauseRequest?.Invoke());
        UIKit.Place((RectTransform)pause.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(40f, 40f), new Vector2(-8f, -6f - _st));
        SmallButton("CAM", new Vector2(-54f, -9f - _st), () => CameraNext?.Invoke());
        _horn = SmallButton("HORN", new Vector2(-104f, -9f - _st), () => Horn?.Invoke());
    }

    private GameObject _horn;

    private GameObject SmallButton(string label, Vector2 posFromTopRight, Action click)
    {
        Image img = FlUiKit.Round(Root, label, FlUiKit.Panel, true);
        UIKit.Place(img.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(46f, 34f), posFromTopRight);
        TextMeshProUGUI t = FlUiKit.Text(img.rectTransform, label, 11f, Color.white);
        UIKit.Stretch(t.rectTransform);
        t.rectTransform.offsetMin = new Vector2(4f, 3f);
        t.rectTransform.offsetMax = new Vector2(-4f, -3f);
        t.enableAutoSizing = true;              // KORNA gibi uzun yazi butonun disina tasmasin
        t.fontSizeMin = 6f;
        t.fontSizeMax = 11f;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        Button b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(() => { UIKit.PlayClick(); click(); });
        return img.gameObject;
    }

    public Vector2 ConsumeCamDrag()
    {
        Vector2 d = CamDrag;
        CamDrag = Vector2.zero;
        return d;
    }

    public void SetVisible(bool v) { if (_canvas != null) _canvas.enabled = v; }

    /// <summary>Gorev butonu (sag alt koseye gore; gaz kolunun solunda kullanilir). Alt guvenli bosluk eklenir.</summary>
    public Image AddAction(string label, Vector2 posFromBottomRight, Vector2 size, Action click, out TextMeshProUGUI text)
    {
        Image img = FlUiKit.Round(Root, label, new Color(0.05f, 0.35f, 0.55f, 0.85f), true);
        UIKit.Place(img.rectTransform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), size, posFromBottomRight + new Vector2(0f, _sb));
        text = FlUiKit.Text(img.rectTransform, label, 12f, Color.white);
        UIKit.Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(4f, 3f);
        text.rectTransform.offsetMax = new Vector2(-4f, -3f);
        text.enableAutoSizing = true;
        text.fontSizeMin = 7f;
        text.fontSizeMax = 12f;
        Button b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(() => { UIKit.PlayClick(); click(); });
        return img;
    }

    private void Update()
    {
        if (Screen.width != _lastW || Screen.height != _lastH)
        {
            _lastW = Screen.width; _lastH = Screen.height;
            FlUiKit.FitScaler(_scaler);
        }
        float dt = Time.unscaledDeltaTime;
        Keyboard kb = Keyboard.current;
        float kr = 0f;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kr -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kr += 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) _thrTarget = Mathf.Clamp(_thrTarget + dt * 0.8f, -1f, MaxThr);
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) _thrTarget = Mathf.Clamp(_thrTarget - dt * 0.8f, -1f, MaxThr);
            if (kb.xKey.wasPressedThisFrame) Throttle = 0f;
            if (kb.cKey.wasPressedThisFrame) CameraNext?.Invoke();
            if (kb.hKey.wasPressedThisFrame) Horn?.Invoke();
            if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame) PauseRequest?.Invoke();
        }
        _kbRudder = Mathf.MoveTowards(_kbRudder, kr, dt * (kr == 0f ? 3f : 2f));
        // birakinca dumen direksiyon gibi kendiliginden ortalanir
        if (!_steerHeld) _wheelAng = Mathf.MoveTowards(_wheelAng * Mathf.Exp(-dt * 2.2f), 0f, dt * 20f);
        Rudder = Mathf.Clamp(_wheelAng / WheelLock + _kbRudder, -1f, 1f);
        // telgraf kolu: agir kol, parmagi yumusakca izler (STOP'tan FULL'e ~2 sn)
        _thr = Mathf.MoveTowards(_thr, _thrTarget, dt * 0.34f);     // kol sakin ilerler (geri tam yol -> ileri tam yol ~6.5 sn)

        _wheel.localRotation = Quaternion.Euler(0f, 0f, -Rudder * WheelLock);
        _lever.anchoredPosition = new Vector2(0f, 15f + LeverPos(_thr) * TrackH);
        _gearText.text = _thr > 1.005f ? "FLANK" : _thr > 0.02f ? "AHEAD " + Mathf.RoundToInt(_thr * 100f) + "%" : _thr < -0.02f ? "ASTERN" : "STOP";
        _gearText.color = _thr > 1.005f ? new Color(1f, 0.62f, 0.3f, 1f) : _thr > 0.02f ? FlUiKit.Green : _thr < -0.02f ? FlUiKit.Red : FlUiKit.Amber;
    }

    /// <summary>Kol konumu (0 alt .. 1 ust): -1 geri .. MaxThr FLANK.</summary>
    private static float LeverPos(float v) => (v + 1f) / (MaxThr + 1f);

    /// <summary>Parmagin dumen merkezine gore acisi (derece) ve uzakligi (kanvas birimi).</summary>
    private float WheelAngle(Vector2 screen, out float radius)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, screen, null, out Vector2 lp);
        Vector2 o = lp - (_wheelCenter - Root.rect.size * Root.pivot);
        radius = o.magnitude;
        return Mathf.Atan2(o.y, o.x) * Mathf.Rad2Deg;
    }
}

/// <summary>Tekne gostergeleri: hiz (knot), pusula, devir, gorev, hedef isaretcisi, uyari ve buyuk yazilar.</summary>
public sealed class SeHud : MonoBehaviour
{
    public RectTransform Root { get; private set; }
    private CanvasScaler _scaler;
    private TextMeshProUGUI _spd, _hdg, _rpm, _hull, _objective, _big, _sub, _toast, _warn;
    private RectTransform _marker, _arrow, _needle;
    private TextMeshProUGUI _markerText;
    private Image _fade;
    private float _toastT, _bigT;
    private Image _bigBox;
    private int _lastW, _lastH;
    private Camera _cam;

    public static SeHud Create(Transform parent, Camera cam)
    {
        GameObject go = new GameObject("SeHud");
        go.transform.SetParent(parent, false);
        SeHud h = go.AddComponent<SeHud>();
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

        Image spd = FlUiKit.Round(Root, "Spd", FlUiKit.Panel);
        FlUiKit.Place(spd, new Vector2(0f, 1f), new Vector2(98f, 58f), new Vector2(8f, -8f - st));
        _spd = FlUiKit.Text(spd.rectTransform, "0", 26f, Color.white);
        UIKit.Place(_spd.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(96f, 30f), new Vector2(0f, 6f));
        TextMeshProUGUI kn = FlUiKit.Text(spd.rectTransform, "KNOTS", 9f, FlUiKit.Cyan);
        UIKit.Place(kn.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(96f, 12f), new Vector2(0f, 5f));

        // pusula (ortada ust)
        Image comp = FlUiKit.Box(Root, "Compass", new Color(0f, 0f, 0f, 0.42f), false, CareerKit.Disc);
        // hiz kutusu ile sag ustteki butonlarin tam ortasinda (KORNA butonunun altina girmez)
        FlUiKit.Place(comp, new Vector2(0.5f, 1f), new Vector2(60f, 60f), new Vector2(-21f, -8f - st));
        _needle = UIKit.NewRect("Needle", comp.rectTransform);
        UIKit.Stretch(_needle);
        string[] nesw = { "N", "E", "S", "W" };
        for (int k = 0; k < 4; k++)
        {
            RectTransform holder = UIKit.NewRect("C" + k, _needle);
            UIKit.Stretch(holder);
            holder.localRotation = Quaternion.Euler(0f, 0f, -k * 90f);
            TextMeshProUGUI t = FlUiKit.Text(holder, nesw[k], 9f, k == 0 ? FlUiKit.Red : Color.white);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(20f, 14f), new Vector2(0f, -3f));
        }
        Image lub = FlUiKit.Box(comp.rectTransform, "Lubber", FlUiKit.Amber);
        UIKit.Place(lub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(3f, 12f), new Vector2(0f, 4f));
        _hdg = FlUiKit.Text(comp.rectTransform, "000", 12f, Color.white);
        UIKit.Place(_hdg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 16f), Vector2.zero);

        Image rpmBox = FlUiKit.Round(Root, "Rpm", FlUiKit.Panel);
        FlUiKit.Place(rpmBox, new Vector2(0f, 1f), new Vector2(98f, 22f), new Vector2(8f, -70f - st));
        _rpm = FlUiKit.Text(rpmBox.rectTransform, "", 10f, FlUiKit.Cyan);
        UIKit.Stretch(_rpm.rectTransform);

        Image hullBox = FlUiKit.Round(Root, "Hull", FlUiKit.Panel);
        FlUiKit.Place(hullBox, new Vector2(1f, 1f), new Vector2(98f, 22f), new Vector2(-8f, -70f - st));
        _hull = FlUiKit.Text(hullBox.rectTransform, "HULL 100%", 10f, FlUiKit.Green);
        UIKit.Stretch(_hull.rectTransform);

        Image objBg = FlUiKit.Round(Root, "ObjBg", FlUiKit.Panel);
        FlUiKit.Place(objBg, new Vector2(0.5f, 1f), new Vector2(344f, 28f), new Vector2(0f, -100f - st));
        _objective = FlUiKit.Text(objBg.rectTransform, "", 12f, Color.white);
        UIKit.Stretch(_objective.rectTransform);

        _warn = FlUiKit.Text(Root, "", 20f, FlUiKit.Red);
        FlUiKit.Place(_warn, new Vector2(0.5f, 0.5f), new Vector2(344f, 30f), new Vector2(0f, 20f));
        _bigBox = FlUiKit.Round(Root, "BigBox", new Color(0.03f, 0.06f, 0.12f, 0f));
        FlUiKit.Place(_bigBox, new Vector2(0.5f, 0.5f), new Vector2(340f, 118f), new Vector2(0f, 93f));
        _big = FlUiKit.Text(Root, "", 32f, Color.white);
        _big.enableAutoSizing = true;           // uzun (or. Turkce) baslik iki satira bolunup alt yaziya binmesin
        _big.fontSizeMax = 28f;
        _big.fontSizeMin = 18f;
        _big.textWrappingMode = TextWrappingModes.NoWrap;
        FlUiKit.Place(_big, new Vector2(0.5f, 0.5f), new Vector2(312f, 36f), new Vector2(0f, 129f));
        _sub = FlUiKit.Text(Root, "", 13f, new Color(1f, 0.9f, 0.6f, 1f));
        _sub.enableAutoSizing = true; _sub.fontSizeMin = 11f; _sub.fontSizeMax = 14f;
        FlUiKit.Place(_sub, new Vector2(0.5f, 0.5f), new Vector2(312f, 60f), new Vector2(0f, 74f));
        _toast = FlUiKit.Text(Root, "", 15f, Color.white);
        FlUiKit.Place(_toast, new Vector2(0.5f, 0.5f), new Vector2(344f, 22f), new Vector2(0f, -20f));

        _marker = UIKit.NewRect("Marker", Root);
        UIKit.Place(_marker, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30f, 30f), Vector2.zero);
        Image mk = FlUiKit.Box(_marker, "Diamond", FlUiKit.Target);
        UIKit.Place(mk.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(14f, 14f), Vector2.zero);
        mk.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        _arrow = UIKit.NewRect("Arrow", _marker);
        UIKit.Place(_arrow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(4f, 40f), Vector2.zero);
        Image ar = FlUiKit.Box(_arrow, "Tip", FlUiKit.Target);
        UIKit.Place(ar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(10f, 10f), Vector2.zero);
        ar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        _markerText = FlUiKit.Text(_marker, "", 10f, FlUiKit.Target);
        UIKit.Place(_markerText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(120f, 14f), new Vector2(0f, -4f));
        _marker.gameObject.SetActive(false);

        BuildProx();
        _fade = FlUiKit.Box(Root, "Fade", new Color(0f, 0f, 0f, 1f));
        UIKit.Stretch(_fade.rectTransform);
        _fade.raycastTarget = false;
    }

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
            _bigBox.color = new Color(0.03f, 0.06f, 0.12f, string.IsNullOrEmpty(_sub.text) ? 0f : a * 0.55f);
            if (_bigT <= 0f) { _big.text = ""; _sub.text = ""; }
        }
    }

    public void SetBoat(SeBoat b)
    {
        _spd.text = Mathf.RoundToInt(b.SpeedKn).ToString();
        _hdg.text = Mathf.RoundToInt(b.Heading).ToString("000");
        _needle.localRotation = Quaternion.Euler(0f, 0f, b.Heading);
        _rpm.text = Mathf.RoundToInt(b.Rpm / 50f) * 50 + " RPM";
    }

    public void SetHull(float pct)
    {
        int p = Mathf.Clamp(Mathf.RoundToInt(pct), 0, 100);
        _hull.text = "HULL " + p + "%";
        _hull.color = p > 60 ? FlUiKit.Green : p > 30 ? FlUiKit.Amber : FlUiKit.Red;
    }

    public void SetObjective(string s) => _objective.text = s;
    public void SetWarning(string s, Color c) { _warn.color = c; SetWarning(s); }
    public void SetWarning(string s) { _warn.text = s; _warn.alpha = string.IsNullOrEmpty(s) ? 0f : 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)); }
    public void Toast(string s, Color c, float hold = 2f) { _toast.text = s; _toast.color = c; _toastT = hold; _toast.alpha = 1f; }
    public void Big(string s, string sub, Color c, float hold = 2.4f) { _big.text = s; _big.color = c; _sub.text = sub ?? ""; _bigT = hold; _big.alpha = 1f; _sub.alpha = 1f; }
    public void SetFade(float a) { _fade.color = new Color(0f, 0f, 0f, a); _fade.enabled = a > 0.001f; }

    // yakinlik unlemleri: teknenin yaklastigi kose / yan (sol on, sag on, sol, sag, sol kic, sag kic)
    private readonly RectTransform[] _prox = new RectTransform[6];
    private readonly Image[] _proxImg = new Image[6];

    private void BuildProx()
    {
        for (int i = 0; i < _prox.Length; i++)
        {
            Image img = FlUiKit.Round(Root, "Prox" + i, FlUiKit.Amber);
            img.raycastTarget = false;
            RectTransform r = img.rectTransform;
            UIKit.Place(r, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30f, 30f), Vector2.zero);
            TextMeshProUGUI t = FlUiKit.Text(r, "!", 20f, Color.white);
            UIKit.Stretch(t.rectTransform);
            _prox[i] = r;
            _proxImg[i] = img;
            r.gameObject.SetActive(false);
        }
    }

    /// <summary>Teknenin bir kosesinde unlem: level 0 gizli .. 1 degmek uzere (sarı -> kirmizi, hizli nabiz).</summary>
    public void SetProximity(int i, Vector3 world, float level)
    {
        if (i < 0 || i >= _prox.Length || _prox[i] == null) return;
        RectTransform r = _prox[i];
        Vector3 sp = _cam != null ? _cam.WorldToScreenPoint(world) : Vector3.back;
        if (level < 0.18f || sp.z < 0f) { if (r.gameObject.activeSelf) r.gameObject.SetActive(false); return; }
        Vector2 size = Root.rect.size;
        Vector2 p = new Vector2(sp.x / Mathf.Max(1, Screen.width) * size.x - size.x * 0.5f, sp.y / Mathf.Max(1, Screen.height) * size.y - size.y * 0.5f);
        p.x = Mathf.Clamp(p.x, -size.x * 0.5f + 24f, size.x * 0.5f - 24f);
        p.y = Mathf.Clamp(p.y, -size.y * 0.5f + 140f, size.y * 0.5f - 150f);
        if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
        r.anchoredPosition = p;
        float pulse = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * (6f + level * 10f));
        r.localScale = Vector3.one * Mathf.Lerp(0.75f, 1.1f, level) * pulse;
        Color c = Color.Lerp(FlUiKit.Amber, FlUiKit.Red, Mathf.Clamp01((level - 0.4f) / 0.4f));
        c.a = Mathf.Lerp(0.6f, 0.95f, level);
        _proxImg[i].color = c;
    }

    public void SetMarker(Vector3? world, string label)
    {
        if (world == null || _cam == null) { _marker.gameObject.SetActive(false); return; }
        _marker.gameObject.SetActive(true);
        Vector3 sp = _cam.WorldToScreenPoint(world.Value);
        bool behind = sp.z < 0f;
        if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; }
        Vector2 size = Root.rect.size;
        Vector2 p = new Vector2(sp.x / Mathf.Max(1, Screen.width) * size.x - size.x * 0.5f, sp.y / Mathf.Max(1, Screen.height) * size.y - size.y * 0.5f);
        Vector2 lim = size * 0.5f - new Vector2(40f, 60f);
        bool off = behind || Mathf.Abs(p.x) > lim.x || Mathf.Abs(p.y) > lim.y;
        if (off)
        {
            if (behind && p.sqrMagnitude < 1f) p = Vector2.down;
            if (behind) { Vector2 dir = p.normalized; p = new Vector2(dir.x * lim.x, dir.y * lim.y); }
            else
            {
                float k = Mathf.Min(lim.x / Mathf.Max(1e-3f, Mathf.Abs(p.x)), lim.y / Mathf.Max(1e-3f, Mathf.Abs(p.y)));
                p *= Mathf.Min(1f, k);
            }
            _arrow.gameObject.SetActive(true);
            _arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-p.x, p.y) * Mathf.Rad2Deg);
        }
        else _arrow.gameObject.SetActive(false);
        // ust gostergelerin ve alt kontrollerin ustune binmesin
        p.x = Mathf.Clamp(p.x, -lim.x, lim.x);
        p.y = Mathf.Clamp(p.y, -size.y * 0.5f + 150f, size.y * 0.5f - 160f);
        _marker.anchoredPosition = p;
        _markerText.text = label;
    }
}
