using UnityEngine;

/// <summary>Sfx seslerini calan kucuk ses kaynagi havuzu (sahneler arasi kalir).</summary>
[DisallowMultipleComponent]
public sealed class SfxPlayer : MonoBehaviour
{
    private const int Voices = 6;

    private static SfxPlayer _instance;
    private AudioSource[] _sources;
    private float[] _started;
    private int _next;

    public static SfxPlayer Instance
    {
        get
        {
            if (_instance == null)
            {
                GameObject go = new GameObject("SfxPlayer");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<SfxPlayer>();
            }
            return _instance;
        }
    }

    private void Awake()
    {
        _sources = new AudioSource[Voices];
        _started = new float[Voices];
        for (int i = 0; i < Voices; i++)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            s.ignoreListenerPause = true;
            SoundBank.Route(s, SoundBank.SFX);
            _sources[i] = s;
        }
    }

    public void Play(AudioClip clip, float volume, float pitch)
    {
        if (clip == null || _sources == null) return;
        AudioSource s = _sources[_next];
        _next = (_next + 1) % _sources.Length;
        s.pitch = pitch;
        s.volume = volume;
        s.clip = clip;
        s.Play();
        _started[System.Array.IndexOf(_sources, s)] = Time.unscaledTime;
    }

    /// <summary>Ekran degisince: en az `olderThan` saniye once baslamis sesleri keser (yeni tiklamalar kalir).</summary>
    public static void StopLingering(float olderThan)
    {
        if (_instance == null || _instance._sources == null) return;
        float now = Time.unscaledTime;
        for (int i = 0; i < _instance._sources.Length; i++)
        {
            AudioSource s = _instance._sources[i];
            if (s != null && s.isPlaying && now - _instance._started[i] >= olderThan) s.Stop();
        }
    }
}
