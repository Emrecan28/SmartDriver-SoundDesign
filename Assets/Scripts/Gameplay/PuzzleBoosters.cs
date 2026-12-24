using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bulmaca guclendiricileri (ust bardaki alet cantasi). Once stoktan (paket / hediye), yoksa altinla kullanilir; ayni
/// denemede her tekrar daha pahalidir. Deneme basina bir kez reklam izleyip ucretsiz +hamle / +sure alinabilir.
///  * Cekici: dokunulan bir arabayi tahtadan kaldirir.
///  * +5 hamle: bu bolumun hamle hakkina ekler (hamle siniri olan bolumlerde).
///  * +30 saniye: bu bolumun suresine ekler.
/// Fiyatlar: MonetizationConfig.Economy.cs
/// </summary>
public static class PuzzleBoosters
{
    private const int SortingOrder = 940;
    private const int MovesGain = 5, TimeGain = 30;

    private static OfferPanel _panel;

    public static bool Picking { get; private set; }

    private static int TowPrice => Economy.Escalate(Economy.C.towPrice, Economy.C.boosterRepeatStep, PuzzleRun.Tows);
    private static int MovesPrice => Economy.Escalate(Economy.C.movesPrice, Economy.C.boosterRepeatStep, PuzzleRun.ExtraMoves / MovesGain);
    private static int TimePrice => Economy.Escalate(Economy.C.timePrice, Economy.C.boosterRepeatStep, PuzzleRun.ExtraTime / TimeGain);

    public static void Open()
    {
        if (_panel != null) return;
        GameplayTimerAndLevelUI t = GameplayTimerAndLevelUI.Instance;
        if (t != null && t.IsEnded) return;
        CancelPick();
        Time.timeScale = 0f;

        bool limited = GameStats.HasMoveLimit;
        _panel = OfferPanel.Create("BoosterPanel", SortingOrder, "BOOSTERS",
            () => Wallet.Coins + "|" + BoosterStock.Count(BoosterStock.Kind.Tow) + "|" + BoosterStock.Count(BoosterStock.Kind.Moves) + "|" +
                  BoosterStock.Count(BoosterStock.Kind.Time) + "|" + AdManager.CanOffer(AdPlacements.FreeBooster),
            (p, v) =>
            {
                p.Balance(v);
                AddBooster(p, v, BoosterStock.Kind.Tow, BoosterArt.Hook(), null, "TOW TRUCK", "REMOVES ONE CAR", TowPrice, true, () =>
                {
                    Close();
                    StartPick();
                });
                AddBooster(p, v, BoosterStock.Kind.Moves, BoosterArt.Badge(), "+5", "+5 MOVES", limited ? "MORE MOVES FOR THIS LEVEL" : "NO MOVE LIMIT IN THIS LEVEL",
                    MovesPrice, limited, () => { if (Pay(BoosterStock.Kind.Moves, MovesPrice)) GiveMoves(); });
                AddBooster(p, v, BoosterStock.Kind.Time, UIKit.GetSprite("ui_icon_timer"), null, "+30 SECONDS", "MORE TIME FOR THIS LEVEL",
                    TimePrice, t != null, () => { if (Pay(BoosterStock.Kind.Time, TimePrice)) GiveTime(); });
                // istege bagli: reklam izle, ucretsiz kullan (deneme basina bir kez)
                if (limited) RewardedAdController.AddRewardedButton(p.Kit, v, AdPlacements.FreeBooster, "+5 MOVES", GiveMoves, 240f, 46f, 17f);
                else if (t != null) RewardedAdController.AddRewardedButton(p.Kit, v, AdPlacements.FreeBooster, "+30 SECONDS", GiveTime, 240f, 46f, 17f);
            }, Close);
    }

    public static void Close()
    {
        if (_panel != null) _panel.Close();
        _panel = null;
        Time.timeScale = 1f;
    }

    private static bool Pay(BoosterStock.Kind kind, int price) => BoosterStock.TryUse(kind) || Wallet.TrySpend(price, "booster_" + kind);

    private static void GiveMoves()
    {
        GameStats.AddBonusMoves(MovesGain);
        PuzzleRun.ExtraMoves += MovesGain;
        Sfx.Star(1);
        Close();
    }

    private static void GiveTime()
    {
        if (GameplayTimerAndLevelUI.Instance != null) GameplayTimerAndLevelUI.Instance.AddSeconds(TimeGain);
        PuzzleRun.ExtraTime += TimeGain;
        Sfx.Star(1);
        Close();
    }

    private static void AddBooster(OfferPanel p, RectTransform v, BoosterStock.Kind kind, Sprite icon, string iconText, string name, string desc,
        int price, bool usable, System.Action use)
    {
        int stock = BoosterStock.Count(kind);
        bool afford = stock > 0 || Wallet.CanAfford(price);
        Button b = p.Row(v, icon, name, desc, stock > 0 ? "ui_btn_yellow" : usable ? "ui_btn_green" : "ui_btn_blue",
            stock > 0 ? "USE x" + stock : price.ToString(), stock > 0 ? null : "ui_icon_coin", () =>
            {
                if (!usable) return;
                if (!afford) { CoinOffer.Show(SortingOrder + 50); return; }
                use();
            }, 58f, null, iconText);
        if (!usable) b.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f;
        else if (!afford) LivesPanel.Dim(b);
    }

    // ------------------------------------------------------------------ cekici: araba secimi
    private static void StartPick()
    {
        Picking = true;
        int price = TowPrice;
        TouchControls.CarPicker = car =>
        {
            if (car != null && !car.Removed && Pay(BoosterStock.Kind.Tow, price)) { car.Tow(); PuzzleRun.Tows++; }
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
    internal static readonly Color Navy = new Color32(36, 40, 82, 255);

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

    internal static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

    internal static Sprite Draw(int size, System.Func<Vector2, Color> f)
    {
        int n = size * 2;           // cift cozunurluk: telefonda net
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                px[y * n + x] = f(new Vector2(x + 0.5f, y + 0.5f) * 0.5f);
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    internal static float Cover(float sdf) => Mathf.Clamp01(0.5f - sdf * 2f);

    internal static float Box(Vector2 p, Vector2 half, float r = 0f)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + new Vector2(r, r);
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }

    internal static Color Over(Color under, Color top, float a)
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
