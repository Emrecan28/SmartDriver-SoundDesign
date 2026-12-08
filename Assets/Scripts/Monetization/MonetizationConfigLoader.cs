using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Ayarlari yukler: kod varsayilanlari -> Resources JSON -> cihazda saklanan son uzak ayar.
/// Ardindan arka planda uzak JSON'u indirir; gecerliyse saklar ve hemen uygular.
/// Internet yoksa / adres bos ise oyun bundled ayarlarla normal calisir.
/// </summary>
public static class MonetizationConfigLoader
{
    private const string DefaultResource = "Monetization/monetization_default";
    private const string IdsResource = "Monetization/ad_ids";
    private const string CacheKey = "mon_remote_cfg_v1";

    public static string LastRemoteStatus { get; private set; } = "not fetched";

    public static MonetizationConfig LoadLocal()
    {
        MonetizationConfig cfg = new MonetizationConfig();

        TextAsset def = Resources.Load<TextAsset>(DefaultResource);
        if (def != null) TryOverwrite(cfg, def.text, "bundled");

        string cached = PlayerPrefs.GetString(CacheKey, "");
        if (!string.IsNullOrEmpty(cached)) TryOverwrite(cfg, cached, "cached remote");

        TextAsset ids = Resources.Load<TextAsset>(IdsResource);
        if (ids != null)
        {
            try { JsonUtility.FromJsonOverwrite(ids.text, cfg.ids); }
            catch (Exception e) { Debug.LogWarning("[Ads] ad_ids.json okunamadi: " + e.Message); }
        }

        cfg.Sanitize();
        return cfg;
    }

    /// <summary>Uzak ayari indirir. Basariliysa cfg uzerine yazar, saklar ve done(true) cagirir.</summary>
    public static IEnumerator FetchRemote(MonetizationConfig cfg, Action<bool> done)
    {
        if (cfg == null || string.IsNullOrEmpty(cfg.remoteConfigUrl))
        {
            LastRemoteStatus = "no url";
            done?.Invoke(false);
            yield break;
        }

        using (UnityWebRequest req = UnityWebRequest.Get(cfg.remoteConfigUrl))
        {
            req.timeout = Mathf.CeilToInt(cfg.remoteTimeoutSeconds);
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                LastRemoteStatus = "error: " + req.error;
                done?.Invoke(false);
                yield break;
            }

            string json = req.downloadHandler != null ? req.downloadHandler.text : null;
            // once bos bir kopyada dene: bozuk JSON mevcut ayari bozmasin
            MonetizationConfig probe = new MonetizationConfig();
            if (string.IsNullOrEmpty(json) || !TryOverwrite(probe, json, "remote probe"))
            {
                LastRemoteStatus = "invalid json";
                done?.Invoke(false);
                yield break;
            }

            TryOverwrite(cfg, json, "remote");
            cfg.Sanitize();
            PlayerPrefs.SetString(CacheKey, json);
            PlayerPrefs.Save();
            LastRemoteStatus = "ok v" + cfg.version;
            done?.Invoke(true);
        }
    }

    private static bool TryOverwrite(MonetizationConfig cfg, string json, string source)
    {
        try
        {
            string url = cfg.remoteConfigUrl;
            JsonUtility.FromJsonOverwrite(json, cfg);
            // uzak dosya kendi adresini bosaltip sistemi kilitleyemesin
            if (string.IsNullOrEmpty(cfg.remoteConfigUrl)) cfg.remoteConfigUrl = url;
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Ads] Ayar (" + source + ") okunamadi: " + e.Message);
            return false;
        }
    }
}
