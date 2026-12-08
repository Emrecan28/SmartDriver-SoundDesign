using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Araba bulmaca bolumlerinin kilavuz giris noktasi. MobileBootstrap her gameplay sahnesi acildiginda
/// TryStart() cagirir; asil isi CarPuzzleCoach yapar (ilk bolumlerde adim adim anlatim, bosta tepkiler,
/// takilinca yardim). Kilavuz Ayarlar > TIPS ile kapatilabilir.
/// </summary>
public sealed class TutorialHand : MonoBehaviour
{
    public static void TryStart()
    {
        if (!GameplaySceneResolver.TryGetLevelFromSceneName(SceneManager.GetActiveScene().name, out int level))
            level = LevelProgression.GetCurrentLevel();
        if (FindFirstObjectByType<TopDownStepMove2D>() == null) return;
        CarPuzzleCoach.Begin(level);
    }
}
