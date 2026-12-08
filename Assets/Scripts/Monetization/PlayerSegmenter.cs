using System;
using System.Text;
using UnityEngine;

/// <summary>Oyuncu bir anda birden fazla segmentte olabilir.</summary>
[Flags]
public enum PlayerSegment
{
    None = 0,
    NewPlayer = 1 << 0,       // ilk gunler / az seviye: koruma suresi
    Engaged = 1 << 1,         // A: duzenli ve uzun oynuyor
    Struggling = 1 << 2,      // B: zor seviyelerde sik kaybediyor
    ShortSessions = 1 << 3,   // C: kisa oturumlar
    RewardedFan = 1 << 4,     // D: odullu reklami gonullu izliyor
    NearMilestone = 1 << 5,   // E: bir sonraki araca az coin kaldi
    AtRisk = 1 << 6,          // F: ilgisi azaliyor
    AdSensitive = 1 << 7      // G: reklamdan sonra oyunu birakma egilimi
}

/// <summary>Segmentlerin reklam stratejisine etkisi (carpanlar).</summary>
public struct SegmentPolicy
{
    public PlayerSegment Segments;
    public float IntervalMultiplier;   // >1 gecis reklamlari daha seyrek
    public float CapMultiplier;        // <1 limitler daha dusuk
    public float RetentionRiskMultiplier; // karar modelindeki tutma maliyeti carpani
    public bool BlockInterstitial;     // bu oyuncuya simdilik gecis reklami yok

    public override string ToString()
    {
        if (Segments == PlayerSegment.None) return "none";
        StringBuilder sb = new StringBuilder();
        foreach (PlayerSegment s in Enum.GetValues(typeof(PlayerSegment)))
        {
            if (s == PlayerSegment.None || (Segments & s) == 0) continue;
            if (sb.Length > 0) sb.Append('|');
            sb.Append(s);
        }
        return sb.ToString();
    }
}

/// <summary>
/// Kural tabanli segmentasyon (yol haritasinin 1. asamasi). Yeterli veri olusunca ayni arayuzu
/// bir model (churn / kabul tahmini) doldurabilir. Sadece oyun ici davranis kullanilir.
/// </summary>
public static class PlayerSegmenter
{
    /// <summary>Bir sonraki satin alinabilir aracin fiyati (oyun tarafindan verilir, yoksa 0).</summary>
    public static Func<int> NextGoalPrice;

    public static SegmentPolicy Evaluate(MonetizationConfig cfg)
    {
        MonProfile p = PlayerSessionAnalytics.P;
        SegmentPolicy pol = new SegmentPolicy
        {
            Segments = PlayerSegment.None,
            IntervalMultiplier = 1f,
            CapMultiplier = 1f,
            RetentionRiskMultiplier = 1f,
            BlockInterstitial = false
        };
        if (p == null) return pol;

        float avgSession = PlayerSessionAnalytics.AvgRecentSessionSec;
        float winRate = PlayerSessionAnalytics.RecentWinRate;
        float accept = PlayerSessionAnalytics.RewardedAcceptRate;
        int active7 = PlayerSessionAnalytics.ActiveDaysInLast(7);

        if (p.sessions <= cfg.graceSessions || p.levelsCompleted < cfg.graceCompletedLevels)
            pol.Segments |= PlayerSegment.NewPlayer;
        if (active7 >= 4 || avgSession >= 480f)
            pol.Segments |= PlayerSegment.Engaged;
        if (p.consecutiveFails >= 2 || (winRate >= 0f && winRate < 0.45f && p.recentResults.Length >= 6))
            pol.Segments |= PlayerSegment.Struggling;
        if (avgSession >= 0f && avgSession < 180f && p.recentSessionSec.Length >= 3)
            pol.Segments |= PlayerSegment.ShortSessions;
        if (p.rewardedOffers >= 5 && accept >= 0.4f)
            pol.Segments |= PlayerSegment.RewardedFan;

        int goal = NextGoalPrice != null ? NextGoalPrice() : 0;
        if (goal > 0 && Wallet.Coins < goal && Wallet.Coins >= goal * 0.75f)
            pol.Segments |= PlayerSegment.NearMilestone;

        bool longAway = p.lastSessionEndUnix > 0 && p.sessions > 3 && PlayerSessionAnalytics.ActiveDaysInLast(14) <= 2;
        bool shrinking = p.recentSessionSec.Length >= 6 && Trend(p.recentSessionSec) < -0.25f;
        if (longAway || shrinking) pol.Segments |= PlayerSegment.AtRisk;

        if (p.earlyQuitAfterInterstitial >= 2 && p.interstitialShown > 0 &&
            (float)p.earlyQuitAfterInterstitial / p.interstitialShown >= 0.15f)
            pol.Segments |= PlayerSegment.AdSensitive;

        // ---- strateji
        if ((pol.Segments & PlayerSegment.NewPlayer) != 0) pol.BlockInterstitial = true;
        if ((pol.Segments & PlayerSegment.Engaged) != 0) { pol.RetentionRiskMultiplier *= 0.8f; }
        if ((pol.Segments & PlayerSegment.Struggling) != 0) { pol.IntervalMultiplier *= 1.4f; pol.RetentionRiskMultiplier *= 1.4f; }
        if ((pol.Segments & PlayerSegment.ShortSessions) != 0) { pol.IntervalMultiplier *= 1.3f; pol.CapMultiplier *= 0.75f; }
        if ((pol.Segments & PlayerSegment.RewardedFan) != 0) { pol.IntervalMultiplier *= 1.25f; } // odullu zaten gelir getiriyor
        if ((pol.Segments & PlayerSegment.AtRisk) != 0) { pol.IntervalMultiplier *= 1.6f; pol.CapMultiplier *= 0.5f; pol.RetentionRiskMultiplier *= 2f; }
        if ((pol.Segments & PlayerSegment.AdSensitive) != 0) { pol.IntervalMultiplier *= 2f; pol.CapMultiplier *= 0.5f; pol.RetentionRiskMultiplier *= 2.5f; }
        return pol;
    }

    /// <summary>Son yarinin ortalamasinin ilk yariya gore goreli degisimi.</summary>
    private static float Trend(float[] a)
    {
        int h = a.Length / 2;
        float s0 = 0f, s1 = 0f;
        for (int i = 0; i < h; i++) s0 += a[i];
        for (int i = h; i < a.Length; i++) s1 += a[i];
        s0 /= Mathf.Max(1, h);
        s1 /= Mathf.Max(1, a.Length - h);
        return s0 > 1f ? (s1 - s0) / s0 : 0f;
    }
}
