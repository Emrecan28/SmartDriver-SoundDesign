using UnityEngine;

/// <summary>Bir reklam firsati icin verilen karar ve gerekcesi (analitige aynen yazilir).</summary>
public struct AdDecision
{
    public bool Show;
    public string Reason;          // "ok" veya engel nedeni
    public float ExpectedValue;    // USD: beklenen artimsal deger
    public float ExpectedRevenue;  // USD: P(gosterim) x beklenen gelir
    public float RetentionCost;    // USD esdegeri
    public float ExperienceCost;   // USD esdegeri
    public string Segments;
}

/// <summary>
/// Reklam Firsat Puani:
///   Beklenen Deger = P(gecerli gosterim) x beklenen net gelir - beklenen tutma (retention) etkisi - deneyim maliyeti
/// * Beklenen gelir: gercek ILRD ortalamasi; veri azken onsel eCPM ile Bayes harmanlanir.
/// * Tutma etkisi: (HIPOTEZ) gecis reklami basina oyuncuyu kaybetme olasiligi artisi x oyuncunun gelecekteki degeri.
///   Baslangic katsayisi muhafazakardir ve A/B testindeki kontrol grubu ile kalibre edilir.
/// * Model reklam GOSTERMEMEYI onerebilir; deger esigin altindaysa reklam bastirilir.
/// </summary>
public static class AdOpportunityEvaluator
{
    public static AdDecision EvaluateInterstitial(MonetizationConfig cfg, IAdProvider provider, bool afterFail)
    {
        SegmentPolicy pol = PlayerSegmenter.Evaluate(cfg);
        ExperimentArm arm = MonetizationExperimentManager.Arm;
        AdDecision d = new AdDecision { Segments = pol.ToString() };

        string block = AdFrequencyLimiter.CheckInterstitial(cfg, pol, arm);
        if (block != null) { d.Reason = block; return d; }

        bool ready = provider != null && provider.IsInitialized && provider.IsReady(AdFormat.Interstitial);
        if (!ready) { d.Reason = "not_ready"; return d; }

        const float pComplete = 0.97f;
        d.ExpectedRevenue = pComplete * ExpectedRevenuePerImpression(cfg, AdFormat.Interstitial);

        float future = FutureValueUsd(cfg);
        float pressure = 1f + 0.35f * PlayerSessionAnalytics.SessionInterstitials
                            + 0.05f * PlayerSessionAnalytics.P.interstitialsToday;
        float churnLift = cfg.baseChurnLiftPerInterstitial * pol.RetentionRiskMultiplier * pressure * (afterFail ? 1.3f : 1f);
        d.RetentionCost = churnLift * future;

        float ux = cfg.uxCostPerInterstitialUsd * (afterFail ? 1.5f : 1f);
        if ((pol.Segments & PlayerSegment.ShortSessions) != 0) ux *= 1.3f;
        d.ExperienceCost = ux;

        d.ExpectedValue = d.ExpectedRevenue - d.RetentionCost - d.ExperienceCost;
        d.Show = d.ExpectedValue > cfg.decisionThresholdUsd;
        d.Reason = d.Show ? "ok" : "negative_value";
        return d;
    }

    /// <summary>Odullu teklif karari. Oyuncu kendi secer; burada sadece teklif etmenin uygun olup olmadigi bakilir.</summary>
    public static AdDecision EvaluateRewardedOffer(MonetizationConfig cfg, IAdProvider provider, string placement)
    {
        AdDecision d = new AdDecision();
        string block = AdFrequencyLimiter.CheckRewardedOffer(cfg, MonetizationExperimentManager.Arm, placement);
        if (block != null) { d.Reason = block; return d; }
        bool ready = provider != null && provider.IsInitialized && provider.IsReady(AdFormat.Rewarded);
        if (!ready) { d.Reason = "not_ready"; return d; }

        MonProfile p = PlayerSessionAnalytics.P;
        float pAccept = (p.rewardedAccepts + 2f) / (p.rewardedOffers + 5f);   // Bayes duzeltmeli kabul orani
        d.ExpectedRevenue = pAccept * 0.95f * ExpectedRevenuePerImpression(cfg, AdFormat.Rewarded);
        d.ExpectedValue = d.ExpectedRevenue;   // gonullu: tutma maliyeti ihmal edilebilir kabul edilir (A/B ile dogrulanir)
        d.Show = true;
        d.Reason = "ok";
        return d;
    }

    /// <summary>Gosterim basina beklenen gelir (USD). Gercek ILRD ile onsel eCPM'in agirlikli ortalamasi.</summary>
    public static float ExpectedRevenuePerImpression(MonetizationConfig cfg, AdFormat f)
    {
        MonProfile p = PlayerSessionAnalytics.P;
        double rev; int imp; float prior;
        switch (f)
        {
            case AdFormat.Rewarded: rev = p.revenueRewarded; imp = p.impRewarded; prior = cfg.priorEcpmRewardedUsd; break;
            case AdFormat.Interstitial: rev = p.revenueInterstitial; imp = p.impInterstitial; prior = cfg.priorEcpmInterstitialUsd; break;
            default: rev = p.revenueBanner; imp = p.impBanner; prior = cfg.priorEcpmBannerUsd; break;
        }
        float w = cfg.priorWeightImpressions;
        return (float)((rev + prior / 1000.0 * w) / (imp + w));
    }

    public static float FutureValueUsd(MonetizationConfig cfg)
    {
        double arpdau = PlayerSessionAnalytics.ObservedArpdau;
        if (arpdau > 0 && PlayerSessionAnalytics.P.totalActiveDays >= 3)
            return Mathf.Max(0.01f, (float)arpdau * cfg.expectedRemainingDays);
        return cfg.expectedFutureValueUsd;
    }
}
