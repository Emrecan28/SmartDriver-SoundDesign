using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Oyunun tek muzik kaynagi (sahneler arasi kalir).
///  - Menu ve seviye secimi ekranlari: menu muzigi.
///  - Tum oyun ekranlari (araba bulmacasi, DRIVE, ucak / gemi bulmacalari, ucus, deniz, kariyer modlari): oyun muzigi.
///    Ucak ve gemi oyunlarinda menu muzigi artik calmaz.
///  - Menu ekranlarinin hepsi ayni seviye (iki parca da -14 seviyesinde: Tools/Music/muzik.py). Oyun sirasinda muzik arka planda,
///    motor ve oyun seslerini bastirmayacak kadar kisik calar.
///  - Ekran degisince yumusak gecis; menuye donunce menu muzigi kaldigi yerden devam eder.
///  - Ekran degisince bir onceki ekrandan kalan uzun sesler (kazanma, kaybetme, kutlama vb.) susturulur.
/// Muzik ayari kapaliysa ikisi de susar.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class MusicPlayerController : MonoBehaviour
{
    private const string MusicEnabledKey = "music_enabled";
    private const string GameplayTrack = "Driver/Audio/drive_music";

    /// <summary>Menu / seviye secimi muzik seviyesi.</summary>
    public const float Volume = 0.3f;
    /// <summary>Oyun sirasinda muzik seviyesi (motor ve efektlerin altinda kalir).</summary>
    public const float GameplayVolume = 0.13f;
    private const float FadeTime = 0.6f;

    // sahnede kayitli eski alanlar (sahne dosyasi bozulmasin diye duruyor; artik kullanilmiyor)
#pragma warning disable 0414
    [SerializeField] private string gameplaySceneName = "Gameplayscene";
    [SerializeField] private string levelSceneName = "LevelScenes";
    [SerializeField, Range(0f, 1f)] private float baseVolume = 0.35f;
    [SerializeField, Range(0f, 1f)] private float levelSceneVolumeMultiplier = 0.6f;
#pragma warning restore 0414

    private static MusicPlayerController _instance;
    private AudioSource _menu, _game;
    private bool _gameplay;

    /// <summary>Oyun ekranlarinin muzigini bu bilesen caliyor mu (eski sahne ici muzikler o zaman susar).</summary>
    public static bool HandlesGameplayMusic => _instance != null;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);

        _menu = GetComponent<AudioSource>();
        AudioClip ours = SoundBank.Get("mus_menu_loop_01");
        if (ours != null) _menu.clip = ours;
        _menu.loop = true;
        _menu.playOnAwake = false;
        _menu.volume = 0f;

        _game = gameObject.AddComponent<AudioSource>();
        _game.loop = true;
        _game.playOnAwake = false;
        _game.spatialBlend = 0f;
        _game.volume = 0f;
        _game.clip = SoundBank.Or("mus_drive_loop_01", Resources.Load<AudioClip>(GameplayTrack));
        SoundBank.Route(_menu, SoundBank.Music);
        SoundBank.Route(_game, SoundBank.Music);

        SceneManager.activeSceneChanged += HandleSceneChanged;
        _gameplay = IsGameplay(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            SceneManager.activeSceneChanged -= HandleSceneChanged;
            _instance = null;
        }
    }

    /// <summary>Ayarlardan muzik acilip kapatildiginda cagrilir.</summary>
    public static void RefreshNow()
    {
        if (_instance == null) return;
        _instance.Tick(1f);
    }

    /// <summary>Menu ve seviye secimi disindaki her ekran oyun ekranidir.</summary>
    public static bool IsGameplay(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return false;
        return sceneName != "Menuscenes" && sceneName != "LevelScenes";
    }

    private void HandleSceneChanged(Scene from, Scene to)
    {
        _gameplay = IsGameplay(to.name);
        StopLeftoverSounds();
    }

    /// <summary>Onceki ekrandan kalan uzun sesleri keser (dugme tiklamasi gibi yeni baslamis kisa sesler kalir).</summary>
    public static void StopLeftoverSounds()
    {
        SfxPlayer.StopLingering(0.2f);
        if (UIAudioManager.Instance != null) UIAudioManager.Instance.StopLongSounds();
    }

    private void Update()
    {
        Tick(Time.unscaledDeltaTime / FadeTime);
        _listenT -= Time.unscaledDeltaTime;
        if (_listenT <= 0f) { _listenT = 0.2f; KeepListener(); }
    }

    // Ekranlar arasi geciste (eski sahne kapanip yenisi kamera / dinleyici kurana kadar) sahnede ses dinleyicisi
    // kalmayinca muzik bir an kesilip geri geliyordu. Dinleyici yoksa bu kalici nesnedeki yedek dinleyici devreye girer.
    private AudioListener _fallback;
    private float _listenT;

    private void KeepListener()
    {
        int others = 0;
        AudioListener[] all = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null && all[i] != _fallback && all[i].isActiveAndEnabled) others++;
        bool need = others == 0;
        if (_fallback == null)
        {
            if (!need) return;
            _fallback = gameObject.AddComponent<AudioListener>();
        }
        if (_fallback.enabled != need) _fallback.enabled = need;
    }

    private void Tick(float step)
    {
        if (_menu == null || _game == null) return;
        bool on = PlayerPrefs.GetInt(MusicEnabledKey, 1) == 1;
        _menu.mute = false;
        _game.mute = false;
        Fade(_menu, on && !_gameplay ? Volume : 0f, step);
        // puzzle levels play only the soft ambient pad (SoundBank); the drive music stays in drive mode
        bool puzzle = SceneManager.GetActiveScene().name.StartsWith("Gameplayscene");
        Fade(_game, on && _gameplay && !puzzle ? GameplayVolume : 0f, step);
    }

    private static void Fade(AudioSource s, float target, float step)
    {
        if (target > 0f && (s.clip != null || s.resource != null))
        {
            if (!s.isPlaying)
            {
                s.UnPause();
                if (!s.isPlaying) s.Play();
            }
        }
        s.volume = Mathf.MoveTowards(s.volume, target, step * Volume);
        if (target <= 0f && s.volume <= 0.0001f && s.isPlaying) s.Pause();     // kaldigi yer korunur
    }
}
