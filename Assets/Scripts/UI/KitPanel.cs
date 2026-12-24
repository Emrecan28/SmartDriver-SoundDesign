using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Ortak stilde acilir pencere: karartilmis arka plan, cerceveli kart, baslik seridi
/// (veya hazir afis), kapat butonu ve satir/buton ekleme yardimcilari.
/// Ayarlar, pause, kazanma ve kaybetme panelleri bunu kullanir.
/// </summary>
[DisallowMultipleComponent]
public sealed class KitPanel : MonoBehaviour
{
    public const float CardWidth = 316f;
    public const float RowWidth = 280f;
    public const float TopPad = 50f;

    /// <summary>Gorunum icinde yukaridan asagi yerlesim imleci.</summary>
    public float Y;

    public RectTransform Card { get; private set; }
    public System.Action Closed;

    private CanvasGroup _group;
    private RectTransform _fit;
    private RectTransform _ribbon;
    private TMP_Text _title;
    private bool _closing;

    /// <param name="onCloseButton">Kapat (X) butonu ve bosluga dokunma bunu cagirir; null ise panel kapanir.</param>
    public static KitPanel Create(string name, int sortingOrder, string title, bool showClose, bool closeOnDim,
        UnityAction onCloseButton = null, string cardSprite = "ui_panel")
    {
        GameObject go = new GameObject(name);
        KitPanel p = go.AddComponent<KitPanel>();
        p.Build(sortingOrder, title, showClose, closeOnDim, onCloseButton, cardSprite);
        if (name != null && name.Contains("Pause"))
        {
            p.AddSoundToggle();   // mola panellerinde kucuk ses ac/kapa
        }
        return p;
    }

    /// <summary>Kartin sol ust kosesine kucuk, goze batmayan ses ac/kapa dugmesi (ses + muzik birlikte).</summary>
    public void AddSoundToggle()
    {
        // kapat (X) dugmesinin birebir aynasi: sol ust kosede, ayni boyda koseli dugme (acik: mavi, kapali: gri)
        Button b = null;
        Image img = null;
        b = UIKit.IconButton(Card, "ui_icon_close", 36f, () =>
        {
            bool on = GameSettings.Sound || GameSettings.Music;
            GameSettings.Sound = !on;
            GameSettings.Music = !on;
            if (!on) UIKit.PlayClick();
            img.sprite = PauseArt.SoundTile(!on);
            StartCoroutine(Punch((RectTransform)b.transform, 0.18f));
        });
        b.gameObject.name = "SoundToggle";
        RectTransform r = (RectTransform)b.transform;
        UIKit.Place(r, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(36f, 36f), new Vector2(8f, -8f));
        img = b.targetGraphic as Image;
        img.sprite = PauseArt.SoundTile(GameSettings.Sound || GameSettings.Music);
    }

    private void Build(int sortingOrder, string title, bool showClose, bool closeOnDim, UnityAction onCloseButton, string cardSprite)
    {
        UIKit.CreateCanvas(gameObject, sortingOrder);
        _group = gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;

        UnityAction closeAction = onCloseButton != null ? onCloseButton : new UnityAction(Close);

        Image dim = UIKit.NewImage("Dim", transform, null, new Color(0f, 0f, 0f, 0.62f), true);
        UIKit.Stretch(dim.rectTransform);
        if (closeOnDim)
        {
            Button dimButton = dim.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(closeAction);
        }

        _fit = UIKit.NewRect("Fit", transform);
        _fit.anchorMin = _fit.anchorMax = new Vector2(0.5f, 0.5f);
        _fit.sizeDelta = Vector2.zero;

        Image card = UIKit.NewImage("Card", _fit, UIKit.GetSprite(cardSprite), Color.white, true);
        card.type = Image.Type.Sliced;
        card.pixelsPerUnitMultiplier = 2.3f;
        Card = card.rectTransform;
        Card.sizeDelta = new Vector2(CardWidth, 300f);

        if (title != null)
        {
            Image ribbon = UIKit.NewImage("Ribbon", Card, UIKit.GetSprite("ui_ribbon"), Color.white);
            _ribbon = ribbon.rectTransform;
            UIKit.Place(_ribbon, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(214f, 46f), new Vector2(0f, 2f));
            UIKit.SetSliced(ribbon, 46f);
            _title = UIKit.NewText("Title", _ribbon, title, 21f, UIKit.TitleColor);
            UIKit.Stretch(_title.rectTransform);
            // uzun (or. Turkce) baslik serit icinde tek satir kalir, sigmazsa kuculur
            _title.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            _title.margin = new Vector4(16f, 0f, 16f, 0f);
            _title.enableAutoSizing = true;
            _title.fontSizeMax = 21f;
            _title.fontSizeMin = 11f;
        }

        if (showClose)
        {
            Button close = UIKit.IconButton(Card, "ui_icon_close", 36f, closeAction);
            UIKit.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(36f, 36f), new Vector2(-8f, -8f));
        }
    }

    private void Start()
    {
        StartCoroutine(PopIn());
    }

    // ---------- baslik ----------

    /// <summary>Serit yazisi yerine buyuk, yumusak koseli bir duraklat (||) simgesi.</summary>
    public void SetPauseGlyph()
    {
        if (_title == null || _ribbon == null) return;
        _title.gameObject.SetActive(false);
        Image g = UIKit.NewImage("PauseGlyph", _ribbon, PauseArt.Glyph(), Color.white);
        g.preserveAspect = true;
        UIKit.Place(g.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30f, 30f), new Vector2(0f, 2f));
        StartCoroutine(Breathe(g.rectTransform));
    }

    private static IEnumerator Breathe(RectTransform r)
    {
        while (r != null)
        {
            float k = 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 3f);
            r.localScale = new Vector3(k, k, 1f);
            yield return null;
        }
    }

    public void SetTitle(string title)
    {
        if (_title != null) _title.text = title;
    }

    /// <summary>Seridin yerine buyuk kazanma / kaybetme afisi koyar.</summary>
    public RectTransform SetBanner(bool win, float width)
    {
        if (_ribbon != null) _ribbon.gameObject.SetActive(false);
        Sprite s = UIKit.GetSprite(win ? "ui_banner_victory" : "ui_banner_defeat");
        float h = s != null ? width * s.rect.height / Mathf.Max(1f, s.rect.width) : 70f;
        Image banner = UIKit.NewImage("Banner", Card, s, Color.white);
        banner.preserveAspect = true;
        UIKit.Place(banner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(width, h), new Vector2(0f, 4f));
        SignText.Add(banner.transform, win ? "VICTORY!" : "DEFEAT!", new Rect(0.17f, win ? 0.36f : 0.38f, 0.66f, 0.48f), 32f, win ? SignText.Look.Gold : SignText.Look.Red, 0.035f);
        return banner.rectTransform;
    }

    // ---------- icerik ----------

    public RectTransform NewView(string name)
    {
        RectTransform v = UIKit.NewRect(name, Card);
        UIKit.Stretch(v);
        return v;
    }

    public void SetHeight(float height)
    {
        Card.sizeDelta = new Vector2(CardWidth, height);
        FitToScreen();
    }

    /// <param name="advance">false ise imlec ilerlemez (yan yana iki kutu icin).</param>
    public RectTransform AddRow(RectTransform parent, float height, Color tint, float width = RowWidth, float x = 0f, bool advance = true)
    {
        Image bg = UIKit.NewImage("Row", parent, UIKit.GetSprite("ui_round"), tint);
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = 2.5f;
        RectTransform r = bg.rectTransform;
        UIKit.Place(r, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(width, height), new Vector2(x, -Y));
        if (advance) Y += height + 8f;
        return r;
    }

    /// <summary>Yerlesim imlecinde ortalanmis yazi.</summary>
    public TextMeshProUGUI AddLabel(RectTransform parent, string text, float size, float height, Color color)
    {
        TextMeshProUGUI t = UIKit.NewText("Label", parent, text, size, color, TextAlignmentOptions.Center, true);
        UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(RowWidth, height), new Vector2(0f, -Y));
        Y += height + 6f;
        return t;
    }

    /// <param name="advance">false ise imlec ilerlemez (yan yana iki buton icin).</param>
    public Button AddButton(RectTransform parent, string sprite, string label, float width, float x, UnityAction onClick,
        string icon = null, float height = 44f, float fontSize = 16f, bool advance = true, bool clickSound = true)
    {
        Button b = UIKit.PillButton(parent, sprite, label, new Vector2(width, height), fontSize, onClick, icon, clickSound);
        UIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(width, height), new Vector2(x, -Y));
        // butun panel dugmeleri: yazi tek satir, sigmazsa kuculur (Turkce uzun etiketler tasmasin)
        TMP_Text t = b.GetComponentInChildren<TMP_Text>();
        if (t != null)
        {
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMin = Mathf.Min(10f, fontSize);
            t.fontSizeMax = fontSize;
        }
        if (height >= 48f && (sprite == "ui_btn_green" || sprite == "ui_btn_purple")) KitShine.Add(b);     // panelin ana dugmesi
        if (advance) Y += height + 10f;
        return b;
    }

    public void AddToggleRow(RectTransform parent, string icon, string label, System.Func<bool> get, System.Action<bool> set)
    {
        RectTransform row = AddRow(parent, 46f, UIKit.RowTint);

        Image ic = UIKit.NewIcon("Icon", row, icon, 32f);
        UIKit.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(32f, 32f), new Vector2(10f, 0f));

        TextMeshProUGUI t = UIKit.NewText("Label", row, label, 17f, Color.white, TextAlignmentOptions.MidlineLeft);
        t.rectTransform.anchorMin = Vector2.zero;
        t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.offsetMin = new Vector2(50f, 0f);
        t.rectTransform.offsetMax = new Vector2(-96f, 0f);
        t.enableAutoSizing = true;          // uzun (or. Turkce) etiket sigmazsa kuculur
        t.fontSizeMax = 17f;
        t.fontSizeMin = 10f;

        Sprite on = UIKit.GetSprite("ui_toggle_on");
        Sprite off = UIKit.GetSprite("ui_toggle_off");
        Image toggle = UIKit.NewImage("Toggle", row, get() ? on : off, Color.white, true);
        toggle.preserveAspect = true;
        RectTransform gr = toggle.rectTransform;
        UIKit.Place(gr, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(82f, 28f), new Vector2(-9f, 0f));

        // dokunma alani: yalnizca kucuk anahtar degil, satirin tamami (parmak icin rahat)
        toggle.raycastTarget = false;
        Image rowImg = row.GetComponent<Image>();
        if (rowImg == null) rowImg = row.gameObject.AddComponent<Image>();
        rowImg.raycastTarget = true;
        Button b = row.gameObject.AddComponent<Button>();
        b.targetGraphic = rowImg;
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() =>
        {
            bool v = !get();
            set(v);
            toggle.sprite = v ? on : off;
            UIKit.PlayClick();
            StartCoroutine(Punch(gr, 0.1f));
        });
    }

    // ---------- kapatma / animasyon ----------

    public void Close()
    {
        if (_closing) return;
        _closing = true;
        if (isActiveAndEnabled) StartCoroutine(PopOut());
        else Finish();
    }

    private void Finish()
    {
        System.Action cb = Closed;
        Closed = null;
        cb?.Invoke();
        Destroy(gameObject);
    }

    /// <summary>Kisa (or. tablet) ekranlarda kart sigmazsa orantili kucultur.</summary>
    public void FitToScreen()
    {
        if (_fit == null || Card == null) return;
        Canvas.ForceUpdateCanvases();
        float available = ((RectTransform)transform).rect.height;
        float need = Card.sizeDelta.y + 90f;
        float s = (available > 1f && need > available) ? available / need : 1f;
        _fit.localScale = new Vector3(s, s, 1f);
    }

    private IEnumerator PopIn()
    {
        yield return null;
        FitToScreen();
        const float dur = 0.22f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / dur);
            _group.alpha = u;
            float s = Mathf.LerpUnclamped(0.82f, 1f, UIPanelUtil.EaseOutBack(u));
            Card.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        _group.alpha = 1f;
        Card.localScale = Vector3.one;
    }

    private IEnumerator PopOut()
    {
        _group.interactable = false;
        _group.blocksRaycasts = false;
        const float dur = 0.13f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / dur);
            _group.alpha = 1f - u;
            float s = Mathf.Lerp(1f, 0.9f, u);
            Card.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        Finish();
    }

    public static IEnumerator Punch(RectTransform r, float amount)
    {
        const float dur = 0.16f;
        float t = 0f;
        Vector3 baseScale = r != null ? r.localScale : Vector3.one;
        while (t < dur && r != null)
        {
            t += Time.unscaledDeltaTime;
            float s = 1f + amount * Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);
            r.localScale = baseScale * s;
            yield return null;
        }
        if (r != null) r.localScale = baseScale;
    }

    /// <summary>Bir ogeyi sifirdan buyuterek (zipla) gosterir.</summary>
    public static IEnumerator PopElement(RectTransform r, float delay, float dur = 0.3f)
    {
        if (r == null) yield break;
        Vector3 target = r.localScale;
        r.localScale = Vector3.zero;
        float w = 0f;
        while (w < delay) { w += Time.unscaledDeltaTime; yield return null; }
        float t = 0f;
        while (t < dur && r != null)
        {
            t += Time.unscaledDeltaTime;
            float s = UIPanelUtil.EaseOutBack(Mathf.Clamp01(t / dur));
            r.localScale = target * s;
            yield return null;
        }
        if (r != null) r.localScale = target;
    }
}


/// <summary>Duraklatma panellerinin ortak dugmeleri: her yerde ayni sira ve gorunum.</summary>
public static class PauseKit
{
    public const float Width = 232f;

    /// <summary>DEVAM ET, TEKRAR DENE, AYARLAR, CIKIS, KARIYER MODU.</summary>
    public static void AddButtons(KitPanel p, RectTransform v, UnityAction resume, UnityAction retry, UnityAction settings,
        UnityAction exit, UnityAction career)
    {
        p.AddButton(v, "ui_btn_green", "RESUME", Width, 0f, resume, "ui_g_play", 44f, 17f);
        p.AddButton(v, "ui_btn_yellow", "TRY AGAIN", Width, 0f, retry, "ui_g_restart", 40f, 15f);
        p.AddButton(v, "ui_btn_blue", "SETTINGS", Width, 0f, settings, "ui_g_gear", 40f, 15f);
        p.AddButton(v, "ui_btn_red", "EXIT", Width, 0f, exit, "ui_g_home", 40f, 15f);
        p.AddButton(v, "ui_btn_purple", "CAREER MODE", Width, 0f, career ?? GoCareer, "ui_g_flag", 40f, 15f);
    }

    /// <summary>Secili dunyanin kariyer ekrani: araba = bolum haritasi, ucak / gemi = gorev panosu.</summary>
    public static void GoCareer()
    {
        Time.timeScale = 1f;
        GameWorld w = WorldState.Current;
        if (w == GameWorld.Car)
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("LevelScenes");
            return;
        }
        CareerOpener.Arm(w);
        UnityEngine.SceneManagement.SceneManager.LoadScene("Menuscenes");
    }
}

/// <summary>Menu sahnesi yuklenince ucak / gemi gorev panosunu acar (sahneler arasi tek seferlik).</summary>
public sealed class CareerOpener : MonoBehaviour
{
    private GameWorld _world;

    public static void Arm(GameWorld w)
    {
        GameObject go = new GameObject("CareerOpener");
        DontDestroyOnLoad(go);
        go.AddComponent<CareerOpener>()._world = w;
    }

    private IEnumerator Start()
    {
        float t = 0f;
        while (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Menuscenes" && t < 6f)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null;
        yield return null;
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Menuscenes")
        {
            if (_world == GameWorld.Plane) FlightGame3D.ShowBoard();
            else if (_world == GameWorld.Ship) SeGame.ShowBoard();
        }
        Destroy(gameObject);
    }
}

/// <summary>Duraklat simgesi (kodla cizilir).</summary>
public static class PauseArt
{
    private static Sprite _glyph;

    public static Sprite Glyph()
    {
        if (_glyph != null) return _glyph;
        const int n = 96;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        Color fill = UIKit.TitleColor;
        Color edge = new Color32(255, 255, 255, 255);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float d = Mathf.Min(Bar(p, 33f), Bar(p, 63f));
                float a = Mathf.Clamp01(0.5f - d);
                float rim = Mathf.Clamp01(0.5f - (d - 5f));
                Color c = Color.Lerp(edge, fill, a);
                c.a = Mathf.Max(a, rim);
                px[y * n + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply();
        _glyph = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return _glyph;
    }

    private static Sprite _soundOn, _soundOff;

    /// <summary>Kapat (X) dugmesiyle ayni bicimde koseli dugme: acikken mavi + hoparlor ve dalgalar, kapaliyken gri + carpi.</summary>
    public static Sprite SoundTile(bool on)
    {
        if (on && _soundOn != null) return _soundOn;
        if (!on && _soundOff != null) return _soundOff;
        const int n = 128;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        Color edge = new Color32(22, 34, 60, 255);
        Color top = on ? new Color32(92, 170, 250, 255) : new Color32(168, 172, 182, 255);
        Color bot = on ? new Color32(36, 104, 214, 255) : new Color32(112, 116, 128, 255);
        Color white = Color.white;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float outer = RBox(p - new Vector2(64f, 64f), new Vector2(62f, 62f), 18f);
                float inner = RBox(p - new Vector2(64f, 64f), new Vector2(55f, 55f), 13f);
                Color c = new Color(0f, 0f, 0f, 0f);
                c = Over(c, edge, Mathf.Clamp01(0.5f - outer));
                Color fill = Color.Lerp(bot, top, y / (float)n);
                c = Over(c, fill, Mathf.Clamp01(0.5f - inner));
                // ust parlama
                float gloss = RBox(p - new Vector2(64f, 96f), new Vector2(46f, 14f), 12f);
                c = Over(c, new Color(1f, 1f, 1f, 0.22f), Mathf.Clamp01(0.5f - gloss));
                // hoparlor govdesi + koni
                float body = RBox(p - new Vector2(40f, 64f), new Vector2(9f, 12f), 2f);
                float cone = Cone(p);
                float spk = Mathf.Min(body, cone);
                if (on)
                {
                    Vector2 q = p - new Vector2(56f, 64f);
                    float ang = Mathf.Abs(Mathf.Atan2(q.y, q.x));
                    float r = q.magnitude;
                    if (ang < 0.85f && q.x > 0f)
                    {
                        spk = Mathf.Min(spk, Mathf.Abs(r - 22f) - 4f);
                        spk = Mathf.Min(spk, Mathf.Abs(r - 36f) - 4f);
                    }
                }
                else
                {
                    Vector2 q = p - new Vector2(86f, 64f);
                    float d1 = Mathf.Abs(q.x - q.y) * 0.7071f - 4.5f, d2 = Mathf.Abs(q.x + q.y) * 0.7071f - 4.5f;
                    float box = Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.y)) - 14f;
                    spk = Mathf.Min(spk, Mathf.Max(Mathf.Min(d1, d2), box));
                }
                c = Over(c, new Color(0.08f, 0.12f, 0.25f, 0.35f), Mathf.Clamp01(0.5f - (spk - 2f)) * Mathf.Clamp01(0.5f - inner));
                c = Over(c, white, Mathf.Clamp01(0.5f - spk));
                px[y * n + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply();
        Sprite sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        if (on) _soundOn = sp; else _soundOff = sp;
        return sp;
    }

    private static float Cone(Vector2 p)
    {
        // hoparlor konisi: x 46..66, sol yukseklik 24, sag yukseklik 60
        float u = Mathf.InverseLerp(46f, 66f, p.x);
        float half = Mathf.Lerp(12f, 28f, u);
        float dx = Mathf.Max(46f - p.x, p.x - 66f);
        float dy = Mathf.Abs(p.y - 64f) - half;
        return Mathf.Max(dx, dy);
    }

    private static float RBox(Vector2 p, Vector2 half, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + new Vector2(r, r);
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }

    private static Color Over(Color under, Color topC, float a)
    {
        if (a <= 0f) return under;
        float ta = topC.a * a;
        float oa = ta + under.a * (1f - ta);
        if (oa <= 0f) return new Color(0f, 0f, 0f, 0f);
        Color c = (topC * ta + under * under.a * (1f - ta)) / oa;
        c.a = oa;
        return c;
    }

    private static float Bar(Vector2 p, float cx)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x - cx), Mathf.Abs(p.y - 48f)) - new Vector2(10f, 30f) + new Vector2(7f, 7f);
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - 7f;
    }
}
