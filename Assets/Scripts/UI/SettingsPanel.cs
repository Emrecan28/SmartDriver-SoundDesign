using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ayarlar paneli (ana menude ve oyun icindeki pause menusunde ayni).
/// Icerik: ses / muzik / titresim, ilerleme (level + yildiz), nasil oynanir,
/// ilerlemeyi sifirlama (sadece menude) ve surum bilgisi.
/// </summary>
public static class SettingsPanel
{
    private const int SortingOrder = 1100;

    private static KitPanel _panel;
    private static RectTransform _mainView;
    private static RectTransform _helpView;
    private static RectTransform _confirmView;
    private static float _mainHeight;
    private static float _helpHeight;
    private static float _confirmHeight;
    private static TMP_Text _progressText;

    public static bool IsOpen => _panel != null;

    public static void Show(bool inGame)
    {
        if (_panel != null) return;

        _panel = KitPanel.Create("SettingsPanel", SortingOrder, "SETTINGS", true, true);
        _panel.Closed = () => _panel = null;

        BuildMain(inGame);
        BuildHelp();
        _confirmView = null;
        if (!inGame) BuildConfirm();

        TMP_Text version = UIKit.NewText("Version", _panel.Card, "v" + Application.version, 11f, new Color(1f, 1f, 1f, 0.65f));
        UIKit.Place(version.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(200f, 18f), new Vector2(0f, 10f));

        ShowMain();
    }

    public static void Hide()
    {
        if (_panel != null) _panel.Close();
    }

    /// <summary>Android geri tusu: alt sayfadaysa ana sayfaya doner, degilse paneli kapatir.</summary>
    public static void HandleBack()
    {
        if (_panel == null) return;
        if (_mainView != null && !_mainView.gameObject.activeSelf) ShowMain();
        else _panel.Close();
    }

    // ---------- sayfalar ----------

    private static void BuildMain(bool inGame)
    {
        KitPanel p = _panel;
        _mainView = p.NewView("Main");
        p.Y = KitPanel.TopPad;

        p.AddToggleRow(_mainView, "ui_icon_sound", "SOUND", () => GameSettings.Sound, v => GameSettings.Sound = v);
        p.AddToggleRow(_mainView, "ui_icon_music", "MUSIC", () => GameSettings.Music, v => GameSettings.Music = v);
        p.AddToggleRow(_mainView, "ui_icon_vibrate", "VIBRATION", () => GameSettings.Vibration, v =>
        {
            GameSettings.Vibration = v;
            if (v) GameSettings.Vibrate(); // acildigini hissettir
        });
        p.AddToggleRow(_mainView, "ui_icon_star", "TIPS & HINTS", () => GuideProgress.Enabled, v => GuideProgress.Enabled = v);
        AddLanguageRow(p);

        p.Y += 4f;
        RectTransform progress = p.AddRow(_mainView, 60f, new Color(0f, 0f, 0f, 0.24f));
        Image star = UIKit.NewIcon("Star", progress, "ui_icon_star", 42f);
        UIKit.Place(star.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(42f, 42f), new Vector2(10f, 0f));
        _progressText = UIKit.NewText("Progress", progress, "", 15f, Color.white, TextAlignmentOptions.MidlineLeft);
        _progressText.rectTransform.anchorMin = Vector2.zero;
        _progressText.rectTransform.anchorMax = Vector2.one;
        _progressText.rectTransform.offsetMin = new Vector2(62f, 0f);
        _progressText.rectTransform.offsetMax = new Vector2(-10f, 0f);
        RefreshProgress();

        p.Y += 4f;
        p.AddButton(_mainView, "ui_btn_blue", "HOW TO PLAY", 220f, 0f, ShowHelp);
        p.AddButton(_mainView, "ui_btn_blue", "PRIVACY", 220f, 0f, () => ConsentManager.ShowDialog(null));
        if (!inGame) p.AddButton(_mainView, "ui_btn_red", "RESET PROGRESS", 220f, 0f, ShowConfirm);

        _mainHeight = p.Y + 24f;
    }

    /// <summary>Dil satiri: TÜRKÇE / ENGLISH. Dokununca tum yazilar aninda degisir (Loc).</summary>
    private static void AddLanguageRow(KitPanel p)
    {
        RectTransform row = p.AddRow(_mainView, 46f, UIKit.RowTint);
        TextMeshProUGUI label = UIKit.NewText("Label", row, "LANGUAGE", 17f, Color.white, TextAlignmentOptions.MidlineLeft);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(14f, 0f);
        label.rectTransform.offsetMax = new Vector2(-170f, 0f);
        label.enableAutoSizing = true;
        label.fontSizeMax = 17f;
        label.fontSizeMin = 10f;

        // dil adlari cevrilmez (her dilde kendi adiyla)
        Button tr = UIKit.PillButton(row, "ui_btn_green", Loc.Native("TÜRKÇE"), new Vector2(78f, 36f), 12f, null);
        UIKit.Place((RectTransform)tr.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(78f, 36f), new Vector2(-90f, 0f));
        Button en = UIKit.PillButton(row, "ui_btn_green", "ENGLISH", new Vector2(78f, 36f), 12f, null);
        UIKit.Place((RectTransform)en.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(78f, 36f), new Vector2(-8f, 0f));

        Image trImg = tr.GetComponent<Image>(), enImg = en.GetComponent<Image>();
        System.Action paint = () =>
        {
            bool t = Loc.Turkish;
            Paint(trImg, t);
            Paint(enImg, !t);
        };
        tr.onClick.AddListener(() => { Loc.SetTurkish(true); paint(); });
        en.onClick.AddListener(() => { Loc.SetTurkish(false); paint(); });
        paint();
    }

    private static void Paint(Image img, bool active)
    {
        if (img == null) return;
        img.sprite = UIKit.GetSprite(active ? "ui_btn_green" : "ui_btn_blue");
        UIKit.SetSliced(img, 36f);
        img.color = active ? Color.white : new Color(1f, 1f, 1f, 0.45f);
    }

    private static void BuildHelp()
    {
        KitPanel p = _panel;
        _helpView = p.NewView("Help");
        p.Y = KitPanel.TopPad;

        string[] rules =
        {
            "TAP A CAR TO MOVE IT FORWARD. SWIPE ALONG A CAR TO MOVE IT FORWARD OR BACK.",
            "SWIPE ANYWHERE ELSE TO DRIVE YOUR CAR ONE CAR LENGTH.",
            "CARS NEVER MOVE SIDEWAYS. CLEAR A PATH TO THE FINISH!",
            "WATCH YOUR MOVES! DRIVING INTO A CAR COSTS A HEART. LOSE 3 HEARTS AND IT'S OVER.",
            "REACH THE FINISH LINE. THE FASTER YOU ARE, THE MORE STARS YOU GET."
        };

        for (int i = 0; i < rules.Length; i++)
        {
            RectTransform row = p.AddRow(_helpView, 58f, UIKit.RowTint);

            Image badge = UIKit.NewImage("Badge", row, UIKit.GetSprite("ui_round"), new Color32(255, 200, 45, 255));
            badge.type = Image.Type.Sliced;
            badge.pixelsPerUnitMultiplier = 2.2f;
            UIKit.Place(badge.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 28f), new Vector2(10f, 0f));
            TMP_Text num = UIKit.NewText("Num", badge.rectTransform, (i + 1).ToString(), 15f, UIKit.TitleColor);
            UIKit.Stretch(num.rectTransform);

            TextMeshProUGUI text = UIKit.NewText("Rule", row, rules[i], 12f, Color.white, TextAlignmentOptions.MidlineLeft);
            text.enableAutoSizing = true;
            text.fontSizeMin = 8f;
            text.fontSizeMax = 12.5f;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(46f, 4f);
            text.rectTransform.offsetMax = new Vector2(-8f, -4f);
        }

        p.Y += 4f;
        p.AddButton(_helpView, "ui_btn_green", "GOT IT!", 170f, 0f, ShowMain);
        _helpHeight = p.Y + 24f;
    }

    private static void BuildConfirm()
    {
        KitPanel p = _panel;
        _confirmView = p.NewView("Confirm");
        p.Y = KitPanel.TopPad + 6f;

        p.AddLabel(_confirmView,
            "<size=18>RESET ALL PROGRESS?</size>\n<size=12>ALL LEVELS AND STARS WILL BE LOST.\nYOUR SETTINGS WILL BE KEPT.</size>",
            16f, 84f, Color.white);
        p.Y += 6f;

        p.AddButton(_confirmView, "ui_btn_red", "YES", 120f, -68f, ResetProgress, null, 44f, 16f, false, false);
        p.AddButton(_confirmView, "ui_btn_green", "NO", 120f, 68f, ShowMain);
        _confirmHeight = p.Y + 24f;
    }

    private static void ShowMain() => ShowView(_mainView, "SETTINGS", _mainHeight);
    private static void ShowHelp() => ShowView(_helpView, "HOW TO PLAY", _helpHeight);
    private static void ShowConfirm() => ShowView(_confirmView, "RESET", _confirmHeight);

    private static void ShowView(RectTransform view, string title, float height)
    {
        if (_panel == null || view == null) return;
        if (_mainView != null) _mainView.gameObject.SetActive(view == _mainView);
        if (_helpView != null) _helpView.gameObject.SetActive(view == _helpView);
        if (_confirmView != null) _confirmView.gameObject.SetActive(view == _confirmView);
        _panel.SetTitle(title);
        _panel.SetHeight(height);
    }

    private static void ResetProgress()
    {
        LevelProgression.ResetAll(GameSettings.TotalLevels);
        RefreshProgress();
        ShowMain();
        GameSettings.Vibrate();
    }

    private static void RefreshProgress()
    {
        if (_progressText == null) return;
        int total = GameSettings.TotalLevels;
        int done = LevelProgression.GetCompletedCount(total);
        int stars = LevelProgression.GetTotalStars(total);
        _progressText.text = "LEVELS  " + done + " / " + total + "\nSTARS  " + stars + " / " + (total * 3);
    }
}
