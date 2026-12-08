using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Editor kolayligi: Play'e basinca hangi sahne acik olursa olsun oyun ana menuden (Menuscenes) baslar.
/// Kapatmak/acmak icin: Tools > Play From Menu.
/// </summary>
[InitializeOnLoad]
public static class PlayFromMenuScene
{
    private const string MenuPath = "Tools/Play From Menu";
    private const string PrefKey = "SDTJ_PlayFromMenu";
    private const string ScenePath = "Assets/Scenes/Menuscenes.unity";

    static PlayFromMenuScene()
    {
        EditorApplication.delayCall += Apply;
    }

    private static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    private static void Apply()
    {
        EditorSceneManager.playModeStartScene = Enabled ? AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) : null;
    }

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        Enabled = !Enabled;
        Apply();
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }
}
