using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ROBOTIK PLATFORM bolumu (levels.txt ortam: "robot spin"). Dorduncu hamleden sonra alarm calar, "PLATFORM DONUYOR"
/// uyarisi cikar ve platform 180 derece doner: asagidan yukari giden araba yukaridan asagi gitmeye baslar.
/// Platform bolumde TEK KEZ doner: cikis bundan sonra hep asagidadir.
/// Donen sadece goruntu ve ekran yonleridir; bulmacanin kendisi (cozum, ipuclari, carpisma) degismez.
/// 3D gorunum yoksa hic kurulmaz, bolum duz oynanir.
/// </summary>
[DisallowMultipleComponent]
public sealed class BoardSpin : MonoBehaviour
{
    private const int AtMove = 4;   // kacinci hamleden sonra doner
    private const float WarnSeconds = 1.7f, TurnSeconds = 1.7f, DoneSeconds = 1.2f;

    private static BoardSpin _inst;

    /// <summary>Platform ters duruyor: ekranda asagi, oyunda yukari demek.</summary>
    public static bool Flipped => _inst != null && _inst._flipped;

    /// <summary>Platform donuyor: hamle yapilamaz, sure islemez, ipucu bekler.</summary>
    public static bool Locked => _inst != null && _inst._locked;

    /// <summary>Ekran yonunu oyun yonune (ve tersini) cevirir.</summary>
    public static Vector2 Map(Vector2 dir) => Flipped ? -dir : dir;

    private CarView3D _view;
    private bool _flipped, _locked, _station;
    private AudioSource _hum;
    private float _humLevel;

    public static void Attach(CarView3D view)
    {
        BoardSpin s = view.gameObject.AddComponent<BoardSpin>();
        s._view = view;
        s._station = GeneratedLevels.TryLook(LevelProgression.GetCurrentLevel(), out string look, out _) && look == "space";
        _inst = s;
    }

    private void Start()
    {
        BuildUi();
        Sfx.PreparePlatform();
        _hum = gameObject.AddComponent<AudioSource>();
        _hum.clip = Sfx.PlatformHumClip;
        _hum.loop = true;
        _hum.playOnAwake = false;
        _hum.spatialBlend = 0f;
        _hum.volume = 0f;
        _hum.mute = !GameSettings.Sound;
        _hum.Play();
        StartCoroutine(Run());
    }

    private void OnDestroy()
    {
        if (_inst == this) _inst = null;
        if (_ui != null) Destroy(_ui);
        for (int i = 0; i < _made.Count; i++) if (_made[i] != null) Destroy(_made[i]);
        _made.Clear();
    }

    private static bool Ended => GameplayTimerAndLevelUI.Instance != null && GameplayTimerAndLevelUI.Instance.IsEnded;
    private static bool Busy => PuzzleCarController.AnyMoving || (TopDownStepMove2D.Instance != null && TopDownStepMove2D.Instance.IsMoving);

    /// <summary>Oyun durunca (ayarlar acikken) donus de durur.</summary>
    private static float Dt => Time.timeScale > 0f ? Mathf.Min(Time.unscaledDeltaTime, 0.05f) : 0f;

    private void Update()
    {
        // ortam ugultusu: donerken yukselir, oyun durunca / bitince susar
        float want = Time.timeScale <= 0f || Ended ? 0f : _locked ? 0.2f : 0.09f;
        _humLevel = Mathf.MoveTowards(_humLevel, want, Time.unscaledDeltaTime * 0.25f);
        _hum.volume = _humLevel;
        _hum.pitch = Mathf.MoveTowards(_hum.pitch, _locked ? 1.25f : 1f, Time.unscaledDeltaTime * 0.6f);
    }

    private IEnumerator Run()
    {
        while (!_flipped)
        {
            yield return null;
            if (Ended || GameStats.OutOfMoves || GameplayStartSfx.Playing || PuzzleBoosters.Picking) continue;
            if (GameStats.Moves < AtMove || Busy) continue;

            yield return Warn();
            if (Ended) { Calm(); continue; }

            // yeni hamle alinmaz; suren hamle bitsin
            _locked = true;
            while (Busy && !Ended) yield return null;
            // son hamlede bitise girdiyse ya da hamle hakki bittiyse donme
            if (Ended || GameStats.OutOfMoves) { _locked = false; Calm(); continue; }
            Guide.ShowMarker(null);
            Guide.Hide();
            yield return Turn();
            _locked = false;
            yield return Done();
        }
    }

    private void Calm()
    {
        _view.SetAlarm(0f);
        _ui.SetActive(false);
    }

    // ------------------------------------------------------------------ evreler
    private IEnumerator Warn()
    {
        Sfx.PlatformAlarm();
        GameSettings.Vibrate();
        Show(_station ? "STATION ROTATING!" : "PLATFORM ROTATING!", "DIRECTION WILL FLIP", Amber);
        float t = 0f;
        while (t < WarnSeconds && !Ended)
        {
            t += Dt;
            Animate(t, Mathf.Clamp01(t / 0.22f), Pulse(t));
            _view.SetAlarm(Pulse(t));
            yield return null;
        }
    }

    private IEnumerator Turn()
    {
        Sfx.PlatformTurn();
        float t = 0f;
        while (t < TurnSeconds)
        {
            t += Dt;
            float u = Mathf.Clamp01(t / TurnSeconds);
            float e = u * u * u * (u * (u * 6f - 15f) + 10f);   // yumusak kalkis ve durus
            _view.SetSpin(180f * e, 1f + 0.55f * Mathf.Sin(Mathf.PI * e));
            _view.SetAlarm(Pulse(t + WarnSeconds));
            Animate(t + WarnSeconds, 1f, Pulse(t + WarnSeconds));
            yield return null;
        }
        _flipped = true;
        _view.SetSpin(180f, 1f);
        Sfx.PlatformLock();
        Fx.Shake(0.09f, 0.3f);
        GameSettings.Vibrate();
    }

    private IEnumerator Done()
    {
        Show("DIRECTION FLIPPED!", "FINISH IS AT THE BOTTOM", Mint);
        _arrow.localEulerAngles = Vector3.zero;
        float t = 0f;
        while (t < DoneSeconds && !Ended)
        {
            t += Dt;
            _view.SetAlarm(1f - t / 0.4f);
            Animate(t, Mathf.Clamp01((DoneSeconds - t) / 0.25f), 0.7f * Mathf.Clamp01(1f - t / 0.6f));
            yield return null;
        }
        Calm();
    }

    /// <summary>Alarmin ritmi (ses de ayni aralikla calar).</summary>
    private static float Pulse(float t) => 0.5f - 0.5f * Mathf.Cos(t / Sfx.AlarmBeat * 2f * Mathf.PI);

    // ------------------------------------------------------------------ uyari seridi
    private static readonly Color Amber = new Color32(255, 178, 44, 255), Mint = new Color32(142, 226, 170, 255);
    private const float PanelW = 330f, PanelH = 90f, StripeH = 11f;

    private GameObject _ui;
    private RectTransform _panel, _arrow;
    private CanvasGroup _group;
    private Image _edge, _lineA, _lineB, _icon;
    private RawImage _stripeA, _stripeB;
    private TextMeshProUGUI _title, _sub;
    private Color _tint;
    private readonly System.Collections.Generic.List<Object> _made = new System.Collections.Generic.List<Object>();

    private void BuildUi()
    {
        _ui = new GameObject("PlatformWarning");
        UIKit.CreateCanvas(_ui, 46);
        Destroy(_ui.GetComponent<GraphicRaycaster>());   // dokunuslari hic tutmaz

        _edge = UIKit.NewImage("Edge", _ui.transform, EdgeSprite(), Color.clear);
        UIKit.Stretch(_edge.rectTransform);

        _panel = UIKit.NewRect("Panel", _ui.transform);
        UIKit.Place(_panel, new Vector2(0.5f, 0.795f), new Vector2(0.5f, 0.5f), new Vector2(PanelW, PanelH), Vector2.zero);
        _group = _panel.gameObject.AddComponent<CanvasGroup>();
        _group.blocksRaycasts = false;
        _group.interactable = false;

        Image back = UIKit.NewImage("Back", _panel, null, new Color(0.13f, 0.14f, 0.17f, 0.94f));
        UIKit.Stretch(back.rectTransform);
        Texture2D hazard = HazardTexture();
        _stripeA = Stripe(hazard, 1f);
        _stripeB = Stripe(hazard, 0f);
        _lineA = Line(1f);
        _lineB = Line(0f);

        _icon = UIKit.NewImage("Turn", _panel, ArrowSprite(), Color.white);
        _arrow = _icon.rectTransform;
        UIKit.Place(_arrow, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(52f, 52f), new Vector2(38f, 0f));

        _title = Label("Title", 23f, 10f, 32f);
        _sub = Label("Sub", 12f, -15f, 18f);
        _ui.SetActive(false);
    }

    private RawImage Stripe(Texture2D tex, float y)
    {
        RectTransform r = UIKit.NewRect("Hazard", _panel);
        UIKit.Place(r, new Vector2(0.5f, y), new Vector2(0.5f, y), new Vector2(PanelW, StripeH), Vector2.zero);
        RawImage i = r.gameObject.AddComponent<RawImage>();
        i.texture = tex;
        i.raycastTarget = false;
        return i;
    }

    private Image Line(float y)
    {
        Image i = UIKit.NewImage("Line", _panel, null, Color.white);
        UIKit.Place(i.rectTransform, new Vector2(0.5f, y), new Vector2(0.5f, 0.5f), new Vector2(PanelW, 2.5f), Vector2.zero);
        return i;
    }

    private TextMeshProUGUI Label(string name, float size, float y, float h)
    {
        TextMeshProUGUI t = UIKit.NewText(name, _panel, "", size, Color.white);
        UIKit.Place(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(PanelW - 82f, h), new Vector2(72f, y));
        t.enableAutoSizing = true;
        t.fontSizeMin = 8f;
        t.fontSizeMax = size;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    private void Show(string title, string sub, Color tint)
    {
        _tint = tint;
        _title.text = Loc.T(title, _title.font);
        _sub.text = Loc.T(sub, _sub.font);
        _sub.color = Color.Lerp(tint, Color.white, 0.55f);
        _icon.color = Color.Lerp(tint, Color.white, 0.2f);
        _stripeA.color = _stripeB.color = tint;
        // bant hep bitis tarafinda durur: oyuncunun arabasini kapatmaz
        float side = _flipped ? 0.2f : 0.795f;
        _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, side);
        Animate(0f, 0f, 0f);
        _ui.SetActive(true);
    }

    /// <summary>t: gecen sure, open: panelin acikligi (0-1), glow: kenar parlamasi (0-1).</summary>
    private void Animate(float t, float open, float glow)
    {
        float e = 1f - (1f - open) * (1f - open);
        _panel.localScale = new Vector3(1f, e, 1f);
        _group.alpha = e;
        Color c = _tint;
        c.a = 0.26f * glow * e;
        _edge.color = c;
        Color line = Color.Lerp(_tint, Color.white, 0.35f + 0.4f * glow);
        _lineA.color = _lineB.color = line;
        _title.color = Color.Lerp(Color.white, _tint, 0.45f * glow);
        _stripeA.uvRect = new Rect(t * 1.1f, 0f, PanelW / (StripeH * 2f), 1f);
        _stripeB.uvRect = new Rect(-t * 1.1f, 0f, PanelW / (StripeH * 2f), 1f);
        if (_tint == Amber) _arrow.localEulerAngles = new Vector3(0f, 0f, -t * 190f);
    }

    // ---------- kodla cizilen gorseller ----------
    private Texture2D NewTexture(int w, int h, System.Func<float, float, float> alpha, TextureWrapMode wrap, bool dark = false)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = wrap, filterMode = FilterMode.Bilinear };
        Color32[] px = new Color32[w * h];
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float a = Mathf.Clamp01(alpha((i + 0.5f) / w, (j + 0.5f) / h));
                byte v = (byte)Mathf.RoundToInt(a * 255f);
                px[j * w + i] = dark ? new Color32(v, v, v, 255) : new Color32(255, 255, 255, v);
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        _made.Add(tex);
        return tex;
    }

    private Sprite ToSprite(Texture2D tex)
    {
        Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        _made.Add(s);
        return s;
    }

    /// <summary>Egik ikaz seridi (yatayda kesintisiz tekrar eder).</summary>
    private Texture2D HazardTexture() => NewTexture(64, 32, (x, y) =>
    {
        float d = Mathf.Abs(Mathf.Repeat(x + y * 0.5f, 1f) - 0.5f);      // 0-0.5
        return Mathf.Clamp01((d - 0.25f) * 32f + 0.5f);
    }, TextureWrapMode.Repeat, true);

    /// <summary>Ekran kenarindan iceri dogru sonen isik.</summary>
    private Sprite EdgeSprite() => ToSprite(NewTexture(64, 128, (x, y) =>
    {
        float ex = Mathf.Clamp01(1f - Mathf.Min(x, 1f - x) / 0.2f), ey = Mathf.Clamp01(1f - Mathf.Min(y, 1f - y) / 0.1f);
        float k = 1f - (1f - ex * ex) * (1f - ey * ey);
        return k * k;
    }, TextureWrapMode.Clamp));

    /// <summary>Iki oklu donus isareti.</summary>
    private Sprite ArrowSprite() => ToSprite(NewTexture(128, 128, (x, y) =>
    {
        Vector2 p = new Vector2(x - 0.5f, y - 0.5f);
        if (p.x + p.y * 0.0001f < 0f) p = -p;                            // iki yarisi ayni (180 derece simetri)
        float r = p.magnitude, a = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg; // -90..90
        float ring = Mathf.Min((0.05f - Mathf.Abs(r - 0.33f)) * 128f + 0.5f, (a + 42f) * 0.75f + 0.5f);
        ring = Mathf.Min(ring, (72f - a) * 0.75f + 0.5f);
        // ok ucu: yayin alt ucunda, saat yonune bakar
        float th = -42f * Mathf.Deg2Rad;
        Vector2 c = new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * 0.33f, dir = new Vector2(Mathf.Sin(th), -Mathf.Cos(th));
        Vector2 q = p - c;
        float along = Vector2.Dot(q, dir), side = Mathf.Abs(Vector2.Dot(q, new Vector2(-dir.y, dir.x)));
        float head = Mathf.Min((along + 0.01f) * 128f + 0.5f, (0.13f * (1f - along / 0.17f) - side) * 100f + 0.5f);
        return Mathf.Max(ring, head);
    }, TextureWrapMode.Clamp));
}
