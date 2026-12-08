using UnityEditor;
using UnityEditor.Callbacks;
#if UNITY_IOS
using System.IO;
using UnityEditor.iOS.Xcode;
#endif

/// <summary>
/// iOS derlemesinde Info.plist'e ATT izin penceresinin aciklamasini ekler (Apple zorunlu tutar)
/// ve AppTrackingTransparency framework'unu baglar.
/// </summary>
public static class MonetizationIosPostBuild
{
#if UNITY_IOS
    private const string TrackingText =
        "Your data will be used to show you ads that are more relevant to you and to keep this game free.";

    [PostProcessBuild(999)]
    public static void OnPostProcessBuild(BuildTarget target, string buildPath)
    {
        if (target != BuildTarget.iOS) return;

        string plistPath = Path.Combine(buildPath, "Info.plist");
        PlistDocument plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        plist.root.SetString("NSUserTrackingUsageDescription", TrackingText);
        plist.WriteToFile(plistPath);

        string projPath = PBXProject.GetPBXProjectPath(buildPath);
        PBXProject proj = new PBXProject();
        proj.ReadFromFile(projPath);
        string fw = proj.GetUnityFrameworkTargetGuid();
        proj.AddFrameworkToProject(fw, "AppTrackingTransparency.framework", true);
        proj.WriteToFile(projPath);

        UnityEngine.Debug.Log("[Ads] iOS: NSUserTrackingUsageDescription + AppTrackingTransparency eklendi");
    }
#endif
}
