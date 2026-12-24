using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Reklam sisteminin tek giris kapisi. Sahneye eklenmesi gerekmez: oyun acilinca kendini kurar.
///
/// Akis: ayarlar (yerel + uzak) -> deney kolu -> riza -> saglayici init -> reklam yukleme.
/// Oyun kodu sadece su cagrilari kullanir:
///   AdManager.LevelStart / LevelComplete / LevelFail      (davranis sinyalleri)
///   AdManager.CanOffer(placement)                          (odullu buton gosterilsin mi)
///   AdManager.ShowRewarded(placement, onReward, onDone)    (oyuncu butona basinca)
///   AdManager.BreakPoint(placement, afterFail, next)       (dogal gecis: karar motoru onaylarsa gecis reklami, sonra next)
/// Reklam servisi yoksa / hata verirse oyun aynen devam eder (next her durumda cagrilir, odul sadece izlenince verilir).
/// </summary>
[DisallowMultipleComponent]
public sealed class AdManager : MonoBehaviour
{
    public static AdManager Instance { get; private set; }
    public static MonetizationConfig Config { get; private set; }
    public static IAdProvider Provider { get; private set; }

    /// <summary>
    /// Gercek SDK adaptoru (or. LevelPlayAdProvider) kendini buraya kaydeder:
    ///   [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Reg() => AdManager.ProviderFactory = h => new LevelPlayAdProvider(h);
    /// Kayit yoksa Editor/dev build'de test reklami, yayin surumunde "reklam yok" saglayicisi kullanilir.
    /// </summary>
    public static Func<MonoBehaviour, IAdProvider> ProviderFactory;

    public static bool IsShowing => Instance != null && Instance._showing;

    private const float WatchdogSec = 150f;
    private bool _showing;
    private float _savedTimeScale = 1f;
    private bool _savedAudioPause;
    private DateTime _backgroundAt;
    private bool _inBackground;
    private bool _bannerVisible;
    private PlayContext _lastContext = (PlayContext)(-1);
    private bool _startupDone;

    // ------------------------------------------------------------------ kurulum
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("AdManager");
        DontDestroyOnLoad(go);
        go.AddComponent<AdManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        PlayerSessionAnalytics.Init();
        Config = MonetizationConfigLoader.LoadLocal();
        MonetizationExperimentManager.Assign(Config, PlayerSessionAnalytics.P.installId);
        PlayerSegmenter.NextGoalPrice = CheapestLockedPrice;
        Provider = new NullAdProvider();   // init bitene kadar guvenli varsayilan
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);   // ilk sahne icin baglam
        StartCoroutine(Startup());
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance != this) return;
        if (Provider != null) Provider.Dispose();
    }

    private IEnumerator Startup()
    {
        // 1) uzak ayar (zaman asimli; basarisizsa yerel ayarla devam)
        bool fetched = false;
        yield return MonetizationConfigLoader.FetchRemote(Config, ok => fetched = ok);
        if (fetched) MonetizationExperimentManager.Assign(Config, PlayerSessionAnalytics.P.installId);
        MonAnalytics.Log("config_loaded", "version", Config.version, "remote", MonetizationConfigLoader.LastRemoteStatus,
            "arms", MonetizationExperimentManager.ArmSummary);

        if (!Config.adsEnabled) { MonAnalytics.Log("ads_disabled"); _startupDone = true; yield break; }

        // 2) yas kapisi + riza (SDK init'inden ONCE; oyun icinde degil, menude sorulur)
        ConsentState cs = ConsentManager.State;
        if (Config.childDirected)
        {
            if (!cs.answered || !cs.childDirected) ConsentManager.Set(false, true);
        }
        else
        {
            if (!cs.ageAsked && Config.askAgeOnFirstLaunch)
            {
                while (PlayerSessionAnalytics.Context != PlayContext.Menu) yield return null;
                yield return new WaitForSecondsRealtime(1.0f);
                bool aged = false;
                ConsentManager.ShowAgeGate(() => aged = true);
                while (!aged) yield return null;
            }
            if (ConsentManager.IsMinor)
            {
                // 16 alti: riza sorulmaz, kisisellestirme kapali; 13 alti COPPA cocuk
                if (!cs.answered) ConsentManager.Set(false, ConsentManager.IsChild);
            }
            else if (!cs.answered && Config.askConsentOnFirstLaunch && (!Application.isEditor || Config.editorShowConsent))
            {
                while (PlayerSessionAnalytics.Context != PlayContext.Menu) yield return null;
                yield return new WaitForSecondsRealtime(0.4f);
                bool done = false;
                ConsentManager.ShowDialog(() => done = true);
                while (!done) yield return null;
            }
        }

        // 2b) iOS ATT sistem penceresi: sadece oyuncu kendi penceremizde izin verdiyse sorulur
        if (AttPermission.Applies && !ConsentManager.IsMinor && ConsentManager.State.personalizedAds)
            yield return AttPermission.Request();

        // 3) saglayici (etkin riza = oyuncu izni VE iOS'ta ATT izni)
        IAdProvider p = CreateProvider();
        bool initDone = false, initOk = false;
        p.Initialize(ConsentManager.Effective(), ok => { initDone = true; initOk = ok; });
        float waited = 0f;
        while (!initDone && waited < 30f) { waited += Time.unscaledDeltaTime; yield return null; }
        MonAnalytics.Log("ads_init", "provider", p.Name, "ok", initOk, "timeout", !initDone);
        if (!initOk)
        {
            p.Dispose();
            _startupDone = true;
            yield break;   // NullAdProvider ile devam: oyun etkilenmez
        }

        Provider = p;
        Provider.RevenuePaid += OnRevenue;
        if (Config.rewardedEnabled) Provider.Load(AdFormat.Rewarded);
        if (Config.interstitialEnabled) Provider.Load(AdFormat.Interstitial);
        RefreshBanner(true);
        _startupDone = true;
    }

    /// <summary>Oyuncu izin ekranini (or. Ayarlar > PRIVACY) yeniden cevapladi: gerekirse ATT sor, SDK'ya uygula.</summary>
    public static void OnConsentChanged()
    {
        if (Instance == null || !Instance._startupDone) return;   // ilk acilista akisi Startup yonetir
        Instance.StartCoroutine(Instance.ReapplyConsent());
    }

    private IEnumerator ReapplyConsent()
    {
        if (AttPermission.Applies && !ConsentManager.IsMinor && ConsentManager.State.personalizedAds)
            yield return AttPermission.Request();
        if (Provider != null && Provider.IsInitialized) Provider.UpdateConsent(ConsentManager.Effective());
    }

    private IAdProvider CreateProvider()
    {
        if (ProviderFactory != null && Config.ids.HasAppKey)
        {
            try { return ProviderFactory(this); }
            catch (Exception e) { Debug.LogWarning("[Ads] saglayici olusturulamadi: " + e.Message); }
        }
        if (Application.isEditor || (Debug.isDebugBuild && Config.useMockAdsInDevelopmentBuild)) return new MockAdProvider(this);
        return new NullAdProvider();
    }

    private void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        // kariyer/surus modlari kendi LevelStart'larini cagirir; sahne yuklenince varsayilan menu
        bool gameplay = FindFirstObjectByType<TopDownStepMove2D>() != null;
        if (gameplay && PlayerSessionAnalytics.P != null) PlayerSessionAnalytics.LevelStart("puzzle", LevelProgression.GetCurrentLevel());
        else PlayerSessionAnalytics.SetContext(gameplay ? PlayContext.Gameplay : PlayContext.Menu);
    }

    // ------------------------------------------------------------------ yasam dongusu
    private void Update()
    {
        PlayerSessionAnalytics.Tick(Time.unscaledDeltaTime);
        if (PlayerSessionAnalytics.Context != _lastContext)
        {
            _lastContext = PlayerSessionAnalytics.Context;
            RefreshBanner(false);
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (_showing) return;   // reklam ekrani uygulamayi duraklatir: bu oyuncu cikisi DEGILDIR
        if (paused)
        {
            if (_inBackground) return;
            _inBackground = true;
            _backgroundAt = DateTime.UtcNow;
            PlayerSessionAnalytics.OnBackground();
        }
        else if (_inBackground)
        {
            _inBackground = false;
            PlayerSessionAnalytics.OnForeground((DateTime.UtcNow - _backgroundAt).TotalSeconds);
        }
    }

    private void OnApplicationQuit()
    {
        if (!_showing) PlayerSessionAnalytics.OnBackground();
        PlayerSessionAnalytics.EndSession();
    }

    // ------------------------------------------------------------------ oyun sinyalleri
    public static void LevelStart(string mode, int level) { if (Ready()) PlayerSessionAnalytics.LevelStart(mode, level); }
    public static void LevelComplete(string mode, int level, int stars, int coins) { if (Ready()) PlayerSessionAnalytics.LevelComplete(mode, level, stars, coins); }
    public static void LevelFail(string mode, int level, string reason) { if (Ready()) PlayerSessionAnalytics.LevelFail(mode, level, reason); }
    public static void SetContext(PlayContext c) { if (Ready()) PlayerSessionAnalytics.SetContext(c); }

    private static bool Ready() => Instance != null && PlayerSessionAnalytics.P != null;

    // ------------------------------------------------------------------ odullu
    /// <summary>Bu odullu teklif su an gosterilebilir mi (limitler + reklam hazir)? Hazir degilse yuklemeyi tetikler.</summary>
    public static bool CanOffer(string placement)
    {
        if (!Ready() || Config == null || IsShowing) return false;
        AdDecision d = AdOpportunityEvaluator.EvaluateRewardedOffer(Config, Provider, placement);
        if (!d.Show && d.Reason == "not_ready" && Provider != null && Provider.IsInitialized) Provider.Load(AdFormat.Rewarded);
        return d.Show;
    }

    /// <summary>Oyuncuya odullu teklif butonu gosterildi (analitik).</summary>
    public static void NotifyOffered(string placement)
    {
        if (!Ready()) return;
        MonetizationExperimentManager.LogExposure();
        PlayerSessionAnalytics.RewardedOffered(placement);
    }

    /// <summary>Oyuncu teklifi acikca reddetti / teklifi kullanmadan devam etti.</summary>
    public static void NotifyDeclined(string placement)
    {
        if (Ready()) PlayerSessionAnalytics.RewardedDeclined(placement);
    }

    /// <summary>
    /// Odullu reklam gosterir. onReward SADECE reklam sonuna kadar izlendiyse ve en fazla BIR KEZ cagrilir.
    /// onDone her durumda (sonuc ile) bir kez cagrilir.
    /// </summary>
    public static void ShowRewarded(string placement, Action onReward, Action<AdShowOutcome> onDone = null)
    {
        if (!Ready() || Instance._showing || Provider == null || !Provider.IsReady(AdFormat.Rewarded))
        {
            if (Ready() && Provider != null) Provider.Load(AdFormat.Rewarded);
            MonAnalytics.Log("ad_show_fail", "format", "rewarded", "placement", placement, "error", "not_ready");
            onDone?.Invoke(AdShowOutcome.NotReady);
            return;
        }
        PlayerSessionAnalytics.RewardedAccepted(placement);
        Instance.RunShow(AdFormat.Rewarded, placement, (r) =>
        {
            if (r.Rewarded)
            {
                PlayerSessionAnalytics.RewardedCompleted(placement);
                MonAnalytics.Log("ad_reward_granted", "placement", placement, "network", r.Network);
                try { onReward?.Invoke(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            onDone?.Invoke(r.Outcome);
        });
    }

    // ------------------------------------------------------------------ gecis reklami
    /// <summary>
    /// Dogal kesinti noktasi (seviye sonu -> sonraki seviye / menu). Karar motoru degerli bulursa gecis reklami
    /// gosterir, sonra next'i cagirir; bulmazsa next'i hemen cagirir. next HER DURUMDA bir kez cagrilir.
    /// </summary>
    public static void BreakPoint(string placement, bool afterFail, Action next)
    {
        if (Ready() && Instance._showing) return;   // reklam acikken gelen ikinci dokunus: ilk cagrinin next'i zaten calisacak
        if (!Ready() || Config == null)
        {
            next?.Invoke();
            return;
        }
        PlayerSessionAnalytics.BreakPoint();
        MonetizationExperimentManager.LogExposure();
        AdDecision d = AdOpportunityEvaluator.EvaluateInterstitial(Config, Provider, afterFail);
        MonAnalytics.Log("ad_opportunity", "format", "interstitial", "placement", placement, "show", d.Show, "reason", d.Reason,
            "ev", Round(d.ExpectedValue), "rev", Round(d.ExpectedRevenue), "ret_cost", Round(d.RetentionCost),
            "ux_cost", Round(d.ExperienceCost), "segments", d.Segments, "after_fail", afterFail);

        if (!d.Show)
        {
            if (d.Reason == "not_ready" && Provider != null && Provider.IsInitialized) Provider.Load(AdFormat.Interstitial);
            next?.Invoke();
            return;
        }
        Instance.RunShow(AdFormat.Interstitial, placement, r =>
        {
            if (r.Outcome == AdShowOutcome.Completed)
            {
                PlayerSessionAnalytics.InterstitialShown(placement);
                PlayerSessionAnalytics.InterstitialClosed();
            }
            next?.Invoke();
        });
    }

    // ------------------------------------------------------------------ ortak gosterim
    private void RunShow(AdFormat f, string placement, Action<AdShowResult> finish)
    {
        _showing = true;
        _savedTimeScale = Time.timeScale;
        _savedAudioPause = AudioListener.pause;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        string fmt = f == AdFormat.Rewarded ? "rewarded" : "interstitial";
        MonAnalytics.Log("ad_show_start", "format", fmt, "placement", placement, "provider", Provider.Name);

        bool handled = false;
        Action<AdShowResult> once = r =>
        {
            if (handled)
            {
                MonAnalytics.Log("ad_late_callback", "format", fmt, "placement", placement, "outcome", r.Outcome.ToString());
                return;
            }
            handled = true;
            _showing = false;
            Time.timeScale = _savedTimeScale;
            AudioListener.pause = _savedAudioPause;
            if (r.Outcome == AdShowOutcome.Completed || r.Outcome == AdShowOutcome.Skipped)
                MonAnalytics.Log("ad_show_complete", "format", fmt, "placement", placement, "outcome", r.Outcome.ToString(), "network", r.Network);
            else
                MonAnalytics.Log("ad_show_fail", "format", fmt, "placement", placement, "outcome", r.Outcome.ToString(), "error", r.Error);
            if (Provider != null) Provider.Load(f);
            finish(r);
        };

        StartCoroutine(Watchdog(() => handled, () => once(AdShowResult.Of(AdShowOutcome.Failed, "watchdog_timeout"))));
        try
        {
            if (f == AdFormat.Rewarded) Provider.ShowRewarded(placement, r => Dispatch(() => once(r)));
            else Provider.ShowInterstitial(placement, r => Dispatch(() => once(r)));
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            once(AdShowResult.Of(AdShowOutcome.Failed, e.Message));
        }
    }

    private IEnumerator Watchdog(Func<bool> handled, Action fire)
    {
        float t = 0f;
        while (!handled() && t < WatchdogSec) { t += Time.unscaledDeltaTime; yield return null; }
        if (!handled()) fire();
    }

    // SDK geri cagrilari ana is parcacigindan gelmeyebilir: bir sonraki karede ana is parcaciginda calistir
    private readonly System.Collections.Generic.Queue<Action> _mainQueue = new System.Collections.Generic.Queue<Action>();
    private readonly object _qLock = new object();

    public void Dispatch(Action a)
    {
        lock (_qLock) _mainQueue.Enqueue(a);
    }

    private void LateUpdate()
    {
        while (true)
        {
            Action a;
            lock (_qLock)
            {
                if (_mainQueue.Count == 0) break;
                a = _mainQueue.Dequeue();
            }
            try { a(); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    // ------------------------------------------------------------------ banner
    /// <summary>No Ads satin alindi / geri yuklendi: banner varsa hemen kalkar (gecis reklami AdFrequencyLimiter'da kesilir).</summary>
    public static void OnAdsRemoved() { if (Instance != null) Instance.RefreshBanner(true); }

    private void RefreshBanner(bool force)
    {
        if (Provider == null || !Provider.IsInitialized || Config == null) return;
        bool want = Config.adsEnabled && Config.bannerEnabled && !StoreCatalog.HasNoAds && !ConsentManager.IsChild &&
                    (!Config.bannerMenusOnly || PlayerSessionAnalytics.Context == PlayContext.Menu);
        if (want == _bannerVisible && !force) return;
        _bannerVisible = want;
        if (want) Provider.ShowBanner(AdPlacements.MenuBanner);
        else Provider.HideBanner();
    }

    // ------------------------------------------------------------------ gelir
    private void OnRevenue(AdRevenueEvent e)
    {
        Dispatch(() =>
        {
            PlayerSessionAnalytics.RecordRevenue(e);
            MonAnalytics.Log("ad_revenue", "format", e.Format.ToString().ToLowerInvariant(), "placement", e.Placement,
                "network", e.Network, "revenue_usd", e.RevenueUsd, "precision", e.Precision, "is_test", e.IsTest);
        });
    }

    // ------------------------------------------------------------------ yardimcilar
    private static int CheapestLockedPrice()
    {
        int best = 0;
        GameWorld w = WorldState.Current;
        System.Collections.Generic.List<CarDef> list = CarCatalog.ForWorld(w);
        for (int i = 0; i < list.Count; i++)
        {
            CarDef c = list[i];
            if (c == null || c.PriceType != CarPriceType.Coins || Garage.IsOwned(c.Id)) continue;
            if (best == 0 || c.CoinPrice < best) best = c.CoinPrice;
        }
        return best;
    }

    private static float Round(float v) => Mathf.Round(v * 100000f) / 100000f;

    /// <summary>Gelistirme icin durum ozeti.</summary>
    public static string DebugReport()
    {
        if (!Ready()) return "AdManager not ready";
        MonProfile p = PlayerSessionAnalytics.P;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("provider: " + (Provider != null ? Provider.Name : "-") + "  remote: " + MonetizationConfigLoader.LastRemoteStatus);
        sb.AppendLine("arms: " + MonetizationExperimentManager.ArmSummary + "  segments: " + PlayerSegmenter.Evaluate(Config));
        sb.AppendLine("session " + p.sessions + "  sec " + Mathf.RoundToInt(PlayerSessionAnalytics.SessionSec) +
                      "  inter " + PlayerSessionAnalytics.SessionInterstitials + "/" + p.interstitialsToday + " today");
        sb.AppendLine("rewarded offers/accepts/completes " + p.rewardedOffers + "/" + p.rewardedAccepts + "/" + p.rewardedCompletes);
        sb.AppendLine("REAL revenue usd " + p.RevenueTotal.ToString("0.0000") + "  arpdau " + PlayerSessionAnalytics.ObservedArpdau.ToString("0.0000"));
        return sb.ToString();
    }
}
