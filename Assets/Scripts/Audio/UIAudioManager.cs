using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class UIAudioManager : MonoBehaviour
{
    private const string SoundEnabledKey = "sound_enabled";

    [SerializeField] private AudioClip clickClip;
    [SerializeField, Range(0f, 1f)] private float clickVolume = 1f;
    [SerializeField] private AudioClip crashClip;
    [SerializeField, Range(0f, 1f)] private float crashVolume = 1f;
    [Tooltip("Oynatilmis arabaya dayanip durunca calan hafif carpma sesi (carpma sesinin kisik hali).")]
    [SerializeField, Range(0f, 1f)] private float bumpVolume = 0.3f;
    [SerializeField] private AudioClip loseClip;
    [SerializeField, Range(0f, 1f)] private float loseVolume = 1f;
    [SerializeField] private AudioClip winClip;
    [SerializeField, Range(0f, 1f)] private float winVolume = 1f;
    [SerializeField] private AudioClip hornClip;
    [SerializeField, Range(0f, 1f)] private float hornVolume = 1f;
    [SerializeField] private AudioClip engineStartClip;
    [SerializeField, Range(0f, 1f)] private float engineStartVolume = 1f;

    private static UIAudioManager _instance;
    private AudioSource _src;      // kisa sesler (tiklama)
    private AudioSource _long;     // uzun sesler (kazanma, kaybetme, carpma, korna, motor): ekran degisince susar

    public static UIAudioManager Instance => _instance;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);

        _src = GetComponent<AudioSource>();
        _src.loop = false;
        _src.playOnAwake = false;
        _long = gameObject.AddComponent<AudioSource>();
        _long.loop = false;
        _long.playOnAwake = false;
        _long.spatialBlend = 0f;
    }

    /// <summary>Ekran degisince onceki ekrandan kalan uzun sesleri keser.</summary>
    public void StopLongSounds()
    {
        if (_long != null) _long.Stop();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    public void PlayClick()
    {
        if (clickClip == null) return;
        if (PlayerPrefs.GetInt(SoundEnabledKey, 1) != 1) return;
        if (_src == null) return;
        _src.PlayOneShot(clickClip, clickVolume);
    }

    public void PlayCrash()
    {
        if (crashClip == null) return;
        if (PlayerPrefs.GetInt(SoundEnabledKey, 1) != 1) return;
        if (_src == null) return;
        _long.PlayOneShot(crashClip, crashVolume);
    }

    public void PlayBump()
    {
        if (crashClip == null) return;
        if (PlayerPrefs.GetInt(SoundEnabledKey, 1) != 1) return;
        if (_src == null) return;
        _long.PlayOneShot(crashClip, bumpVolume);
    }

    public void PlayLose()
    {
        if (PlayerPrefs.GetInt(SoundEnabledKey, 1) != 1) return;
        if (_src == null) return;
        // oyuna ozel, kodla uretilen kaybetme melodisi (eski hazir parca yerine)
        AudioClip c = Sfx.LoseJingleClip;
        if (c == null) c = loseClip;
        if (c == null) return;
        _long.PlayOneShot(c, loseVolume);
    }

    public void PlayWin()
    {
        if (winClip == null) return;
        if (PlayerPrefs.GetInt(SoundEnabledKey, 1) != 1) return;
        if (_src == null) return;
        _long.PlayOneShot(winClip, winVolume);
    }

    public void PlayHorn()
    {
        if (hornClip == null) return;
        if (PlayerPrefs.GetInt(SoundEnabledKey, 1) != 1) return;
        if (_src == null) return;
        _long.PlayOneShot(hornClip, hornVolume);
    }

    public void PlayEngineStart()
    {
        if (engineStartClip == null) return;
        if (PlayerPrefs.GetInt(SoundEnabledKey, 1) != 1) return;
        if (_src == null) return;
        _long.PlayOneShot(engineStartClip, engineStartVolume);
    }
}

