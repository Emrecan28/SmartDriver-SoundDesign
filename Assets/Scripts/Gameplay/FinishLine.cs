using UnityEngine;
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider2D))]
public sealed class FinishLine : MonoBehaviour
{
    [SerializeField] private string playerObjectName = "player";
    [SerializeField] private bool advanceLevel = true;
    [SerializeField] private bool openWinPanel = true;

    private bool _triggered;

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
        }

        if (openWinPanel)
        {
            WinPanelController win = FindFirstObjectByType<WinPanelController>(FindObjectsInactive.Include);
            if (win != null)
            {
                win.SetEarnedStars(earnedStars);
                win.Open();
            }
        }

        LevelProgression.MarkCompleted(completedLevel);
        LevelProgression.SetStars(completedLevel, earnedStars);

        if (advanceLevel)
        {
            int next = completedLevel + 1;
            LevelProgression.UnlockLevel(next);
        }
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

