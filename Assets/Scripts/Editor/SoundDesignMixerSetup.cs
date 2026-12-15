#if UNITY_EDITOR
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>Creates Assets/Resources/SoundDesignMixer.mixer (Master > Music, SFX, Ambience, UI) if it is missing.</summary>
[InitializeOnLoad]
public static class SoundDesignMixerSetup
{
    private const string Path = "Assets/Resources/SoundDesignMixer.mixer";

    static SoundDesignMixerSetup() { EditorApplication.delayCall += Create; }

    [MenuItem("Tools/Sound Design/Create Audio Mixer")]
    public static void Create()
    {
        if (AssetDatabase.LoadAssetAtPath<AudioMixer>(Path) != null) return;
        try
        {
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
            System.Type t = typeof(Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController");
            object ctl = t.GetMethod("CreateMixerControllerAtPath", F).Invoke(null, new object[] { Path });
            object master = t.GetProperty("masterGroup", F).GetValue(ctl);
            MethodInfo create = t.GetMethod("CreateNewGroup", F);
            MethodInfo add = t.GetMethod("AddChildToParent", F);
            foreach (string g in new[] { "Music", "SFX", "Ambience", "UI" })
                add.Invoke(ctl, new[] { create.Invoke(ctl, new object[] { g, false }), master });
            AssetDatabase.SaveAssets();
            Debug.Log("[SoundDesign] Mixer created: " + Path);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[SoundDesign] Create the mixer by hand: Assets/Resources > Create > Audio Mixer 'SoundDesignMixer', groups Music, SFX, Ambience, UI. (" + e.Message + ")");
        }
    }
}
#endif
