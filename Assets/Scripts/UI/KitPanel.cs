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
        if (name != null && name.Contains("Pause")) p.AddSoundToggle();   // mola panellerinde kucuk ses ac/kapa
        return p;
    }

    /// <summary>Kartin sol ust kosesine kucuk, goze batmayan ses ac/kapa dugmesi (ses + muzik birlikte).</summary>
    public void AddSoundToggle()
    {
        // kapat (X) dugmesinin aynasi: sol ust kosede, ayni boyda yuvarlak mavi dugme
        Image bg = UIKit.NewImage("SoundToggle", Card, UIKit.GetSprite("ui_btn_blue"), Color.white, true);
        UIKit.SetSliced(bg, 38f);
        RectTransform r = bg.rectTransform;
        UIKit.Place(r, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(38f, 38f), new Vector2(8f, -8f));
        Image ic = UIKit.NewIcon("Icon", r, "ui_icon_sound", 24f);
        UIKit.Place(ic.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(24f, 24f), new Vector2(0f, 1.5f));
        Image slashBg = UIKit.NewImage("SlashBg", r, null, Color.white);
        UIKit.Place(slashBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(31f, 7f), new Vector2(0f, 1.5f));
        slashBg.rectTransform.localEulerAngles = new Vector3(0f, 0f, -45f);
        Image slash = UIKit.NewImage("Slash", slashBg.rectTransform, null, new Color(0.9f, 0.16f, 0.14f, 1f));
        UIKit.Place(slash.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(29f, 4f), Vector2.zero);

        System.Action refresh = () =>
        {
            bool on = GameSettings.Sound || GameSettings.Music;
            ic.color = on ? Color.white : new Color(1f, 1f, 1f, 0.75f);
            slashBg.gameObject.SetActive(!on);
        };
        refresh();

        Button b = bg.gameObject.AddComponent<Button>();
        b.targetGraphic = bg;
        bg.gameObject.AddComponent<KitPress>().HandlesClickSound = true;
        b.onClick.AddListener(() =>
        {
            bool on = GameSettings.Sound || GameSettings.Music;
            GameSettings.Sound = !on;
            GameSettings.Music = !on;
            if (!on) UIKit.PlayClick();
            refresh();
            StartCoroutine(Punch(r, 0.18f));
        });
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

    public void SetTitle(string title)
    {
        if (_title != null) _title.text = title;
    }

    /// <summary>Seridin yerine hazir bir afis gorseli koyar (or. VICTORY!, DEFEAT!).</summary>
    public RectTransform SetBanner(string sprite, float width)
    {
        if (_ribbon != null) _ribbon.gameObject.SetActive(false);
        Sprite s = UIKit.GetSprite(sprite);
        float h = s != null ? width * s.rect.height / Mathf.Max(1f, s.rect.width) : 70f;
        Image banner = UIKit.NewImage("Banner", Card, s, Color.white);
        banner.preserveAspect = true;
        UIKit.Place(banner.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(width, h), new Vector2(0f, 4f));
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
