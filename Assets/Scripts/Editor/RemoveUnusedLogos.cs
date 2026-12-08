using UnityEditor;
using UnityEngine;

/// <summary>
/// Kullanilmayan ucak / gemi logo denemelerini bir kez temizler (Resources icinde kalip oyunu buyutmesin):
/// dosyalar silinmez, isletim sisteminin cop kutusuna tasinir (geri alinabilir). Dosyalar yoksa hicbir sey yapmaz.
/// </summary>
[InitializeOnLoad]
public static class RemoveUnusedLogos
{
    private static readonly string[] Paths =
    {
        "Assets/Resources/Worlds/UI/logo_plane.png",
        "Assets/Resources/Worlds/UI/logo_ship.png",
    };

    static RemoveUnusedLogos()
    {
        EditorApplication.delayCall += Run;
    }

    private static void Run()
    {
        int n = 0;
        foreach (string p in Paths)
        {
            if (AssetDatabase.LoadMainAssetAtPath(p) == null && !System.IO.File.Exists(p)) continue;
            if (AssetDatabase.MoveAssetToTrash(p)) n++;
        }
        if (n > 0) Debug.Log("[Cleanup] Unused world logos: " + n + " file(s) moved to the trash.");
    }
}
