using UnityEngine;

/// <summary>Ekonomi ayarlarina tek kapi ve gunluk sayaclar. Sayilarin hepsi MonetizationConfig.Economy.cs / JSON'da.</summary>
public static class Economy
{
    private static MonetizationConfig _local;

    /// <summary>Gecerli ayarlar (reklam sistemi henuz kurulmadiysa oyunla gelen dosya).</summary>
    public static MonetizationConfig C => AdManager.Config ?? (_local ?? (_local = MonetizationConfigLoader.LoadLocal()));

    /// <summary>Telefonun yerel tarihine gore gun numarasi.</summary>
    public static int Today => (int)(System.DateTime.Now.Date - new System.DateTime(2020, 1, 1)).TotalDays;

    // ------------------------------------------------------------------ gunluk sayaclar
    public static int DayCount(string key) => PlayerPrefs.GetInt("day_" + key + "_d", -1) == Today ? PlayerPrefs.GetInt("day_" + key, 0) : 0;

    public static void AddDay(string key, int n)
    {
        int v = DayCount(key) + n;
        PlayerPrefs.SetInt("day_" + key + "_d", Today);
        PlayerPrefs.SetInt("day_" + key, v);
        PlayerPrefs.Save();
    }

    // ------------------------------------------------------------------ altin
    /// <summary>Bulmaca odulu: ilk gecis tam, tekrar oynama kucuk; kazanilan her YENI yildiz ayrica odenir.</summary>
    public static int WinReward(int level, int stars, bool firstClear, int newStars)
    {
        MonetizationConfig c = C;
        float r = firstClear ? c.winBase + c.winFirstClear + Mathf.Clamp(stars, 0, 3) * c.winPerStar
                             : c.winReplay + Mathf.Clamp(newStars, 0, 3) * c.winPerStar;
        if (!firstClear) return Mathf.RoundToInt(r);
        return Mathf.RoundToInt(r * LevelTier.RewardMultiplier(level)) + (LevelTier.IsRescue(level) ? c.winRescueBonus : 0);
    }

    /// <summary>
    /// Tekrar tekrar oynanabilen modlarin (surus, taksi, ucus, gemi) altini: gunun ilk altinlari tam, sonrasi azaltilmis.
    /// Boylece bulmaca ve reklam degerini korur, modlar yine de oynanmaya deger. Donus: gercekten verilecek miktar.
    /// </summary>
    public static int Arcade(int raw)
    {
        if (raw <= 0) return 0;
        int full = Mathf.Clamp(C.arcadeFullPerDay - DayCount("arcade"), 0, raw);
        AddDay("arcade", raw);
        return Mathf.Max(1, full + Mathf.RoundToInt((raw - full) * C.arcadeAfterRate));
    }

    /// <summary>Sonuc panelinde durust not: gunun tam odemesi dolduysa altin azaltildi.</summary>
    public static void AddCutNote(KitPanel p, RectTransform v, int raw, int paid)
    {
        if (paid < raw) p.AddLabel(v, "TODAY'S FULL PAY IS USED UP. FULL COINS AGAIN TOMORROW!", 9f, 13f, new Color(1f, 1f, 1f, 0.75f));
    }

    /// <summary>Ayni denemede tekrarlanan alimlarin fiyati (5'in katina yuvarlanir).</summary>
    public static int Escalate(int price, float step, int used) => Mathf.CeilToInt(price * (1f + step * used) / 5f - 0.001f) * 5;
}

/// <summary>Paketlerden / reklamlardan gelen, bekleyen guclendiriciler (altindan once bunlar kullanilir).</summary>
public static class BoosterStock
{
    public enum Kind { Tow, Moves, Time, Hint }

    public static event System.Action Changed;

    /// <summary>Herkes 1 ucretsiz cekiciyle baslar (kullanmayi ogrensin).</summary>
    public static int Count(Kind k) => Mathf.Max(0, PlayerPrefs.GetInt("stock_" + k, k == Kind.Tow ? 1 : 0));

    public static void Add(Kind k, int n)
    {
        if (n <= 0) return;
        PlayerPrefs.SetInt("stock_" + k, Count(k) + n);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static bool TryUse(Kind k)
    {
        int n = Count(k);
        if (n <= 0) return false;
        PlayerPrefs.SetInt("stock_" + k, n - 1);
        PlayerPrefs.Save();
        Changed?.Invoke();
        return true;
    }
}

/// <summary>Ampul haklari: ilk bolumlerde sinirsiz, sonra gunluk ucretsiz hak + paketten / reklamdan / altinla gelenler.</summary>
public static class HintStock
{
    public static bool FreeAt(int level) => level <= Economy.C.hintsFreeUntilLevel;

    private static int DailyLeft => Mathf.Max(0, Economy.C.hintsPerDay - Economy.DayCount("hint"));

    public static int Left => DailyLeft + BoosterStock.Count(BoosterStock.Kind.Hint);

    public static bool TryUse()
    {
        if (DailyLeft > 0) { Economy.AddDay("hint", 1); return true; }
        return BoosterStock.TryUse(BoosterStock.Kind.Hint);
    }
}
