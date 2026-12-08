using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 3D ucus modu icin gercek 3D renderer'i (URP Universal Renderer) hazirlar:
///  * Assets/Settings/FlightRenderer.asset olusturur ve UniversalRP.asset'in renderer listesine ekler
///    (menuler eskisi gibi 2D renderer ile cizilir; sadece ucus kamerasi bu renderer'i kullanir).
///  * Golge / kenar yumusatma (MSAA) kalitesini yukseltir.
///  * Calisma anindaki kamera hangi sirayi kullanacagini Resources/Flight/FlightRendererIndex.txt'den okur.
/// Editor her acildiginda / derlendiginde kendiliginden calisir; Smart Driver > Developer > Setup 3D Flight Renderer ile de calistirilabilir.
/// </summary>
[InitializeOnLoad]
public static class FlightRendererSetup
{
    private const string RendererPath = "Assets/Settings/FlightRenderer.asset";
    private const string IndexPath = "Assets/Resources/Flight/FlightRendererIndex.txt";
    private const string PostProcessGuid = "41439944d30ece34e96484bdb6645b55";

    static FlightRendererSetup()
    {
        EditorApplication.delayCall += () => Run(false);
    }

    [MenuItem("Smart Driver/Developer/Setup 3D Flight Renderer", false, 80)]
    private static void RunMenu() => Run(true);

    private static void Run(bool verbose)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        UniversalRenderPipelineAsset urp = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null) urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
        if (urp == null)
        {
            string[] guids = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset");
            if (guids.Length > 0) urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }
        if (urp == null) { if (verbose) Debug.LogWarning("[Flight3D] URP asset bulunamadi."); return; }

        // 1) renderer verisi
        UniversalRendererData data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<UniversalRendererData>();
            data.name = "FlightRenderer";
            string ppPath = AssetDatabase.GUIDToAssetPath(PostProcessGuid);
            PostProcessData pp = string.IsNullOrEmpty(ppPath) ? null : AssetDatabase.LoadAssetAtPath<PostProcessData>(ppPath);
            if (pp != null) data.postProcessData = pp;
            Directory.CreateDirectory(Path.GetDirectoryName(RendererPath));
            AssetDatabase.CreateAsset(data, RendererPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Flight3D] FlightRenderer.asset olusturuldu.");
        }

        // 2) URP listesine ekle + kalite ayarlari
        SerializedObject so = new SerializedObject(urp);
        SerializedProperty list = so.FindProperty("m_RendererDataList");
        int index = -1;
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == data) { index = i; break; }
        bool changed = false;
        if (index < 0)
        {
            list.arraySize++;
            index = list.arraySize - 1;
            list.GetArrayElementAtIndex(index).objectReferenceValue = data;
            changed = true;
        }
        changed |= SetInt(so, "m_MSAA", 4);
        changed |= SetInt(so, "m_MainLightShadowsSupported", 1);
        changed |= SetInt(so, "m_MainLightShadowmapResolution", 2048);
        changed |= SetInt(so, "m_SoftShadowsSupported", 1);
        changed |= SetInt(so, "m_SoftShadowQuality", 2);
        changed |= SetInt(so, "m_SupportsHDR", 1);
        if (changed)
        {
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(urp);
            AssetDatabase.SaveAssets();
            Debug.Log("[Flight3D] UniversalRP.asset guncellendi (FlightRenderer sirasi " + index + ", MSAA 4x, yumusak golge).");
        }

        // 3) calisma ani icin sira numarasi
        string want = index.ToString();
        string have = File.Exists(IndexPath) ? File.ReadAllText(IndexPath).Trim() : "";
        if (have != want)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(IndexPath));
            File.WriteAllText(IndexPath, want);
            AssetDatabase.ImportAsset(IndexPath);
        }
        if (verbose) Debug.Log("[Flight3D] Renderer hazir. Sira: " + index);
    }

    private static bool SetInt(SerializedObject so, string name, int value)
    {
        SerializedProperty p = so.FindProperty(name);
        if (p == null) return false;
        if (p.propertyType == SerializedPropertyType.Boolean)
        {
            if (p.boolValue == (value != 0)) return false;
            p.boolValue = value != 0;
            return true;
        }
        if (p.intValue == value) return false;
        p.intValue = value;
        return true;
    }
}
