using UnityEditor;
using UnityEngine;

/// <summary>
/// Eski havalimani / liman bulmaca bolumleri (ve eski 2D pilot / kaptan kariyerleri) kaldirildi: yerlerini 3D kariyer
/// gorevleri aldi. Bu betik ilgili kod dosyalarini ve kaynaklari (seviye json'lari, eski sprite / ses klasorleri)
/// bir kez cop kutusuna tasir; oyun boyutu kuculur. Dosyalar zaten yoksa hicbir sey yapmaz.
/// </summary>
[InitializeOnLoad]
public static class RemoveWorldPuzzle
{
    private static readonly string[] Paths =
    {
        "Assets/Scripts/Worlds/PilotGame.cs",
        "Assets/Scripts/Worlds/CaptainGame.cs",
        "Assets/Scripts/Worlds/WorldPuzzleGame.cs",
        "Assets/Scripts/Worlds/WorldPuzzleGame-1.cs",
        "Assets/Scripts/Worlds/WorldRules.cs",
        "Assets/Scripts/Worlds/WorldLevels.cs",
        "Assets/Scripts/Worlds/WorldLevelSelect.cs",
        "Assets/Scripts/Car3D/WorldPuzzle3D.cs",
        "Assets/Scripts/Guide/Guide-1.cs",
        "Assets/Scripts/Guide/GuideTips.cs",
        "Assets/Resources/Worlds/plane_levels.json",
        "Assets/Resources/Worlds/ship_levels.json",
        "Assets/Resources/Worlds/Boards",
        "Assets/Resources/Worlds/Pilot",
        "Assets/Resources/Worlds/Sea",
        "Assets/Resources/Worlds/Sprites",
        "Assets/Resources/Worlds/Audio",
        "Assets/Resources/Worlds/UI/map_bg_plane.png",
        "Assets/Resources/Worlds/UI/map_bg_ship.png",
        "Assets/Resources/Worlds/UI/ui_g_hint.png",
        "Assets/Resources/Worlds/UI/ui_g_undo.png",
    };

    static RemoveWorldPuzzle()
    {
        EditorApplication.delayCall += Run;
    }

    private static void Run()
    {
        int n = 0;
        foreach (string p in Paths)
        {
            bool exists = AssetDatabase.IsValidFolder(p) || AssetDatabase.LoadAssetAtPath<Object>(p) != null;
            if (!exists) continue;
            if (AssetDatabase.MoveAssetToTrash(p)) n++;
        }
        // eski teshis ciktilari (proje kok klasorunde, oyuna girmez ama klasoru kirletir)
        string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));
        foreach (string f in new[] { "Car3D_diag.txt", "Car3D_diag_a.png", "Car3D_diag_b_nopost.png", "Car3D_diag_c_only3d.png" })
        {
            string full = System.IO.Path.Combine(root, f);
            if (System.IO.File.Exists(full)) { System.IO.File.Delete(full); n++; }
        }
        if (n > 0)
        {
            AssetDatabase.Refresh();
            Debug.Log("[Cleanup] Eski bulmaca dunyasi kaldirildi: " + n + " dosya / klasor cop kutusuna tasindi.");
        }
    }
}
