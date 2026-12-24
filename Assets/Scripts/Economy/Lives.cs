using System;
using UnityEngine;

/// <summary>
/// CANLAR (bulmaca bolumleri + ucak / gemi gorevleri, ortak havuz). En fazla 5; kaybedilen her deneme bir can goturur, her 30 dakikada bir can dolar.
/// Can biterse: beklenir, reklamla +1, altinla doldurulur ya da gercek parayla sinirsiz sure alinir.
/// * Can yalnizca deneme kaybedilince ya da en az bir hamle yapilip birakilinca gider; kazanan can kaybetmez.
/// * Ilk bolumlerde (livesFromLevel'dan once) can gitmez. Surus, taksi, serbest ucus ve serbest seyir can istemez.
/// * Uygulama telefon tarafindan kapatilirsa (arama, bellek) can gitmez.
/// </summary>
public static class Lives
{
    private const string CountKey = "lives_n", AnchorKey = "lives_t", InfKey = "lives_inf";

    public static event Action Changed;

    public static int Max => Economy.C.livesMax;
    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    private static long Period => Mathf.Max(60, Mathf.RoundToInt(Economy.C.lifeMinutes * 60f));

    private static long GetLong(string key) => long.TryParse(PlayerPrefs.GetString(key, "0"), out long v) ? v : 0L;

    // ------------------------------------------------------------------ durum
    /// <summary>Dolan canlari hesaba katar. Saat geri alinirsa sayac bastan baslar (bedava can yok, ceza da yok).</summary>
    private static int Read(out long anchor)
    {
        int n = Mathf.Clamp(PlayerPrefs.GetInt(CountKey, Max), 0, Max);
        long now = Now;
        anchor = GetLong(AnchorKey);
        if (n >= Max) return n;
        if (anchor <= 0 || anchor > now) { anchor = now; Write(n, anchor); return n; }
        long gained = (now - anchor) / Period;
        if (gained <= 0) return n;
        n = (int)Math.Min(Max, n + gained);
        anchor += gained * Period;
        Write(n, anchor);
        return n;
    }

    private static void Write(int n, long anchor)
    {
        PlayerPrefs.SetInt(CountKey, Mathf.Clamp(n, 0, Max));
        PlayerPrefs.SetString(AnchorKey, anchor.ToString());
        PlayerPrefs.Save();
    }

    public static int Count => Read(out _);

    public static bool Full => Count >= Max;

    /// <summary>Sonraki cana kalan saniye (doluysa 0).</summary>
    public static int NextIn
    {
        get
        {
            int n = Read(out long a);
            return n >= Max ? 0 : (int)Math.Max(0, Period - (Now - a));
        }
    }

    /// <summary>Sinirsiz candan kalan saniye (yoksa 0).</summary>
    public static int InfiniteLeft => (int)Math.Max(0, Math.Min(int.MaxValue, GetLong(InfKey) - Now));

    public static bool Infinite => InfiniteLeft > 0;

    /// <summary>Bu bolumde kaybetmek can goturur mu?</summary>
    public static bool Costs(int level) => Economy.C.livesEnabled && level >= Economy.C.livesFromLevel && !Infinite;

    public static bool CanPlay(int level) => !Costs(level) || Count > 0;

    // ------------------------------------------------------------------ degistirme
    public static void Add(int n)
    {
        if (n <= 0) return;
        int c = Read(out long a);
        Write(Mathf.Min(Max, c + n), a);
        Changed?.Invoke();
    }

    public static void Refill() => Add(Max);

    public static int RefillPrice => Mathf.Max(1, Max - Count) * Economy.C.lifePrice;

    public static void AddInfinite(float hours)
    {
        long from = Math.Max(Now, GetLong(InfKey));
        PlayerPrefs.SetString(InfKey, (from + (long)(hours * 3600f)).ToString());
        PlayerPrefs.Save();
        Refill();
        Changed?.Invoke();
    }

    private static void Lose()
    {
        int c = Read(out long a);
        if (c <= 0) return;
        Write(c - 1, c >= Max ? Now : a);       // doluyken sayac simdi baslar
        MonAnalytics.Log("life_lost", "left", c - 1, "level", _level);
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ bolum denemesi
    /// <summary>Ucak / gemi gorevlerinin numaralari buradan baslar (bkz. SimRun).</summary>
    public const int MissionBase = 100000;

    private static bool _active, _quitting, _touched;
    private static int _level;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        _active = _quitting = false;
        Changed = null;
        Application.quitting -= OnQuit;
        Application.quitting += OnQuit;
    }

    private static void OnQuit() => _quitting = true;

    public static void BeginAttempt(int level) { _active = true; _touched = false; _level = level; }

    /// <summary>Gorev gercekten oynanmaya basladi: artik birakmak can goturur.</summary>
    public static void Touch() => _touched = true;

    public static void WinAttempt() => _active = false;

    /// <summary>Simdi cikilirsa / bastan baslanirsa can gider mi (en az bir hamle yapildi)?</summary>
    public static bool AtRisk => _active && (_level >= MissionBase ? _touched : GameStats.Moves > 0) && Costs(_level);

    /// <summary>Deneme kaybedildi: bir kez can duser. Donus: gercekten can gitti mi.</summary>
    public static bool FailAttempt()
    {
        if (!_active) return false;
        _active = false;
        if (!Costs(_level) || Count <= 0) return false;
        Lose();
        return true;
    }

    /// <summary>Bolum sahnesi kapaniyor: kazanmadan ve kaybetmeden birakildiysa (cikis, yeniden baslat) can gider.</summary>
    public static void LeaveAttempt()
    {
        if (_quitting) { _active = false; return; }
        if (AtRisk) FailAttempt();
        _active = false;
    }

    // ------------------------------------------------------------------ giris kapisi
    /// <summary>Can varsa go hemen calisir; yoksa can penceresi acilir, can gelince go calisir, vazgecilirse cancel.</summary>
    public static void Gate(int level, Action go, Action cancel = null, int sortingOrder = 1000)
    {
        if (CanPlay(level)) { go?.Invoke(); return; }
        MonAnalytics.Log("out_of_lives", "level", level);
        LivesPanel.Show(sortingOrder, go, cancel);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static void DevSet(int n) { PlayerPrefs.DeleteKey(InfKey); Write(n, Now); Changed?.Invoke(); }
#endif
}
