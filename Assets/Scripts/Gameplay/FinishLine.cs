using UnityEngine;
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider2D))]
public sealed class FinishLine : MonoBehaviour
{
    [SerializeField] private string playerObjectName = "player";
    [SerializeField] private bool advanceLevel = true;
    [SerializeField] private bool openWinPanel = true;

    private bool _triggered;

    /// <summary>Bu bolumde bitise ulasildi (kazanma paneli henuz acilmamis olabilir).</summary>
    public static bool Reached { get; private set; }

    private void Awake() => Reached = false;

    private void OnValidate()
    {
        Collider2D c = GetComponent<Collider2D>();
        if (c != null) c.isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_triggered) return;
        if (other == null) return;

        GameObject hitGo = other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;
        if (!IsPlayer(hitGo, other)) return;

        GameplayTimerAndLevelUI timer = GameplayTimerAndLevelUI.Instance;
        // Oyun zaten bittiyse (sure doldu / carpisma) kazanma sayilmaz.
        if (timer != null && timer.IsEnded) return;

        _triggered = true;
        Reached = true;
        int completedLevel = LevelProgression.GetCurrentLevel();
        int earnedStars = 1;

        TopDownStepMove2D step = hitGo.GetComponentInParent<TopDownStepMove2D>();
        if (step != null)
        {
            step.StopMovement();
            step.enabled = false;
        }

        if (timer != null)
        {
            earnedStars = timer.GetEarnedStars();
            timer.MarkWon();
            Praise.Finish(WinFeat.Judge(completedLevel, earnedStars, timer.RemainingSeconds, timer.ElapsedSeconds));
        }

        // arac bitisten kendisi hizlanarak cikar (ambulansta sirenle), sonra kazanma paneli acilir
        StartCoroutine(ExitRun(step, completedLevel, earnedStars));
    }

    private System.Collections.IEnumerator ExitRun(TopDownStepMove2D step, int level, int earnedStars)
    {
        if (step != null)
        {
            Rigidbody2D rb = step.GetComponent<Rigidbody2D>();
            if (rb != null) rb.simulated = false;
            bool amb = LevelTier.IsRescue(level);
            if (amb) Sfx.Siren(); else Sfx.Whoosh();
            Transform t = step.transform;
            Collider2D pc = step.GetComponentInChildren<Collider2D>();
            float half = pc != null ? pc.bounds.extents.y : 0.6f;
            // hizlanarak ekranin ustunden (platform ters duruyorsa altindan) tamamen cikar; kazanma ekrani ondan sonra acilir
            float v = 2.5f, gone = 0f, puff = 0f;
            while (gone < MaxExit && !OffScreen(t.position + Vector3.down * half))
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                v += 13f * dt;
                gone += v * dt;
                puff -= dt;
                t.position += Vector3.up * (v * dt);
                if (puff <= 0f && gone < 2.5f)
                {
                    puff = 0.08f;
                    Fx.Puff(t.position + Vector3.down * half, Vector2.up, 2, 0.22f);
                }
                yield return null;
            }
        }

        if (openWinPanel)
        {
            WinPanelController win = FindFirstObjectByType<WinPanelController>(FindObjectsInactive.Include);
            if (win != null)
            {
                win.SetEarnedStars(earnedStars);
                win.Open();   // panel istatistikleri (ilk gecis, yeni yildiz) kayittan ONCE okur
            }
        }

        LevelProgression.MarkCompleted(level);
        LevelProgression.SetStars(level, earnedStars);
        if (advanceLevel) LevelProgression.UnlockLevel(level + 1);
    }

    private const float MaxExit = 9f;   // en fazla bu kadar (birim) gider

    private static bool OffScreen(Vector3 board)
    {
        // alttan cikarken arabanin tavani en son kaybolur
        Vector2? s = Board3D.BoardToScreen(board, BoardSpin.Flipped ? 1.8f : 0f);
        return s == null || (BoardSpin.Flipped ? s.Value.y < -Screen.height * 0.01f : s.Value.y > Screen.height * 1.02f);
    }

    private bool IsPlayer(GameObject go, Collider2D hitCollider)
    {
        if (go == null) return false;

        if (!string.IsNullOrWhiteSpace(playerObjectName))
        {
            Transform t = go.transform;
            if (t.name == playerObjectName) return true;
            if (t.root != null && t.root.name == playerObjectName) return true;
        }

        if (go.GetComponentInParent<TopDownStepMove2D>() != null) return true;
        if (hitCollider != null && hitCollider.GetComponentInParent<TopDownStepMove2D>() != null) return true;

        return false;
    }
}

