using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ekran uyumu ayarlari (tum telefonlar, iPad, Android tablet / katlanabilir). Proje acildiginda bir kez
/// kendiliginden uygulanir; menuden tekrar uygulanabilir: Smart Driver > Developer > Apply Display Settings.
///  - Sadece dikey (portre) yonlendirme, iPad'de tam ekran
///  - Android uygulama kategorisi "game": Android 16 tabletlerde ve katlanabilirlerin ic ekraninda dikey kilidi korur
///  - Android ekran orani "native": 21:9 ve daha uzun ekranlarda siyah bant yok
///  - Android kamera deligi / centik: iPhone'daki gibi tam ekran (arayuz Screen.safeArea'yi zaten hesaba katiyor)
/// Yayin oncesi ayarlara (paket adi, hedef API, AAB, imza) dokunmaz.
/// </summary>
[InitializeOnLoad]
public static class DisplaySettingsSetup
{
    private const string DoneKey = "SmartDriver.DisplaySettings.v1";

    static DisplaySettingsSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(DoneKey + "." + Application.dataPath, false)) return;
            Apply();
            EditorPrefs.SetBool(DoneKey + "." + Application.dataPath, true);
        };
    }

    [MenuItem("Smart Driver/Developer/Apply Display Settings", false, 81)]
    public static void Apply()
    {
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = false;
        PlayerSettings.allowedAutorotateToLandscapeRight = false;
        PlayerSettings.iOS.requiresFullScreen = true;
        PlayerSettings.Android.renderOutsideSafeArea = true;

        SetStatic("androidIsGame", true);
        SetStatic("appCategory", "game");

        try
        {
            Object o = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
            if (o != null)
            {
                SerializedObject ps = new SerializedObject(o);
                SerializedProperty ar = ps.FindProperty("androidSupportedAspectRatio");
                if (ar != null) ar.intValue = 2;   // native aspect ratio
                ps.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[DisplaySettings] Aspect ratio not set: " + e.Message);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[DisplaySettings] Portrait only, iPad full screen, Android category = game, native aspect ratio, edge-to-edge applied.");
    }

    private static void SetStatic(string name, object value)
    {
        PropertyInfo p = typeof(PlayerSettings.Android).GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (p == null || !p.CanWrite) return;
        try
        {
            if (p.PropertyType == typeof(string)) p.SetValue(null, value.ToString());
            else if (p.PropertyType == typeof(bool) && value is bool) p.SetValue(null, value);
            else if (p.PropertyType.IsEnum)
            {
                foreach (object e in System.Enum.GetValues(p.PropertyType))
                    if (string.Equals(e.ToString(), value.ToString(), System.StringComparison.OrdinalIgnoreCase)) { p.SetValue(null, e); break; }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[DisplaySettings] " + name + " not set: " + e.Message);
        }
    }
}
