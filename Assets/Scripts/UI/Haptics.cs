using UnityEngine;

/// <summary>
/// Kisa titresimler. Android'de sure ve siddet verilir (Handheld.Vibrate yarim saniyelik kaba bir titresimdir);
/// iOS'ta yalnizca guclu olan calisir. Ayarlardaki VIBRATION kapaliysa hicbiri calismaz.
/// </summary>
public static class Haptics
{
    /// <summary>Dugmeye basma.</summary>
    public static void Light() => Play(12, 70);
    /// <summary>Basari / odul.</summary>
    public static void Medium() => Play(28, 130);
    /// <summary>Carpma / kaybetme.</summary>
    public static void Heavy() => Play(60, 220);

    private static float _last = -1f;

    private static void Play(int ms, int amplitude)
    {
        if (!GameSettings.Vibration || Time.unscaledTime - _last < 0.04f) return;
        _last = Time.unscaledTime;
#if UNITY_ANDROID || UNITY_EDITOR
        if (Application.platform == RuntimePlatform.Android) Android(ms, amplitude);
#endif
#if UNITY_IOS
        if (ms >= 60) Handheld.Vibrate();
#endif
    }

#if UNITY_ANDROID || UNITY_EDITOR
    private static AndroidJavaObject _vibrator;
    private static int _sdk;
    private static bool _failed;

    private static void Android(int ms, int amplitude)
    {
        if (_failed) return;
        try
        {
            if (_vibrator == null)
            {
                using (AndroidJavaClass v = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = v.GetStatic<int>("SDK_INT");
                using (AndroidJavaClass p = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject a = p.GetStatic<AndroidJavaObject>("currentActivity"))
                    _vibrator = a.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (_vibrator == null || !_vibrator.Call<bool>("hasVibrator")) { _failed = true; return; }
            }
            if (_sdk >= 26)
            {
                using (AndroidJavaClass e = new AndroidJavaClass("android.os.VibrationEffect"))
                using (AndroidJavaObject one = e.CallStatic<AndroidJavaObject>("createOneShot", (long)ms, amplitude))
                    _vibrator.Call("vibrate", one);
            }
            else _vibrator.Call("vibrate", (long)ms);
        }
        catch (System.Exception)
        {
            _failed = true;     // titresim olmazsa oyun aynen surer
        }
    }
#endif
}
