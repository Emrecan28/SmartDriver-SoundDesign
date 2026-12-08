using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ana menu duzenini (MenuLayout) sahneye KALICI olarak kurar; boylece Play'e basmadan da gorunur ve
/// Unity'de elle tasinabilir. Menuscenes acildiginda duzen yoksa kendiliginden kurulur.
/// Yeniden kurmak icin: Tools > Smart Driver > Ana Menuyu Yeniden Kur.
/// </summary>
[InitializeOnLoad]
public static class MenuLayoutBuilder
{
    private const string MenuSceneName = "Menuscenes";
    private const string FontPath = "Assets/Fonts/Bungee-Regular SDF.asset";

    static MenuLayoutBuilder()
    {
        EditorSceneManager.sceneOpened += (scene, mode) => EditorApplication.delayCall += AutoBuild;
        EditorApplication.delayCall += AutoBuild;
    }

    private static void AutoBuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        Scene scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != MenuSceneName) return;
        GameObject existing = MenuLayout.FindRoot(scene);
        if (existing != null)
        {
            if (MenuLayout.IsCurrent(existing)) return;
            // eski surum duzen: yenisiyle degistir (kullanicinin kaydedilmemis isi varsa kaydetmez)
            bool wasDirty = scene.isDirty;
            Object.DestroyImmediate(existing);
            Build(scene, !wasDirty);
            return;
        }
        Build(scene, true);
    }

    [MenuItem("Tools/Smart Driver/Ana Menuyu Yeniden Kur")]
    private static void Rebuild()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Ana menu duzeni Play modunda kurulamaz. Once Play'i durdur.");
            return;
        }
        Scene scene = EditorSceneManager.GetActiveScene();
        if (scene.name != MenuSceneName)
        {
            Debug.LogWarning("Once Menuscenes sahnesini ac.");
            return;
        }
        GameObject old = MenuLayout.FindRoot(scene);
        if (old != null) Undo.DestroyObjectImmediate(old);
        Build(scene, false);
    }

    private static void Build(Scene scene, bool autoSave)
    {
        bool wasDirty = scene.isDirty;
        RectTransform canvas = MenuLayout.FindMenuCanvas(scene);
        if (canvas == null)
        {
            Debug.LogWarning("Menuscenes icinde Canvas bulunamadi; ana menu duzeni kurulamadi.");
            return;
        }

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        GameObject root = MenuLayout.Build(canvas, font);
        if (root == null) return;
        Undo.RegisterCreatedObjectUndo(root, "Ana Menu Duzeni");

        foreach (Component c in root.GetComponentsInChildren<Component>(true)) EditorUtility.SetDirty(c);
        foreach (string n in new[] { MenuLayout.MapButtonName, MenuLayout.StartButtonName, MenuLayout.SettingsButtonName, MenuLayout.LogoName })
        {
            Transform t = MenuLayout.FindDeep(canvas, n);
            if (t == null) continue;
            foreach (Component c in t.GetComponents<Component>()) EditorUtility.SetDirty(c);
            EditorUtility.SetDirty(t.gameObject);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        if (autoSave && !wasDirty) EditorSceneManager.SaveScene(scene);
        Debug.Log("Smart Driver: ana menu duzeni sahneye kuruldu (ayarlar sol ust, coin sag ust, alt sira MAP | DRIVE | GARAGE).");
    }
}
