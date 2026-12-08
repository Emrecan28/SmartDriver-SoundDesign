using UnityEditor;

/// <summary>
/// Acilis: Unity'nin "Made with Unity" acilis ekrani (koyu zemin + logo, ~2 sn bekletir) kapali; telefonda oyun
/// dogrudan menuyle acilir. Editorde bir kez uygulanir (ayar zaten kapaliysa dokunmaz).
/// </summary>
[InitializeOnLoad]
public static class SplashSetup
{
    static SplashSetup()
    {
        EditorApplication.delayCall += Apply;
    }

    private static void Apply()
    {
        if (!PlayerSettings.SplashScreen.show) return;
        PlayerSettings.SplashScreen.show = false;
        AssetDatabase.SaveAssets();
    }
}
