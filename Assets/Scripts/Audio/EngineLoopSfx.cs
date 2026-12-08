using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gameplay sirasinda motor dongu sesini calar.
/// Sahne acilir acilmaz kisa bir gecikmeyle hizlica (fade-in) baslar.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class EngineLoopSfx : MonoBehaviour
{
    private const string SoundEnabledKey = "sound_enabled";

    [SerializeField] private string gameplaySceneName = "Gameplayscene";
    [SerializeField] private AudioClip engineLoopClip;
    [SerializeField, Range(0f, 1f)] private float volume = 0.15f;

    [Tooltip("Sahne acildiktan sonra motor sesinin baslamasi icin beklenecek sure.")]
    [SerializeField] private float engineDelaySeconds = 0.15f;
    [Tooltip("Motor sesinin sifirdan hedef sese cikma suresi.")]
    [SerializeField] private float engineFadeSeconds = 0.35f;

    private AudioSource _src;
    private float _fade;

    private void Awake()
    {
        _src = GetComponent<AudioSource>();
        _src.playOnAwake = false;
        _src.loop = true;
        if (_src.isPlaying) _src.Stop();
    }

    private void Update()
    {
        if (_src == null) return;
        // bu dongu aslinda oyun muzigiydi; artik tum ekranlarda ayni seviyede MusicPlayerController caliyor
        if (MusicPlayerController.HandlesGameplayMusic)
        {
            if (_src.isPlaying) _src.Stop();
            return;
        }

        bool soundEnabled = PlayerPrefs.GetInt(SoundEnabledKey, 1) == 1;
        string active = SceneManager.GetActiveScene().name;
        bool inGameplay = string.IsNullOrWhiteSpace(gameplaySceneName) ||
                          (!string.IsNullOrWhiteSpace(active) && active.StartsWith(gameplaySceneName, StringComparison.OrdinalIgnoreCase));
        bool running = Time.timeScale > 0f;
        bool delayDone = Time.timeSinceLevelLoad >= engineDelaySeconds;
        bool shouldPlay = soundEnabled && inGameplay && running && delayDone && engineLoopClip != null;

        if (!shouldPlay)
        {
            if (_src.isPlaying) _src.Pause();
            return;
        }

        if (engineFadeSeconds > 0f) _fade = Mathf.MoveTowards(_fade, 1f, Time.unscaledDeltaTime / engineFadeSeconds);
        else _fade = 1f;
        _src.volume = volume * _fade;

        if (_src.clip != engineLoopClip)
        {
            _src.clip = engineLoopClip;
            _src.Play();
        }
        else if (!_src.isPlaying)
        {
            _src.UnPause();
            if (!_src.isPlaying) _src.Play();
        }
    }
}
