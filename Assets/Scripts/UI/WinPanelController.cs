using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Level tamamlaninca: once kutlama (konfeti, flas, nese sesi), sonra ortak stilde panel.
/// Panelde: yildizlar (sesli, tek tek), sure + YENI REKOR, hamle sayisi, kazanilan yildiz,
/// art arda kazanma serisi ve butonlar. FinishLine: SetEarnedStars(...) ve Open() cagirir.
/// </summary>
[DisallowMultipleComponent]
public sealed class WinPanelController : MonoBehaviour
{
    private const int SortingOrder = 950;
    private static readonly Color32 Gold = new Color32(255, 205, 60, 255);

    [SerializeField] private string menuSceneName = "Menuscenes";
    [SerializeField] private string levelSceneName = "LevelScenes";
    [SerializeField] private string gameplaySceneName = "Gameplayscene";

    private KitPanel _panel;
    private bool _opening;
    private bool _loading;
    private int _earnedStars = 3;
    private int _coinReward;
    private bool _firstClear;
    private GiftTrack.Result _gift;
    private TMP_Text _coinText;

    public void SetEarnedStars(int stars)
    {
        _earnedStars = Mathf.Clamp(stars, 0, 3);
    }

    public void Open()
    {
        if (_panel != null || _opening) return;
        _opening = true;

        // istatistikler (FinishLine yildizlari kaydetmeden once okunmali)
        int level = LevelProgression.GetCurrentLevel();
        int prevStars = LevelProgression.GetStars(level);
        int gained = Mathf.Max(0, _earnedStars - prevStars);
        GameplayTimerAndLevelUI timer = GameplayTimerAndLevelUI.Instance;
        float elapsed = timer != null ? timer.ElapsedSeconds : -1f;
        bool newBest = elapsed > 0f && LevelProgression.TrySetBestTime(level, elapsed);
        bool firstClear = !LevelProgression.IsCompleted(level);
        int streak = LevelProgression.AddWin();
        int moves = GameStats.Moves;
        // ilk gecis tam odul (zor bolum / ambulans ekiyle), tekrar oynama kucuk; yeni yildiz her zaman odenir
        _firstClear = firstClear;
        _coinReward = Economy.WinReward(level, _earnedStars, firstClear, gained);
        Wallet.Add(_coinReward, firstClear ? "level" : "level_replay");
        if (firstClear) _gift = GiftTrack.Advance();
        AdManager.LevelComplete("puzzle", level, _earnedStars, _coinReward);
        AdaptiveDifficulty.Record(AdaptiveDifficulty.Puzzle, level, true);

        Time.timeScale = 0f;
        FxRunner.Get().StartCoroutine(Celebrate(level, gained, elapsed, newBest && !firstClear, streak, moves));
    }

    private IEnumerator Celebrate(int level, int gained, float elapsed, bool newBest, int streak, int moves)
    {
        Sfx.Celebrate();
        Fx.Confetti();
        Fx.Flash(new Color(1f, 1f, 0.85f, 0.45f), 0.3f);
        GameSettings.Vibrate();

        float t = 0f;
        while (t < 0.55f) { t += Time.unscaledDeltaTime; yield return null; }

        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayWin();
        Build(level, gained, elapsed, newBest, streak, moves);
        _opening = false;
    }

    private void Build(int level, int gained, float elapsed, bool newBest, int streak, int moves)
    {
        bool hasNext = level < GameSettings.TotalLevels && Application.CanStreamedLevelBeLoaded(GameplaySceneResolver.ResolveGameplaySceneName(level + 1, gameplaySceneName));

        _panel = KitPanel.Create("WinPanel", SortingOrder, null, false, false);
        _panel.Closed = () => _panel = null;
        _panel.SetBanner(true, 270f);
        RectTransform v = _panel.NewView("Main");

        Stars(_panel, v, _earnedStars);

        _panel.Y = 146f;
        // bitis cizgisindeki kutlamayla ayni soz: bolum nasil kazanildiysa o
        string title = WinFeat.Last.Title ?? "LEVEL CLEARED!";
        TMP_Text head = _panel.AddLabel(v, title, 28f, 32f, WinFeat.Last.Tier >= 3 ? (Color)new Color32(255, 214, 70, 255) : Color.white);
        _panel.StartCoroutine(KitPanel.PopElement(head.rectTransform, 0.2f, 0.3f));

        // sure ve hamle kutucuklari
        if (elapsed >= 0f)
        {
            float rowY = _panel.Y;
            RectTransform timeChip = _panel.AddRow(v, 34f, UIKit.DarkTint, 132f, -70f, false);
            Chip(timeChip, "ui_icon_timer", UIKit.FormatTime(elapsed));
            RectTransform moveChip = _panel.AddRow(v, 34f, UIKit.DarkTint, 132f, 70f);
            Chip(moveChip, null, moves + (moves == 1 ? " MOVE" : " MOVES"));

            if (newBest)
            {
                RectTransform badge = Sticker(timeChip, "NEW BEST!");
                _panel.StartCoroutine(KitPanel.PopElement(badge, 1.2f, 0.35f));
                _panel.StartCoroutine(Pulse(badge, 1.6f));
            }
            _panel.Y = Mathf.Max(_panel.Y, rowY + 42f);
        }

        // kazanilan yildiz ve seri
        string extra = "";
        if (gained > 0) extra += "<color=#FFCD3C>+" + gained + (gained == 1 ? " STAR" : " STARS") + "</color>";
        if (streak >= 2)
        {
            if (extra.Length > 0) extra += "   ";
            extra += "<color=#FF9E4A>WIN STREAK x" + streak + "</color>";
        }
        if (extra.Length > 0)
        {
            TMP_Text info = _panel.AddLabel(v, extra, 14f, 18f, Color.white);
            _panel.StartCoroutine(KitPanel.PopElement(info.rectTransform, 1.0f, 0.3f));
        }

        // zor bolum / ambulans gorevi rozeti
        LevelTier.Kind tier = LevelTier.For(level);
        bool rescue = LevelTier.IsRescue(level);
        if (_firstClear && (tier != LevelTier.Kind.Normal || rescue))
        {
            Color bc = rescue ? LevelTier.RescueColor : LevelTier.TierColor(tier);
            string bt = rescue ? "AMBULANCE SAVED!  +" + Economy.C.winRescueBonus + " BONUS"
                               : (tier == LevelTier.Kind.SuperHard ? "SUPER HARD CLEARED!  x2 REWARD"
                                   : "HARD LEVEL CLEARED!  x" + LevelTier.RewardMultiplier(level).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " REWARD");
            RectTransform br = _panel.AddRow(v, 30f, bc, 250f);
            TMP_Text btx = UIKit.NewText("Text", br, bt, 13.5f, Color.white, TextAlignmentOptions.Center, true);
            UIKit.Stretch(btx.rectTransform);
            btx.enableAutoSizing = true; btx.fontSizeMin = 9f; btx.fontSizeMax = 13.5f;
            _panel.StartCoroutine(KitPanel.PopElement(br, 1.1f, 0.35f));
            _panel.StartCoroutine(Pulse(br, 1.5f));
        }

        // kazanilan coin
        if (_coinReward > 0)
        {
            RectTransform coinRow = _panel.AddRow(v, 32f, UIKit.DarkTint, 150f);
            Image ci = UIKit.NewIcon("Coin", coinRow, "ui_icon_coin", 28f);
            UIKit.Place(ci.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 28f), new Vector2(10f, 0f));
            TMP_Text ct = UIKit.NewText("Text", coinRow, "+" + _coinReward + " COINS", 15f, new Color32(255, 214, 70, 255), TextAlignmentOptions.Center, true);
            _coinText = ct;
            UIKit.Stretch(ct.rectTransform);
            ct.rectTransform.offsetMin = new Vector2(26f, 0f);
            _panel.StartCoroutine(KitPanel.PopElement(coinRow, 1.25f, 0.3f));
            _panel.StartCoroutine(CountCoins(ct, _coinReward, 1.3f));
        }

        if (_firstClear) GiftTrack.AddRow(_panel, v, _gift);

        _panel.Y += 6f;
        if (level >= Economy.C.doubleCoinsFromLevel) RewardedAdController.AddDoubleCoinsButton(_panel, v, _coinReward, _coinText);
        Button next = _panel.AddButton(v, "ui_btn_green", hasNext ? "NEXT LEVEL" : "ALL LEVELS", 230f, 0f, () => AdManager.BreakPoint(AdPlacements.LevelEnd, false, GoNextLevel), "ui_g_next", 50f, 18f);
        // Turkcede ("SONRAKI BOLUM") uzun: tek satirda kalsin, sigmazsa kuculsun
        TMP_Text nt = next != null ? next.GetComponentInChildren<TMP_Text>() : null;
        if (nt != null)
        {
            nt.textWrappingMode = TextWrappingModes.NoWrap;
            nt.enableAutoSizing = true;
            nt.fontSizeMin = 11f;
            nt.fontSizeMax = 18f;
        }
        _panel.AddButton(v, "ui_btn_yellow", "REPLAY", 110f, -60f, () => AdManager.BreakPoint(AdPlacements.LevelEnd, false, Replay), null, 42f, 15f, false);
        _panel.AddButton(v, "ui_btn_blue", "LEVELS", 110f, 60f, () => AdManager.BreakPoint(AdPlacements.LevelEnd, false, GoLevelScene), null, 42f, 15f);
        _panel.AddButton(v, "ui_btn_red", "MAIN MENU", 230f, 0f, () => AdManager.BreakPoint(AdPlacements.LevelEnd, false, GoMenu), "ui_g_home", 42f, 15f);
        _panel.SetHeight(_panel.Y + 14f);
    }

    /// <summary>Yildizlar: ortadaki biraz yukarda ve buyuk, kazanilanlar sesle tek tek gelir (ucak / gemi sonucu da kullanir).</summary>
    public static void Stars(KitPanel p, RectTransform v, int count)
    {
        RectTransform starRow = UIKit.NewRect("Stars", v);
        UIKit.Place(starRow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(240f, 80f), new Vector2(0f, -58f));
        float[] xs = { -74f, 0f, 74f };
        float[] ys = { -8f, 4f, -8f };
        float[] sizes = { 58f, 72f, 58f };
        for (int i = 0; i < 3; i++)
        {
            Image slot = UIKit.NewIcon("Slot" + i, starRow, "ui_icon_star", sizes[i]);
            slot.color = new Color(0.15f, 0.12f, 0.1f, 0.45f);
            UIKit.Place(slot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(sizes[i], sizes[i]), new Vector2(xs[i], ys[i]));
            if (i >= count) continue;
            Image star = UIKit.NewIcon("Star" + i, starRow, "ui_icon_star", sizes[i]);
            UIKit.Place(star.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(sizes[i], sizes[i]), new Vector2(xs[i], ys[i]));
            float delay = 0.3f + i * 0.28f;
            p.StartCoroutine(KitPanel.PopElement(star.rectTransform, delay, 0.32f));
            p.StartCoroutine(StarSound(i, delay + 0.05f));
        }
    }

    private static void Chip(RectTransform chip, string icon, string text)
    {
        TMP_Text t = UIKit.NewText("Text", chip, text, 15f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Stretch(t.rectTransform);
        if (string.IsNullOrEmpty(icon)) return;
        Image ic = UIKit.NewIcon("Icon", chip, icon, 26f);
        UIKit.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 26f), new Vector2(8f, 0f));
        t.rectTransform.offsetMin = new Vector2(26f, 0f);
    }

    /// <summary>Kutucugun kosesine egik altin etiket (or. NEW BEST!).</summary>
    private static RectTransform Sticker(RectTransform parent, string text)
    {
        Image bg = UIKit.NewImage("Sticker", parent, UIKit.GetSprite("ui_round"), Gold);
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = 3f;
        RectTransform r = bg.rectTransform;
        UIKit.Place(r, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(74f, 20f), new Vector2(18f, 9f));      // sol ust kose: sureyi ve basligi kapatmaz
        r.localRotation = Quaternion.Euler(0f, 0f, 10f);
        TMP_Text t = UIKit.NewText("Text", r, text, 10f, UIKit.TitleColor);
        UIKit.Stretch(t.rectTransform);
        return r;
    }

    /// <summary>Kazanilan altin sifirdan sayarak yukselir, tikirtisiyla.</summary>
    public static IEnumerator CountCoins(TMP_Text text, int total, float delay)
    {
        text.text = Loc.T("+0 COINS", text.font);
        for (float t = 0f; t < delay; t += Time.unscaledDeltaTime) yield return null;
        const float dur = 0.6f;
        int shown = 0;
        float nextTick = 0f;
        for (float t = 0f; t < dur && text != null; t += Time.unscaledDeltaTime)
        {
            int n = Mathf.RoundToInt(total * Mathf.SmoothStep(0f, 1f, t / dur));
            if (n != shown)
            {
                shown = n;
                text.text = Loc.T("+" + n + " COINS", text.font);
                if (t >= nextTick) { Sfx.CarPop(); nextTick = t + 0.12f; }
            }
            yield return null;
        }
        if (text == null) yield break;
        text.text = Loc.T("+" + total + " COINS", text.font);
        Haptics.Light();
    }

    private static IEnumerator StarSound(int index, float delay)
    {
        float t = 0f;
        while (t < delay) { t += Time.unscaledDeltaTime; yield return null; }
        Sfx.Star(index);
    }

    private static IEnumerator Pulse(RectTransform r, float delay)
    {
        float t = 0f;
        while (t < delay) { t += Time.unscaledDeltaTime; yield return null; }
        while (r != null)
        {
            float s = 1f + 0.07f * Mathf.Sin(Time.unscaledTime * 6f);
            r.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
    }

    public void Close()
    {
        if (_panel != null) _panel.Close();
    }

    private void GoMenu() => Load(menuSceneName);

    private void GoLevelScene() => Load(levelSceneName);

    private void Replay() => Load(SceneManager.GetActiveScene().name);

    private void GoNextLevel()
    {
        if (_loading) return;

        int current = LevelProgression.GetCurrentLevel();
        int next = Mathf.Max(1, current + 1);
        string sceneToLoad = GameplaySceneResolver.ResolveGameplaySceneName(next, gameplaySceneName);

        // son level bittiyse sonraki sahne yok: level secim ekranina don
        if (string.IsNullOrWhiteSpace(sceneToLoad) || !Application.CanStreamedLevelBeLoaded(sceneToLoad))
        {
            Load(levelSceneName);
            return;
        }

        LevelProgression.UnlockLevel(next);
        LevelProgression.SetCurrentLevel(next);
        Load(sceneToLoad);
    }

    private void Load(string sceneName)
    {
        if (_loading || string.IsNullOrWhiteSpace(sceneName)) return;
        _loading = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }
}
