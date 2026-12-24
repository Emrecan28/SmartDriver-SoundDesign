using UnityEngine;

/// <summary>
/// Bulmaca bolumu basina oyuncu verisi (bolum zorlugunu sonradan ayarlamak icin). Bolum bitince / yarida
/// birakilinca analitik olayina eklenir: kacinci deneme, hamle (en iyi cozume gore), sure, ampul, guclendiriciler,
/// carpma. Kisisel veri yok.
/// </summary>
public static class PuzzleRun
{
    public const string Mode = "puzzle";

    public static int Level { get; private set; } = -1;
    public static int Attempt { get; private set; }
    public static int Moves, Crashes, Hints, Tows, ExtraMoves, ExtraTime;

    private static float _start;
    private static bool _open;
    private static int _limit;

    private static string AttemptKey(int level) => "pz_attempt_" + level;

    public static void Begin(int level)
    {
        if (_open) Quit();
        Level = level;
        Moves = Crashes = Hints = Tows = ExtraMoves = ExtraTime = 0;
        _start = Time.realtimeSinceStartup;
        _open = true;
        _limit = GameStats.HasMoveLimit ? GameStats.MoveLimit : 0;
        Attempt = PlayerPrefs.GetInt(AttemptKey(level), 0) + 1;
        PlayerPrefs.SetInt(AttemptKey(level), Attempt);
    }

    public static void End(bool won)
    {
        if (!_open) return;
        _open = false;
        if (won) PlayerPrefs.DeleteKey(AttemptKey(Level));
    }

    /// <summary>Bolum bitmeden cikildi / yeniden baslandi.</summary>
    private static void Quit()
    {
        _open = false;
        MonAnalytics.Log("level_quit", Join(new object[] { "mode", Mode, "level", Level }, Fields()));
    }

    /// <summary>Uygulama kapanirken acik bolum varsa "yarida birakti" olarak kaydedilir.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        Application.quitting += () => { if (_open) Quit(); };
    }

    public static object[] Fields()
    {
        int optimal = 0;
        PuzzleHints.Plan plan = PuzzleHints.For(Level);
        if (plan != null) optimal = plan.Steps.Length;
        return new object[]
        {
            "attempt", Attempt, "moves", Moves, "optimalMoves", optimal, "moveLimit", _limit,
            "timeSec", Mathf.RoundToInt(Time.realtimeSinceStartup - _start), "hints", Hints, "tows", Tows,
            "extraMoves", ExtraMoves, "extraTime", ExtraTime, "crashes", Crashes
        };
    }

    /// <summary>Bulmaca olaylarina bolum verisini ekler (diger modlarda aynen doner).</summary>
    public static object[] With(string mode, params object[] kv)
    {
        if (mode != Mode || !_open) return kv;
        return Join(kv, Fields());
    }

    private static object[] Join(object[] a, object[] b)
    {
        object[] r = new object[a.Length + b.Length];
        a.CopyTo(r, 0);
        b.CopyTo(r, a.Length);
        return r;
    }
}
