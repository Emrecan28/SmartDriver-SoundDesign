using UnityEngine;

/// <summary>
/// Oyun ici para (coin). PlayerPrefs'te saklanir.
/// Ne kadar kazanilip harcanacagi Economy / MonetizationConfig.Economy.cs'te; burasi yalnizca kasa.
/// Kazanma: level bitirme, gunluk odul, diger modlar, reklam, paketler. Harcama: arac, guclendirici, devam, can, ipucu.
/// </summary>
public static class Wallet
{
    private const string Key = "wallet_coins";

    /// <summary>Bakiye degisince (yeni bakiye ile) cagrilir; arayuzdeki coin sayaclari dinler.</summary>
    public static event System.Action<int> Changed;

    /// <summary>Bakiye. Ilk kurulumda (hic kayit yokken) baslangic hediyesi vardir.</summary>
    public static int Coins => Mathf.Max(0, PlayerPrefs.HasKey(Key) ? PlayerPrefs.GetInt(Key, 0) : Economy.C.startCoins);

    /// <param name="source">Analitik icin: nereden kazanildi.</param>
    public static void Add(int amount, string source = "other")
    {
        if (amount <= 0) return;
        Set(Coins + amount);
        MonAnalytics.Log("coin_earn", "source", source, "amount", amount, "balance", Coins);
    }

    public static bool CanAfford(int amount) => amount <= Coins;

    /// <summary>Yeterli coin varsa duser ve true doner.</summary>
    /// <param name="sink">Analitik icin: neye harcandi.</param>
    public static bool TrySpend(int amount, string sink = "other")
    {
        if (amount < 0) return false;
        if (amount > Coins) return false;
        Set(Coins - amount);
        MonAnalytics.Log("coin_spend", "sink", sink, "amount", amount, "balance", Coins);
        return true;
    }

    private static void Set(int value)
    {
        PlayerPrefs.SetInt(Key, Mathf.Max(0, value));
        PlayerPrefs.Save();
        Changed?.Invoke(Coins);
    }
}
