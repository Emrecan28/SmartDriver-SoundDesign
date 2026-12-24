using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Can penceresi: kalpler, sonraki cana kalan sure, reklamla +1, altinla doldur, gercek parayla sinirsiz sure.</summary>
public static class LivesPanel
{
    private static OfferPanel _p;

    /// <param name="go">Can gelince devam edilecek is (bolume giris). null: sadece bilgi penceresi (menudeki can kapsulu).</param>
    public static void Show(int order, Action go = null, Action cancel = null)
    {
        if (_p != null) return;
        bool done = false;
        void Finish(bool ok)
        {
            if (done) return;
            done = true;
            if (_p != null) _p.Close();
            _p = null;
            if (ok) go?.Invoke(); else cancel?.Invoke();
        }

        _p = OfferPanel.Create("LivesPanel", order, go != null ? "OUT OF LIVES!" : "LIVES",
            () => Lives.Count + "|" + Lives.Infinite + "|" + AdManager.CanOffer(AdPlacements.LifeRefill) + "|" + Wallet.CanAfford(Lives.RefillPrice) + "|" + StoreCatalog.Open,
            (p, v) => Build(p, v, go, Finish), () => Finish(false));
    }

    private static void Build(OfferPanel p, RectTransform v, Action go, Action<bool> finish)
    {
        KitPanel k = p.Kit;
        bool ready = Lives.Infinite || Lives.Count > 0;
        if (go != null && ready)
        {
            // bekledi, reklam izledi ya da aldi: oyuncunun istedigi bolum acilir
            k.StartCoroutine(Later(0.35f, () => finish(true)));
        }
        Hearts(k, v, Lives.Count, 40f, -1);
        TMP_Text time = k.AddLabel(v, "", 15f, 20f, Color.white);
        p.Tick = () =>
        {
            string s = Lives.Infinite ? "UNLIMITED LIVES  " + OfferPanel.Clock(Lives.InfiniteLeft)
                : Lives.Full ? "ALL LIVES ARE FULL" : "NEXT LIFE IN  " + OfferPanel.Clock(Lives.NextIn);
            s = Loc.T(s);
            if (time != null && time.text != s) time.text = s;
        };
        p.Tick();
        if (Lives.Infinite) return;

        if (!Lives.Full)
        {
            RewardedAdController.AddRewardedButton(k, v, AdPlacements.LifeRefill, "+1 LIFE", () => { Lives.Add(1); Sfx.Celebrate(); }, 240f, 48f, 18f);
            int price = Lives.RefillPrice;
            Button b = k.AddButton(v, "ui_btn_green", price + "  REFILL ALL", 240f, 0f, () =>
            {
                if (!Wallet.TrySpend(price, "lives")) { CoinOffer.Show(Order(k) + 10); return; }
                Lives.Refill();
                Sfx.Celebrate();
                p.Rebuild();
            }, "ui_icon_coin", 48f, 17f);
            if (!Wallet.CanAfford(price)) Dim(b);
        }
        if (StoreCatalog.Open)
            p.Row(v, UIKit.GetSprite("ui_icon_heart"), "UNLIMITED LIVES", "PLAY 2 HOURS WITHOUT LOSING LIVES", "ui_btn_purple", StoreCatalog.Price(StoreCatalog.LifePass), null,
                () => p.Buy(StoreCatalog.LifePass, null));
        if (go != null && !ready && TaxiGame.Supported())
            k.AddButton(v, "ui_btn_blue", "PLAY TAXI MEANWHILE", 240f, 0f, () =>
            {
                p.Close();
                Time.timeScale = 1f;
                TaxiGame.Launch();
            }, null, 40f, 14f);
        k.AddLabel(v, "FAILING A LEVEL COSTS 1 LIFE", 11f, 15f, new Color(1f, 1f, 1f, 0.85f));
    }

    private static System.Collections.IEnumerator Later(float s, Action a)
    {
        yield return new WaitForSecondsRealtime(s);
        a();
    }

    internal static int Order(KitPanel k) => k.GetComponent<Canvas>().sortingOrder;

    internal static void Dim(Button b)
    {
        Image i = b != null ? b.targetGraphic as Image : null;
        if (i != null) i.color = new Color(0.72f, 0.72f, 0.72f, 1f);
    }

    /// <summary>Yan yana kalpler. lost: az once giden can (bosalarak sallanir), yoksa -1.</summary>
    internal static void Hearts(KitPanel k, RectTransform v, int count, float size, int lost)
    {
        int max = Lives.Max;
        float step = Mathf.Min(size + 6f, KitPanel.RowWidth / max);
        size = Mathf.Min(size, step - 2f);
        RectTransform row = UIKit.NewRect("Hearts", v);
        UIKit.Place(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(KitPanel.RowWidth, size), new Vector2(0f, -k.Y));
        for (int i = 0; i < max; i++)
        {
            Image h = UIKit.NewIcon("Life" + i, row, i < count ? "ui_icon_heart" : "ui_icon_heart_empty", size);
            UIKit.Place(h.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(size, size), new Vector2((i - (max - 1) * 0.5f) * step, 0f));
            if (i == lost) k.StartCoroutine(Break(h));
        }
        if (Lives.Infinite)
        {
            Image inf = UIKit.NewImage("Inf", row, MonetArt.Infinity(), Color.white);
            UIKit.Place(inf.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(size * 1.2f, size * 1.2f), Vector2.zero);
        }
        k.Y += size + 8f;
    }

    private static System.Collections.IEnumerator Break(Image h)
    {
        h.sprite = UIKit.GetSprite("ui_icon_heart");
        yield return new WaitForSecondsRealtime(0.55f);
        if (h == null) yield break;
        for (float t = 0f; t < 0.4f && h != null; t += Time.unscaledDeltaTime)
        {
            h.rectTransform.localEulerAngles = new Vector3(0f, 0f, 14f * Mathf.Sin(t * 45f) * (1f - t / 0.4f));
            if (t > 0.2f) h.sprite = UIKit.GetSprite("ui_icon_heart_empty");
            yield return null;
        }
        if (h == null) yield break;
        h.sprite = UIKit.GetSprite("ui_icon_heart_empty");
        h.rectTransform.localEulerAngles = Vector3.zero;
    }
}

/// <summary>
/// Kaybetme ani: "devam et". Ilk seferde reklamla, her seferinde altinla (tekrarinda pahali), takilan oyuncuya kucuk paketle.
/// Hicbiri mumkun degilse acilmaz. Oyuncu her zaman bedelsiz vazgecebilir; neyi kaybedecegi dugmede yazar.
/// </summary>
public static class ContinuePanel
{
    public static bool Show(LoseReason reason, string title, string gain, int used, int fails, Action onContinue, Action onGiveUp, string keep = null)
    {
        MonetizationConfig c = Economy.C;
        if (used >= c.continueMaxPerLevel) return false;
        int price = Economy.Escalate(c.continuePrice, c.continueStep, used);
        bool pack = fails >= 1 && StoreCatalog.Open;
        if (!AdManager.CanOffer(AdPlacements.Revive) && !Wallet.CanAfford(price) && !StoreCatalog.Open) return false;

        OfferPanel p = null;
        bool done = false;
        void Finish(bool go)
        {
            if (done) return;
            done = true;
            if (p != null) p.Close();
            if (go) onContinue?.Invoke(); else onGiveUp?.Invoke();
        }

        p = OfferPanel.Create("ContinuePanel", 960, title,
            () => AdManager.CanOffer(AdPlacements.Revive) + "|" + Wallet.CanAfford(price),
            (q, v) =>
            {
                KitPanel k = q.Kit;
                q.Balance(v);
                RectTransform row = k.AddRow(v, 50f, UIKit.DarkTint);
                Image ic = UIKit.NewImage("Icon", row, reason == LoseReason.Crashed ? MonetArt.Shield(true) : UIKit.GetSprite(reason == LoseReason.Timeout ? "ui_icon_timer" : "ui_icon_star"), Color.white);
                ic.preserveAspect = true;
                UIKit.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(38f, 38f), new Vector2(34f, 0f));
                TMP_Text g = UIKit.NewText("Gain", row, gain, 22f, new Color32(255, 214, 70, 255), TextAlignmentOptions.Center, true);
                UIKit.Stretch(g.rectTransform);
                g.rectTransform.offsetMin = new Vector2(56f, 0f);
                g.rectTransform.offsetMax = new Vector2(-14f, 0f);
                OfferPanel.Fit(g, 12f, 22f);
                k.StartCoroutine(KitPanel.PopElement(g.rectTransform, 0.15f, 0.3f));
                float done = keep != null ? -1f : CarPuzzleCoach.Progress;
                if (done >= 0.5f) k.AddLabel(v, "SO CLOSE!  " + Mathf.Min(99, Mathf.FloorToInt(done * 100f)) + "% DONE", 15f, 19f, new Color32(140, 236, 120, 255));
                else k.AddLabel(v, keep ?? "KEEP THIS BOARD AS IT IS", 12f, 16f, new Color(1f, 1f, 1f, 0.9f));

                RewardedAdController.AddRewardedButton(k, v, AdPlacements.Revive, "CONTINUE", () => Finish(true), 240f, 50f, 18f);
                Button b = k.AddButton(v, "ui_btn_green", price + "  CONTINUE", 240f, 0f, () =>
                {
                    if (!Wallet.TrySpend(price, "continue")) { CoinOffer.Show(970); return; }
                    Finish(true);
                }, "ui_icon_coin", 50f, 18f);
                if (!Wallet.CanAfford(price)) LivesPanel.Dim(b);
                if (pack)
                    q.Row(v, BoosterArt.Hook(), "RESCUE PACK", "CONTINUE + 800 COINS + 1 TOW TRUCK + 1 H UNLIMITED LIVES", "ui_btn_purple", StoreCatalog.Price(StoreCatalog.Rescue), null,
                        () => q.Buy(StoreCatalog.Rescue, () => Finish(true)), 68f, ShopPanel.OfferTint);
                k.AddButton(v, "ui_btn_red", Lives.AtRisk ? "GIVE UP  (-1 LIFE)" : "GIVE UP", 180f, 0f, () => Finish(false), null, 38f, 13f);
            }, null);
        return true;
    }
}

/// <summary>Bolumden hamle yaptiktan sonra cikis / yeniden baslatma: bir can gidecegi once sorulur.</summary>
public static class LeaveConfirm
{
    public static void Show(Action leave, int order = 910)
    {
        OfferPanel p = null;
        p = OfferPanel.Create("LeaveConfirm", order, "ARE YOU SURE?", () => "", (q, v) =>
        {
            LivesPanel.Hearts(q.Kit, v, Lives.Count, 34f, -1);
            q.Kit.AddLabel(v, "IF YOU LEAVE THIS LEVEL NOW,\nYOU LOSE 1 LIFE", 13f, 34f, Color.white);
            q.Kit.AddButton(v, "ui_btn_green", "KEEP PLAYING", 230f, 0f, () => p.Close(), "ui_g_play", 48f, 17f);
            q.Kit.AddButton(v, "ui_btn_red", "LEAVE  (-1 LIFE)", 230f, 0f, () => { p.Close(); leave(); }, null, 40f, 14f);
        }, () => p.Close());
    }
}

/// <summary>Altin yetmeyince: odullu reklamla bedava altin ve (magaza bagliysa) altin paketleri.</summary>
public static class CoinOffer
{
    private static OfferPanel _p;

    public static void Show(int order, Action changed = null)
    {
        if (_p != null) return;
        int amount = Economy.C.freeCoinsAmount;
        if (!AdManager.CanOffer(AdPlacements.FreeCoins))
        {
            if (StoreCatalog.Open) ShopPanel.Show(order, changed);
            else Sfx.Blocked();
            return;
        }
        _p = OfferPanel.Create("CoinOffer", order, "NEED COINS?",
            () => AdManager.CanOffer(AdPlacements.FreeCoins) + "",
            (p, v) =>
            {
                p.Balance(v);
                RewardedAdController.AddRewardedButton(p.Kit, v, AdPlacements.FreeCoins, "+" + amount + " COINS", () =>
                {
                    Wallet.Add(amount, "ad");
                    Sfx.Celebrate();
                    changed?.Invoke();
                    Close();
                }, 240f, 50f, 18f);
                if (StoreCatalog.Open)
                    p.Kit.AddButton(v, "ui_btn_green", "COIN PACKS", 240f, 0f, () => { Close(); ShopPanel.Show(order, changed); }, "ui_icon_coin", 48f, 17f);
            }, Close);
    }

    private static void Close()
    {
        if (_p != null) _p.Close();
        _p = null;
    }
}

/// <summary>Magaza: No Ads paketi, altin paketleri, sinirsiz can, satin almalari geri yukleme.</summary>
public static class ShopPanel
{
    private static OfferPanel _p;
    /// <summary>One cikan teklif satirinin koyu lacivert zemini (beyaz yazi ve mor dugme net durur).</summary>
    internal static readonly Color OfferTint = new Color(0.11f, 0.13f, 0.42f, 0.62f);

    public static void Show(int order, Action changed = null)
    {
        if (_p != null || !StoreCatalog.Open) return;
        void Close()
        {
            if (_p != null) _p.Close();
            _p = null;
            changed?.Invoke();
        }
        _p = OfferPanel.Create("ShopPanel", order, "SHOP", () => StoreCatalog.HasNoAds + "|" + Lives.Infinite, (p, v) =>
        {
            KitPanel k = p.Kit;
            p.Balance(v);
            if (!StoreCatalog.HasNoAds)
                p.Row(v, MonetArt.NoAds(), "NO ADS PACK", "NO FORCED ADS + " + 1500.ToString("N0") + " COINS + GIFTS", "ui_btn_purple", StoreCatalog.Price(StoreCatalog.NoAdsPack), null,
                    () => NoAdsPanel.Show(order + 5), 64f, OfferTint);
            foreach (StoreItem i in StoreCatalog.CoinPacks)
            {
                StoreItem it = i;
                p.Row(v, UIKit.GetSprite("ui_icon_coin"), it.Title, i.Id == "coins_2" ? "MOST POPULAR" : i.Id == "coins_4" ? "BEST VALUE" : null, "ui_btn_purple", StoreCatalog.Price(it), null, () => p.Buy(it, null), 50f);
            }
            p.Row(v, UIKit.GetSprite("ui_icon_heart"), "UNLIMITED LIVES", "2 HOURS", "ui_btn_purple", StoreCatalog.Price(StoreCatalog.LifePass), null, () => p.Buy(StoreCatalog.LifePass, null), 50f);
            k.AddButton(v, "ui_btn_blue", "RESTORE PURCHASES", 200f, 0f, () => StoreCatalog.Restore((ok, m) => { if (p != null) p.Say(m); }), null, 34f, 12f);
        }, Close);
    }
}

/// <summary>No Ads paketi: ust bolumde buyuk paket, altinda yalniz reklam kaldirma.</summary>
public static class NoAdsPanel
{
    private static OfferPanel _p;

    public static bool IsOpen => _p != null;

    public static void Show(int order)
    {
        if (_p != null || StoreCatalog.HasNoAds || !StoreCatalog.Open) return;
        void Close()
        {
            if (_p != null) _p.Close();
            _p = null;
        }
        MonAnalytics.Log("no_ads_shown");
        _p = OfferPanel.Create("NoAdsPanel", order, "NO ADS PACK", () => "", (p, v) =>
        {
            KitPanel k = p.Kit;
            Image ic = UIKit.NewImage("Big", v, MonetArt.NoAds(), Color.white);
            UIKit.Place(ic.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(84f, 84f), new Vector2(0f, -k.Y + 8f));
            k.StartCoroutine(KitPanel.PopElement(ic.rectTransform, 0.12f, 0.35f));
            k.Y += 82f;
            TMP_Text head = k.AddLabel(v, "PLAY WITHOUT AD BREAKS", 14f, 18f, Color.white);
            head.textWrappingMode = TextWrappingModes.NoWrap;
            OfferPanel.Fit(head, 8f, 14f);
            p.Chips(v, OfferPanel.Contents(StoreCatalog.NoAdsPack));
            k.Y += 2f;
            k.AddButton(v, "ui_btn_purple", StoreCatalog.Price(StoreCatalog.NoAdsPack), 230f, 0f, () => p.Buy(StoreCatalog.NoAdsPack, Close), null, 52f, 22f);
            k.AddButton(v, "ui_btn_blue", "ONLY NO ADS  " + StoreCatalog.Price(StoreCatalog.NoAds), 230f, 0f, () => p.Buy(StoreCatalog.NoAds, Close), null, 38f, 13f);
            k.AddLabel(v, "Optional reward ads stay: you choose when to watch.", 10.5f, 28f, new Color(1f, 1f, 1f, 0.85f));
        }, Close);
    }
}

/// <summary>Ampul hakki bitince: reklamla ya da altinla yeni ipuclari.</summary>
public static class HintOffer
{
    private static OfferPanel _p;

    public static void Show(Action onGot)
    {
        if (_p != null) return;
        MonetizationConfig c = Economy.C;
        Time.timeScale = 0f;
        void Finish(bool ok)
        {
            if (_p != null) _p.Close();
            _p = null;
            Time.timeScale = 1f;
            if (ok) onGot?.Invoke();
        }
        void Got() { BoosterStock.Add(BoosterStock.Kind.Hint, c.hintPackSize); Sfx.Star(1); Finish(true); }

        _p = OfferPanel.Create("HintOffer", 945, "OUT OF HINTS", () => AdManager.CanOffer(AdPlacements.FreeHints) + "|" + Wallet.CanAfford(c.hintPackPrice), (p, v) =>
        {
            KitPanel k = p.Kit;
            p.Balance(v);
            Image b = UIKit.NewImage("Bulb", v, WatchArt.Bulb(), Color.white);
            UIKit.Place(b.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(60f, 60f), new Vector2(0f, -k.Y));
            k.Y += 66f;
            k.AddLabel(v, "+" + c.hintPackSize + " HINTS", 20f, 25f, new Color32(255, 214, 70, 255));
            RewardedAdController.AddRewardedButton(k, v, AdPlacements.FreeHints, "+" + c.hintPackSize + " HINTS", Got, 240f, 48f, 18f);
            Button buy = k.AddButton(v, "ui_btn_green", c.hintPackPrice.ToString(), 240f, 0f, () =>
            {
                if (!Wallet.TrySpend(c.hintPackPrice, "hints")) { CoinOffer.Show(955); return; }
                Got();
            }, "ui_icon_coin", 48f, 18f);
            if (!Wallet.CanAfford(c.hintPackPrice)) LivesPanel.Dim(buy);
            k.AddLabel(v, c.hintsPerDay + " FREE HINTS EVERY DAY", 11f, 15f, new Color(1f, 1f, 1f, 0.85f));
        }, () => Finish(false));
    }
}
