using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Oyuncunun arabasinin altindaki isigin zamanlamasi (3D ve duz gorunum ortak). Hep yanmaz: bolum basinda ve platform
/// donunce kisa sure, sonra yalnizca oyuncu bir sure dokunmazsa ara ara yanar; dokununca soner.
/// </summary>
public sealed class PlayerGlow
{
    public const float ShowSeconds = 4f, IdleSeconds = 8f, BlinkOn = 3f, BlinkOff = 5f;

    private float _shown, _idle, _a;

    /// <summary>Her karede cagrilir; 0 (sonuk) .. 1 (yanik) dondurur.</summary>
    public float Tick(bool playing)
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (BoardSpin.Locked) _shown = 0f;              // araba ekranda yer degistirdi: donus bitince yeniden goster
        bool on = false;
        if (!playing || GameplayStartSfx.Playing || BoardSpin.Locked || Time.timeScale <= 0f) _idle = 0f;
        else
        {
            _shown += dt;
            bool touch = (Pointer.current != null && Pointer.current.press.isPressed) || (Keyboard.current != null && Keyboard.current.anyKey.isPressed);
            _idle = touch ? 0f : _idle + dt;
            on = _shown < ShowSeconds || (_idle >= IdleSeconds && Mathf.Repeat(_idle - IdleSeconds, BlinkOn + BlinkOff) < BlinkOn);
        }
        _a = Mathf.MoveTowards(_a, on ? 1f : 0f, dt * 1.8f);
        return Mathf.SmoothStep(0f, 1f, _a);
    }
}
