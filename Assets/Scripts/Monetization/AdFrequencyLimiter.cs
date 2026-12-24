using UnityEngine;

/// <summary>
/// Kesin kurallar (karar modelinden ONCE uygulanir; model bunlari asamaz):
/// aktif oyun/egitim sirasinda reklam yok, koruma suresi, araliklar, oturum/gun limitleri,
/// ust uste kayiplardan sonra gecis reklami yok, odullu teklif limitleri ve "hayir" sonrasi bekleme.
/// Tum degerler uzaktan ayarlanabilir; segment ve deney kolu carpanlari burada uygulanir.
/// </summary>
public static class AdFrequencyLimiter
{
    public struct Effective
    {
        public float Interval;
        public int SessionCap;
        public int DayCap;
        public int NthBreak;
    }

    public static Effective Compute(MonetizationConfig cfg, SegmentPolicy pol, ExperimentArm arm)
    {
        float capMul = Mathf.Clamp(pol.CapMultiplier * arm.capMultiplier, 0f, 2f);
        Effective e = new Effective
        {
            Interval = cfg.interstitialMinIntervalSec * Mathf.Max(1f, pol.IntervalMultiplier) * Mathf.Max(0.5f, arm.intervalMultiplier),
            SessionCap = Mathf.FloorToInt(cfg.interstitialMaxPerSession * capMul),
            DayCap = Mathf.FloorToInt(cfg.interstitialMaxPerDay * capMul),
            NthBreak = Mathf.Max(1, cfg.interstitialEveryNthBreak + arm.extraNthBreak)
        };
        if (ConsentManager.IsChild)
        {
            // cocuk kullanici: daha seyrek ve daha az gecis reklami
            e.Interval = Mathf.Max(e.Interval, cfg.childInterstitialMinIntervalSec);
            e.SessionCap = Mathf.Min(e.SessionCap, cfg.childInterstitialMaxPerSession);
            e.DayCap = Mathf.Min(e.DayCap, cfg.childInterstitialMaxPerSession * 3);
        }
        return e;
    }

    /// <summary>null donerse gecis reklamina kural acisindan izin var; aksi halde engel nedeni.</summary>
    public static string CheckInterstitial(MonetizationConfig cfg, SegmentPolicy pol, ExperimentArm arm)
    {
        MonProfile p = PlayerSessionAnalytics.P;
        if (p == null) return "not_initialized";
        if (StoreCatalog.HasNoAds) return "no_ads_owned";      // satin alindi: gecis reklami bir daha asla
        if (!cfg.adsEnabled || !cfg.interstitialEnabled) return "disabled";
        if (Application.isEditor && !cfg.editorInterstitials) return "editor_off";
        if (!arm.interstitialEnabled) return "experiment_arm_off";

        PlayContext c = PlayerSessionAnalytics.Context;
        if (c == PlayContext.Gameplay || c == PlayContext.Tutorial) return "active_gameplay";
        if (pol.BlockInterstitial) return "new_player_grace";
        if (p.consecutiveFails >= cfg.noInterstitialAfterConsecutiveFails) return "consecutive_fails";

        float now = PlayerSessionAnalytics.SessionSec;
        if (now < cfg.firstInterstitialAfterSessionSec) return "session_start_grace";

        Effective e = Compute(cfg, pol, arm);
        if (now - PlayerSessionAnalytics.LastInterstitialAt < e.Interval) return "min_interval";
        if (now - PlayerSessionAnalytics.LastRewardedAt < cfg.interstitialAfterRewardedSec) return "after_rewarded";
        if (PlayerSessionAnalytics.SessionInterstitials >= e.SessionCap) return "session_cap";
        if (p.interstitialsToday >= e.DayCap) return "day_cap";
        if (PlayerSessionAnalytics.SessionBreaks % e.NthBreak != 0) return "nth_break";
        return null;
    }

    /// <summary>Odullu teklif gosterilebilir mi? null = evet.</summary>
    public static string CheckRewardedOffer(MonetizationConfig cfg, ExperimentArm arm, string placement)
    {
        MonProfile p = PlayerSessionAnalytics.P;
        if (p == null) return "not_initialized";
        if (!cfg.adsEnabled || !cfg.rewardedEnabled) return "disabled";
        if (p.rewardedToday >= cfg.rewardedMaxPerDay) return "day_cap";
        if (PlayerSessionAnalytics.SecondsSinceDecline(placement) < cfg.offerDeclineCooldownMin * 60f) return "declined_recently";

        switch (placement)
        {
            case AdPlacements.DoubleCoins:
                if (!arm.rewardedDoubleCoins) return "experiment_arm_off";
                if (p.doubleCoinsToday >= cfg.doubleCoinsMaxPerDay) return "placement_day_cap";
                break;
            case AdPlacements.Revive:
                if (PlayerSessionAnalytics.RunCount(AdPlacements.Revive) >= cfg.reviveMaxPerRun) return "placement_run_cap";
                break;
            case AdPlacements.FreeCoins:
                if (p.freeCoinsToday >= cfg.freeCoinsMaxPerDay) return "placement_day_cap";
                if (PlayerSessionAnalytics.NowUnix - p.lastFreeCoinsUnix < (long)(cfg.freeCoinsCooldownMin * 60f)) return "placement_cooldown";
                break;
            case AdPlacements.LifeRefill:
                if (Economy.DayCount("ad_" + placement) >= cfg.lifeAdsPerDay) return "placement_day_cap";
                break;
            case AdPlacements.FreeHints:
                if (Economy.DayCount("ad_" + placement) >= cfg.hintAdsPerDay) return "placement_day_cap";
                break;
            case AdPlacements.FreeBooster:
                if (PlayerSessionAnalytics.RunCount(placement) >= 1) return "placement_run_cap";
                if (Economy.DayCount("ad_" + placement) >= cfg.boosterAdsPerDay) return "placement_day_cap";
                break;
        }
        return null;
    }
}
