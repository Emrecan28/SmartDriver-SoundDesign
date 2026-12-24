using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ana menunun gelir ogeleri: sag ustte altinin hemen solunda can kapsulu, sol kenarda NO ADS dugmesi, altin kapsulune
/// dokununca magaza. Menu duzeni kurulunca MenuExtras ekler. Oyuncu ilk gecis reklamini gordukten sonra No Ads penceresi
/// gunde en fazla bir kez kendiliginden acilir.
/// </summary>
public sealed class HomeOffers : MonoBehaviour
{
    private const string PopDayKey = "noads_pop_day", PopCountKey = "noads_pop_n";

    private GameObject _noAds;
    private RectTransform _icon;

    public static void Attach(GameObject root)
    {
        if (root == null || root.GetComponent<HomeOffers>() != null) return;
        root.AddComponent<HomeOffers>().Build((RectTransform)root.transform);
    }

    private void Build(RectTransform root)
    {
        // can ve altin yan yana, sag ustte: harcanan / kazanilan iki sey ayni yerde okunur
        float h = MenuLayout.CoinHeight, coinW = h * 3.2f + h * 0.54f;     // kapsul + sola tasan altin
        LivesPill.Create(root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f - coinW - 12f, -18f), h).gameObject.AddComponent<SafeAreaPad>().Edge = SafeAreaPad.Side.Top;

        // altin kapsulu: dokununca magaza (magaza bagli degilse yalnizca bakiye)
        CoinCounter coins = root.GetComponentInChildren<CoinCounter>();
        if (coins != null && StoreCatalog.Open) MakeTap(coins.gameObject, () => ShopPanel.Show(1000));

        RectTransform b = UIKit.NewRect("NoAdsButton", root);
        UIKit.Place(b, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, 66f), new Vector2(6f, -112f));       // logonun altindaki bos sol kose
        Image hit = b.gameObject.AddComponent<Image>();
        hit.color = new Color(1f, 1f, 1f, 0f);
        Button btn = b.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        b.gameObject.AddComponent<KitPress>().HandlesClickSound = true;
        btn.onClick.AddListener(() => { UIKit.PlayClick(); NoAdsPanel.Show(1000); });
        Image ic = UIKit.NewImage("Icon", b, MonetArt.NoAds(), Color.white);
        _icon = ic.rectTransform;
        UIKit.Place(_icon, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(52f, 52f), new Vector2(0f, -26f));
        Image tag = UIKit.NewImage("Tag", b, UIKit.GetSprite("ui_round"), new Color32(214, 44, 44, 255));
        tag.type = Image.Type.Sliced;
        tag.pixelsPerUnitMultiplier = 4f;
        UIKit.Place(tag.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(60f, 17f), Vector2.zero);
        TMP_Text t = UIKit.NewText("Text", tag.rectTransform, "NO ADS", 11f, Color.white, TextAlignmentOptions.Center);
        UIKit.Stretch(t.rectTransform);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.margin = new Vector4(3f, 0f, 3f, 0f);
        OfferPanel.Fit(t, 7f, 11f);
        b.gameObject.AddComponent<SafeAreaPad>().Edge = SafeAreaPad.Side.Top;
        _noAds = b.gameObject;
        Refresh(null);
        StoreCatalog.Delivered += Refresh;
        StartCoroutine(Popup());
    }

    private void OnDestroy() => StoreCatalog.Delivered -= Refresh;

    private void Refresh(string id)
    {
        if (_noAds != null) _noAds.SetActive(!StoreCatalog.HasNoAds && StoreCatalog.Open);
    }

    /// <summary>Kapsul gibi bir gorsele dokunma ekler (dokunma alani gorselden buyuk).</summary>
    public static void MakeTap(GameObject go, UnityEngine.Events.UnityAction a)
    {
        Image img = go.GetComponent<Image>();
        if (img == null) return;
        img.raycastTarget = true;
        img.raycastPadding = new Vector4(-6f, -12f, -6f, -12f);
        Button b = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => { UIKit.PlayClick(); a(); });
        RectTransform r = (RectTransform)go.transform;
        Image plus = UIKit.NewImage("Plus", r, MonetArt.Plus(), Color.white);
        float s = r.sizeDelta.y * 0.95f;
        UIKit.Place(plus.rectTransform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(s, s), new Vector2(-1f, 1f));
    }

    private void Update()
    {
        if (_icon == null) return;
        // her 6 saniyede bir kisa sallanma; surekli hareket yok
        float c = Mathf.Repeat(Time.unscaledTime, 6f);
        _icon.localEulerAngles = new Vector3(0f, 0f, c < 0.7f ? 9f * Mathf.Sin(c / 0.7f * Mathf.PI * 4f) * (1f - c / 0.7f) : 0f);
    }

    private IEnumerator Popup()
    {
        yield return new WaitForSecondsRealtime(1.8f);
        MonetizationConfig c = Economy.C;
        MonProfile prof = PlayerSessionAnalytics.P;
        if (prof == null || prof.interstitialShown < Mathf.Max(1, c.noAdsPopupMinInterstitials)) yield break;
        if (PlayerPrefs.GetInt(PopDayKey, 0) == Economy.Today || PlayerPrefs.GetInt(PopCountKey, 0) >= c.noAdsPopupMax) yield break;
        while (DailyReward.IsOpen || SettingsPanel.IsOpen || GarageScreen.IsOpen || OfferPanel.AnyOpen || Guide.IsShowing || AdManager.IsShowing) yield return new WaitForSecondsRealtime(0.5f);
        if (!StoreCatalog.Open || StoreCatalog.HasNoAds || CareerBoard.Current != null || DriverGame.Instance != null || TaxiGame.Instance != null || FlightGame3D.Instance != null || SeGame.Instance != null) yield break;
        PlayerPrefs.SetInt(PopDayKey, Economy.Today);
        PlayerPrefs.SetInt(PopCountKey, PlayerPrefs.GetInt(PopCountKey, 0) + 1);
        PlayerPrefs.Save();
        NoAdsPanel.Show(1000);
    }
}

/// <summary>Kucuk can gostergesi: kalp + sayi + sonraki cana kalan sure. Dokununca can penceresi acilir.</summary>
public sealed class LivesPill : MonoBehaviour
{
    private TMP_Text _count, _time;
    private Image _inf;
    private CanvasGroup _group;
    private float _next;

    public static LivesPill Create(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, float height)
    {
        Image bg = UIKit.NewImage("LivesPill", parent, UIKit.GetSprite("ui_round"), new Color(0.05f, 0.07f, 0.13f, 0.62f), true);
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = 2f * 32f / height;
        UIKit.Place(bg.rectTransform, anchor, pivot, new Vector2(height * 4f, height), pos);
        LivesPill p = bg.gameObject.AddComponent<LivesPill>();
        p._group = bg.gameObject.AddComponent<CanvasGroup>();
        float s = height * 1.5f;
        Image h = UIKit.NewIcon("Heart", bg.rectTransform, "ui_icon_heart", s);
        UIKit.Place(h.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(s, s), new Vector2(height * 0.2f, 0f));
        p._count = UIKit.NewText("Count", h.rectTransform, "", height * 0.72f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Stretch(p._count.rectTransform);
        p._inf = UIKit.NewImage("Inf", h.rectTransform, MonetArt.Infinity(), Color.white);
        UIKit.Place(p._inf.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(s * 0.75f, s * 0.75f), Vector2.zero);
        p._time = UIKit.NewText("Time", bg.rectTransform, "", height * 0.58f, Color.white, TextAlignmentOptions.Center);
        UIKit.Stretch(p._time.rectTransform);
        p._time.rectTransform.offsetMin = new Vector2(height * 0.95f, 0f);
        p._time.rectTransform.offsetMax = new Vector2(-height * 0.7f, 0f);
        p._time.textWrappingMode = TextWrappingModes.NoWrap;
        OfferPanel.Fit(p._time, height * 0.3f, height * 0.58f);
        HomeOffers.MakeTap(bg.gameObject, () => LivesPanel.Show(1000));
        p.Refresh();
        return p;
    }

    private void OnEnable() => Lives.Changed += Refresh;
    private void OnDisable() => Lives.Changed -= Refresh;

    private void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.5f;
        Refresh();
    }

    private void Refresh()
    {
        if (_count == null || _time == null || _group == null) return;
        bool on = Economy.C.livesEnabled;
        _group.alpha = on ? 1f : 0f;
        _group.blocksRaycasts = on;
        if (!on) return;
        bool inf = Lives.Infinite;
        _inf.enabled = inf;
        Set(_count, inf ? "" : Lives.Count.ToString());
        Set(_time, inf ? OfferPanel.Clock(Lives.InfiniteLeft) : Lives.Full ? Loc.T("FULL") : OfferPanel.Clock(Lives.NextIn));
    }

    private static void Set(TMP_Text t, string s) { if (t.text != s) t.text = s; }
}
