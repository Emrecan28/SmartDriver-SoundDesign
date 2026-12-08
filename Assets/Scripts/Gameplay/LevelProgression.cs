using UnityEngine;

public static class LevelProgression
{
    private const string CurrentLevelKey = "current_level";
    private const string MaxUnlockedLevelKey = "max_unlocked_level";
    private const string CompletedPrefix = "completed_level_";
    private const string StarsPrefix = "stars_level_";

    public static int GetCurrentLevel()
    {
        return Mathf.Max(1, PlayerPrefs.GetInt(CurrentLevelKey, 1));
    }

    public static void SetCurrentLevel(int level)
    {
        int v = Mathf.Max(1, level);
        PlayerPrefs.SetInt(CurrentLevelKey, v);
        PlayerPrefs.Save();
    }

    public static int GetMaxUnlockedLevel()
    {
        return Mathf.Max(1, PlayerPrefs.GetInt(MaxUnlockedLevelKey, 1));
    }

    public static void UnlockLevel(int level)
    {
        int v = Mathf.Max(1, level);
        if (GetMaxUnlockedLevel() < v)
        {
            PlayerPrefs.SetInt(MaxUnlockedLevelKey, v);
            PlayerPrefs.Save();
        }
    }

    public static void MarkCompleted(int level)
    {
        int v = Mathf.Max(1, level);
        PlayerPrefs.SetInt(CompletedPrefix + v, 1);
        PlayerPrefs.Save();
    }

    public static bool IsCompleted(int level)
    {
        int v = Mathf.Max(1, level);
        return PlayerPrefs.GetInt(CompletedPrefix + v, 0) == 1;
    }

    public static int GetStars(int level)
    {
        int v = Mathf.Max(1, level);
        return Mathf.Clamp(PlayerPrefs.GetInt(StarsPrefix + v, 0), 0, 3);
    }

    public static int GetCompletedCount(int totalLevels)
    {
        int n = 0;
        for (int i = 1; i <= totalLevels; i++) if (IsCompleted(i)) n++;
        return n;
    }

    public static int GetTotalStars(int totalLevels)
    {
        int n = 0;
        for (int i = 1; i <= totalLevels; i++) n += GetStars(i);
        return n;
    }

    /// <summary>Tum level ilerlemesini (acilan leveller, tamamlananlar, yildizlar) siler. Ayarlara dokunmaz.</summary>
    public static void ResetAll(int totalLevels)
    {
        int limit = Mathf.Max(totalLevels, GetMaxUnlockedLevel()) + 5;
        for (int i = 1; i <= limit; i++)
        {
            PlayerPrefs.DeleteKey(CompletedPrefix + i);
            PlayerPrefs.DeleteKey(StarsPrefix + i);
            PlayerPrefs.DeleteKey(BestTimePrefix + i);
        }
        PlayerPrefs.DeleteKey(WinStreakKey);
        PlayerPrefs.DeleteKey(BestStreakKey);
        PlayerPrefs.DeleteKey(CurrentLevelKey);
        PlayerPrefs.DeleteKey(MaxUnlockedLevelKey);
        PlayerPrefs.Save();
    }

    private const string BestTimePrefix = "best_time_level_";
    private const string WinStreakKey = "win_streak";
    private const string BestStreakKey = "best_win_streak";

    /// <summary>Levelin en iyi bitirme suresi (saniye). Hic bitirilmediyse 0.</summary>
    public static float GetBestTime(int level)
    {
        return PlayerPrefs.GetFloat(BestTimePrefix + Mathf.Max(1, level), 0f);
    }

    /// <summary>Daha iyi bir sure ise kaydeder ve true doner (yeni rekor).</summary>
    public static bool TrySetBestTime(int level, float seconds)
    {
        float old = GetBestTime(level);
        if (old > 0f && seconds >= old - 0.01f) return false;
        PlayerPrefs.SetFloat(BestTimePrefix + Mathf.Max(1, level), seconds);
        PlayerPrefs.Save();
        return true;
    }

    public static int GetWinStreak() => PlayerPrefs.GetInt(WinStreakKey, 0);

    public static int GetBestWinStreak() => PlayerPrefs.GetInt(BestStreakKey, 0);

    /// <summary>Art arda kazanma serisini bir artirir ve yeni degeri doner.</summary>
    public static int AddWin()
    {
        int s = GetWinStreak() + 1;
        PlayerPrefs.SetInt(WinStreakKey, s);
        if (s > GetBestWinStreak()) PlayerPrefs.SetInt(BestStreakKey, s);
        PlayerPrefs.Save();
        return s;
    }

    public static void BreakStreak()
    {
        if (GetWinStreak() == 0) return;
        PlayerPrefs.SetInt(WinStreakKey, 0);
        PlayerPrefs.Save();
    }

    public static void SetStars(int level, int stars)
    {
        int v = Mathf.Max(1, level);
        int clamped = Mathf.Clamp(stars, 0, 3);
        int current = GetStars(v);
        if (clamped <= current) return;

        PlayerPrefs.SetInt(StarsPrefix + v, clamped);
        PlayerPrefs.Save();
    }
}

