using System;

// ============================================================================
// Reklam sistemi ortak tipleri. Hicbir reklam SDK'sina bagli degildir;
// SDK (LevelPlay vb.) sadece IAdProvider uygulayan tek bir sinifta yasar.
// ============================================================================

public enum AdFormat
{
    Rewarded,
    Interstitial,
    Banner
}

/// <summary>Bir reklam gosteriminin sonucu.</summary>
public enum AdShowOutcome
{
    Completed,      // reklam gosterildi ve kapandi (odullu ise odul hak edildi)
    Skipped,        // odullu reklam erken kapatildi, odul yok
    NotReady,       // yuklu reklam yok
    Failed,         // gosterim hatasi
    Blocked         // kural / limit / karar motoru engelledi
}

/// <summary>Oyuncunun o an nerede oldugu. Aktif oyun sirasinda ASLA reklam acilmaz.</summary>
public enum PlayContext
{
    Menu,
    Gameplay,
    Result,
    Tutorial
}

/// <summary>Reklam yerlesimleri (placement). Analitikte ve limitlerde bu adlar kullanilir.</summary>
public static class AdPlacements
{
    // odullu (oyuncunun secimi)
    public const string DoubleCoins = "double_coins";     // seviye sonu odulunu 2 katina cikar
    public const string Revive = "revive";                 // kaldigin yerden devam (surus modu, bulmacada +hamle / +sure)
    public const string FreeCoins = "free_coins";          // garajda: yetmeyen coin icin bonus
    public const string SkipLevel = "skip_level";          // ayni bolumde 3+ kayiptan sonra: bolumu atla
    public const string StartBoost = "start_boost";        // taksi: vardiyaya ek sureyle basla
    public const string DailyDouble = "daily_double";      // gunluk odulu 2 katina cikar
    public const string LifeRefill = "life_refill";        // can bitince: +1 can
    public const string FreeBooster = "free_booster";      // bulmaca: +5 hamle / +30 saniye (deneme basina 1)
    public const string FreeHints = "free_hints";          // ampul hakki bitince: yeni ipuclari

    // gecis (kesinti noktasi; karar motoru onaylarsa)
    public const string LevelEnd = "level_end";            // seviye sonu -> sonraki seviye / menu gecisi
    public const string RunEnd = "run_end";                // surus modu oyun sonu gecisi

    // banner
    public const string MenuBanner = "menu_banner";
}

public struct AdShowResult
{
    public AdShowOutcome Outcome;
    public bool Rewarded;
    public string Network;
    public string Error;

    public static AdShowResult Of(AdShowOutcome o, string error = null)
    {
        return new AdShowResult { Outcome = o, Error = error };
    }
}

/// <summary>Gosterim basina gelir verisi (ILRD). Revenue USD cinsindendir ve AG'NIN BILDIRDIGI gercek tahmindir.</summary>
public struct AdRevenueEvent
{
    public AdFormat Format;
    public string Placement;
    public string Network;
    public double RevenueUsd;
    public string Precision;   // "exact", "estimated" ... (aga gore)
    public bool IsTest;        // test / mock reklam (raporlarda gercek gelire KARISTIRILMAZ)
}

/// <summary>
/// Reklam saglayici soyutlamasi. LevelPlay, test (mock) ve "reklam yok" saglayicilari bunu uygular.
/// Saglayici degisirse oyunun geri kalani degismez.
/// </summary>
public interface IAdProvider
{
    string Name { get; }
    bool IsInitialized { get; }

    /// <summary>Gizlilik/riza durumu SDK'ya init'ten ONCE uygulanir.</summary>
    void Initialize(ConsentState consent, Action<bool> done);

    bool IsReady(AdFormat format);
    void Load(AdFormat format);

    /// <summary>done tam olarak BIR kez cagrilmalidir (kapaninca veya hata olunca).</summary>
    void ShowRewarded(string placement, Action<AdShowResult> done);

    /// <summary>done tam olarak BIR kez cagrilmalidir.</summary>
    void ShowInterstitial(string placement, Action<AdShowResult> done);

    /// <summary>Oyuncu Ayarlar'dan iznini degistirdi: SDK'ya yeni durumu uygula (sonraki reklam isteklerinden itibaren gecerli).</summary>
    void UpdateConsent(ConsentState consent);

    void ShowBanner(string placement);
    void HideBanner();

    /// <summary>Gosterim basina gelir (ILRD) geldikce tetiklenir.</summary>
    event Action<AdRevenueEvent> RevenuePaid;

    void Dispose();
}
