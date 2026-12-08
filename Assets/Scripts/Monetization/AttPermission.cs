using System.Collections;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>
/// iOS App Tracking Transparency (ATT). Apple, reklam kimligine (IDFA) erismeden once sistem izin penceresini ister;
/// izin reklam SDK'si baslamadan ONCE sorulur. Yerel kod: Assets/Plugins/iOS/ATTRequester.mm,
/// pencere metni: Assets/Editor/MonetizationIosPostBuild.cs (Info.plist NSUserTrackingUsageDescription).
/// Android ve Editor'de hicbir sey yapmaz.
/// </summary>
public static class AttPermission
{
    public const int NotDetermined = 0;
    public const int Restricted = 1;
    public const int Denied = 2;
    public const int Authorized = 3;

#if UNITY_IOS && !UNITY_EDITOR
    private delegate void AttCallback(int status);

    [DllImport("__Internal")] private static extern int _ATT_GetStatus();
    [DllImport("__Internal")] private static extern void _ATT_RequestPermission(AttCallback callback);

    private static bool _done;

    [AOT.MonoPInvokeCallback(typeof(AttCallback))]
    private static void OnAttCallback(int status)
    {
        _done = true;
    }
#endif

    /// <summary>Bu platformda ATT gecerli mi (sadece iOS cihaz).</summary>
    public static bool Applies
    {
        get
        {
#if UNITY_IOS && !UNITY_EDITOR
            return true;
#else
            return false;
#endif
        }
    }

    /// <summary>Guncel durum (iOS disinda her zaman Authorized sayilir).</summary>
    public static int Status
    {
        get
        {
#if UNITY_IOS && !UNITY_EDITOR
            return _ATT_GetStatus();
#else
            return Authorized;
#endif
        }
    }

    /// <summary>Daha once sorulmadiysa sistem penceresini acar ve cevabi bekler (en fazla 2 dk).</summary>
    public static IEnumerator Request()
    {
#if UNITY_IOS && !UNITY_EDITOR
        if (_ATT_GetStatus() != NotDetermined) yield break;
        _done = false;
        _ATT_RequestPermission(OnAttCallback);
        float t = 0f;
        while (!_done && t < 120f)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        MonAnalytics.Log("att_answered", "status", _ATT_GetStatus());
#else
        yield break;
#endif
    }
}
