using UnityEngine;

/// <summary>
/// Eskiden bolum sahnelerinin kendi muzigini calardi; muzigi artik MusicPlayerController tek basina calar.
/// 50 sahnede kayitli oldugu icin sinif duruyor (parcaya baglantisi kaldirildi: ayni muzik oyuna iki kez girmez).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class EngineLoopSfx : MonoBehaviour
{
    private void Awake()
    {
        AudioSource s = GetComponent<AudioSource>();
        s.playOnAwake = false;
        SoundBank.Route(s, SoundBank.Music);
        if (s.isPlaying) s.Stop();
    }
}
