using System;
using UnityEngine;

/// <summary>
/// Reklam sisteminin TUM ayarlari. Uc katman, sirayla ust uste yazilir:
///   1) koddaki varsayilanlar (asagidaki alan degerleri)
///   2) Resources/Monetization/monetization_default.json (oyunla gelen dosya)
///   3) uzaktan JSON (remoteConfigUrl) - yeni surum cikarmadan degistirmek icin; son basarili kopya cihazda saklanir
/// Uzak JSON'da sadece degistirmek istedigin alanlari yazman yeterli (JsonUtility.FromJsonOverwrite).
/// Sanitize() her yuklemeden sonra degerleri guvenli araliga ceker: yanlis bir uzak ayar reklam yagmuru yapamaz.
/// </summary>
[Serializable]
public sealed partial class MonetizationConfig
{
    public int version = 1;

    // ---------------- genel anahtarlar
    public bool adsEnabled = true;
    public bool rewardedEnabled = true;
    public bool interstitialEnabled = true;
    public bool bannerEnabled = false;          // dikey arayuzde alt butonlarla cakisma + yanlislikla tiklama riski: varsayilan KAPALI
    public bool useMockAdsInDevelopmentBuild = true;
    /// <summary>Unity Editor'de (gelistirici) izin ekrani acilista cikmasin; Ayarlar > PRIVACY ile elle acilabilir. Telefonda her zaman cikar.</summary>
    public bool editorShowConsent = false;
    /// <summary>Unity Editor'de test gecis reklamlari cikmasin (odullu test reklamlari sadece butona basinca acilir).</summary>
    public bool editorInterstitials = false;

    /// <summary>Oyun cocuklara yonelikse true (COPPA / Families). Kisisellestirilmis reklam kapanir, gecis reklami azalir.</summary>
    public bool childDirected = false;
    /// <summary>Ilk acilista kisisellestirilmis reklam izni sorulsun mu (AB/EEA icin sertifikali CMP ayrica onerilir).</summary>
    public bool askConsentOnFirstLaunch = true;
    /// <summary>Kapali. Magazada hedef kitleye 13 alti eklenirse acilir: yonlendirmesiz yas kapisi (13 alti COPPA cocuk, 16 alti kisisellestirme yok).</summary>
    public bool askAgeOnFirstLaunch = false;
    /// <summary>Gizlilik politikasi sayfasi (izin ekraninda link olarak cikar; bossa link gizlenir).</summary>
    public string privacyPolicyUrl = "";
    /// <summary>KVKK/GDPR basvurulari icin iletisim e-postasi (izin metninde gosterilir; bossa satir gizlenir).</summary>
    public string privacyContactEmail = "";
    public float childInterstitialMinIntervalSec = 300f;
    public int childInterstitialMaxPerSession = 2;

    // ---------------- uzak ayar
    public string remoteConfigUrl = "";
    public float remoteTimeoutSeconds = 6f;

    // ---------------- gecis reklami limitleri (temel deger; deney kolu ve segment carpanlari uygulanir)
    public float interstitialMinIntervalSec = 150f;     // iki gecis reklami arasi en az sure
    public float interstitialAfterRewardedSec = 120f;   // odullu izledikten sonra gecis reklami yok
    public float firstInterstitialAfterSessionSec = 180f; // oturumun ilk X saniyesi gecis reklami yok
    public int interstitialMaxPerSession = 4;
    public int interstitialMaxPerDay = 14;
    public int interstitialEveryNthBreak = 2;           // en fazla her N. kesinti noktasinda
    public int graceCompletedLevels = 6;                // toplam bu kadar seviye bitirmeden gecis reklami yok
    public int graceSessions = 1;                       // ilk oturum(lar)da gecis reklami yok
    public int noInterstitialAfterConsecutiveFails = 2; // ust uste bu kadar kayiptan sonra gecis reklami YOK (sinirli oyuncu somurulmez)

    // ---------------- odullu reklam
    public int rewardedMaxPerDay = 40;
    public int doubleCoinsMaxPerDay = 12;
    public int doubleCoinsMinReward = 10;               // cok kucuk odulu 2 katlamak icin reklam teklif etme
    public int doubleCoinsMaxBonus = 400;               // ekonomi korumasi: 2x ile en fazla bu kadar ek coin
    public int reviveMaxPerRun = 1;
    public float reviveMinRunSec = 20f;                 // cok kisa surusler icin devam teklifi yok
    public int freeCoinsAmount = 60;
    public int freeCoinsMaxPerDay = 6;
    public float freeCoinsCooldownMin = 10f;
    public float offerDeclineCooldownMin = 8f;          // oyuncu "hayir" derse ayni teklif bu sure gosterilmez

    // ---------------- banner
    public bool bannerMenusOnly = true;

    // ---------------- karar modeli (ONSEL tahminler; gercek ILRD verisi geldikce yerini gercek ortalama alir)
    public float priorEcpmRewardedUsd = 8f;
    public float priorEcpmInterstitialUsd = 5f;
    public float priorEcpmBannerUsd = 0.3f;
    public float priorWeightImpressions = 30f;          // onsel kac gosterim agirliginda (gercek veri bunu asinca baskin olur)
    public float expectedFutureValueUsd = 0.25f;        // bir oyuncunun gelecekteki tahmini reklam degeri (gercek ARPDAU ile guncellenir)
    public float expectedRemainingDays = 20f;
    public float baseChurnLiftPerInterstitial = 0.004f; // HIPOTEZ: tek gecis reklaminin oyuncuyu kaybetme olasiligina eki; A/B ile kalibre edilecek
    public float uxCostPerInterstitialUsd = 0.0015f;    // deneyim maliyeti (USD esdegeri) - muhafazakar
    public float decisionThresholdUsd = 0.0f;           // beklenen artimsal deger bunun ustundeyse goster

    // ---------------- deneyler
    public ExperimentDef[] experiments = new ExperimentDef[0];

    // ---------------- reklam birimi kimlikleri (gizli degildir ama repoda tutulmamasi icin ayri dosyada: Resources/Monetization/ad_ids.json)
    [NonSerialized] public AdIds ids = new AdIds();

    /// <summary>Degerleri guvenli araliga ceker. Uzak ayardaki bir hata oyunu bozamaz / reklam yagdiramaz.</summary>
    public void Sanitize()
    {
        interstitialMinIntervalSec = Mathf.Clamp(interstitialMinIntervalSec, 60f, 3600f);
        interstitialAfterRewardedSec = Mathf.Clamp(interstitialAfterRewardedSec, 30f, 3600f);
        firstInterstitialAfterSessionSec = Mathf.Clamp(firstInterstitialAfterSessionSec, 60f, 3600f);
        interstitialMaxPerSession = Mathf.Clamp(interstitialMaxPerSession, 0, 8);
        interstitialMaxPerDay = Mathf.Clamp(interstitialMaxPerDay, 0, 30);
        interstitialEveryNthBreak = Mathf.Clamp(interstitialEveryNthBreak, 1, 10);
        graceCompletedLevels = Mathf.Clamp(graceCompletedLevels, 2, 100);
        graceSessions = Mathf.Clamp(graceSessions, 0, 10);
        noInterstitialAfterConsecutiveFails = Mathf.Clamp(noInterstitialAfterConsecutiveFails, 1, 10);

        rewardedMaxPerDay = Mathf.Clamp(rewardedMaxPerDay, 0, 60);
        doubleCoinsMaxPerDay = Mathf.Clamp(doubleCoinsMaxPerDay, 0, 40);
        doubleCoinsMinReward = Mathf.Clamp(doubleCoinsMinReward, 0, 1000);
        doubleCoinsMaxBonus = Mathf.Clamp(doubleCoinsMaxBonus, 10, 5000);
        reviveMaxPerRun = Mathf.Clamp(reviveMaxPerRun, 0, 3);
        reviveMinRunSec = Mathf.Clamp(reviveMinRunSec, 0f, 600f);
        freeCoinsAmount = Mathf.Clamp(freeCoinsAmount, 10, 2000);
        freeCoinsMaxPerDay = Mathf.Clamp(freeCoinsMaxPerDay, 0, 20);
        freeCoinsCooldownMin = Mathf.Clamp(freeCoinsCooldownMin, 1f, 1440f);
        offerDeclineCooldownMin = Mathf.Clamp(offerDeclineCooldownMin, 0f, 1440f);

        priorEcpmRewardedUsd = Mathf.Clamp(priorEcpmRewardedUsd, 0.01f, 200f);
        priorEcpmInterstitialUsd = Mathf.Clamp(priorEcpmInterstitialUsd, 0.01f, 200f);
        priorEcpmBannerUsd = Mathf.Clamp(priorEcpmBannerUsd, 0.001f, 50f);
        priorWeightImpressions = Mathf.Clamp(priorWeightImpressions, 1f, 10000f);
        expectedFutureValueUsd = Mathf.Clamp(expectedFutureValueUsd, 0f, 100f);
        expectedRemainingDays = Mathf.Clamp(expectedRemainingDays, 1f, 365f);
        baseChurnLiftPerInterstitial = Mathf.Clamp(baseChurnLiftPerInterstitial, 0f, 0.2f);
        uxCostPerInterstitialUsd = Mathf.Clamp(uxCostPerInterstitialUsd, 0f, 1f);
        remoteTimeoutSeconds = Mathf.Clamp(remoteTimeoutSeconds, 1f, 20f);
        childInterstitialMinIntervalSec = Mathf.Clamp(childInterstitialMinIntervalSec, 180f, 3600f);
        childInterstitialMaxPerSession = Mathf.Clamp(childInterstitialMaxPerSession, 0, 3);
        if (experiments == null) experiments = new ExperimentDef[0];
        SanitizeEconomy();

        if (childDirected)
        {
            bannerEnabled = false;
            interstitialMaxPerSession = Mathf.Min(interstitialMaxPerSession, 2);
            interstitialMinIntervalSec = Mathf.Max(interstitialMinIntervalSec, 240f);
        }
    }
}

[Serializable]
public sealed class ExperimentDef
{
    public string id = "";
    public bool active = false;
    public ExperimentArm[] arms = new ExperimentArm[0];
}

/// <summary>Deney kolu: temel limitlere carpan uygular. Kontrol grubu = hafif reklam deneyimi.</summary>
[Serializable]
public sealed class ExperimentArm
{
    public string name = "baseline";
    public float weight = 1f;
    public float intervalMultiplier = 1f;   // >1: gecis reklamlari daha seyrek
    public float capMultiplier = 1f;        // <1: oturum/gun limitleri daha dusuk
    public int extraNthBreak = 0;           // >0: kesinti noktalarinin daha azinda gecis reklami
    public bool interstitialEnabled = true;
    public bool rewardedDoubleCoins = true; // seviye sonu 2x teklifi
}

[Serializable]
public sealed class AdIds
{
    public string androidAppKey = "";
    public string iosAppKey = "";
    public string androidRewarded = "";
    public string androidInterstitial = "";
    public string androidBanner = "";
    public string iosRewarded = "";
    public string iosInterstitial = "";
    public string iosBanner = "";

    public string AppKey => Application.platform == RuntimePlatform.IPhonePlayer ? iosAppKey : androidAppKey;
    public string Rewarded => Application.platform == RuntimePlatform.IPhonePlayer ? iosRewarded : androidRewarded;
    public string Interstitial => Application.platform == RuntimePlatform.IPhonePlayer ? iosInterstitial : androidInterstitial;
    public string Banner => Application.platform == RuntimePlatform.IPhonePlayer ? iosBanner : androidBanner;
    public bool HasAppKey => !string.IsNullOrEmpty(AppKey);
}
