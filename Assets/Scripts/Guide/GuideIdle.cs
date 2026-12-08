using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Bir oyun modunun "oyuncu bir sure dokunmazsa" davranisi.</summary>
public sealed class IdleProfile
{
    public float HintAfter = 7f;      // bu kadar saniye dokunulmazsa ipucu (el)
    public float FunAfter = 15f;      // bu kadar saniye sonra eglenceli tepki
    public float FunRepeat = 12f;     // tepkiler arasi
    public Func<bool> Active;         // sadece oyun gercekten oynanirken say (panel / duraklatma yok)
    public Action Hint;
    public Action Fun;
}

/// <summary>
/// Oyuncu bir sure ekrana dokunmazsa once nazik bir ipucu (el), sonra eglenceli tepkiler (korna, sallanma,
/// komik balonlar, uyuyan "Zzz") gosterir. Dokununca kendi actigi ipucunu kapatir ve sayaci sifirlar.
/// Her mod kendi profilini verir: GuideIdle.Begin(profile, host).
/// </summary>
public sealed class GuideIdle : MonoBehaviour
{
    private static GuideIdle _inst;
    private IdleProfile _p;
    private float _idle;
    private bool _hinted;
    private int _funCount;

    public static void Begin(IdleProfile profile, MonoBehaviour host)
    {
        if (profile == null || host == null) return;
        if (_inst == null || _inst.gameObject != host.gameObject)
        {
            if (_inst != null) Destroy(_inst);
            _inst = host.gameObject.AddComponent<GuideIdle>();
        }
        _inst._p = profile;
        _inst.ResetIdle();
    }

    public static void End()
    {
        if (_inst != null) Destroy(_inst);
        _inst = null;
        Guide.HideIfOwner("idle");
    }

    /// <summary>Disaridan "oyuncu bir sey yapti" bildirimi (or. hamle yapildi).</summary>
    public static void Poke()
    {
        if (_inst != null) _inst.ResetIdle();
    }

    private void OnDestroy()
    {
        if (_inst == this) _inst = null;
    }

    private void ResetIdle()
    {
        _idle = 0f;
        _hinted = false;
        _funCount = 0;
    }

    private void Update()
    {
        if (_p == null) return;
        if (AnyInput())
        {
            ResetIdle();
            Guide.HideIfOwner("idle");
            return;
        }
        bool active = GuideProgress.Enabled && (_p.Active == null || _p.Active());
        if (!active)
        {
            _idle = 0f;
            Guide.HideIfOwner("idle");
            return;
        }
        // ogretici / takilma ipucu acikken bosta sayaci beklesin
        if (Guide.IsShowing && Guide.Owner != "idle") { _idle = Mathf.Min(_idle, _p.HintAfter * 0.5f); return; }

        _idle += Time.unscaledDeltaTime;
        if (!_hinted && _idle >= _p.HintAfter)
        {
            _hinted = true;
            try { _p.Hint?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        }
        float nextFun = _p.FunAfter + _funCount * _p.FunRepeat;
        if (_idle >= nextFun)
        {
            _funCount++;
            try { _p.Fun?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        }
    }

    private static bool AnyInput()
    {
        Pointer p = Pointer.current;
        if (p != null && (p.press.wasPressedThisFrame || p.press.isPressed)) return true;
        Keyboard k = Keyboard.current;
        return k != null && k.anyKey.isPressed;
    }
}

/// <summary>Eglenceli tepkiler: korna, uyku "Zzz", sevimli balonlar.</summary>
public static class GuideFun
{
    /// <summary>Iki kisa korna (sesi acik ise).</summary>
    public static void Honk(MonoBehaviour host)
    {
        if (host == null || !GameSettings.Sound) return;
        host.StartCoroutine(HonkRoutine());
    }

    private static IEnumerator HonkRoutine()
    {
        CareerKit.PlayClip("Driver/Audio/beep", 0.45f, 0.75f);
        float t = Time.unscaledTime + 0.18f;
        while (Time.unscaledTime < t) yield return null;
        CareerKit.PlayClip("Driver/Audio/beep", 0.45f, 0.75f);
    }

    /// <summary>Hedefin ustunden yukselen "Z z z" harfleri.</summary>
    public static void Zzz(MonoBehaviour host, GuideTarget target)
    {
        if (host == null || !target.IsSet) return;
        host.StartCoroutine(ZzzRoutine(target));
    }

    private static IEnumerator ZzzRoutine(GuideTarget target)
    {
        GameObject go = new GameObject("Zzz");
        UIKit.CreateCanvas(go, 870);
        go.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = false;
        RectTransform root = (RectTransform)go.transform;
        TMP_Text[] z = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            z[i] = UIKit.NewText("Z" + i, root, "z", 16f + i * 6f, new Color(1f, 1f, 1f, 0f), TextAlignmentOptions.Center, true);
            z[i].rectTransform.anchorMin = z[i].rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            z[i].rectTransform.sizeDelta = new Vector2(40f, 40f);
        }
        float t = 0f;
        const float dur = 2.4f;
        while (t < dur && go != null)
        {
            t += Time.unscaledDeltaTime;
            Vector2? sp = target.ScreenPos();
            if (sp.HasValue && RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp.Value, null, out Vector2 local))
            {
                for (int i = 0; i < 3; i++)
                {
                    float u = Mathf.Clamp01((t - i * 0.35f) / 1.6f);
                    z[i].rectTransform.anchoredPosition = local + new Vector2(14f + i * 12f + Mathf.Sin(u * 6f) * 5f, 26f + u * 60f);
                    z[i].alpha = u <= 0f ? 0f : u < 0.2f ? u / 0.2f : 1f - (u - 0.2f) / 0.8f;
                }
            }
            yield return null;
        }
        if (go != null) UnityEngine.Object.Destroy(go);
    }

    public static string Pick(string[] lines)
    {
        if (lines == null || lines.Length == 0) return "";
        return lines[UnityEngine.Random.Range(0, lines.Length)];
    }

    public static readonly string[] CarLines =
    {
        "Honk honk!\nThe finish line is waiting!",
        "Zzz... wake me up\nat the finish line",
        "Are we there yet?",
        "Psst... tap a car\nto move it!",
        "This traffic won't\nclear itself :)",
        "I can almost see\nthe exit from here!"
    };

    public static readonly string[] BlockerLines =
    {
        "Hey! I'm in your way!\nTap me!",
        "Move me, move me!",
        "Sorry, I'm parked\nright here...",
        "Beep! Swipe me\nout of the way!"
    };

    public static readonly string[] PlaneLines =
    {
        "Tower to pilot:\ndo you copy?",
        "The passengers are\ngetting sleepy...",
        "Captain? Coffee's\nready!",
        "Runway's clear,\nlet's roll!"
    };

    public static readonly string[] ShipLines =
    {
        "Ahoy! Anybody\nat the helm?",
        "The fish are waiting!",
        "Even the seagulls\nare bored...",
        "Full speed ahead,\ncaptain!"
    };

    public static readonly string[] DriveLines =
    {
        "Beep beep!\nStill there, driver?",
        "Coins ahead!\nGo grab them!",
        "Tap left or right\nto dodge!"
    };

    public static readonly string[] MenuLines =
    {
        "Ready to roll?\nTap START!",
        "Your garage has\nshiny new cars!",
        "Try FLY and SAIL\nin the other worlds!"
    };
}
