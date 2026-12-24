using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bolum turleri:
///  * ZOR: her 10'luk blokta en uzun cozumlu iki bolum (bilgisayar cozumunun hamle sayisina gore).
///    Oyun basinda ve ust barda farkli renkle gosterilir (haritada isaret yok); ilk gecis odulu katlanir.
///  * AMBULANS GOREVI: her blokta bir bolumde oyuncunun araci ambulanstir (siren, isiklar); ek altin (Economy).
/// 11. bolumden itibaren (ilk 10 bolum ogrenme).
/// </summary>
public static class LevelTier
{
    public enum Kind { Normal, Hard, SuperHard }

    public const int FirstTierLevel = 11;

    private static Dictionary<int, Kind> _tiers;
    private static HashSet<int> _rescue;

    private static void Build()
    {
        _tiers = new Dictionary<int, Kind>();
        _rescue = new HashSet<int>();
        for (int b = 2; b <= 15; b++)
        {
            int a = b * 10 - 9, z = b * 10;
            List<int> lv = new List<int>();
            for (int l = a; l <= z; l++) lv.Add(l);
            // uzun cozum once; esitlikte blok sonu (boss) once, sonra buyuk numara
            lv.Sort((x, y) =>
            {
                int c = Len(y).CompareTo(Len(x));
                if (c != 0) return c;
                if (x == z) return -1;
                if (y == z) return 1;
                return y.CompareTo(x);
            });
            if (Len(lv[0]) <= 0) continue;
            _tiers[lv[0]] = Kind.Hard;   // tek tur: ZOR (cok zor kaldirildi)
            _tiers[lv[1]] = Kind.Hard;
            // ambulans: blogun ortasinda, zor isaretli olmayan bir bolum (x7, olmazsa x6, x4)
            int[] pick = { a + 6, a + 5, a + 3, a + 7 };
            for (int i = 0; i < pick.Length; i++)
                if (!_tiers.ContainsKey(pick[i])) { _rescue.Add(pick[i]); break; }
        }
    }

    private static int Len(int level)
    {
        PuzzleHints.Plan p = PuzzleHints.For(level);
        return p != null ? p.Steps.Length : 0;
    }

    public static Kind For(int level)
    {
        if (_tiers == null) Build();
        return _tiers.TryGetValue(level, out Kind k) ? k : Kind.Normal;
    }

    public static bool IsRescue(int level)
    {
        if (_rescue == null) Build();
        return _rescue.Contains(level);
    }

    public static float RewardMultiplier(int level)
    {
        Kind k = For(level);
        return k == Kind.SuperHard ? 2f : k == Kind.Hard ? Economy.C.winHardMultiplier : 1f;
    }

    public static string Label(Kind k) => k == Kind.SuperHard ? "SUPER HARD" : k == Kind.Hard ? "HARD LEVEL" : "";

    public static Color TierColor(Kind k) => k == Kind.SuperHard ? new Color32(214, 46, 80, 255) : new Color32(255, 140, 30, 255);

    public static readonly Color RescueColor = new Color32(40, 170, 230, 255);
}
