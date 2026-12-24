using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class LoadSceneOnClick : MonoBehaviour
{
    [SerializeField] private string sceneName;
    [SerializeField] private bool setCurrentLevelBeforeLoad;
    [SerializeField] private int currentLevelValue = 1;

    [Tooltip("Hedef bir gameplay sahnesiyse, oyuncunun kaldigi (acilmis en yuksek) levelden baslatir. " +
             "Son level de bittiyse son leveli acar.")]
    [SerializeField] private bool continueFromLastLevel = true;

    private Button _button;

    private void Awake()
    {
        _button = GetComponent<Button>();
        _button.onClick.AddListener(HandleClick);
    }

    private void OnDestroy()
    {
        if (_button != null) _button.onClick.RemoveListener(HandleClick);
    }

    private void HandleClick()
    {
        if (string.IsNullOrWhiteSpace(sceneName)) return;

        // ana menude ucak / gemi dunyasi seciliyse START / MAP o dunyanin ekranini acar
        if (WorldRouter.TryHandleSceneButton(sceneName)) return;

        string sceneToLoad = sceneName;

        if (continueFromLastLevel && GameplaySceneResolver.TryGetLevelFromSceneName(sceneName, out _))
        {
            int level = FindContinueLevel(sceneName, out string target);
            Lives.Gate(level, () =>         // can yoksa once can penceresi
            {
                LevelProgression.SetCurrentLevel(level);
                _button.interactable = false;
                SceneManager.LoadScene(target, LoadSceneMode.Single);
            });
            return;
        }
        else if (setCurrentLevelBeforeLoad)
        {
            LevelProgression.SetCurrentLevel(Mathf.Max(1, currentLevelValue));
        }

        _button.interactable = false;
        SceneManager.LoadScene(sceneToLoad, LoadSceneMode.Single);
    }

    /// <summary>
    /// Acilmis en yuksek levelden geriye dogru, sahnesi build'de olan ilk leveli bulur.
    /// </summary>
    private static int FindContinueLevel(string baseSceneName, out string sceneToLoad)
    {
        for (int level = LevelProgression.GetMaxUnlockedLevel(); level > 1; level--)
        {
            string candidate = GameplaySceneResolver.ResolveGameplaySceneName(level, baseSceneName);
            if (Application.CanStreamedLevelBeLoaded(candidate))
            {
                sceneToLoad = candidate;
                return level;
            }
        }

        sceneToLoad = GameplaySceneResolver.ResolveGameplaySceneName(1, baseSceneName);
        return 1;
    }
}
