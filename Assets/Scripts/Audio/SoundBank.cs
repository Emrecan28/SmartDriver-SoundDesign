using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>
/// Game-audio final project: our team's sounds (Resources/SoundDesign) and the Audio Mixer
/// (Resources/SoundDesignMixer: Music, SFX, Ambience, UI). Every AudioSource in the game is routed to a group.
/// Also plays a very quiet ambient music pad in puzzle levels.
/// </summary>
public static class SoundBank
{
    public const string Music = "Music", SFX = "SFX", Ambience = "Ambience", UI = "UI";

    private static AudioMixer _mixer;
    private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

    public static AudioMixer Mixer
    {
        get { if (_mixer == null) _mixer = Resources.Load<AudioMixer>("SoundDesignMixer"); return _mixer; }
    }

    /// <summary>Clip from Resources/SoundDesign, or null.</summary>
    public static AudioClip Get(string name)
    {
        if (Cache.TryGetValue(name, out AudioClip c) && c != null) return c;
        c = Resources.Load<AudioClip>("SoundDesign/" + name);
        if (c == null) Debug.LogWarning("[SoundDesign] missing clip: " + name);
        else Debug.Log("[SoundDesign] loaded: " + name);
        Cache[name] = c;
        return c;
    }

    /// <summary>Our clip if it exists, else the old one.</summary>
    public static AudioClip Or(string name, AudioClip fallback) => Get(name) ?? fallback;

    public static AudioMixerGroup Group(string name)
    {
        if (Mixer == null) return null;
        AudioMixerGroup[] g = Mixer.FindMatchingGroups(name);
        return g.Length > 0 ? g[0] : null;
    }

    public static void Route(AudioSource s, string group)
    {
        if (s != null) s.outputAudioMixerGroup = Group(group);
    }

    // ------------------------------------------------------------------ puzzle-level ambience bed
    private static AudioSource _bed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.activeSceneChanged += (_, s) => UpdateBed(s.name);
        UpdateBed(SceneManager.GetActiveScene().name);
        _bed.gameObject.AddComponent<MixerRouter>();
    }

    /// <summary>Safety net: any AudioSource that a game system creates without a mixer group is sent to SFX.</summary>
    private sealed class MixerRouter : MonoBehaviour
    {
        private float _t;
        private void Update()
        {
            _t -= Time.unscaledDeltaTime;
            if (_t > 0f) return;
            _t = 0.25f;
            foreach (AudioSource s in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (s.outputAudioMixerGroup == null) Route(s, SFX);
        }
    }

    private static void UpdateBed(string scene)
    {
        if (_bed == null)
        {
            GameObject go = new GameObject("SoundDesign Ambience");
            Object.DontDestroyOnLoad(go);
            _bed = go.AddComponent<AudioSource>();
            _bed.loop = true;
            _bed.playOnAwake = false;
            _bed.spatialBlend = 0f;
            _bed.clip = Get("mus_parking_ambient_loop_01");   // soft ambient pad instead of the parking recording
            Route(_bed, Music);
        }
        bool puzzle = scene.StartsWith("Gameplayscene");
        bool on = puzzle && PlayerPrefs.GetInt("sound_enabled", 1) == 1 && _bed.clip != null;
        if (on && !_bed.isPlaying) { _bed.volume = 0.07f; _bed.Play(); }
        else if (!on && _bed.isPlaying) _bed.Stop();
    }
}
