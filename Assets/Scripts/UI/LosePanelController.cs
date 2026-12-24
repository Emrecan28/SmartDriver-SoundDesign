using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Kaybedince acilan panel (carpisma veya sure bitti). Sahnedeki eski panel artik gosterilmez;
/// ortak stilde (DEFEAT afisi, sebep, butonlar) yeni panel kurulur.
/// GameplayTimerAndLevelUI.TriggerLose -> Open(reason) cagirir.
/// </summary>
[DisallowMultipleComponent]
public sealed class LosePanelController : MonoBehaviour
{
    private const int SortingOrder = 950;

    [SerializeField] private string menuSceneName = "Menuscenes";
    [SerializeField] private string levelSceneName = "LevelScenes";
    [SerializeField] private string gameplaySceneName = "Gameplayscene";

    private KitPanel _panel;
    private bool _loading;

    public void Open() => Open(LoseReason.Timeout);

    /// <param name="lifeLost">Bu kayip bir can goturdu mu (kalpler gosterilir, giden kalp kirilir).</param>
    public void Open(LoseReason reason, bool lifeLost = false)
    {
        if (_panel != null) return;
        int level = LevelProgression.GetCurrentLevel();
        AdManager.LevelFail("puzzle", level, reason.ToString());
        AdaptiveDifficulty.Record(AdaptiveDifficulty.Puzzle, level, false);
        int fails = AdaptiveDifficulty.LevelFails(AdaptiveDifficulty.Puzzle, level);
        Time.timeScale = 0f;
        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayLose();

        bool crashed = reason == LoseReason.Crashed;
        bool noMoves = reason == LoseReason.OutOfMoves;
        string title = crashed ? "YOU CRASHED!" : noMoves ? "OUT OF MOVES!" : "TIME'S UP!";
        string detail = crashed ? "YOU DROVE INTO CARS 3 TIMES. CLEAR THE ROAD FIRST!"
            : noMoves ? "YOU USED ALL YOUR MOVES. TRY A SHORTER WAY!"
            : "THE CLOCK RAN OUT. BE A BIT FASTER!";

        _panel = KitPanel.Create("LosePanel", SortingOrder, null, false, false, null, "ui_panel_purple");
        _panel.Closed = () => _panel = null;
        _panel.SetBanner(false, 270f);
        RectTransform v = _panel.NewView("Main");

        Image icon = UIKit.NewIcon("Icon", v, noMoves ? "ui_icon_danger" : "ui_icon_timer", 70f);
        if (crashed) icon.sprite = MonetArt.Shield(false);
        UIKit.Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(70f, 70f), new Vector2(0f, -56f));
        _panel.StartCoroutine(KitPanel.PopElement(icon.rectTransform, 0.25f, 0.32f));

        _panel.Y = 134f;
        _panel.AddLabel(v, title, 22f, 28f, Color.white);
        TMP_Text sub = _panel.AddLabel(v, detail, 12f, 32f, new Color(1f, 1f, 1f, 0.85f));
        sub.enableAutoSizing = true;
        sub.fontSizeMin = 9f;
        sub.fontSizeMax = 12f;
        if (lifeLost || Lives.Costs(level)) LivesPanel.Hearts(_panel, v, Lives.Count, 28f, lifeLost ? Lives.Count : -1);

        // oyuncuya acikca soylenir: ayni bolumde takildiysa sonraki deneme biraz daha kolay
        if (AdaptiveDifficulty.Help(AdaptiveDifficulty.Puzzle, level) > 0f)
            _panel.AddLabel(v, GameStats.HasMoveLimit ? "NEXT TRY: EXTRA MOVES AND TIME" : "NEXT TRY: EXTRA TIME", 11f, 18f, new Color(0.55f, 1f, 0.6f, 1f));

        _panel.Y += 8f;
        _panel.AddButton(v, "ui_btn_green", "TRY AGAIN", 230f, 0f, () => Lives.Gate(level, () => AdManager.BreakPoint(AdPlacements.LevelEnd, true, Retry), null, SortingOrder + 10), "ui_g_restart", 50f, 20f);
        // 3 kez ust uste takildiysa: istege bagli, odullu "bolumu atla" (yildizsiz gecer, sonra donup oynanabilir)
        if (fails >= 3 && SceneExists(level + 1))
            RewardedAdController.AddRewardedButton(_panel, v, AdPlacements.SkipLevel, "SKIP LEVEL", SkipLevel, 230f, 44f, 17f);
        _panel.AddButton(v, "ui_btn_blue", "LEVELS", 110f, -60f, () => AdManager.BreakPoint(AdPlacements.LevelEnd, true, GoLevelScene), null, 42f, 15f, false);
        _panel.AddButton(v, "ui_btn_red", "MENU", 110f, 60f, () => AdManager.BreakPoint(AdPlacements.LevelEnd, true, GoMenu), null, 42f, 15f);
        _panel.SetHeight(_panel.Y + 14f);
    }

    public void Close()
    {
        if (_panel != null) _panel.Close();
    }

    private void GoMenu() => Load(menuSceneName);

    private void GoLevelScene() => Load(levelSceneName);

    private bool SceneExists(int level)
    {
        string s = GameplaySceneResolver.ResolveGameplaySceneName(level, gameplaySceneName);
        return !string.IsNullOrWhiteSpace(s) && Application.CanStreamedLevelBeLoaded(s);
    }

    private void SkipLevel()
    {
        int next = LevelProgression.GetCurrentLevel() + 1;
        if (!SceneExists(next)) { GoLevelScene(); return; }
        LevelProgression.UnlockLevel(next);
        LevelProgression.SetCurrentLevel(next);
        if (!Lives.CanPlay(next)) Lives.Add(1);     // reklam izledi: bolume girmek icin ikinci bir reklam istenmez
        Load(GameplaySceneResolver.ResolveGameplaySceneName(next, gameplaySceneName));
    }

    private void Retry()
    {
        int level = LevelProgression.GetCurrentLevel();
        Load(GameplaySceneResolver.ResolveGameplaySceneName(level, gameplaySceneName));
    }

    private void Load(string sceneName)
    {
        if (_loading || string.IsNullOrWhiteSpace(sceneName)) return;
        _loading = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }
}
