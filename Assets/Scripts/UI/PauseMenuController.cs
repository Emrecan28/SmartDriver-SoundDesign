using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Oyun ici pause menusu. Sahnedeki eski pause butonu ve paneli ("w") gizlenir;
/// ust bardaki pause butonu (GameHud) Open() cagirir ve ortak stilde panel acilir.
/// </summary>
[DisallowMultipleComponent]
public sealed class PauseMenuController : MonoBehaviour
{
    private const int SortingOrder = 900;

    [SerializeField] private string panelObjectName = "w";
    [SerializeField] private string menuSceneName = "Menuscenes";

    private KitPanel _panel;
    private bool _loading;
    private TopDownStepMove2D _stepMove;
    private VirtualDpadButton[] _dpadButtons;

    public bool IsOpen => _panel != null;

    private void Awake()
    {
        // eski panel ve butonun gorseli: yeni ust bar ve panel kullaniliyor
        Transform oldPanel = UIPanelUtil.FindChild(transform, panelObjectName);
        if (oldPanel != null) oldPanel.gameObject.SetActive(false);
        Graphic g = GetComponent<Graphic>();
        if (g != null) g.enabled = false;
        Button b = GetComponent<Button>();
        if (b != null) b.enabled = false;

        _stepMove = FindFirstObjectByType<TopDownStepMove2D>();
        _dpadButtons = FindObjectsByType<VirtualDpadButton>(FindObjectsSortMode.None);
        SetPaused(false);
    }

    public void Open()
    {
        if (_panel != null || _loading) return;
        // oyun bittiyse (kazanma/kaybetme paneli acikken) pause acilmasin
        if (GameplayTimerAndLevelUI.Instance != null && GameplayTimerAndLevelUI.Instance.IsEnded) return;
        if (FindFirstObjectByType<TutorialHand>() != null) return;

        SetPaused(true);

        _panel = KitPanel.Create("PausePanel", SortingOrder, "PAUSED", true, false, Resume);
        _panel.Closed = () => _panel = null;
        RectTransform v = _panel.NewView("Main");
        _panel.Y = KitPanel.TopPad + 2f;

        int level = LevelProgression.GetCurrentLevel();
        _panel.AddLabel(v, "LEVEL " + level, 15f, 20f, new Color(1f, 1f, 1f, 0.85f));
        _panel.Y += 2f;
        _panel.AddButton(v, "ui_btn_green", "RESUME", 220f, 0f, Resume, "ui_g_play", 46f, 18f);
        _panel.AddButton(v, "ui_btn_yellow", "RESTART", 220f, 0f, Restart, "ui_g_restart", 46f, 18f);
        _panel.AddButton(v, "ui_btn_blue", "SETTINGS", 220f, 0f, GoSettings, "ui_g_gear", 46f, 18f);
        _panel.AddButton(v, "ui_btn_red", "MAIN MENU", 220f, 0f, GoMenu, "ui_g_home", 46f, 18f);
        _panel.SetHeight(_panel.Y + 16f);
    }

    public void Resume()
    {
        if (_panel != null) _panel.Close();
        _panel = null;
        SetPaused(false);
    }

    public void Close() => Resume();

    /// <summary>Ayni leveli bastan baslatir.</summary>
    public void Restart()
    {
        if (_loading) return;
        _loading = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name, LoadSceneMode.Single);
    }

    public void GoMenu()
    {
        if (_loading) return;
        _loading = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(menuSceneName, LoadSceneMode.Single);
    }

    /// <summary>Ayarlari oyundan cikmadan, pause menusunun ustunde acar.</summary>
    public void GoSettings()
    {
        if (_loading) return;
        SettingsPanel.Show(true);
    }

    private void SetPaused(bool paused)
    {
        Time.timeScale = paused ? 0f : 1f;

        if (_stepMove != null) _stepMove.enabled = !paused;

        if (_dpadButtons != null)
        {
            for (int i = 0; i < _dpadButtons.Length; i++)
            {
                if (_dpadButtons[i] != null) _dpadButtons[i].enabled = !paused;
            }
        }
    }
}
