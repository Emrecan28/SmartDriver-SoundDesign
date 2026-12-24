using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Gercek parayla satilan paket. Fiyat yazisi, magaza baglanana kadar gosterilen tahmini fiyattir.</summary>
public sealed class StoreItem
{
    public string Id, Title, PriceLabel;
    /// <summary>Kalici urun (non-consumable): bir kez alinir, geri yuklenebilir.</summary>
    public bool Once;
    public bool NoAds;
    public int Coins, Tow, Moves, Time, Hints;
    public float LifeHours;
}

/// <summary>
/// Magaza urunleri (arabalar haric; onlar CarCatalog'da). Yayin asamasinda Google Play / App Store'da AYNI kimliklerle
/// tanimlanir ve IPremiumStore uygulanir; buradaki kod degismez. Icerik sayilari buradan ayarlanir.
/// </summary>
public static class StoreCatalog
{
    public static readonly StoreItem NoAds = new StoreItem { Id = "no_ads", Title = "NO ADS", PriceLabel = "$4.99", Once = true, NoAds = true };
    public static readonly StoreItem NoAdsPack = new StoreItem { Id = "no_ads_pack", Title = "NO ADS PACK", PriceLabel = "$7.99", Once = true, NoAds = true,
        Coins = 1500, Tow = 3, Moves = 5, Hints = 10, LifeHours = 24f };
    /// <summary>Kaybedince cikan teklif: devam + kucuk paket.</summary>
    public static readonly StoreItem Rescue = new StoreItem { Id = "rescue_pack", Title = "RESCUE PACK", PriceLabel = "$1.99", Coins = 800, Tow = 1, LifeHours = 1f };
    public static readonly StoreItem LifePass = new StoreItem { Id = "lives_2h", Title = "UNLIMITED LIVES", PriceLabel = "$0.99", LifeHours = 2f };

    public static readonly StoreItem[] CoinPacks =
    {
        new StoreItem { Id = "coins_1", Title = 1500.ToString("N0") + " COINS",  PriceLabel = "$1.99",  Coins = 1500 },
        new StoreItem { Id = "coins_2", Title = 4500.ToString("N0") + " COINS",  PriceLabel = "$4.99",  Coins = 4500 },
        new StoreItem { Id = "coins_3", Title = 10000.ToString("N0") + " COINS", PriceLabel = "$9.99",  Coins = 10000 },
        new StoreItem { Id = "coins_4", Title = 24000.ToString("N0") + " COINS", PriceLabel = "$19.99", Coins = 24000 },
    };

    private const string NoAdsKey = "own_no_ads";

    /// <summary>Oyuncu gecis reklamlarini kaldirdi mi (odullu reklamlar istege bagli oldugu icin kalir)?</summary>
    public static bool HasNoAds => PlayerPrefs.GetInt(NoAdsKey, 0) == 1;

    /// <summary>Magaza bagli mi? Degilse gercek paralik dugmeler hic gosterilmez (bos vaat yok).</summary>
    public static bool Open => PurchaseService.Store != null && PurchaseService.Store.IsReady;

    /// <summary>Paket teslim edildi (kimlik).</summary>
    public static event Action<string> Delivered;

    public static string Price(StoreItem i)
    {
        string p = PurchaseService.Store != null ? PurchaseService.Store.GetLocalizedPrice(i.Id) : null;
        return string.IsNullOrEmpty(p) ? i.PriceLabel : p;
    }

    public static StoreItem Find(string id)
    {
        foreach (StoreItem i in All()) if (i.Id == id) return i;
        return null;
    }

    private static IEnumerable<StoreItem> All()
    {
        yield return NoAds;
        yield return NoAdsPack;
        yield return Rescue;
        yield return LifePass;
        foreach (StoreItem i in CoinPacks) yield return i;
    }

    public static void Buy(StoreItem item, Action<bool, string> done)
    {
        if (item == null || PurchaseService.Store == null) { done?.Invoke(false, "STORE NOT AVAILABLE"); return; }
        MonAnalytics.Log("iap_click", "product", item.Id);
        PurchaseService.Store.Purchase(item.Id, (ok, msg) =>
        {
            MonAnalytics.Log(ok ? "iap_success" : "iap_fail", "product", item.Id);
            if (ok) Deliver(item.Id);
            done?.Invoke(ok, msg);
        });
    }

    /// <summary>
    /// Satin alinan urunu verir. Magaza adaptoru, yarim kalmis (uygulama kapanmis) satin almalarda ve geri yuklemede de
    /// bunu cagirir. Kalici urunun altin / guclendirici icerigi yalnizca bir kez verilir.
    /// </summary>
    public static void Deliver(string id)
    {
        StoreItem i = Find(id);
        if (i == null)
        {
            foreach (GameWorld w in new[] { GameWorld.Car, GameWorld.Plane, GameWorld.Ship })
                foreach (CarDef c in CarCatalog.ForWorld(w))
                    if (c.ProductId == id) Garage.Unlock(c.Id);
            return;
        }
        if (i.NoAds) PlayerPrefs.SetInt(NoAdsKey, 1);
        string gotKey = "got_" + i.Id;
        bool give = !i.Once || PlayerPrefs.GetInt(gotKey, 0) == 0;
        if (i.Once) PlayerPrefs.SetInt(gotKey, 1);
        PlayerPrefs.Save();
        if (give)
        {
            Wallet.Add(i.Coins);
            BoosterStock.Add(BoosterStock.Kind.Tow, i.Tow);
            BoosterStock.Add(BoosterStock.Kind.Moves, i.Moves);
            BoosterStock.Add(BoosterStock.Kind.Time, i.Time);
            BoosterStock.Add(BoosterStock.Kind.Hint, i.Hints);
            if (i.LifeHours > 0f) Lives.AddInfinite(i.LifeHours);
        }
        if (i.NoAds) AdManager.OnAdsRemoved();
        Delivered?.Invoke(id);
    }

    public static void Restore(Action<bool, string> done)
    {
        if (PurchaseService.Store == null) { done?.Invoke(false, "STORE NOT AVAILABLE"); return; }
        PurchaseService.Store.Restore(Deliver, done);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static void DevForget()
    {
        PlayerPrefs.DeleteKey(NoAdsKey);
        foreach (StoreItem i in All()) PlayerPrefs.DeleteKey("got_" + i.Id);
        PlayerPrefs.Save();
    }
#endif
}
