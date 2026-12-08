using UnityEditor;
using UnityEngine;

/// <summary>
/// Garajdan cikarilan eski 10. arabanin (VORTEX) dosyalarini bir kez temizler: dosyalar silinmez,
/// isletim sisteminin cop kutusuna tasinir (geri alinabilir). Dosyalar yoksa hicbir sey yapmaz.
/// </summary>
[InitializeOnLoad]
public static class RemoveOldCarAssets
{
    private static readonly string[] Paths =
    {
        "Assets/Resources/Car3D/Models/c_goldenace.bytes",
        "Assets/Resources/Car3D/Models/c_goldenace_hi.bytes",
        "Assets/Resources/Garage/Cars/car_goldenace.png",
    };

    static RemoveOldCarAssets()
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
        if (n > 0) Debug.Log("[Cleanup] Old car VORTEX: " + n + " file(s) moved to the trash.");
    }
}
