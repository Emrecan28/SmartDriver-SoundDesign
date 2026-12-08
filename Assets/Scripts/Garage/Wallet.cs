using UnityEngine;

/// <summary>
/// Oyun ici para (coin). PlayerPrefs'te saklanir.
/// Kazanma: level bitirme (WinPanelController), Driver modunda toplanan coinler.
/// Harcama: garajda arac satin alma.
/// </summary>
public static class Wallet
{
    private const string Key = "wallet_coins";

    /// <summary>Bakiye degisince (yeni bakiye ile) cagrilir; arayuzdeki coin sayaclari dinler.</summary>
    public static event System.Action<int> Changed;

    public static int Coins => Mathf.Max(0, PlayerPrefs.GetInt(Key, 0));

    public static void Add(int amount)
    {
        if (amount <= 0) return;
        Set(Coins + amount);
    }

    public static bool CanAfford(int amount) => amount <= Coins;

    /// <summary>Yeterli coin varsa duser ve true doner.</summary>
    public static bool TrySpend(int amount)
    {
        if (amount < 0) return false;
        if (amount > Coins) return false;
        Set(Coins - amount);
        return true;
    }

    private static void Set(int value)
    {
        PlayerPrefs.SetInt(Key, Mathf.Max(0, value));
        PlayerPrefs.Save();
        Changed?.Invoke(Coins);
    }

    /// <summary>Level bitirince verilecek coin: temel + yildiz basina + ilk bitirme bonusu.</summary>
    public static int LevelReward(int stars, bool firstClear)
    {
        int r = 10 + Mathf.Clamp(stars, 0, 3) * 5;
        if (firstClear) r += 20;
        return r;
    }
}
