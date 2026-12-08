using System.Collections;
using UnityEngine;

/// <summary>Fx efektlerinin coroutine'lerini calistiran gorunmez obje (her sahnede bir tane).</summary>
[DisallowMultipleComponent]
public sealed class FxRunner : MonoBehaviour
{
    private static FxRunner _instance;

    private Transform _shakeTarget;
    private Vector3 _shakeBase;
    private Coroutine _shakeCo;

    public static FxRunner Get()
    {
        if (_instance == null) _instance = new GameObject("FxRunner").AddComponent<FxRunner>();
        return _instance;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
        RestoreShake();
    }

    public void Shake(Transform target, float strength, float duration)
    {
        if (target == null) return;
        if (_shakeCo != null)
        {
            StopCoroutine(_shakeCo);
            RestoreShake();
        }
        _shakeTarget = target;
        _shakeBase = target.localPosition;
        _shakeCo = StartCoroutine(ShakeRoutine(strength, duration));
    }

    private IEnumerator ShakeRoutine(float strength, float duration)
    {
        float t = 0f;
        while (t < duration && _shakeTarget != null)
        {
            t += Time.unscaledDeltaTime;
            float k = strength * (1f - Mathf.Clamp01(t / duration));
            _shakeTarget.localPosition = _shakeBase + new Vector3(Random.Range(-1f, 1f) * k, Random.Range(-1f, 1f) * k, 0f);
            yield return null;
        }
        RestoreShake();
        _shakeCo = null;
    }

    private void RestoreShake()
    {
        if (_shakeTarget != null) _shakeTarget.localPosition = _shakeBase;
        _shakeTarget = null;
    }
}
