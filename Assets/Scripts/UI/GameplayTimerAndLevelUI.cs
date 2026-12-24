using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class GameplayTimerAndLevelUI : MonoBehaviour
{
    public static GameplayTimerAndLevelUI Instance { get; private set; }

    [SerializeField] private TMP_Text timeText;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private int baseSeconds = 60;
    [SerializeField] private int extraSecondsPerLevel = 30;
    [Tooltip("Bir levelin alabilecegi en uzun sure (saniye). Ileri levellerde surenin anlamsiz uzamasini engeller.")]
    [SerializeField] private int maxSeconds = 300;
    [SerializeField] private LosePanelController losePanel;
    [Tooltip("Acikken level numarasi sahne adindan okunur (Gameplayscene = 1, Gameplayscene_Level3 = 3). Sahneyi editorde direkt acip test ederken yildizlar/sure dogru levele yazilir.")]
    [SerializeField] private bool syncLevelFromSceneName = true;

    private float _remaining;
    private float _outOfMovesTimer;
    private int _totalSeconds;
    private int _starSeconds;          // yildiz esikleri hep tasarim suresine gore (ek sure yildizi kolaylastirmaz)
    private int _continues;            // bu denemede kac kez "devam" edildi (fiyat her seferinde artar)
    private bool _stepWasEnabled;
    private bool[] _dpadWasEnabled;
    private int _lastShownSecond = int.MinValue;
    private bool _ended;

    public bool IsEnded => _ended;

    /// <summary>Kilavuz (ilk bolumler) adim adim anlatirken sure islemez.</summary>
    public static bool Hold;
    public float RemainingSeconds => Mathf.Max(0f, _remaining);
    public int TotalSeconds => _totalSeconds;
    public float ElapsedSeconds => Mathf.Max(0f, _totalSeconds - _remaining);

    /// <summary>
    /// Sahnedeki eski sure/level yazilarini gizler (yeni ust bar GameHud bunlari gosteriyor).
    /// Yazilar arka plan gorselinin icindeyse o gorsel de gizlenir.
    /// </summary>
    public void HideLegacyUi()
    {
        HideText(timeText);
        HideText(levelText);
    }

    private static void HideText(TMP_Text t)
    {
        if (t == null) return;
        Transform parent = t.transform.parent;
        bool parentIsPlate = parent != null && parent.GetComponent<Canvas>() == null && parent.GetComponent<UnityEngine.UI.Image>() != null;
        if (parentIsPlate) parent.gameObject.SetActive(false);
        else t.gameObject.SetActive(false);
    }

    private TopDownStepMove2D _stepMove;
    private VirtualDpadButton[] _dpadButtons;

    private void Awake()
    {
        Instance = this;
        Hold = false;

        if (syncLevelFromSceneName &&
            !GeneratedLevels.IsGenerated(LevelProgression.GetCurrentLevel()) &&
            GameplaySceneResolver.TryGetLevelFromSceneName(SceneManager.GetActiveScene().name, out int sceneLevel) &&
            sceneLevel != LevelProgression.GetCurrentLevel())
        {
            LevelProgression.SetCurrentLevel(sceneLevel);
        }

        _stepMove = FindFirstObjectByType<TopDownStepMove2D>();
        _dpadButtons = FindObjectsByType<VirtualDpadButton>(FindObjectsSortMode.None);
        if (losePanel == null) losePanel = FindFirstObjectByType<LosePanelController>(FindObjectsInactive.Include);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Lives.LeaveAttempt();          // yarida birakildiysa (en az bir hamle yapilmissa) can gider
    }

    private void Start()
    {
        int level = LevelProgression.GetCurrentLevel();
        _starSeconds = Mathf.Clamp(baseSeconds + (level - 1) * extraSecondsPerLevel, 1, Mathf.Max(1, maxSeconds));
        if (GeneratedLevels.IsGenerated(level)) _starSeconds = GeneratedLevels.TimeLimit(level); // zor bolumlere daha fazla sure
        // oyuncuya gore: bu levelde takildiysa %40'a kadar ek sure, cok rahat geciyorsa en fazla %10 az
        _totalSeconds = AdaptiveDifficulty.ScaleRounded(_starSeconds, AdaptiveDifficulty.Puzzle, level, 0.4f, 0.1f, 5);
        _remaining = _totalSeconds;
        AdManager.LevelStart(AdaptiveDifficulty.Puzzle, level);
        Lives.BeginAttempt(level);
        if (!Lives.CanPlay(level))
        {
            // normalde bolume girmeden sorulur; baska bir yoldan gelindiyse burada durur
            Time.timeScale = 0f;
            Lives.Gate(level, () => Time.timeScale = 1f, () => { Time.timeScale = 1f; SceneManager.LoadScene("LevelScenes"); }, 960);
        }

        if (levelText != null) levelText.text = "Level " + level;
        UpdateTimeText(force: true);
    }

    private void Update()
    {
        if (_ended) return;
        if (Time.timeScale <= 0f) return;

        // hamle hakki bitti: son hamle bitsin, bitise ulasilmadiysa kaybet
        if (GameStats.OutOfMoves)
        {
            bool busy = (_stepMove != null && _stepMove.IsMoving) || PuzzleCarController.AnyMoving;
            _outOfMovesTimer = busy ? 0f : _outOfMovesTimer + Time.unscaledDeltaTime;
            if (_outOfMovesTimer > 0.6f)
            {
                TriggerLose(LoseReason.OutOfMoves);
                return;
            }
        }

        if (Hold || GameplayStartSfx.Playing || BoardSpin.Locked) { UpdateTimeText(force: false); return; }
        _remaining -= Time.deltaTime;
        if (_remaining <= 0f)
        {
            _remaining = 0f;
            UpdateTimeText(force: true);
            TriggerLose(LoseReason.Timeout);
            return;
        }

        UpdateTimeText(force: false);
    }

    private void UpdateTimeText(bool force)
    {
        if (timeText == null) return;

        int sec = Mathf.CeilToInt(_remaining);
        if (!force && sec == _lastShownSecond) return;
        _lastShownSecond = sec;

        if (sec < 60)
        {
            timeText.text = "00:" + sec.ToString("00");
            return;
        }

        int m = sec / 60;
        int s = sec % 60;
        timeText.text = m.ToString("00") + ":" + s.ToString("00");
    }

    public void TriggerLose() => TriggerLose(LoseReason.Timeout);

    /// <summary>Guclendirici: bu bolumun suresine ekler (yildiz esikleri degismez).</summary>
    public void AddSeconds(float seconds)
    {
        if (_ended || seconds <= 0f) return;
        _remaining += seconds;
        _totalSeconds += Mathf.RoundToInt(seconds);
        UpdateTimeText(force: true);
    }

    /// <summary>Bitis cizgisine ulasildi: sure durur, sonradan kaybetme tetiklenemez.</summary>
    public void MarkWon()
    {
        _ended = true;
        Lives.WinAttempt();
    }

    public int GetEarnedStars()
    {
        int shown = Mathf.Clamp(Mathf.CeilToInt(_remaining), 0, _totalSeconds);
        int elapsed = Mathf.Max(0, _totalSeconds - shown);
        int baseSec = _starSeconds > 0 ? _starSeconds : _totalSeconds;
        int threeStarLimit = Mathf.Max(1, Mathf.FloorToInt(baseSec / 3f));
        int twoStarLimit = Mathf.Max(threeStarLimit + 1, Mathf.FloorToInt((baseSec * 2f) / 3f));

        if (elapsed <= threeStarLimit) return 3;
        if (elapsed <= twoStarLimit) return 2;
        return 1;
    }

    public void TriggerLose(LoseReason reason)
    {
        if (_ended) return;
        _ended = true;

        if (reason == LoseReason.Crashed && UIAudioManager.Instance != null) UIAudioManager.Instance.PlayCrash();

        if (_stepMove != null)
        {
            _stepWasEnabled = _stepMove.enabled;
            _stepMove.StopMovement();
            _stepMove.enabled = false;
        }

        if (_dpadButtons != null)
        {
            _dpadWasEnabled = new bool[_dpadButtons.Length];
            for (int i = 0; i < _dpadButtons.Length; i++)
            {
                if (_dpadButtons[i] == null) continue;
                _dpadWasEnabled[i] = _dpadButtons[i].enabled;
                _dpadButtons[i].enabled = false;
            }
        }

        Time.timeScale = 0f;

        if (reason == LoseReason.Crashed)
        {
            // carpismayi hissettir: sarsinti + kirmizi flas + titresim, panel kisa bir an sonra
            Fx.Shake(0.22f, 0.4f);
            Fx.Flash(new Color(1f, 0.15f, 0.1f, 0.38f), 0.35f);
            GameSettings.Vibrate();
            FxRunner.Get().StartCoroutine(OpenLoseDelayed(reason, 0.65f));
            return;
        }

        if (TryOfferContinue(reason)) return;
        OpenLose(reason);
    }

    /// <summary>
    /// "Devam" teklifi (cok kisa denemelerde yok): hamle bittiyse +hamle, sure bittiyse +sure, carptiysa +kalkan.
    /// Ilk seferde reklamla, her seferinde altinla (tekrarinda pahali). Tahta oldugu gibi kalir.
    /// Vazgecerse normal kaybetme paneli acilir ve (6. bolumden itibaren) bir can gider.
    /// </summary>
    private bool TryOfferContinue(LoseReason reason)
    {
        bool crash = reason == LoseReason.Crashed;
        if (!crash && ElapsedSeconds < 15f) return false;
        bool moves = reason == LoseReason.OutOfMoves;
        int level = LevelProgression.GetCurrentLevel();

        int extraMoves = moves ? Mathf.Clamp(Mathf.CeilToInt(GameStats.MoveLimit * 0.15f / 5f) * 5, 5, 15) : 0;
        int extraSec = moves || crash ? 0 : Mathf.Clamp(Mathf.CeilToInt(_starSeconds * 0.2f / 5f) * 5, 20, 60);
        int shields = crash ? Economy.C.continueShields : 0;
        string title = crash ? "YOU CRASHED!" : !moves ? "TIME'S UP!" : GeneratedLevels.IsVolcano(level) ? "LAVA REACHED THE ROAD!" : "OUT OF MOVES!";
        string gain = crash ? "+" + shields + " SHIELDS" : moves ? "+" + extraMoves + " MOVES" : "+" + extraSec + " SECONDS";
        return ContinuePanel.Show(reason, title, gain, _continues, AdaptiveDifficulty.LevelFails(AdaptiveDifficulty.Puzzle, level),
            () => Continue(extraMoves, extraSec, shields), () => OpenLose(reason));
    }

    private void Continue(int extraMoves, int extraSec, int shields)
    {
        if (this == null) return;
        _continues++;
        GameStats.RestoreShields(shields);
        // baska bir sinir da tukenmek uzereyse o da toparlanir: odenen "devam" hemen bosa gitmesin
        extraMoves = Mathf.Max(extraMoves, GameStats.HasMoveLimit ? 5 - GameStats.MovesLeft : 0);
        extraSec = Mathf.Max(extraSec, Mathf.CeilToInt(20f - _remaining));
        if (extraMoves > 0) GameStats.AddBonusMoves(extraMoves);
        if (extraSec > 0)
        {
            _remaining += extraSec;
            _totalSeconds += extraSec;
        }
        _outOfMovesTimer = 0f;
        _ended = false;
        if (_stepMove != null) _stepMove.enabled = _stepWasEnabled;
        if (_dpadButtons != null && _dpadWasEnabled != null)
        {
            for (int i = 0; i < _dpadButtons.Length && i < _dpadWasEnabled.Length; i++)
            {
                if (_dpadButtons[i] != null) _dpadButtons[i].enabled = _dpadWasEnabled[i];
            }
        }
        Time.timeScale = 1f;
        UpdateTimeText(force: true);
        Sfx.Celebrate();
    }

    private System.Collections.IEnumerator OpenLoseDelayed(LoseReason reason, float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        if (this == null || TryOfferContinue(reason)) yield break;
        OpenLose(reason);
    }

    private void OpenLose(LoseReason reason)
    {
        LevelProgression.BreakStreak();
        bool lifeLost = Lives.FailAttempt();
        if (losePanel != null) losePanel.Open(reason, lifeLost);
        else if (timeText != null) timeText.text = "GAME OVER";
    }
}

