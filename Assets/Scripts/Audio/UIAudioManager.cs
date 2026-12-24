using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class UIAudioManager : MonoBehaviour
{
    private const string SoundEnabledKey = "sound_enabled";

    [SerializeField, Range(0f, 1f)] private float clickVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float crashVolume = 1f;
    [Tooltip("Oynatilmis arabaya dayanip durunca calan hafif carpma sesi.")]
    [SerializeField, Range(0f, 1f)] private float bumpVolume = 0.3f;
    [SerializeField, Range(0f, 1f)] private float loseVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float winVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float hornVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float engineStartVolume = 1f;

    // gain staging: all files peak at -1 dBFS, these keep them balanced and leave headroom in the mix
    private const float ClickGain = 0.5f, JingleGain = 0.85f, HornGain = 0.3f, StartGain = 0.5f, CrashGain = 0.6f;

    private static UIAudioManager _instance;
    private AudioSource _src;      // kisa sesler (tiklama)
    private AudioSource _long;     // uzun sesler (kazanma, kaybetme, carpma, ...): ekran degisince susar
    private AudioSource _world;    // car sounds (horn, engine start, crash, bump): SFX group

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
        GameObject world = new GameObject("WorldSfx");
        world.transform.SetParent(transform, false);
        _world = world.AddComponent<AudioSource>();
        _world.playOnAwake = false;
        _world.spatialBlend = 0f;
        _world.minDistance = 60f;
        _world.maxDistance = 600f;
        _world.dopplerLevel = 0f;
        SoundBank.Route(_world, SoundBank.SFX);

        // game-audio final: UI sounds go to the UI mixer group, car sounds to SFX
        SoundBank.Route(_src, SoundBank.UI);
        SoundBank.Route(_long, SoundBank.UI);
        Sfx.Warm();
    }

    /// <summary>Ekran degisince onceki ekrandan kalan uzun sesleri keser.</summary>
    public void StopLongSounds()
    {
        if (_long != null) _long.Stop();
        if (_world != null) _world.Stop();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private static bool On => PlayerPrefs.GetInt(SoundEnabledKey, 1) == 1;

    // our files (Resources/SoundDesign) first, the game's own code-made sounds as a fallback
    public void PlayClick() { if (On && _src != null) _src.PlayOneShot(SoundBank.Or("ui_button_click_01", Sfx.ClickClip), clickVolume * ClickGain); }
    public void PlayCrash() => World(SoundBank.Or("sfx_car_crash_light_01", Sfx.CrashClip), crashVolume * CrashGain, Random.Range(0.93f, 1.07f));
    public void PlayBump(Vector3? at = null) { if (On && bumpVolume > 0f) World(SoundBank.Or("sfx_car_crash_light_01", Sfx.CrashClip), 0.35f, Random.Range(0.93f, 1.07f), at); }
    public void PlayLose() => Long(SoundBank.Or("ui_jingle_gameover_01", Sfx.LoseJingleClip), loseVolume * JingleGain);
    public void PlayWin() => Long(SoundBank.Or("ui_jingle_win_01", Sfx.WinJingleClip), winVolume * JingleGain);
    // horn: 2 own recordings (Clio 5), random clip + slight pitch variation
    public void PlayHorn() => World(SoundBank.Or("sfx_car_horn_0" + Random.Range(1, 3), Sfx.HornClip), hornVolume * HornGain, Random.Range(0.97f, 1.03f));
    // the car drives in, brakes and idles: made by the engine synth for the selected car
    public void PlayEngineStart() => World(Sfx.EngineArriveClip, engineStartVolume * StartGain, 1f);

    private void Long(AudioClip clip, float volume)
    {
        if (On && _long != null && clip != null) _long.PlayOneShot(clip, volume);
    }

    /// <summary>Car sound in the SFX group; 3D when it has a place in the scene.</summary>
    private void World(AudioClip clip, float volume, float pitch, Vector3? at = null)
    {
        if (!On || _world == null || clip == null) return;
        _world.spatialBlend = at.HasValue ? 1f : 0f;
        _world.transform.position = at ?? Vector3.zero;
        _world.pitch = pitch;
        _world.PlayOneShot(clip, volume);
    }
}
