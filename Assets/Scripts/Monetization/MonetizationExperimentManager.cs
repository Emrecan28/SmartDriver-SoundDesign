using System.Text;
using UnityEngine;

/// <summary>
/// A/B testleri. Oyuncu, takma adli installId + deney adinin karmasi ile deterministik olarak bir kola atanir
/// (ayni oyuncu hep ayni kolda kalir; sunucu gerekmez). Kollar ve agirliklar uzak ayardan gelir.
/// Ayni anda birden cok aktif deney varsa carpanlar birlesir; temiz olcum icin genelde TEK deney acik tutulmali.
/// </summary>
public static class MonetizationExperimentManager
{
    private static ExperimentArm _merged;
    private static string _summary = "";
    private static bool _exposureLogged;

    public static string ArmSummary => _summary;

    /// <summary>Tum aktif deneylerin kollarinin birlesimi (deney yoksa nötr kol).</summary>
    public static ExperimentArm Arm => _merged ?? (_merged = new ExperimentArm());

    public static void Assign(MonetizationConfig cfg, string installId)
    {
        ExperimentArm m = new ExperimentArm { name = "none" };
        StringBuilder sb = new StringBuilder();
        if (cfg != null && cfg.experiments != null)
        {
            for (int i = 0; i < cfg.experiments.Length; i++)
            {
                ExperimentDef d = cfg.experiments[i];
                if (d == null || !d.active || d.arms == null || d.arms.Length == 0 || string.IsNullOrEmpty(d.id)) continue;
                ExperimentArm a = Pick(d, installId);
                if (a == null) continue;
                m.intervalMultiplier *= Mathf.Clamp(a.intervalMultiplier, 0.5f, 5f);
                m.capMultiplier *= Mathf.Clamp(a.capMultiplier, 0f, 2f);
                m.extraNthBreak += Mathf.Clamp(a.extraNthBreak, 0, 5);
                m.interstitialEnabled &= a.interstitialEnabled;
                m.rewardedDoubleCoins &= a.rewardedDoubleCoins;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(d.id).Append(':').Append(a.name);
            }
        }
        _merged = m;
        _summary = sb.ToString();
        _exposureLogged = false;
    }

    /// <summary>Oyuncu deneyin etkiledigi bir karar noktasina ilk geldiginde (oturum basina bir kez) maruziyet kaydi.</summary>
    public static void LogExposure()
    {
        if (_exposureLogged || string.IsNullOrEmpty(_summary)) return;
        _exposureLogged = true;
        MonAnalytics.Log("experiment_exposure", "arms", _summary);
    }

    private static ExperimentArm Pick(ExperimentDef d, string installId)
    {
        float total = 0f;
        for (int i = 0; i < d.arms.Length; i++) if (d.arms[i] != null) total += Mathf.Max(0f, d.arms[i].weight);
        if (total <= 0f) return null;
        float r = Bucket01(installId + "|" + d.id) * total;
        float acc = 0f;
        for (int i = 0; i < d.arms.Length; i++)
        {
            ExperimentArm a = d.arms[i];
            if (a == null) continue;
            acc += Mathf.Max(0f, a.weight);
            if (r < acc) return a;
        }
        return d.arms[d.arms.Length - 1];
    }

    /// <summary>FNV-1a 32 bit -> [0,1). Platformlar arasi kararlidir (string.GetHashCode degildir).</summary>
    public static float Bucket01(string s)
    {
        unchecked
        {
            uint h = 2166136261u;
            for (int i = 0; i < s.Length; i++)
            {
                h ^= s[i];
                h *= 16777619u;
            }
            return (h % 100000u) / 100000f;
        }
    }
}
