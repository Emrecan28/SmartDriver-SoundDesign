using UnityEngine;

/// <summary>
/// Bolum NASIL kazanildi? En nadir / en buyuk basari secilir; kutlama sozu ve buyuklugu ona gore olur.
/// Kayitlar guncellenmeden once (bitis cizgisinde) hesaplanir, kazanma paneli ayni sonucu kullanir.
/// </summary>
public struct WinFeat
{
    /// <summary>1 sade ... 4 en buyuk kutlama.</summary>
    public int Tier;
    public string Title, Why;

    public static WinFeat Last;

    private static WinFeat Make(int tier, string title, string why) => new WinFeat { Tier = tier, Title = title, Why = why };

    public static WinFeat Judge(int level, int stars, float secondsLeft, float elapsed)
    {
        Last = Pick(level, stars, secondsLeft, elapsed);
        MonAnalytics.Log("win_feat", "level", level, "feat", Last.Title);
        return Last;
    }

    private static WinFeat Pick(int level, int stars, float secondsLeft, float elapsed)
    {
        bool first = !LevelProgression.IsCompleted(level);
        LevelTier.Kind kind = LevelTier.For(level);
        int fails = AdaptiveDifficulty.LevelFails(AdaptiveDifficulty.Puzzle, level);
        int streak = LevelProgression.GetWinStreak() + 1;
        float best = LevelProgression.GetBestTime(level);
        bool clean = PuzzleRun.Crashes == 0;
        bool alone = PuzzleRun.Hints == 0 && PuzzleRun.Tows == 0 && PuzzleRun.ExtraMoves == 0 && PuzzleRun.ExtraTime == 0;

        if (first && level % 50 == 0) return Make(4, "LEVEL " + level + "!", "ONLY THE BEST GET THIS FAR");
        if (fails >= 3) return Make(4, "YOU DID IT!", "YOU NEVER GAVE UP");
        if (first && kind == LevelTier.Kind.SuperHard) return Make(4, "CHAMPION!", "YOU BEAT A SUPER HARD LEVEL");
        if (GameStats.HasMoveLimit && GameStats.MovesLeft == 0) return Make(3, "WHAT A FINISH!", "WITH YOUR VERY LAST MOVE");
        if (secondsLeft > 0f && secondsLeft <= 10f) return Make(3, "JUST IN TIME!", Mathf.Max(1, Mathf.CeilToInt(secondsLeft)) + " SECONDS LEFT");
        if (first && kind == LevelTier.Kind.Hard) return Make(3, "MASTERFUL!", "YOU BEAT A HARD LEVEL");
        if (first && LevelTier.IsRescue(level)) return Make(3, "HERO!", "THE AMBULANCE MADE IT");
        if (!first && best > 0f && elapsed > 0f && elapsed < best - 0.01f) return Make(3, "NEW RECORD!", "YOUR FASTEST RUN EVER");
        if (streak >= 5 && streak % 5 == 0) return Make(3, "ON FIRE!", streak + " WINS IN A ROW");
        if (stars >= 3 && clean && alone && level > 10) return level % 2 == 0
            ? Make(2, "GENIUS!", "NO HINTS, NO CRASHES") : Make(2, "FLAWLESS!", "NOT A SINGLE SCRATCH");
        if (stars >= 3) return Make(2, "PERFECT!", "LIGHTNING FAST");
        if (clean) return Make(1, stars == 2 ? "GREAT JOB!" : "WELL DONE!", "NOT A SINGLE SCRATCH");
        return Make(1, stars == 2 ? "GREAT JOB!" : "LEVEL CLEARED!", null);
    }
}
