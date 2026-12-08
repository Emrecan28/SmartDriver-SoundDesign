using UnityEngine;

/// <summary>
/// Oyuncu ayarlari (ses, muzik, titresim) tek yerden okunur/yazilir.
/// Anahtarlar eski kodla ayni oldugu icin daha once kaydedilen ayarlar korunur.
/// </summary>
public static class GameSettings
{
    public const int TotalLevels = 150; // 1-50 elle yapilan, 51-150 uretilen (GeneratedLevels)

    public const string SoundKey = "sound_enabled";
    public const string MusicKey = "music_enabled";
    public const string VibrationKey = "vibration_enabled";

    public static bool Sound
    {
        get => PlayerPrefs.GetInt(SoundKey, 1) == 1;
        set { SetBool(SoundKey, value); ApplyAudioToScene(); }
    }

    public static bool Music
    {
        get => PlayerPrefs.GetInt(MusicKey, 1) == 1;
        set { SetBool(MusicKey, value); ApplyAudioToScene(); MusicPlayerController.RefreshNow(); }
    }

    public static bool Vibration
    {
        get => PlayerPrefs.GetInt(VibrationKey, 1) == 1;
        set => SetBool(VibrationKey, value);
    }

    /// <summary>Titresim acikse telefonu kisa titretir (sadece mobilde).</summary>
    public static void Vibrate()
    {
        if (!Vibration) return;
#if UNITY_ANDROID || UNITY_IOS
        Handheld.Vibrate();
#endif
    }

    /// <summary>
    /// Sahnedeki ses kaynaklarini ayarlara gore susturur. Muzik sadece MusicPlayerController'dir;
    /// motor sesi gibi dongulu efektler "ses" ayarina baglidir.
    /// </summary>
    public static void ApplyAudioToScene()
    {
        bool sound = Sound;
        bool music = Music;
        AudioSource[] sources = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource s = sources[i];
            if (s == null) continue;
            bool isMusic = s.GetComponent<MusicPlayerController>() != null;
            s.mute = isMusic ? !music : !sound;
        }
    }

    private static void SetBool(string key, bool value)
    {
        PlayerPrefs.SetInt(key, value ? 1 : 0);
        PlayerPrefs.Save();
    }
}
