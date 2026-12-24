using UnityEngine;

/// <summary>
/// Oyun ekonomisi ayarlari (altin, guclendirici, devam, can, ipucu). Reklam ayarlariyla AYNI dosyada ve ayni sekilde
/// uzaktan degistirilebilir (monetization_default.json / remoteConfigUrl).
/// Olcu: bir bolum ortalama ~32 altin kazandirir; bir reklam ~2 bolumluk, bir "devam" ~6 bolumluk altindir.
/// </summary>
public sealed partial class MonetizationConfig
{
    // ---------------- altin kazanma
    public int startCoins = 250;                // ilk kurulum hediyesi: harcamayi ogrensin
    public int winBase = 10;                    // ilk gecis: taban + ilk gecis + yildiz x winPerStar
    public int winFirstClear = 10;
    public int winPerStar = 5;
    public int winReplay = 3;                   // gecilmis bolumu tekrar oynamak (altin tarlasi olmasin); yeni yildiz yine odenir
    public float winHardMultiplier = 1.5f;
    public int winRescueBonus = 10;
    public int doubleCoinsFromLevel = 5;
    public int giftEvery = 5;                   // ilk kez gecilen her 5 bolumde hediye kutusu
    public int giftCoins = 40;
    public int[] dailyRewards = { 20, 30, 40, 50, 60, 80, 150 };
    public int arcadeFullPerDay = 250;          // surus / taksi / ucus / gemi: gunde bu kadar altin tam odenir
    public float arcadeAfterRate = 0.3f;        // sonrasi bu oranla

    // ---------------- guclendiriciler
    public int towPrice = 180;
    public int movesPrice = 80;
    public int timePrice = 80;
    public float boosterRepeatStep = 0.5f;      // ayni denemede her tekrar +%50
    public int boosterAdsPerDay = 8;            // reklamla ucretsiz guclendirici (deneme basina 1)

    // ---------------- kaybedince devam
    public int continuePrice = 200;
    public float continueStep = 0.5f;           // ayni denemede her tekrar +%50
    public int continueMaxPerLevel = 3;
    public int continueShields = 2;             // carpma yuzunden bittiyse geri gelen kalkan

    // ---------------- ipucu
    public int hintsFreeUntilLevel = 10;
    public int hintsPerDay = 5;
    public int hintPackSize = 5;
    public int hintPackPrice = 100;
    public int hintAdsPerDay = 5;

    // ---------------- canlar
    public bool livesEnabled = true;
    public int livesMax = 5;
    public int livesFromLevel = 6;              // ilk bolumlerde can gitmez (ogrenme)
    public float lifeMinutes = 30f;
    public int lifePrice = 60;                  // eksik can basina
    public int lifeAdsPerDay = 8;

    // ---------------- No Ads teklifi
    public int noAdsPopupMinInterstitials = 1;  // bu kadar gecis reklami gormeden kendiliginden acilmaz
    public int noAdsPopupMax = 5;               // toplamda en fazla (gunde en fazla 1)

    private void SanitizeEconomy()
    {
        startCoins = Mathf.Clamp(startCoins, 0, 5000);
        winBase = Mathf.Clamp(winBase, 1, 500);
        winFirstClear = Mathf.Clamp(winFirstClear, 0, 500);
        winPerStar = Mathf.Clamp(winPerStar, 0, 200);
        winReplay = Mathf.Clamp(winReplay, 0, 200);
        winHardMultiplier = Mathf.Clamp(winHardMultiplier, 1f, 5f);
        winRescueBonus = Mathf.Clamp(winRescueBonus, 0, 500);
        if (dailyRewards == null || dailyRewards.Length != 7) dailyRewards = new[] { 20, 30, 40, 50, 60, 80, 150 };
        for (int i = 0; i < dailyRewards.Length; i++) dailyRewards[i] = Mathf.Clamp(dailyRewards[i], 1, 5000);
        giftEvery = Mathf.Clamp(giftEvery, 2, 50);
        giftCoins = Mathf.Clamp(giftCoins, 0, 5000);
        arcadeFullPerDay = Mathf.Clamp(arcadeFullPerDay, 0, 100000);
        arcadeAfterRate = Mathf.Clamp01(arcadeAfterRate);
        towPrice = Mathf.Clamp(towPrice, 1, 10000);
        movesPrice = Mathf.Clamp(movesPrice, 1, 10000);
        timePrice = Mathf.Clamp(timePrice, 1, 10000);
        boosterRepeatStep = Mathf.Clamp(boosterRepeatStep, 0f, 3f);
        boosterAdsPerDay = Mathf.Clamp(boosterAdsPerDay, 0, 30);
        continuePrice = Mathf.Clamp(continuePrice, 1, 10000);
        continueStep = Mathf.Clamp(continueStep, 0f, 3f);
        continueMaxPerLevel = Mathf.Clamp(continueMaxPerLevel, 0, 10);
        continueShields = Mathf.Clamp(continueShields, 1, GameStats.MaxCrashes);
        hintsPerDay = Mathf.Clamp(hintsPerDay, 0, 100);
        hintPackSize = Mathf.Clamp(hintPackSize, 1, 50);
        hintPackPrice = Mathf.Clamp(hintPackPrice, 1, 10000);
        hintAdsPerDay = Mathf.Clamp(hintAdsPerDay, 0, 30);
        livesMax = Mathf.Clamp(livesMax, 3, 10);
        livesFromLevel = Mathf.Clamp(livesFromLevel, 1, 1000);
        lifeMinutes = Mathf.Clamp(lifeMinutes, 1f, 240f);
        lifePrice = Mathf.Clamp(lifePrice, 1, 5000);
        lifeAdsPerDay = Mathf.Clamp(lifeAdsPerDay, 0, 30);
        noAdsPopupMinInterstitials = Mathf.Clamp(noAdsPopupMinInterstitials, 0, 100);
        noAdsPopupMax = Mathf.Clamp(noAdsPopupMax, 0, 50);
    }
}
