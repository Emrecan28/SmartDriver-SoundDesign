using UnityEngine;

/// <summary>Sfx seslerini calan kucuk ses kaynagi havuzu (sahneler arasi kalir).</summary>
[DisallowMultipleComponent]
public sealed class SfxPlayer : MonoBehaviour
{
    private const int Voices = 10;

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
            // own object per voice, so world sounds can play from the place of the car
            GameObject go = new GameObject("Voice" + i);
            go.transform.SetParent(transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            s.minDistance = 60f;       // panning yes, fading no
            s.maxDistance = 600f;
            s.dopplerLevel = 0f;
            s.ignoreListenerPause = true;
            SoundBank.Route(s, SoundBank.SFX);
            _sources[i] = s;
        }
    }

    /// <summary>at = null: 2D sound. With a position: 3D sound in the world.</summary>
    public void Play(AudioClip clip, float volume, float pitch, float pan = 0f, Vector3? at = null)
    {
        if (clip == null || _sources == null) return;
        AudioSource s = _sources[_next];
        _next = (_next + 1) % _sources.Length;
        s.spatialBlend = at.HasValue ? 1f : 0f;
        s.transform.position = at ?? Vector3.zero;
        s.pitch = pitch;
        s.volume = volume;
        s.panStereo = Mathf.Clamp(pan, -1f, 1f);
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
