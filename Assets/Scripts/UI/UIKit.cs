using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Oyunun ortak arayuz stili (ayarlar paneliyle ayni gorunum).
/// Tum yeni paneller, butonlar ve HUD bu siniftaki yardimcilarla kurulur.
/// Gorseller: Assets/Resources/SettingsUI/
/// </summary>
public static class UIKit
{
    public const string SpritePath = "SettingsUI/";

    public static readonly Color32 TitleColor = new Color32(96, 50, 12, 255);
    public static readonly Color RowTint = new Color(0f, 0f, 0f, 0.16f);
    public static readonly Color DarkTint = new Color(0f, 0f, 0f, 0.42f);
    public static readonly Color32 TextShadow = new Color32(0, 0, 0, 110);

    private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
    private static TMP_FontAsset _font;

    // ---------- kaynaklar ----------

    public static Sprite GetSprite(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (name == "ui_icon_coin") return CoinArt.Coin;          // coin: kodla cizilen duz sikke (dunyaya gore amblem)
        if (name == "ui_btn_pause") return CoinArt.Pause;         // oyun ici duraklat: yumusak, yari saydam
        if (Cache.TryGetValue(name, out Sprite s) && s != null) return s;
        s = Resources.Load<Sprite>(SpritePath + name);
        Cache[name] = s;
        return s;
    }

    /// <summary>Oyunun fontu (Bungee). Sahnedeki bir yazidan bulunur; bulunamazsa TMP varsayilani.</summary>
    public static TMP_FontAsset Font
    {
        get
        {
            if (_font != null) return _font;
            TMP_FontAsset f = FindFont(out bool isGameFont);
            if (isGameFont) _font = f; // sadece oyunun kendi fontunu kalici sakla
            return f;
        }
    }

    private static TMP_FontAsset FindFont(out bool isGameFont)
    {
        isGameFont = false;
        TMP_Text[] all = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        TMP_FontAsset any = null;
        for (int i = 0; i < all.Length; i++)
        {
            TMP_FontAsset f = all[i] != null ? all[i].font : null;
            if (f == null) continue;
            if (f.name.ToLowerInvariant().Contains("bungee"))
            {
                isGameFont = true;
                return f;
            }
            if (any == null) any = f;
        }
        return any != null ? any : TMP_Settings.defaultFontAsset;
    }

    // ---------- canvas ----------

    public static Canvas CreateCanvas(GameObject go, int sortingOrder)
    {
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = MobileBootstrap.ReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = MobileBootstrap.UiMatch(Screen.width, Screen.height);
        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    /// <summary>Centik / kamera deligi icin ustte birakilmasi gereken bosluk (canvas biriminde).</summary>
    public static float SafeTop(RectTransform canvasRect)
    {
        if (canvasRect == null || Screen.height <= 0) return 0f;
        Rect sa = Screen.safeArea;
        float topPx = Screen.height - (sa.y + sa.height);
        return Mathf.Max(0f, topPx / Screen.height * canvasRect.rect.height);
    }

    /// <summary>Alttaki sistem cubugu icin birakilmasi gereken bosluk (canvas biriminde).</summary>
    public static float SafeBottom(RectTransform canvasRect)
    {
        if (canvasRect == null || Screen.height <= 0) return 0f;
        return Mathf.Max(0f, Screen.safeArea.y / Screen.height * canvasRect.rect.height);
    }

    // ---------- temel parcalar ----------

    public static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static Image NewImage(string name, Transform parent, Sprite sprite, Color color, bool raycast = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    public static Image NewIcon(string name, Transform parent, string sprite, float size)
    {
        Image img = NewImage(name, parent, GetSprite(sprite), Color.white);
        img.preserveAspect = true;
        img.rectTransform.sizeDelta = new Vector2(size, size);
        return img;
    }

    public static TextMeshProUGUI NewText(string name, Transform parent, string text, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Center, bool shadow = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset f = Font;
        if (f != null) t.font = f;
        string shown = Loc.T(text, f);      // secili dile cevir (Turkce / Ingilizce)
        t.text = shown;
        LocRunner.Track(t, text, shown);
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        if (shadow)
        {
            t.outlineWidth = 0.2f;
            t.outlineColor = TextShadow;
        }
        return t;
    }

    public static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    public static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 pos)
    {
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = pivot;
        r.sizeDelta = size;
        r.anchoredPosition = pos;
    }

    /// <summary>Kenarlari bozulmadan uzayan (9-slice) gorsel; kenar kalinligi hedef yukseklige gore olceklenir.</summary>
    public static void SetSliced(Image img, float targetHeight)
    {
        if (img == null || img.sprite == null) return;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = Mathf.Max(0.01f, img.sprite.rect.height / Mathf.Max(1f, targetHeight));
    }

    // ---------- butonlar ----------

    /// <summary>
    /// Renkli hap seklinde buton. sprite: ui_btn_green / ui_btn_blue / ui_btn_red / ui_btn_yellow.
    /// icon verilirse yazinin soluna kucuk ikon eklenir.
    /// </summary>
    public static Button PillButton(Transform parent, string sprite, string label, Vector2 size, float fontSize,
        UnityAction onClick, string icon = null, bool clickSound = true)
    {
        Image img = NewImage(label, parent, GetSprite(sprite), Color.white, true);
        img.rectTransform.sizeDelta = size;
        SetSliced(img, size.y);

        TextMeshProUGUI t = NewText("Text", img.rectTransform, label, fontSize, Color.white, TextAlignmentOptions.Center, true);
        Stretch(t.rectTransform);
        // uzun (or. Turkce) yazi butondan tasmasin: sigmazsa kuculur
        t.margin = new Vector4(size.y * 0.3f, 0f, size.y * 0.3f, size.y * 0.09f);     // yuz, alttaki kalin kenardan yukarida
        t.enableAutoSizing = true;
        t.fontSizeMax = fontSize;
        t.fontSizeMin = Mathf.Max(7f, fontSize * 0.55f);

        if (Rims.TryGetValue(sprite, out Color32 rim))
        {
            t.outlineColor = rim;
            t.outlineWidth = 0.4f;
            t.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.34f);      // kenar disa dogru kalinlasir, harf incelmez
            t.extraPadding = true;
            t.UpdateMeshPadding();
        }

        if (!string.IsNullOrEmpty(icon))
        {
            // ikon solda kendi yerinde; yazi ikonun bittigi yerden baslar (ikona asla binmez)
            float s = size.y * 0.58f;
            float ix = size.y * 0.24f;
            Image ic = NewIcon("Icon", img.rectTransform, icon, s);
            Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(s, s), new Vector2(ix, size.y * 0.045f));
            float left = ix + s + size.y * 0.1f;
            t.margin = new Vector4(0f, 0f, Mathf.Max(size.y * 0.3f, left * 0.45f), size.y * 0.09f);
            t.rectTransform.offsetMin = new Vector2(left, 0f);
        }

        return Wire(img, onClick, clickSound);
    }

    /// <summary>Dugme yazisinin kenari dugmenin kendi renginin koyusu: beyaz yazi (en cok da sarida) net okunur.</summary>
    private static readonly System.Collections.Generic.Dictionary<string, Color32> Rims = new System.Collections.Generic.Dictionary<string, Color32>
    {
        { "ui_btn_yellow", new Color32(150, 74, 0, 255) }, { "ui_btn_green", new Color32(18, 92, 26, 255) },
        { "ui_btn_blue", new Color32(14, 62, 150, 255) }, { "ui_btn_red", new Color32(140, 18, 30, 255) },
        { "ui_btn_purple", new Color32(80, 24, 132, 255) }
    };

    private const float MinTouch = 48f;

    /// <summary>Tek gorselden olusan (or. turuncu pause, geri) kare buton.</summary>
    public static Button IconButton(Transform parent, string sprite, float size, UnityAction onClick, bool clickSound = true)
    {
        Image img = NewImage(sprite, parent, GetSprite(sprite), Color.white, true);
        img.preserveAspect = true;
        img.rectTransform.sizeDelta = new Vector2(size, size);
        return Wire(img, onClick, clickSound);
    }

    private static Button Wire(Image img, UnityAction onClick, bool clickSound)
    {
        Button b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        // kucuk gorunen dugmenin dokunma alani parmak boyunda (komsusuna binmesin diye her yandan en cok 6)
        Vector2 s = img.rectTransform.sizeDelta;
        float px = Mathf.Clamp((MinTouch - s.x) * 0.5f, 0f, 6f), py = Mathf.Clamp((MinTouch - s.y) * 0.5f, 0f, 6f);
        img.raycastPadding = new Vector4(-px, -py, -px, -py);
        img.gameObject.AddComponent<KitPress>().HandlesClickSound = true;
        b.onClick.AddListener(() =>
        {
            if (clickSound) PlayClick();
            onClick?.Invoke();
        });
        return b;
    }

    public static void PlayClick()
    {
        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayClick();
    }

    public static string FormatTime(float seconds)
    {
        int sec = Mathf.Max(0, Mathf.CeilToInt(seconds));
        return (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00");
    }
}
