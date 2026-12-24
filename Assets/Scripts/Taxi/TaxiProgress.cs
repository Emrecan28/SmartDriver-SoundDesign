using UnityEngine;

/// <summary>Taksi modunun kalici ilerlemesi: vardiya numarasi, toplam yolcu, rutbe ve taksi gelistirmeleri.</summary>
public static class TaxiProgress
{
    public enum Upgrade { Engine, Brakes, Comfort }
    public const int MaxLevel = 5;

    private const string ShiftKey = "taxi_shift", FaresKey = "taxi_fares", BestKey = "taxi_best", OwnCarKey = "taxi_own_car", UpKey = "taxi_up_", RunsKey = "taxi_runs";
    private static readonly int[] Prices = { 120, 260, 480, 850, 1400 };
    private static readonly int[] RankAt = { 0, 10, 30, 75, 150, 300 };
    private static readonly string[] Ranks = { "NEW DRIVER", "CITY DRIVER", "PRO DRIVER", "STAR DRIVER", "MASTER DRIVER", "TAXI LEGEND" };
    private static readonly int[] RankReward = { 0, 50, 100, 150, 250, 400 };

    public static int Shift => PlayerPrefs.GetInt(ShiftKey, 1);
    public static int Fares => PlayerPrefs.GetInt(FaresKey, 0);
    public static int Best => PlayerPrefs.GetInt(BestKey, 0);
    public static int Runs { get => PlayerPrefs.GetInt(RunsKey, 0); set => PlayerPrefs.SetInt(RunsKey, value); }

    /// <summary>Taksi yerine garajdaki araba (catisina taksi tabelasi takilir) ile calis.</summary>
    public static bool OwnCar { get => PlayerPrefs.GetInt(OwnCarKey, 0) == 1; set { PlayerPrefs.SetInt(OwnCarKey, value ? 1 : 0); PlayerPrefs.Save(); } }

    /// <summary>Vardiya hedefi (kazanilacak altin) ve hedef odulu; yavasca artar, sonra sabit kalir.</summary>
    public static int Goal(int shift) => Mathf.Min(20 + shift * 4, 90);
    public static int GoalReward(int shift) => Mathf.Min(10 + shift * 2, 40);
    public static float StartSeconds(int shift) => Mathf.Max(62f, 82f - shift * 1.5f);

    public static int Level(Upgrade u) => Mathf.Clamp(PlayerPrefs.GetInt(UpKey + (int)u, 0), 0, MaxLevel);
    public static int Price(Upgrade u) => Level(u) >= MaxLevel ? 0 : Prices[Level(u)];

    public static bool Buy(Upgrade u)
    {
        int lv = Level(u);
        if (lv >= MaxLevel || !Wallet.TrySpend(Prices[lv], "taxi_upgrade")) return false;
        PlayerPrefs.SetInt(UpKey + (int)u, lv + 1);
        PlayerPrefs.Save();
        return true;
    }

    /// <summary>Odeme carpani: kendi araban klasik taksiden, gercek paralik araba daha da iyi kazandirir.</summary>
    public static float FareBonus()
    {
        if (!OwnCar) return 1f;
        CarDef c = Garage.Selected;
        return c == null ? 1f : c.PriceType == CarPriceType.Premium ? 1.5f : c.PriceType == CarPriceType.Coins ? 1.2f : 1f;
    }

    public static int RankIndex(int fares)
    {
        int r = 0;
        for (int i = 0; i < RankAt.Length; i++) if (fares >= RankAt[i]) r = i;
        return r;
    }

    public static string RankName(int i) => Ranks[Mathf.Clamp(i, 0, Ranks.Length - 1)];
    /// <summary>Sonraki rutbeye kadar gereken toplam yolcu (en ustte 0).</summary>
    public static int NextRankAt(int fares) { int r = RankIndex(fares); return r + 1 < RankAt.Length ? RankAt[r + 1] : 0; }

    /// <summary>Vardiya bitti: kaydeder. Donus: yeni rutbe odulu (yoksa 0).</summary>
    public static int Finish(int fares, int earned, bool goalReached)
    {
        int before = RankIndex(Fares);
        PlayerPrefs.SetInt(FaresKey, Fares + fares);
        if (earned > Best) PlayerPrefs.SetInt(BestKey, earned);
        if (goalReached) PlayerPrefs.SetInt(ShiftKey, Shift + 1);
        int after = RankIndex(Fares), reward = 0;
        for (int i = before + 1; i <= after; i++) reward += RankReward[i];
        PlayerPrefs.Save();
        return reward;
    }

    /// <summary>Gelistirici menusu > ilerlemeyi sifirla: vardiya ve rutbe silinir, satin alinan gelistirmeler kalir.</summary>
    public static void ResetProgress()
    {
        foreach (string k in new[] { ShiftKey, FaresKey, BestKey, RunsKey }) PlayerPrefs.DeleteKey(k);
    }
}
