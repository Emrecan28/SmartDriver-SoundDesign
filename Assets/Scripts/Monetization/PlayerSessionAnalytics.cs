using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyuncunun KALICI, takma adli (pseudonymous) oyun ici istatistikleri. Cihaz kimligi, reklam kimligi,
/// konum, yas vb. hicbir kisisel veri TUTULMAZ. installId cihazda rastgele uretilir; silinince sifirlanir.
/// </summary>
[Serializable]
public sealed class MonProfile
{
    public string installId = "";
    public int installDay;                 // Unix gun numarasi
    public int sessions;
    public int[] activeDays = new int[0];  // son 30 aktif gun (Unix gun)
    public int totalActiveDays;

    public int levelsCompleted;
    public int levelsFailed;
    public int consecutiveFails;
    public int[] recentResults = new int[0];   // son 12 sonuc: 1 kazanma, 0 kayip
    public float[] recentSessionSec = new float[0]; // son 10 oturum suresi
    public float totalSessionSec;
    public float totalGameplaySec;
    public float totalMenuSec;
    public long lastSessionEndUnix;
    public float pendingSessionSec;       // arka planda oldurulen oturumun suresi (sonraki acilista kaydedilir)

    public int rewardedOffers;
    public int rewardedAccepts;
    public int rewardedCompletes;
    public int rewardedDeclines;
    public int interstitialShown;
    public int earlyQuitAfterInterstitial;      // gecis reklamindan hemen sonra uygulamadan cikis
    public int revives;

    public int dayStamp;
    public int interstitialsToday;
    public int rewardedToday;
    public int doubleCoinsToday;
    public int freeCoinsToday;
    public long lastFreeCoinsUnix;

    // GERCEK gelir (ag tarafindan bildirilen ILRD; test reklamlari haric)
    public double revenueRewarded;
    public double revenueInterstitial;
    public double revenueBanner;
    public int impRewarded;
    public int impInterstitial;
    public int impBanner;

    public double RevenueTotal => revenueRewarded + revenueInterstitial + revenueBanner;
}

/// <summary>Oturum (bellekte) + profil (kalici) istatistikleri ve analitik olay akisi.</summary>
public static class PlayerSessionAnalytics
{
    private const string ProfileKey = "mon_profile_v1";
    private const float NewSessionGapSec = 300f;   // 5 dk'dan uzun arka plan = yeni oturum
    private const float EarlyQuitWindowSec = 20f;

    public static MonProfile P { get; private set; }

    // ---- oturum durumu (kalici degil)
    public static float SessionSec { get; private set; }
    public static int SessionInterstitials { get; private set; }
    public static int SessionBreaks { get; private set; }
    public static int SessionLevels { get; private set; }
    public static int SessionFails { get; private set; }
    public static float LastInterstitialAt { get; private set; } = -99999f;   // SessionSec cinsinden
    public static float LastRewardedAt { get; private set; } = -99999f;
    public static PlayContext Context { get; private set; } = PlayContext.Menu;
    public static string Mode { get; private set; } = "";

    private static readonly Dictionary<string, float> _declinedAt = new Dictionary<string, float>();
    private static readonly Dictionary<string, int> _runCounts = new Dictionary<string, int>();
    private static bool _earlyQuitArmed;
    private static float _interstitialClosedAt = -99999f;
    private static bool _dirty;

    public static void Init()
    {
        if (P != null) return;
        string json = PlayerPrefs.GetString(ProfileKey, "");
        MonProfile p = null;
        if (!string.IsNullOrEmpty(json))
        {
            try { p = JsonUtility.FromJson<MonProfile>(json); }
            catch (Exception) { p = null; }
        }
        if (p == null) p = new MonProfile();
        if (string.IsNullOrEmpty(p.installId))
        {
            p.installId = Guid.NewGuid().ToString("N");
            p.installDay = Today;
        }
        P = p;
        RollDay();
        if (P.pendingSessionSec > 0f)
        {
            // onceki oturum arka plandayken sistem tarafindan kapatildi: suresini simdi kaydet
            float s = P.pendingSessionSec;
            P.totalSessionSec += s;
            P.recentSessionSec = PushFloat(P.recentSessionSec, s, 10);
            P.pendingSessionSec = 0f;
            MonAnalytics.Log("session_end", "duration_sec", Mathf.RoundToInt(s), "late", true);
        }
        StartSession();
    }

    public static int Today => (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86400L);
    public static long NowUnix => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    public static int DaysSinceInstall => Mathf.Max(0, Today - P.installDay);

    // ------------------------------------------------------------------ oturum
    public static void StartSession()
    {
        RollDay();
        P.sessions++;
        MarkActiveDay();
        SessionSec = 0f;
        SessionInterstitials = 0;
        SessionBreaks = 0;
        SessionLevels = 0;
        SessionFails = 0;
        LastInterstitialAt = -99999f;
        LastRewardedAt = -99999f;
        _declinedAt.Clear();
        _earlyQuitArmed = false;
        int daysAway = P.lastSessionEndUnix > 0 ? (int)((NowUnix - P.lastSessionEndUnix) / 86400L) : -1;
        MonAnalytics.Log("session_start", "session_index", P.sessions, "days_since_install", DaysSinceInstall, "days_away", daysAway);
        Save();
    }

    public static void EndSession()
    {
        if (P == null) return;
        if (SessionSec < 1f && P.pendingSessionSec <= 0f) return;   // zaten kapatildi
        P.totalSessionSec += SessionSec;
        P.recentSessionSec = PushFloat(P.recentSessionSec, SessionSec, 10);
        P.pendingSessionSec = 0f;
        P.lastSessionEndUnix = NowUnix;
        MonAnalytics.Log("session_end", "duration_sec", Mathf.RoundToInt(SessionSec), "levels", SessionLevels,
            "interstitials", SessionInterstitials, "fails", SessionFails);
        SessionSec = 0f;
        Save();
    }

    /// <summary>Her kare (unscaled) cagrilir.</summary>
    public static void Tick(float unscaledDt)
    {
        if (P == null) return;
        SessionSec += unscaledDt;
        if (Context == PlayContext.Gameplay) P.totalGameplaySec += unscaledDt;
        else if (Context == PlayContext.Menu) P.totalMenuSec += unscaledDt;
        if (_dirty && Time.frameCount % 120 == 0) Save();
    }

    /// <summary>Uygulama arka plana gitti.</summary>
    public static void OnBackground()
    {
        if (P == null) return;
        if (_earlyQuitArmed && SessionSec - _interstitialClosedAt < EarlyQuitWindowSec)
        {
            P.earlyQuitAfterInterstitial++;
            MonAnalytics.Log("early_quit_after_ad", "sec_after_ad", Mathf.RoundToInt(SessionSec - _interstitialClosedAt));
        }
        _earlyQuitArmed = false;
        P.lastSessionEndUnix = NowUnix;
        P.pendingSessionSec = SessionSec;
        Save();
    }

    /// <summary>Uygulama geri geldi; uzun sure arka plandaysa yeni oturum.</summary>
    public static void OnForeground(double backgroundSec)
    {
        if (P == null) return;
        if (backgroundSec > NewSessionGapSec)
        {
            EndSession();
            StartSession();
        }
    }

    public static void SetContext(PlayContext c, string mode = null)
    {
        Context = c;
        if (mode != null) Mode = mode;
    }

    // ------------------------------------------------------------------ oyun olaylari
    public static void LevelStart(string mode, int level)
    {
        SetContext(PlayContext.Gameplay, mode);
        _runCounts.Remove(AdPlacements.Revive);
        _runCounts.Remove(AdPlacements.FreeBooster);
        if (mode == PuzzleRun.Mode) PuzzleRun.Begin(level);
        MonAnalytics.Log("level_start", PuzzleRun.With(mode, "mode", mode, "level", level));
    }

    public static void LevelComplete(string mode, int level, int stars, int coins)
    {
        SetContext(PlayContext.Result, mode);
        P.levelsCompleted++;
        P.consecutiveFails = 0;
        SessionLevels++;
        P.recentResults = PushInt(P.recentResults, 1, 12);
        MonAnalytics.Log("level_complete", PuzzleRun.With(mode, "mode", mode, "level", level, "stars", stars, "coins", coins));
        if (mode == PuzzleRun.Mode) PuzzleRun.End(true);
        Save();
    }

    public static void LevelFail(string mode, int level, string reason)
    {
        SetContext(PlayContext.Result, mode);
        P.levelsFailed++;
        P.consecutiveFails++;
        SessionLevels++;
        SessionFails++;
        P.recentResults = PushInt(P.recentResults, 0, 12);
        MonAnalytics.Log("level_fail", PuzzleRun.With(mode, "mode", mode, "level", level, "reason", reason, "consecutive_fails", P.consecutiveFails));
        if (mode == PuzzleRun.Mode) PuzzleRun.End(false);
        Save();
    }

    public static void BreakPoint() { SessionBreaks++; }

    // ------------------------------------------------------------------ reklam olaylari
    public static void RewardedOffered(string placement)
    {
        P.rewardedOffers++;
        MonAnalytics.Log("ad_offer_shown", "placement", placement);
        _dirty = true;
    }

    public static void RewardedAccepted(string placement)
    {
        P.rewardedAccepts++;
        MonAnalytics.Log("ad_offer_accepted", "placement", placement);
        _dirty = true;
    }

    public static void RewardedDeclined(string placement)
    {
        P.rewardedDeclines++;
        _declinedAt[placement] = SessionSec;
        MonAnalytics.Log("ad_offer_declined", "placement", placement);
        _dirty = true;
    }

    public static void RewardedCompleted(string placement)
    {
        RollDay();
        P.rewardedCompletes++;
        P.rewardedToday++;
        if (placement == AdPlacements.DoubleCoins) P.doubleCoinsToday++;
        if (placement == AdPlacements.FreeCoins) { P.freeCoinsToday++; P.lastFreeCoinsUnix = NowUnix; }
        if (placement == AdPlacements.Revive) P.revives++;
        _runCounts[placement] = RunCount(placement) + 1;
        Economy.AddDay("ad_" + placement, 1);
        LastRewardedAt = SessionSec;
        Save();
    }

    public static void InterstitialShown(string placement)
    {
        RollDay();
        P.interstitialShown++;
        P.interstitialsToday++;
        SessionInterstitials++;
        LastInterstitialAt = SessionSec;
        Save();
    }

    public static void InterstitialClosed()
    {
        _interstitialClosedAt = SessionSec;
        _earlyQuitArmed = true;
    }

    public static void RecordRevenue(AdRevenueEvent e)
    {
        if (e.IsTest || e.RevenueUsd <= 0 || double.IsNaN(e.RevenueUsd)) return;
        switch (e.Format)
        {
            case AdFormat.Rewarded: P.revenueRewarded += e.RevenueUsd; P.impRewarded++; break;
            case AdFormat.Interstitial: P.revenueInterstitial += e.RevenueUsd; P.impInterstitial++; break;
            default: P.revenueBanner += e.RevenueUsd; P.impBanner++; break;
        }
        _dirty = true;
    }

    public static float SecondsSinceDecline(string placement)
    {
        return _declinedAt.TryGetValue(placement, out float t) ? SessionSec - t : float.MaxValue;
    }

    public static int RunCount(string placement)
    {
        return _runCounts.TryGetValue(placement, out int n) ? n : 0;
    }

    // ------------------------------------------------------------------ turetilmis sinyaller
    public static float AvgRecentSessionSec
    {
        get
        {
            float[] a = P.recentSessionSec;
            if (a == null || a.Length == 0) return -1f;
            float s = 0f;
            for (int i = 0; i < a.Length; i++) s += a[i];
            return s / a.Length;
        }
    }

    public static float RecentWinRate
    {
        get
        {
            int[] a = P.recentResults;
            if (a == null || a.Length == 0) return -1f;
            int w = 0;
            for (int i = 0; i < a.Length; i++) w += a[i];
            return (float)w / a.Length;
        }
    }

    public static int ActiveDaysInLast(int days)
    {
        int today = Today, n = 0;
        int[] a = P.activeDays;
        for (int i = 0; i < a.Length; i++) if (today - a[i] < days) n++;
        return n;
    }

    public static float RewardedAcceptRate => P.rewardedOffers > 0 ? (float)P.rewardedAccepts / P.rewardedOffers : -1f;

    /// <summary>Gercek (ILRD) reklam geliri / aktif gun. Veri yoksa -1.</summary>
    public static double ObservedArpdau => P.totalActiveDays > 0 && P.RevenueTotal > 0 ? P.RevenueTotal / P.totalActiveDays : -1;

    // ------------------------------------------------------------------ yardimcilar
    private static void RollDay()
    {
        int t = Today;
        if (P.dayStamp == t) return;
        P.dayStamp = t;
        P.interstitialsToday = 0;
        P.rewardedToday = 0;
        P.doubleCoinsToday = 0;
        P.freeCoinsToday = 0;
        MarkActiveDay();
    }

    private static void MarkActiveDay()
    {
        int t = Today;
        int[] a = P.activeDays;
        if (a.Length > 0 && a[a.Length - 1] == t) return;
        P.activeDays = PushInt(a, t, 30);
        P.totalActiveDays++;
    }

    private static int[] PushInt(int[] a, int v, int max)
    {
        List<int> l = new List<int>(a ?? new int[0]);
        l.Add(v);
        while (l.Count > max) l.RemoveAt(0);
        return l.ToArray();
    }

    private static float[] PushFloat(float[] a, float v, int max)
    {
        List<float> l = new List<float>(a ?? new float[0]);
        l.Add(v);
        while (l.Count > max) l.RemoveAt(0);
        return l.ToArray();
    }

    public static void Save()
    {
        if (P == null) return;
        PlayerPrefs.SetString(ProfileKey, JsonUtility.ToJson(P));
        PlayerPrefs.Save();
        _dirty = false;
    }
}
