using UnityEngine;

/// <summary>
/// Oyuncuya gore zorluk, adil surum.
/// Ayni bolumde takilan oyuncu bir sonraki denemede biraz daha fazla hamle / sure / tolerans alir;
/// rahat gecen oyuncuda bolum hafifce sikilasir (sadece fazladan verilen pay kisilir, bolum imkansiz olmaz).
/// Sadece oyuncunun kendi sonuclari kullanilir: cihaz, ulke, harcama ya da reklam gelirine gore zorluk YOK.
/// Kayitlar PlayerPrefs'te: mod basina son 10 sonuc + bolum basina ust uste kayip.
/// </summary>
public static class AdaptiveDifficulty
{
    public const string Puzzle = "puzzle";
    public const string Flight = "flight";
    public const string Sea = "sea";

    private const int Window = 10;
    private const string HistKey = "dd_hist_";   // + mod      -> "10110" (1 = kazandi, en yenisi sonda)
    private const string FailKey = "dd_fail_";   // + mod_bolum -> o bolumde ust uste kayip
    private const string OffKey = "dd_off";

    /// <summary>Ayarlardan kapatilabilir (kapaliyken her bolum tasarlandigi gibi oynanir).</summary>
    public static bool Enabled
    {
        get => PlayerPrefs.GetInt(OffKey, 0) == 0;
        set { PlayerPrefs.SetInt(OffKey, value ? 0 : 1); PlayerPrefs.Save(); }
    }

    /// <summary>Bolum sonucu. Kazaninca o bolumun kayip sayaci sifirlanir.</summary>
    public static void Record(string mode, int level, bool win)
    {
        string h = PlayerPrefs.GetString(HistKey + mode, "") + (win ? "1" : "0");
        if (h.Length > Window) h = h.Substring(h.Length - Window);
        PlayerPrefs.SetString(HistKey + mode, h);
        string fk = FailKey + mode + "_" + level;
        if (win) PlayerPrefs.DeleteKey(fk);
        else PlayerPrefs.SetInt(fk, PlayerPrefs.GetInt(fk, 0) + 1);
        PlayerPrefs.Save();
    }

    public static int LevelFails(string mode, int level) => PlayerPrefs.GetInt(FailKey + mode + "_" + level, 0);

    /// <summary>Son sonuclarda kazanma orani (0..1); n = kac sonuc var.</summary>
    public static float WinRate(string mode, out int n)
    {
        string h = PlayerPrefs.GetString(HistKey + mode, "");
        n = h.Length;
        if (n == 0) return 0.5f;
        int w = 0;
        for (int i = 0; i < n; i++) if (h[i] == '1') w++;
        return w / (float)n;
    }

    /// <summary>
    /// Yardim miktari 0..1. Asil sinyal bu bolumdeki ust uste kayiplar (1 kayip 0.3, 2 kayip 0.6, 3+ 0.9..1);
    /// genel gidisat kotuyse (son sonuclarin yarisindan azi kazanc) biraz daha eklenir.
    /// </summary>
    public static float Help(string mode, int level)
    {
        if (!Enabled) return 0f;
        float f = Mathf.Min(1f, LevelFails(mode, level) * 0.3f);
        float wr = WinRate(mode, out int n);
        float trend = n >= 4 && wr < 0.5f ? (0.5f - wr) : 0f;
        return Mathf.Clamp01(f + trend * 0.6f);
    }

    /// <summary>Usta oyuncu (son 6+ sonucun %85'i kazanc, bu bolumde kaybi yok): 0..1 hafif sikilastirma.</summary>
    public static float Challenge(string mode, int level)
    {
        if (!Enabled || LevelFails(mode, level) > 0) return 0f;
        float wr = WinRate(mode, out int n);
        if (n < 6 || wr < 0.85f) return 0f;
        return Mathf.Clamp01((wr - 0.85f) / 0.15f);
    }

    /// <summary>Carpan: yardimda 1..1+maxBonus, ustalikta 1-maxCut..1, aksi halde 1.</summary>
    public static float Scale(string mode, int level, float maxBonus, float maxCut)
    {
        float h = Help(mode, level);
        if (h > 0f) return 1f + h * maxBonus;
        return 1f - Challenge(mode, level) * maxCut;
    }

    /// <summary>Degeri carpar ve step'in katina YUKARI yuvarlar (hamle 5'er, sure 5 sn); kesinti hic bir zaman fazla olmaz.</summary>
    public static int ScaleRounded(int baseValue, string mode, int level, float maxBonus, float maxCut, int step)
    {
        if (baseValue <= 0 || baseValue == int.MaxValue) return baseValue;
        float v = baseValue * Scale(mode, level, maxBonus, maxCut);
        step = Mathf.Max(1, step);
        return Mathf.Max(step, Mathf.CeilToInt(v / step - 0.01f) * step);
    }

    /// <summary>Test / gelistirici paneli icin kisa ozet.</summary>
    public static string Report(string mode, int level)
    {
        float wr = WinRate(mode, out int n);
        return mode + " L" + level + "  fails " + LevelFails(mode, level) + "  win " + Mathf.RoundToInt(wr * 100f) + "% (" + n + ")" +
               "  help " + Help(mode, level).ToString("0.00") + "  challenge " + Challenge(mode, level).ToString("0.00");
    }
}
