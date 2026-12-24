using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Reklam SDK'si yokken (veya kapaliyken) kullanilan saglayici: hicbir reklam hazir degildir.
/// Oyun tamamen oynanabilir kalir; odullu butonlar gizlenir, gecis reklamlari atlanir.
/// </summary>
public sealed class NullAdProvider : IAdProvider
{
    public string Name => "none";
    public bool IsInitialized => true;
    public event Action<AdRevenueEvent> RevenuePaid { add { } remove { } }

    public void Initialize(ConsentState consent, Action<bool> done) { done?.Invoke(true); }
    public void UpdateConsent(ConsentState consent) { }
    public bool IsReady(AdFormat format) => false;
    public void Load(AdFormat format) { }
    public void ShowRewarded(string placement, Action<AdShowResult> done) { done?.Invoke(AdShowResult.Of(AdShowOutcome.NotReady)); }
    public void ShowInterstitial(string placement, Action<AdShowResult> done) { done?.Invoke(AdShowResult.Of(AdShowOutcome.NotReady)); }
    public void ShowBanner(string placement) { }
    public void HideBanner() { }
    public void Dispose() { }
}

/// <summary>
/// Editor ve gelistirme surumu icin sahte reklam: tam ekran "TEST AD" katmani.
/// Gercek SDK davranisini taklit eder (yukleme gecikmesi, %90 doluluk, odullu reklamda erken kapatma = odul yok).
/// Urettigi gelir IsTest=true isaretlidir ve gercek gelir istatistiklerine KARISMAZ.
/// </summary>
public sealed class MockAdProvider : IAdProvider
{
    private const float FillRate = 0.9f;
    private readonly MonoBehaviour _host;
    private bool _rewardedReady, _interstitialReady;
    private bool _loadingR, _loadingI;
    private GameObject _overlay;
    private GameObject _banner;

    public MockAdProvider(MonoBehaviour host) { _host = host; }

    public string Name => "mock";
    public bool IsInitialized { get; private set; }
    public event Action<AdRevenueEvent> RevenuePaid;

    public void Initialize(ConsentState consent, Action<bool> done)
    {
        IsInitialized = true;
        done?.Invoke(true);
    }

    public void UpdateConsent(ConsentState consent)
    {
        Debug.Log("[Ads] mock: consent updated, personalized=" + (consent != null && consent.personalizedAds));
    }

    public bool IsReady(AdFormat format)
    {
        if (format == AdFormat.Rewarded) return _rewardedReady;
        if (format == AdFormat.Interstitial) return _interstitialReady;
        return true;
    }

    public void Load(AdFormat format)
    {
        if (_host == null) return;
        if (format == AdFormat.Rewarded && !_rewardedReady && !_loadingR) { _loadingR = true; _host.StartCoroutine(LoadRoutine(format)); }
        if (format == AdFormat.Interstitial && !_interstitialReady && !_loadingI) { _loadingI = true; _host.StartCoroutine(LoadRoutine(format)); }
    }

    private IEnumerator LoadRoutine(AdFormat f)
    {
        yield return new WaitForSecondsRealtime(UnityEngine.Random.Range(0.8f, 2f));
        bool ok = UnityEngine.Random.value < FillRate;
        if (f == AdFormat.Rewarded) { _loadingR = false; _rewardedReady = ok; }
        else { _loadingI = false; _interstitialReady = ok; }
        if (!ok)
        {
            // gercek SDK gibi: basarisiz yukleme sonrasi tekrar dene
            yield return new WaitForSecondsRealtime(5f);
            Load(f);
        }
    }

    public void ShowRewarded(string placement, Action<AdShowResult> done)
    {
        if (!_rewardedReady || _overlay != null) { done?.Invoke(AdShowResult.Of(AdShowOutcome.NotReady)); return; }
        _rewardedReady = false;
        _host.StartCoroutine(ShowRoutine(AdFormat.Rewarded, placement, done));
    }

    public void ShowInterstitial(string placement, Action<AdShowResult> done)
    {
        if (!_interstitialReady || _overlay != null) { done?.Invoke(AdShowResult.Of(AdShowOutcome.NotReady)); return; }
        _interstitialReady = false;
        _host.StartCoroutine(ShowRoutine(AdFormat.Interstitial, placement, done));
    }

    private IEnumerator ShowRoutine(AdFormat f, string placement, Action<AdShowResult> done)
    {
        bool rewarded = f == AdFormat.Rewarded;
        float length = rewarded ? 5f : 3f;
        bool closed = false;
        bool earned = false;

        _overlay = new GameObject("MockAd");
        UnityEngine.Object.DontDestroyOnLoad(_overlay);
        UIKit.CreateCanvas(_overlay, 32000);
        Image bg = UIKit.NewImage("Bg", _overlay.transform, null, new Color32(18, 22, 40, 255), true);
        UIKit.Stretch(bg.rectTransform);
        TMP_Text title = UIKit.NewText("Title", _overlay.transform, rewarded ? "TEST REWARDED AD" : "TEST INTERSTITIAL AD",
            22f, new Color32(255, 214, 70, 255), TextAlignmentOptions.Center, true);
        UIKit.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(320f, 40f), new Vector2(0f, 60f));
        TMP_Text info = UIKit.NewText("Info", _overlay.transform, "placement: " + placement, 13f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Place(info.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(320f, 24f), new Vector2(0f, 24f));
        TMP_Text count = UIKit.NewText("Count", _overlay.transform, "", 40f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Place(count.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(200f, 60f), new Vector2(0f, -30f));
        Button close = UIKit.PillButton(_overlay.transform, "ui_btn_red", rewarded ? "SKIP" : "CLOSE AD", new Vector2(120f, 40f), 15f,
            () => closed = true, null, false);
        UIKit.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(120f, 40f), new Vector2(-12f, -40f));
        if (!rewarded) close.gameObject.SetActive(false);

        float t = 0f;
        while (!closed)
        {
            t += Time.unscaledDeltaTime;
            float left = Mathf.Max(0f, length - t);
            count.text = left > 0f ? Mathf.CeilToInt(left).ToString() : (rewarded ? "REWARD EARNED" : "");
            if (left <= 0f)
            {
                if (rewarded && !earned)
                {
                    earned = true;
                    TMP_Text lbl = close.GetComponentInChildren<TMP_Text>();
                    if (lbl != null) lbl.text = "CLOSE AD";
                    close.GetComponent<Image>().sprite = UIKit.GetSprite("ui_btn_green");
                }
                if (!rewarded && !close.gameObject.activeSelf) close.gameObject.SetActive(true);
            }
            yield return null;
        }

        UnityEngine.Object.Destroy(_overlay);
        _overlay = null;

        RevenuePaid?.Invoke(new AdRevenueEvent
        {
            Format = f, Placement = placement, Network = "mock", Precision = "test",
            RevenueUsd = rewarded ? 0.008 : 0.005, IsTest = true
        });
        AdShowResult r = AdShowResult.Of(rewarded && !earned ? AdShowOutcome.Skipped : AdShowOutcome.Completed);
        r.Rewarded = rewarded && earned;
        r.Network = "mock";
        done?.Invoke(r);
        Load(f);
    }

    public void ShowBanner(string placement)
    {
        if (_banner != null) { _banner.SetActive(true); return; }
        _banner = new GameObject("MockBanner");
        UnityEngine.Object.DontDestroyOnLoad(_banner);
        UIKit.CreateCanvas(_banner, 31000);
        RectTransform root = (RectTransform)_banner.transform;
        Image img = UIKit.NewImage("Bar", _banner.transform, null, new Color32(30, 30, 30, 230));
        UIKit.Place(img.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(320f, 50f), new Vector2(0f, UIKit.SafeBottom(root)));
        TMP_Text t = UIKit.NewText("T", img.rectTransform, "TEST BANNER 320x50", 12f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Stretch(t.rectTransform);
    }

    public void HideBanner()
    {
        if (_banner != null) _banner.SetActive(false);
    }

    public void Dispose()
    {
        if (_overlay != null) UnityEngine.Object.Destroy(_overlay);
        if (_banner != null) UnityEngine.Object.Destroy(_banner);
    }
}
