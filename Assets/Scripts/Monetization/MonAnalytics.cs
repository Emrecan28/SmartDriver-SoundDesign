using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>Analitik hedefi (Firebase, Unity Analytics, GameAnalytics, kendi sunucun...). Biri yazilip MonAnalytics.AddSink ile eklenir.</summary>
public interface IAnalyticsSink
{
    void Log(string eventName, IReadOnlyDictionary<string, object> parameters);
}

/// <summary>
/// Reklam/oturum olay akisi. Olay adlari ve alanlari dokumandaki "Analitik olay semasi" ile birebir aynidir.
/// Varsayilan: gelistirme surumunde konsola yazar + son 200 olayi bellekte tutar (debug icin).
/// Kisisel veri gonderilmez; her olaya takma adli install_id, oturum no ve deney kolu eklenir.
/// </summary>
public static class MonAnalytics
{
    private static readonly List<IAnalyticsSink> _sinks = new List<IAnalyticsSink>();
    private static readonly Queue<string> _recent = new Queue<string>();
    private const int RecentMax = 200;

    /// <summary>true: gelistirme surumunde her olay konsola yazilir.</summary>
    public static bool VerboseConsole = true;

    public static void AddSink(IAnalyticsSink sink)
    {
        if (sink != null && !_sinks.Contains(sink)) _sinks.Add(sink);
    }

    public static void RemoveSink(IAnalyticsSink sink) { _sinks.Remove(sink); }

    public static IEnumerable<string> Recent => _recent;

    /// <summary>Log("ad_shown", "placement", "level_end", "format", "interstitial") - anahtar/deger ciftleri.</summary>
    public static void Log(string eventName, params object[] kv)
    {
        Dictionary<string, object> p = new Dictionary<string, object>();
        if (kv != null)
            for (int i = 0; i + 1 < kv.Length; i += 2)
                if (kv[i] != null) p[kv[i].ToString()] = kv[i + 1];

        MonProfile prof = PlayerSessionAnalytics.P;
        if (prof != null)
        {
            p["install_id"] = prof.installId;
            p["session"] = prof.sessions;
        }
        string arm = MonetizationExperimentManager.ArmSummary;
        if (!string.IsNullOrEmpty(arm)) p["exp"] = arm;

        StringBuilder sb = new StringBuilder(eventName);
        foreach (KeyValuePair<string, object> e in p)
        {
            if (e.Key == "install_id") continue;
            sb.Append(' ').Append(e.Key).Append('=').Append(e.Value);
        }
        string line = sb.ToString();
        _recent.Enqueue(line);
        while (_recent.Count > RecentMax) _recent.Dequeue();
        if (VerboseConsole && Debug.isDebugBuild) Debug.Log("[Ads] " + line);

        // analitik servisine (cihaz disina) sadece oyuncu izin verdiyse gonderilir
        if (_sinks.Count == 0 || !ConsentManager.State.analytics) return;
        for (int i = 0; i < _sinks.Count; i++)
        {
            try { _sinks[i].Log(eventName, p); }
            catch (System.Exception ex) { Debug.LogWarning("[Ads] analytics sink hata: " + ex.Message); }
        }
    }
}
