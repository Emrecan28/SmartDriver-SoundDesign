using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bulmaca guclendiricileri (ust bardaki alet cantasi). Simdilik altinla alinir; reklam baglaninca
/// "reklam izle, ucretsiz kullan" secenegi buraya eklenecek.
///  * Cekici: dokunulan bir arabayi tahtadan kaldirir.
///  * +5 hamle: bu bolumun hamle hakkina ekler (hamle siniri olan bolumlerde).
///  * +30 saniye: bu bolumun suresine ekler.
/// </summary>
public static class PuzzleBoosters
{
    public const int TowPrice = 100;
    public const int MovesPrice = 40;
    public const int TimePrice = 40;
    private const int SortingOrder = 940;

    private static KitPanel _panel;
    private static TMP_Text _info;

    public static bool Picking { get; private set; }

    public static void Open()
    {
        if (_panel != null) return;
        GameplayTimerAndLevelUI t = GameplayTimerAndLevelUI.Instance;
        if (t != null && t.IsEnded) return;
        CancelPick();
        Time.timeScale = 0f;

        _panel = KitPanel.Create("BoosterPanel", SortingOrder, "BOOSTERS", true, true, Close);
        _panel.Closed = () => { _panel = null; Time.timeScale = 1f; };
        RectTransform v = _panel.NewView("Main");
        _panel.Y = KitPanel.TopPad + 2f;

        // bakiye
        RectTransform bal = _panel.AddRow(v, 30f, UIKit.DarkTint, 140f);
        Image coin = UIKit.NewIcon("Coin", bal, "ui_icon_coin", 22f);
        UIKit.Place(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 22f), new Vector2(10f, 0f));
        TMP_Text amount = UIKit.NewText("Amount", bal, Wallet.Coins.ToString(), 16f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Stretch(amount.rectTransform);
        amount.rectTransform.offsetMin = new Vector2(30f, 0f);

        bool limited = GameStats.HasMoveLimit;
        AddBooster(v, BoosterArt.Hook(), null, "TOW TRUCK", "REMOVES ONE CAR", TowPrice, true, () =>
        {
            Close();
            StartPick();
        });
        AddBooster(v, BoosterArt.Badge(), "+5", "+5 MOVES", limited ? "MORE MOVES FOR THIS LEVEL" : "NO MOVE LIMIT IN THIS LEVEL",
            MovesPrice, limited, () =>
            {
                if (!Wallet.TrySpend(MovesPrice)) return;
                GameStats.AddBonusMoves(5);
                Sfx.Star(1);
                Close();
            });
        AddBooster(v, UIKit.GetSprite("ui_icon_timer"), null, "+30 SECONDS", "MORE TIME FOR THIS LEVEL", TimePrice, t != null, () =>
        {
            if (!Wallet.TrySpend(TimePrice)) return;
            if (GameplayTimerAndLevelUI.Instance != null) GameplayTimerAndLevelUI.Instance.AddSeconds(30f);
            Sfx.Star(1);
            Close();
        });

        _info = _panel.AddLabel(v, "", 13f, 18f, new Color(1f, 0.85f, 0.4f, 1f));
        _panel.SetHeight(_panel.Y + 12f);
    }

    public static void Close()
    {
        if (_panel != null) _panel.Close();
        _panel = null;
        Time.timeScale = 1f;
    }

    private static void AddBooster(RectTransform v, Sprite icon, string iconText, string name, string desc, int price, bool usable,
        System.Action use)
    {
        RectTransform row = _panel.AddRow(v, 58f, UIKit.RowTint);
        Image ic = UIKit.NewImage("Icon", row, icon, Color.white);
        ic.preserveAspect = true;
        UIKit.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(42f, 42f), new Vector2(30f, 0f));
        if (!string.IsNullOrEmpty(iconText))
        {
            TMP_Text it = UIKit.NewText("T", ic.rectTransform, iconText, 17f, new Color32(36, 40, 82, 255), TextAlignmentOptions.Center);
            UIKit.Stretch(it.rectTransform);
        }

        TMP_Text n = UIKit.NewText("Name", row, name, 15f, Color.white, TextAlignmentOptions.Left, true);
        UIKit.Place(n.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(128f, 22f), new Vector2(58f, 1f));
        n.enableAutoSizing = true; n.fontSizeMin = 9f; n.fontSizeMax = 15f;
        TMP_Text d = UIKit.NewText("Desc", row, desc, 9.5f, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.TopLeft);
        UIKit.Place(d.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(128f, 24f), new Vector2(58f, -1f));
        d.enableAutoSizing = true; d.fontSizeMin = 7f; d.fontSizeMax = 9.5f;

        Button b = null;
        b = UIKit.PillButton(row, usable ? "ui_btn_green" : "ui_btn_blue", price.ToString(), new Vector2(84f, 38f), 16f, () =>
        {
            if (!usable) return;
            if (!Wallet.CanAfford(price))
            {
                if (_info != null) _info.text = Loc.T("NOT ENOUGH COINS", _info.font);
                if (b != null) FxRunner.Get().StartCoroutine(KitPanel.Punch((RectTransform)b.transform, 0.15f));
                return;
            }
            use();
        }, "ui_icon_coin");
        UIKit.Place((RectTransform)b.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(84f, 38f), new Vector2(-8f, 0f));
        if (!usable)
        {
            CanvasGroup g = b.gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0.45f;
        }
    }

    // ------------------------------------------------------------------ cekici: araba secimi
    private static void StartPick()
    {
        Picking = true;
        TouchControls.CarPicker = car =>
        {
            if (car != null && !car.Removed && Wallet.TrySpend(TowPrice)) car.Tow();
            CancelPick();
        };
        Guide.Show(new GuideStep
        {
            Gesture = GuideGesture.None,
            Ring = false,
            Banner = true,
            Text = "TAP THE CAR TO TOW AWAY\n(TAP ANYWHERE ELSE TO CANCEL)"
        }, "booster");
    }

    public static void CancelPick()
    {
        Picking = false;
        TouchControls.CarPicker = null;
        Guide.HideIfOwner("booster");
    }
}

/// <summary>Guclendirici simgeleri (kodla cizilir).</summary>
public static class BoosterArt
{
    private static Sprite _hook, _badge, _box;
    private static readonly Color Navy = new Color32(36, 40, 82, 255);

    /// <summary>Sari daire icinde cekici kancasi.</summary>
    public static Sprite Hook()
    {
        if (_hook != null) return _hook;
        _hook = Draw(96, p =>
        {
            Vector2 c = new Vector2(48f, 48f);
            float disc = (p - c).magnitude - 44f;
            Color col = Over(Clear, Navy, Cover(disc));
            col = Over(col, new Color32(255, 200, 50, 255), Cover(disc + 4f));
            // kanca: ust duz kol + alt yarim halka
            float shaft = Box(p - new Vector2(52f, 62f), new Vector2(4.5f, 16f));
            float ring = Mathf.Abs((p - new Vector2(44f, 40f)).magnitude - 12f) - 4.5f;
            if (p.y > 44f && p.x < 44f) ring = 99f;            // halkanin sol ustu acik
            float tip = (p - new Vector2(32.5f, 44f)).magnitude - 5f;
            float hook = Mathf.Min(Mathf.Min(shaft, ring), tip);
            float rope = Box(p - new Vector2(52f, 83f), new Vector2(2f, 8f));
            col = Over(col, Navy, Cover(Mathf.Min(hook, rope)));
            return col;
        });
        return _hook;
    }

    /// <summary>Sari daire (ustune "+5" yazilir).</summary>
    public static Sprite Badge()
    {
        if (_badge != null) return _badge;
        _badge = Draw(96, p =>
        {
            float disc = (p - new Vector2(48f, 48f)).magnitude - 44f;
            Color col = Over(Clear, Navy, Cover(disc));
            return Over(col, new Color32(255, 200, 50, 255), Cover(disc + 4f));
        });
        return _badge;
    }

    /// <summary>Ust bar dugmesi: kirmizi alet cantasi.</summary>
    public static Sprite Toolbox()
    {
        if (_box != null) return _box;
        _box = Draw(96, p =>
        {
            float body = Box(p - new Vector2(48f, 40f), new Vector2(36f, 24f), 7f);
            float handle = Mathf.Abs(Box(p - new Vector2(48f, 70f), new Vector2(14f, 9f), 6f)) - 4f;
            if (p.y < 64f) handle = 99f;
            float shape = Mathf.Min(body, handle);
            Color col = Over(Clear, Navy, Cover(shape - 4f));
            col = Over(col, new Color32(232, 60, 56, 255), Cover(body));
            col = Over(col, new Color32(255, 110, 100, 255), Cover(Box(p - new Vector2(48f, 54f), new Vector2(34f, 5f), 3f)));
            col = Over(col, new Color32(150, 150, 160, 255), Cover(handle + 1f));
            col = Over(col, new Color32(255, 214, 64, 255), Cover(Box(p - new Vector2(48f, 44f), new Vector2(8f, 5f), 2f)));
            return col;
        });
        return _box;
    }

    private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

    private static Sprite Draw(int n, System.Func<Vector2, Color> f)
    {
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                px[y * n + x] = f(new Vector2(x + 0.5f, y + 0.5f));
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    private static float Cover(float sdf) => Mathf.Clamp01(0.5f - sdf);

    private static float Box(Vector2 p, Vector2 half, float r = 0f)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + new Vector2(r, r);
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }

    private static Color Over(Color under, Color top, float a)
    {
        if (a <= 0f) return under;
        float ta = top.a * a;
        float oa = ta + under.a * (1f - ta);
        if (oa <= 0f) return Clear;
        Color c = (top * ta + under * under.a * (1f - ta)) / oa;
        c.a = oa;
        return c;
    }
}
