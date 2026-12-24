using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gelistirici (oyunun ureticisi) araclari. SADECE Unity Editor'de ve "Development Build" isaretli surumlerde calisir;
/// magazaya giden normal surumde hicbiri gorunmez / calismaz.
///  * Unity menusu: Smart Driver > Developer > ...  (oyun calismiyorken de kullanilabilir)
///  * Oyun icinde: ekranin solundaki kucuk "DEV" butonu (her sahnede).
/// </summary>
public static class DevTools
{
    private const string EnabledKey = "dev_mode";
    private const string ForceTutorialsKey = "dev_force_tutorials";

    /// <summary>Bu surumde gelistirici araclari olabilir mi (Editor veya Development Build).</summary>
    public static bool Allowed => Application.isEditor || Debug.isDebugBuild;

    /// <summary>Oyun icindeki DEV butonu acik mi.</summary>
    public static bool Enabled
    {
        get => Allowed && PlayerPrefs.GetInt(EnabledKey, 1) == 1;
        set { PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0); PlayerPrefs.Save(); DevOverlay.Refresh(); }
    }

    /// <summary>Ogretici bolumler (ilk seviyeler, ilk ucuslar...) bitirilmis olsa bile kilavuz her seferinde gosterilsin.</summary>
    public static bool ForceTutorials
    {
        get => Allowed && PlayerPrefs.GetInt(ForceTutorialsKey, Application.isEditor ? 1 : 0) == 1;
        set { PlayerPrefs.SetInt(ForceTutorialsKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    /// <summary>Tum bolumler (araba, havalimani, liman), tum ucuslar / gorevler ve tum araclar acilir.</summary>
    public static void UnlockEverything()
    {
        if (!Allowed) return;
        LevelProgression.UnlockLevel(GameSettings.TotalLevels);
        FlightGame3D.UnlockAll();
        SeGame.UnlockAll();
        UnlockList(CarCatalog.All);
        UnlockList(CarCatalog.Planes);
        UnlockList(CarCatalog.Ships);
        PlayerPrefs.Save();
        Debug.Log("[Dev] Her sey acildi: tum bolumler, ucuslar, gorevler ve araclar.");
    }

    /// <summary>
    /// Editor / Development Build: bolum sayisi artinca (or. 50 -> 150) tum bolumler test icin bir kez acilir.
    /// Magaza surumunde calismaz; orada bolumler kazandikca acilir.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoUnlockNewLevels()
    {
        if (!Allowed) return;
        const string key = "dev_autounlock_total";
        if (PlayerPrefs.GetInt(key, 0) >= GameSettings.TotalLevels) return;
        LevelProgression.UnlockLevel(GameSettings.TotalLevels);
        PlayerPrefs.SetInt(key, GameSettings.TotalLevels);
        PlayerPrefs.Save();
    }

    private static void UnlockList(System.Collections.Generic.List<CarDef> list)
    {
        if (list == null) return;
        for (int i = 0; i < list.Count; i++)
            if (list[i] != null) Garage.Unlock(list[i].Id);
    }

    public static void AddCoins(int amount)
    {
        if (!Allowed) return;
        Wallet.Add(amount);
        Debug.Log("[Dev] +" + amount + " coin. Bakiye: " + Wallet.Coins);
    }

    /// <summary>Kilavuzun "bir kez gosterildi" kayitlarini siler (surus modu ipuclari dahil).</summary>
    public static void ResetTutorials()
    {
        PlayerPrefs.DeleteKey("driver_runs");
        PlayerPrefs.DeleteKey("guide_enabled");
        PlayerPrefs.Save();
        Debug.Log("[Dev] Kilavuz kayitlari sifirlandi.");
    }

    /// <summary>Bolum / ucus / gorev ilerlemesini sifirlar (coinler ve araclar kalir).</summary>
    public static void ResetProgress()
    {
        if (!Allowed) return;
        LevelProgression.ResetAll(GameSettings.TotalLevels);
        ResetWorld(GameWorld.Plane);
        ResetWorld(GameWorld.Ship);
        ResetCareer("pilot", 30);
        ResetCareer("captain", 30);
        FlightGame3D.ResetProgress();
        SeGame.ResetProgress();
        TaxiProgress.ResetProgress();
        PlayerPrefs.Save();
        Debug.Log("[Dev] Ilerleme sifirlandi (coin ve araclar korundu).");
    }

    private static void ResetWorld(GameWorld w)
    {
        string p = WorldState.Prefix(w) + "_";
        PlayerPrefs.DeleteKey(p + "unlocked");
        for (int i = 1; i <= 60; i++) PlayerPrefs.DeleteKey(p + "stars_" + i);
    }

    private static void ResetCareer(string mode, int count)
    {
        PlayerPrefs.DeleteKey(mode + "_unlocked");
        for (int i = 1; i <= count + 5; i++) PlayerPrefs.DeleteKey(mode + "_stars_" + i);
    }

    /// <summary>Reklam izni / reklam istatistiklerini siler: izin ekrani tekrar sorulur.</summary>
    public static void ResetAdsAndConsent()
    {
        PlayerPrefs.DeleteKey("mon_consent_v1");
        PlayerPrefs.DeleteKey("mon_profile_v1");
        PlayerPrefs.DeleteKey("mon_remote_cfg_v1");
        PlayerPrefs.Save();
        Debug.Log("[Dev] Reklam izni ve reklam istatistikleri silindi (oyunu yeniden baslatinca gecerli).");
    }
}

/// <summary>Oyun icindeki "DEV" butonu ve gelistirici paneli (Editor / Development Build).</summary>
public sealed class DevOverlay : MonoBehaviour
{
    private static DevOverlay _inst;
    private GameObject _button;
    private KitPanel _panel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!DevTools.Allowed || _inst != null) return;
        GameObject go = new GameObject("DevOverlay");
        DontDestroyOnLoad(go);
        _inst = go.AddComponent<DevOverlay>();
        _inst.Build();
    }

    public static void Refresh()
    {
        if (_inst != null && _inst._button != null) _inst._button.SetActive(DevTools.Enabled);
    }

    private void Build()
    {
        UIKit.CreateCanvas(gameObject, 1290);
        Button b = UIKit.PillButton(transform, "ui_btn_purple", "DEV", new Vector2(46f, 26f), 11f, Open, null, false);
        RectTransform r = (RectTransform)b.transform;
        UIKit.Place(r, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(46f, 26f), new Vector2(2f, -40f));
        CanvasGroup g = b.gameObject.AddComponent<CanvasGroup>();
        g.alpha = 0.55f;
        _button = b.gameObject;
        Refresh();
    }

    private void Open()
    {
        if (_panel != null) return;
        MonUi.EnsureEventSystem();
        _panel = KitPanel.Create("DevPanel", 1300, "DEVELOPER", true, true);
        _panel.Closed = () => _panel = null;
        RectTransform v = _panel.NewView("Main");
        _panel.Y = KitPanel.TopPad + 2f;
        _panel.AddLabel(v, "Only in the Editor and development builds.", 11f, 18f, new Color(1f, 1f, 1f, 0.75f));

        _panel.AddButton(v, "ui_btn_purple", "3D FLIGHT (BETA)", 240f, 0f, () => { _panel.Close(); FlightPicker(); }, null, 42f, 15f);
        _panel.AddButton(v, "ui_btn_purple", "3D SEA (BETA)", 240f, 0f, () => { _panel.Close(); SeaPicker(); }, null, 42f, 15f);
        _panel.AddButton(v, "ui_btn_green", "UNLOCK EVERYTHING", 240f, 0f, () => { DevTools.UnlockEverything(); Toast("ALL LEVELS, FLIGHTS, MISSIONS\nAND VEHICLES UNLOCKED"); }, null, 42f, 15f);
        _panel.AddButton(v, "ui_btn_yellow", "+10,000 COINS", 240f, 0f, () => { DevTools.AddCoins(10000); Toast("+10,000 COINS"); }, null, 42f, 15f);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _panel.AddButton(v, "ui_btn_red", "LIVES = 0", 116f, -62f, () => { Lives.DevSet(0); Toast("LIVES = 0"); }, null, 36f, 13f, false);
        _panel.AddButton(v, "ui_btn_green", "LIVES = 5", 116f, 62f, () => { Lives.DevSet(5); Toast("LIVES = 5"); }, null, 36f, 13f);
        _panel.AddButton(v, "ui_btn_blue", "FORGET TEST PURCHASES", 240f, 0f, () => { StoreCatalog.DevForget(); Toast("NO ADS IS NOT OWNED ANYMORE\n(RETURN TO THE MENU)"); }, null, 36f, 13f);
#endif
        _panel.AddToggleRow(v, "ui_icon_star", "ALWAYS SHOW TUTORIALS", () => DevTools.ForceTutorials, val => DevTools.ForceTutorials = val);
        _panel.AddToggleRow(v, "ui_icon_star", "TIPS & HINTS", () => GuideProgress.Enabled, val => GuideProgress.Enabled = val);
        _panel.AddToggleRow(v, "ui_icon_star", "3D CAR GRAPHICS", () => Car3DSettings.Enabled, val => Car3DSettings.Enabled = val);
        _panel.AddButton(v, "ui_btn_blue", "RESET TUTORIALS", 240f, 0f, () => { DevTools.ResetTutorials(); Toast("TUTORIALS RESET"); }, null, 40f, 14f);
        _panel.AddButton(v, "ui_btn_red", "RESET LEVEL PROGRESS", 240f, 0f, () => { DevTools.ResetProgress(); Toast("PROGRESS RESET\n(COINS AND VEHICLES KEPT)"); }, null, 40f, 14f);
        _panel.AddButton(v, "ui_btn_blue", "HIDE DEV BUTTON", 240f, 0f, () => { _panel.Close(); DevTools.Enabled = false; }, null, 36f, 13f);
        _panel.AddLabel(v, "Turn it back on: Smart Driver > Developer menu", 10f, 16f, new Color(1f, 1f, 1f, 0.6f));
        _panel.SetHeight(_panel.Y + 14f);
    }

    /// <summary>Yeni 3D ucus modu (Faz 1) - gorev secici.</summary>
    private void FlightPicker()
    {
        MonUi.EnsureEventSystem();
        KitPanel p = KitPanel.Create("Flight3DPicker", 1300, "3D FLIGHT", true, true);
        RectTransform v = p.NewView("Main");
        p.Y = KitPanel.TopPad + 2f;
        p.AddLabel(v, "SKY CAREER 3D - phase 1 test build", 11f, 18f, new Color(1f, 1f, 1f, 0.75f));
        for (int i = 0; i < FlightGame3D.Missions.Length; i++)
        {
            int idx = i;
            FlightGame3D.Mission m = FlightGame3D.Missions[i];
            int stars = PlayerPrefs.GetInt("fl3d_stars_" + m.Code, 0);
            string label = m.Code + "  " + m.Title + (stars > 0 ? "  " + new string('*', stars) : "");
            p.AddButton(v, i == FlightGame3D.Missions.Length - 1 ? "ui_btn_yellow" : "ui_btn_blue", label, 260f, 0f, () => { p.Close(); FlightGame3D.Launch(idx); }, null, 38f, 12f);
        }
        p.SetHeight(p.Y + 12f);
    }

    /// <summary>Yeni 3D tekne modu (Faz 1) - gorev secici.</summary>
    private void SeaPicker()
    {
        MonUi.EnsureEventSystem();
        KitPanel p = KitPanel.Create("Sea3DPicker", 1300, "3D SEA", true, true);
        RectTransform v = p.NewView("Main");
        p.Y = KitPanel.TopPad + 2f;
        p.AddLabel(v, "CAPTAIN CAREER 3D - phase 1 test build", 11f, 18f, new Color(1f, 1f, 1f, 0.75f));
        for (int i = 0; i < SeGame.Missions.Length; i++)
        {
            int idx = i;
            SeGame.Mission m = SeGame.Missions[i];
            int stars = PlayerPrefs.GetInt("se3d_stars_" + m.Code, 0);
            string label = m.Code + "  " + m.Title + (stars > 0 ? "  " + new string('*', stars) : "");
            p.AddButton(v, i == SeGame.Missions.Length - 1 ? "ui_btn_yellow" : "ui_btn_blue", label, 260f, 0f, () => { p.Close(); SeGame.Launch(idx); }, null, 38f, 12f);
        }
        p.SetHeight(p.Y + 12f);
    }

    private void Toast(string text)
    {
        if (_panel == null) return;
        Guide.Show(new GuideStep
        {
            Target = GuideTarget.Screen01(0.5f, 0.86f),
            Gesture = GuideGesture.None,
            Ring = false,
            Text = text,
            AutoHideAfter = 2.2f,
            SortingOrder = 1310
        }, "tour");
        Sfx.Celebrate();
    }
}
