using System.Collections;
using UnityEngine;

/// <summary>
/// Gameplay sahnesi acildiginda korna + motor calisma sesini bir kez calar.
/// Her gameplay sahnesinde kendi kopyasi oldugu icin sahneler arasi tasinmaz
/// (eski DontDestroyOnLoad mantigi kornanin iki kez calmasina sebep oluyordu).
/// </summary>
[DisallowMultipleComponent]
public sealed class GameplayStartSfx : MonoBehaviour
{
    [SerializeField] private bool playOnStart = true;
    [SerializeField] private float engineStartDelaySeconds = 0.32f;

    private Coroutine _co;

    private void Start()
    {
        if (playOnStart) Play();
    }

    public void Play()
    {
        if (_co != null) StopCoroutine(_co);
        _co = StartCoroutine(PlayRoutine());
    }

    private IEnumerator PlayRoutine()
    {
        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayHorn();

        if (engineStartDelaySeconds > 0f)
        {
            float t = 0f;
            while (t < engineStartDelaySeconds)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayEngineStart();
        _co = null;
    }
}
