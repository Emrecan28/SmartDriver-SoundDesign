using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Kilavuz elinin hareketi.</summary>
public enum GuideGesture
{
    None,       // sadece balon / halka
    Tap,        // dokun
    DoubleTap,  // iki kez dokun
    Hold,       // basili tut
    Swipe,      // kaydir (SwipeDir yonunde)
    Point       // hafifce sallanarak gosterir
}

/// <summary>Elin gosterecegi yer: her karede yeniden hesaplanir (hareket eden araclari takip eder).</summary>
public struct GuideTarget
{
    public Func<Vector2?> ScreenPos;     // ekran pikseli; null = hedef yok/kayboldu
    public Func<Vector2?> ScreenSize;    // spot isigi boyutu (piksel); null = varsayilan

    public bool IsSet => ScreenPos != null;

    /// <summary>Dunyadaki bir obje (ana kamera ile).</summary>
    public static GuideTarget World(Transform t, Vector3 offset = default(Vector3))
    {
        return new GuideTarget
        {
            ScreenPos = () =>
            {
                if (t == null) return null;
                // 3D bulmacada 2D nesnenin 3D ikizinin ustu gosterilir
                if (Board3D.Active) return Board3D.BoardToScreen(t.position + offset, 1.3f);
                Camera cam = Camera.main;
                if (cam == null) return null;
                return (Vector2)cam.WorldToScreenPoint(t.position + offset);
            }
        };
    }

    /// <summary>Dunyadaki bir obje, verilen kamera ile (kendi kamerasini kuran modlar icin).</summary>
    public static GuideTarget World(Transform t, Func<Camera> camera, Vector3 offset = default(Vector3))
    {
        return new GuideTarget
        {
            ScreenPos = () =>
            {
                if (t != null && Board3D.Active) return Board3D.BoardToScreen(t.position + offset, 1.3f);
                Camera cam = camera != null ? camera() : Camera.main;
                if (t == null || cam == null) return null;
                return (Vector2)cam.WorldToScreenPoint(t.position + offset);
            }
        };
    }

    /// <summary>Arayuzdeki bir oge (buton, pedal...). Spot isigi ogenin boyutunda olur.</summary>
    public static GuideTarget Rect(RectTransform rt)
    {
        return new GuideTarget
        {
            ScreenPos = () =>
            {
                if (rt == null || !rt.gameObject.activeInHierarchy) return null;
                return RectScreenCenter(rt);
            },
            ScreenSize = () =>
            {
                if (rt == null) return null;
                Vector3[] c = new Vector3[4];
                rt.GetWorldCorners(c);
                Camera cam = CanvasCamera(rt);
                Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]);
                Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
                return new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
            }
        };
    }

    /// <summary>Sahnede adi verilen arayuz ogesi (bulunamazsa hedef yok sayilir).</summary>
    public static GuideTarget Named(string name)
    {
        RectTransform cached = null;
        Func<RectTransform> find = () =>
        {
            if (cached == null)
            {
                GameObject go = GameObject.Find(name);
                if (go == null) go = FindDeepInScene(name);
                cached = go != null ? go.transform as RectTransform : null;
            }
            return cached;
        };
        return new GuideTarget
        {
            ScreenPos = () =>
            {
                RectTransform rt = find();
                if (rt == null || !rt.gameObject.activeInHierarchy) return null;
                return RectScreenCenter(rt);
            },
            ScreenSize = () =>
            {
                RectTransform rt = find();
                return rt != null ? Rect(rt).ScreenSize() : null;
            }
        };
    }

    /// <summary>Ekranin orani (0..1): or. (0.5, 0.3) = ortada, alttan %30.</summary>
    public static GuideTarget Screen01(float x, float y)
    {
        return new GuideTarget { ScreenPos = () => new Vector2(x * Screen.width, y * Screen.height) };
    }

    private static Vector2 RectScreenCenter(RectTransform rt)
    {
        Vector3 w = rt.TransformPoint(rt.rect.center);
        return RectTransformUtility.WorldToScreenPoint(CanvasCamera(rt), w);
    }

    private static Camera CanvasCamera(RectTransform rt)
    {
        Canvas c = rt.GetComponentInParent<Canvas>();
        if (c == null) return null;
        c = c.rootCanvas;
        return c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
    }

    private static GameObject FindDeepInScene(string name)
    {
        UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!s.IsValid()) return null;
        GameObject[] roots = s.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform t = MenuLayout.FindDeep(roots[i].transform, name);
            if (t != null) return t.gameObject;
        }
        return null;
    }
}

/// <summary>Kilavuzun tek bir adimi.</summary>
public sealed class GuideStep
{
    public GuideTarget Target;
    public GuideGesture Gesture = GuideGesture.Tap;
    public Vector2 SwipeDir = Vector2.up;     // ekran yonu
    public float SwipeLength = 90f;           // kanvas birimi (360 genislik)
    public bool SwipeBothWays;                // ileri-geri (or. sola-saga direksiyon)
    public string Text;
    public bool Ring = true;
    /// <summary>Balon hedefin yaninda degil, alt butonlarin hemen ustundeki sabit seritte durur (oyun alanini kapatmaz).</summary>
    public bool Banner;

    /// <summary>Tur modu: ekran kararir (hedef aydinlik kalir), dokununca devam eder, ATLA butonu cikar.</summary>
    public bool Spotlight;
    public Action OnContinue;
    public Action OnSkip;

    /// <summary>Oyuncu ekrana dokunur dokunmaz (veya kaydirinca / basili tutunca) adim kapanir.</summary>
    public GuideDismiss DismissOn = GuideDismiss.None;
    public float AutoHideAfter;               // >0: bu kadar saniye sonra kendiliginden kapanir
    public int SortingOrder = 880;            // garaj gibi ust ekranlarda daha yuksek verilir
}

public enum GuideDismiss { None, AnyPress, Drag, HoldOneSecond }

/// <summary>
/// Oyunun her yerinde kullanilan kilavuz katmani: animasyonlu el, nabiz gibi atan halka, konusma balonu,
/// istege bagli spot isigi (ekran kararir, hedef aydinlik kalir). Varsayilan olarak oyuncunun dokunuslarini
/// ENGELLEMEZ: oyuncu el gosterirken oynayabilir. Her sahnede ihtiyac olunca kendini kurar.
/// El gorseli: Resources/tutorial_hand.
/// </summary>
public sealed class Guide : MonoBehaviour
{
    private static Guide _inst;

    /// <summary>Su anki adimi kim acti ("tutorial", "idle", "stuck", "tour"...).</summary>
    public static string Owner { get; private set; }
    public static bool IsShowing => _inst != null && _inst._step != null;
    public static GuideStep Current => _inst != null ? _inst._step : null;

    private const float HandSize = 64f;
    private static readonly Vector2 FingertipPivot = new Vector2(0.315f, 0.84f);
    private static readonly Color32 BubbleInk = new Color32(40, 34, 60, 255);
    private const float BubblePadX = 13f, BubblePadY = 9f;

    private Canvas _canvas;
    private RectTransform _root;
    private RectTransform _hand;
    private Image _handImg;
    private Image _trail;                     // parmagin arkasinda kalan yumusak iz: yonu gosterir
    private RectTransform _ring;
    private Image _ringImg;
    private RectTransform _bubble;
    private RectTransform _bubbleBody;
    private RectTransform _tail;
    private TMP_Text _bubbleText;
    private float _bubbleShownAt;
    private readonly Image[] _sparks = new Image[4];
    private readonly Vector2[] _sparkVel = new Vector2[4];
    private float _sparkAt = -9f;
    private RectTransform _marker;
    private Image _markerRing, _markerPin;
    private Transform _markerPoint;
    private GuideTarget _markerTarget;
    private TMP_Text _continueText;
    private Image[] _dim = new Image[4];
    private Button _dimButton;
    private Button _skip;
    private CanvasGroup _group;

    private GuideStep _step;
    private Coroutine _anim;
    private float _shownAt;
    private float _pressStart = -1f;
    private Vector2 _pressPos;
    private int _stepVersion;

    // ------------------------------------------------------------------ genel API
    /// <summary>Adimi gosterir (oncekini degistirir). owner: kimin actigi (bosta tepki sistemi sadece kendisininkini kapatir).</summary>
    public static void Show(GuideStep step, string owner = "tutorial")
    {
        if (step == null) return;
        // oyuncu ipuclarini kapatsa da kendi istedigi ipucu (ampul) ve adim adim cozum gosterilir
        if (!GuideProgress.Enabled && owner != "tour" && owner != "hint" && owner != "guided" && owner != "booster") return;
        Guide g = Ensure();
        Owner = owner;
        g.Begin(step);
    }

    /// <summary>Oyuncunun gidecegi yeri gosteren isaret (adimlardan bagimsiz). null: gizle.</summary>
    public static void ShowMarker(Vector3? world)
    {
        Guide g = Ensure();
        if (!world.HasValue)
        {
            if (g._marker != null) g._marker.gameObject.SetActive(false);
            return;
        }
        if (g._markerPoint == null)
        {
            g._markerPoint = new GameObject("GuideMarkerPoint").transform;
            g._markerPoint.SetParent(g.transform, false);
        }
        g._markerPoint.position = world.Value;
        g._marker.gameObject.SetActive(true);
        g._group.alpha = 1f;
    }

    private void UpdateMarker()
    {
        if (_marker == null || !_marker.gameObject.activeSelf || _markerPoint == null) return;
        if (!_markerTarget.IsSet) _markerTarget = GuideTarget.World(_markerPoint);
        Vector2? sp = _markerTarget.ScreenPos();
        if (!sp.HasValue || !RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, sp.Value, null, out Vector2 lp)) return;
        _marker.anchoredPosition = lp;
        float t = Time.unscaledTime;
        float k = 0.85f + 0.2f * Mathf.Abs(Mathf.Sin(t * 3f));
        _markerRing.rectTransform.sizeDelta = new Vector2(60f, 60f) * k;
        _markerRing.color = new Color(0.35f, 0.95f, 0.55f, 0.5f + 0.4f * Mathf.Abs(Mathf.Sin(t * 3f)));
        _markerPin.rectTransform.anchoredPosition = new Vector2(0f, 4f + 10f * Mathf.Abs(Mathf.Sin(t * 4.2f)));
        if (_step == null && _group.alpha < 1f) _group.alpha = 1f;
    }

    public static void Hide()
    {
        if (_inst == null) return;
        _inst.End();
    }

    /// <summary>Sadece verilen sahibin adimi aciksa kapatir.</summary>
    public static void HideIfOwner(string owner)
    {
        if (_inst != null && _inst._step != null && Owner == owner) _inst.End();
    }

    /// <summary>Kisa sureli konusma balonu (el yok). Bosta tepkileri ve ufak espriler icin.</summary>
    public static void Say(GuideTarget target, string text, float seconds = 2.6f, string owner = "idle")
    {
        Show(new GuideStep
        {
            Target = target, Gesture = GuideGesture.None, Ring = false, Text = text,
            AutoHideAfter = seconds, DismissOn = GuideDismiss.AnyPress
        }, owner);
    }

    /// <summary>Adimlari sirayla gosterir; her biri kapaninca (veya sure dolunca) sonrakine gecer.</summary>
    public static Coroutine Sequence(MonoBehaviour host, GuideStep[] steps, float secondsEach, Action done = null, string owner = "tutorial")
    {
        if (host == null || steps == null) return null;
        return host.StartCoroutine(SequenceRoutine(steps, secondsEach, done, owner));
    }

    private static IEnumerator SequenceRoutine(GuideStep[] steps, float secondsEach, Action done, string owner)
    {
        for (int i = 0; i < steps.Length; i++)
        {
            GuideStep s = steps[i];
            if (s == null) continue;
            if (s.AutoHideAfter <= 0f && !s.Spotlight) s.AutoHideAfter = secondsEach;
            bool next = false;
            Action prev = s.OnContinue;
            s.OnContinue = () => { next = true; prev?.Invoke(); };
            bool skipped = false;
            Action prevSkip = s.OnSkip;
            s.OnSkip = () => { skipped = true; prevSkip?.Invoke(); };
            Show(s, owner);
            while (!next && !skipped && Current == s) yield return null;
            if (skipped) break;
        }
        if (Current != null && Owner == owner) Hide();
        done?.Invoke();
    }

    // ------------------------------------------------------------------ kurulum
    private static Guide Ensure()
    {
        if (_inst != null) return _inst;
        GameObject go = new GameObject("Guide");
        _inst = go.AddComponent<Guide>();
        _inst.Build();
        return _inst;
    }

    private void OnDestroy()
    {
        if (_inst == this) { _inst = null; Owner = null; }
    }

    private void Build()
    {
        MonUi.EnsureEventSystem();
        _canvas = UIKit.CreateCanvas(gameObject, 880);
        _root = (RectTransform)transform;
        _group = gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;

        // spot isigi: hedefin etrafinda 4 karartma parcasi (hedef aydinlik kalir)
        for (int i = 0; i < 4; i++)
        {
            Image d = UIKit.NewImage("Dim" + i, _root, null, new Color(0f, 0f, 0f, 0.6f), true);
            d.rectTransform.anchorMin = d.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            d.gameObject.SetActive(false);
            _dim[i] = d;
        }
        // tur modunda ekranin her yerine dokunmak "devam" demek
        Image catcher = UIKit.NewImage("TapCatcher", _root, null, new Color(0f, 0f, 0f, 0f), true);
        UIKit.Stretch(catcher.rectTransform);
        _dimButton = catcher.gameObject.AddComponent<Button>();
        _dimButton.transition = Selectable.Transition.None;
        _dimButton.onClick.AddListener(OnTapContinue);
        catcher.gameObject.SetActive(false);

        _ringImg = UIKit.NewImage("Ring", _root, RingSprite(), new Color(1f, 0.86f, 0.25f, 0.9f));
        _ring = _ringImg.rectTransform;
        _ring.anchorMin = _ring.anchorMax = new Vector2(0.5f, 0.5f);
        _ring.sizeDelta = new Vector2(70f, 70f);

        // hedef isareti (oyuncunun gidecegi yer): halka + ziplayan igne
        _marker = UIKit.NewRect("Marker", _root);
        _marker.anchorMin = _marker.anchorMax = new Vector2(0.5f, 0.5f);
        _markerRing = UIKit.NewImage("Ring", _marker, RingSprite(), new Color(0.35f, 0.95f, 0.55f, 0.9f));
        _markerRing.rectTransform.sizeDelta = new Vector2(60f, 60f);
        _markerPin = UIKit.NewImage("Pin", _marker, GuideArt.Pin(), Color.white);
        _markerPin.rectTransform.sizeDelta = new Vector2(26f, 34f);
        _markerPin.rectTransform.pivot = new Vector2(0.5f, 0.05f);
        _marker.gameObject.SetActive(false);

        _trail = UIKit.NewImage("Trail", _root, TrailSprite(), Color.clear);
        _trail.rectTransform.anchorMin = _trail.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        _trail.rectTransform.pivot = new Vector2(1f, 0.5f);

        Sprite handSprite = HandSprite();
        _handImg = UIKit.NewImage("Hand", _root, handSprite, Color.white);
        _handImg.preserveAspect = true;
        _hand = _handImg.rectTransform;
        float aspect = handSprite != null ? handSprite.rect.width / Mathf.Max(1f, handSprite.rect.height) : 0.8f;
        _hand.sizeDelta = new Vector2(HandSize * aspect, HandSize);
        _hand.pivot = FingertipPivot;
        _hand.anchorMin = _hand.anchorMax = new Vector2(0.5f, 0.5f);

        // konusma balonu: kalin lacivert kenarli, yumusak gradyanli govde + hedefe bakan kuyruk.
        // _bubble yerlesim icin (boyut / konum), _bubbleBody ise animasyonla olceklenen gorunen kisim.
        _bubble = UIKit.NewRect("Bubble", _root);
        _bubble.anchorMin = _bubble.anchorMax = new Vector2(0.5f, 0.5f);
        Image body = UIKit.NewImage("Body", _bubble, GuideArt.Bubble(), Color.white);
        body.type = Image.Type.Sliced;
        body.pixelsPerUnitMultiplier = 3f;
        _bubbleBody = body.rectTransform;
        UIKit.Stretch(_bubbleBody);
        Shadow sh = body.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.25f);
        sh.effectDistance = new Vector2(0f, -3f);
        Image tail = UIKit.NewImage("Tail", _bubbleBody, GuideArt.Tail(), Color.white);
        _tail = tail.rectTransform;
        _tail.sizeDelta = new Vector2(20f, 13f);
        _tail.anchorMin = _tail.anchorMax = new Vector2(0.5f, 0f);
        _tail.pivot = new Vector2(0.5f, 1f);
        _bubbleText = UIKit.NewText("Text", _bubbleBody, "", 13f, BubbleInk, TextAlignmentOptions.Center);
        _bubbleText.fontStyle = FontStyles.Bold;
        _bubbleText.textWrappingMode = TextWrappingModes.Normal;
        _bubbleText.enableAutoSizing = true;
        _bubbleText.fontSizeMax = 13f;
        _bubbleText.fontSizeMin = 9f;
        UIKit.Stretch(_bubbleText.rectTransform);
        _bubbleText.rectTransform.offsetMin = new Vector2(BubblePadX, BubblePadY);
        _bubbleText.rectTransform.offsetMax = new Vector2(-BubblePadX, -BubblePadY);
        for (int i = 0; i < _sparks.Length; i++)
        {
            _sparks[i] = UIKit.NewImage("Spark" + i, _bubbleBody, GuideArt.Sparkle(), new Color(1f, 0.85f, 0.3f, 0f));
            _sparks[i].rectTransform.sizeDelta = new Vector2(12f, 12f);
            _sparks[i].rectTransform.anchorMin = _sparks[i].rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        }

        _continueText = UIKit.NewText("Continue", _root, "TAP TO CONTINUE", 11f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Center, true);
        _continueText.rectTransform.anchorMin = _continueText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        _continueText.rectTransform.sizeDelta = new Vector2(200f, 18f);

        _skip = UIKit.PillButton(_root, "ui_btn_blue", "SKIP", new Vector2(80f, 32f), 13f, OnSkipPressed);
        RectTransform sr = (RectTransform)_skip.transform;
        Canvas.ForceUpdateCanvases();
        UIKit.Place(sr, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(80f, 32f), new Vector2(-10f, -10f - UIKit.SafeTop(_root)));

        SetVisible(false);
    }

    private void SetVisible(bool on)
    {
        _hand.gameObject.SetActive(on);
        _trail.color = Color.clear;
        _ring.gameObject.SetActive(on);
        _bubble.gameObject.SetActive(on);
        _continueText.gameObject.SetActive(on);
        _skip.gameObject.SetActive(on);
        _dimButton.gameObject.SetActive(on);
        for (int i = 0; i < 4; i++) _dim[i].gameObject.SetActive(on);
    }

    // ------------------------------------------------------------------ adim
    private void Begin(GuideStep s)
    {
        _step = s;
        _stepVersion++;
        _shownAt = Time.unscaledTime;
        _pressStart = -1f;
        _canvas.sortingOrder = s.SortingOrder;

        bool hasTarget = s.Target.IsSet;
        _trail.color = Color.clear;
        _hand.gameObject.SetActive(hasTarget && s.Gesture != GuideGesture.None && _handImg.sprite != null);
        _ring.gameObject.SetActive(hasTarget && s.Ring);
        _bubble.gameObject.SetActive(!string.IsNullOrEmpty(s.Text));
        // yazi secili dilde olculur (Turkce daha uzun): balon her zaman yaziyi tam sarar
        string shown = string.IsNullOrEmpty(s.Text) ? "" : Loc.T(s.Text, _bubbleText.font);
        _bubbleText.text = shown;
        LocRunner.Track(_bubbleText, s.Text ?? "", shown);
        _bubbleText.maxVisibleCharacters = 0;
        _bubbleShownAt = Time.unscaledTime;
        _sparkAt = Time.unscaledTime + 0.12f;
        for (int i = 0; i < _sparks.Length; i++)
        {
            float a = (i * 90f + 45f + UnityEngine.Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            _sparkVel[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(28f, 40f);
        }
        _continueText.gameObject.SetActive(s.Spotlight);
        _skip.gameObject.SetActive(s.Spotlight && s.OnSkip != null);
        _dimButton.gameObject.SetActive(s.Spotlight);
        for (int i = 0; i < 4; i++) _dim[i].gameObject.SetActive(s.Spotlight);
        _dimButton.transform.SetSiblingIndex(4);   // karartmanin ustu, el / balonun alti

        // balon boyutu yaziya gore
        // balon boyutu yaziya gore: derli toplu (ekran genisliginin en fazla ~%65'i)
        float maxW = Mathf.Min(s.Banner ? 268f : 232f, _root.rect.width - 24f);
        float wrap = maxW - BubblePadX * 2f;
        _bubbleText.enableAutoSizing = false;
        _bubbleText.fontSize = 13f;
        Vector2 pref = _bubbleText.GetPreferredValues(shown, wrap, 0f);
        float w = Mathf.Clamp(pref.x + BubblePadX * 2f + 2f, 92f, maxW);
        float h = Mathf.Clamp(pref.y + BubblePadY * 2f + 2f, 34f, 120f);
        _bubble.sizeDelta = new Vector2(w, h);
        _bubbleText.enableAutoSizing = true;   // yine de sigmazsa kuculur, asla tasmaz

        if (_anim != null) StopCoroutine(_anim);
        _anim = StartCoroutine(Animate(s, _stepVersion));
        StartCoroutine(FadeGroup(1f, 0.18f));
        Layout();
    }

    private void End()
    {
        _step = null;
        Owner = null;
        _stepVersion++;
        if (_anim != null) { StopCoroutine(_anim); _anim = null; }
        _hand.localScale = Vector3.one;
        SetVisible(false);
        _group.alpha = _marker != null && _marker.gameObject.activeSelf ? 1f : 0f;
    }

    private void OnTapContinue()
    {
        if (_step == null || !_step.Spotlight) return;
        if (Time.unscaledTime - _shownAt < 0.35f) return;   // yanlislikla cift dokunma
        GuideStep s = _step;
        UIKit.PlayClick();
        End();
        s.OnContinue?.Invoke();
    }

    private void OnSkipPressed()
    {
        if (_step == null) return;
        GuideStep s = _step;
        End();
        s.OnSkip?.Invoke();
    }

    private void LateUpdate()
    {
        UpdateMarker();
        if (_step == null) return;
        AnimateExtras();
        GuideStep s = _step;

        if (s.AutoHideAfter > 0f && Time.unscaledTime - _shownAt >= s.AutoHideAfter)
        {
            End();
            s.OnContinue?.Invoke();
            return;
        }
        if (!s.Spotlight && s.DismissOn != GuideDismiss.None && CheckDismiss(s.DismissOn))
        {
            End();
            s.OnContinue?.Invoke();
            return;
        }
        Layout();
    }

    private bool CheckDismiss(GuideDismiss d)
    {
        UnityEngine.InputSystem.Pointer p = UnityEngine.InputSystem.Pointer.current;
        if (p == null) return false;
        if (Time.unscaledTime - _shownAt < 0.25f) return false;
        if (p.press.wasPressedThisFrame)
        {
            _pressStart = Time.unscaledTime;
            _pressPos = p.position.ReadValue();
            if (d == GuideDismiss.AnyPress) return true;
        }
        // adim acildiginda parmak zaten basiliysa (or. kalkista gaz tutuluyor) olcume simdi basla
        if (_pressStart < 0f && p.press.isPressed)
        {
            _pressStart = Time.unscaledTime;
            _pressPos = p.position.ReadValue();
        }
        if (_pressStart >= 0f && p.press.isPressed)
        {
            if (d == GuideDismiss.Drag && (p.position.ReadValue() - _pressPos).magnitude > Screen.height * 0.03f) return true;
            if (d == GuideDismiss.HoldOneSecond && Time.unscaledTime - _pressStart >= 1f) return true;
        }
        if (p.press.wasReleasedThisFrame) _pressStart = -1f;
        return false;
    }

    // ------------------------------------------------------------------ yerlesim
    private bool TargetLocal(out Vector2 local)
    {
        local = Vector2.zero;
        if (_step == null || !_step.Target.IsSet) return false;
        Vector2? sp = _step.Target.ScreenPos();
        if (!sp.HasValue) return false;
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, sp.Value, null, out local);
    }

    private Vector2 TargetSizeLocal()
    {
        if (_step == null || _step.Target.ScreenSize == null) return new Vector2(70f, 70f);
        Vector2? px = _step.Target.ScreenSize();
        if (!px.HasValue) return new Vector2(70f, 70f);
        float k = _root.rect.width / Mathf.Max(1f, Screen.width);
        return new Vector2(Mathf.Max(40f, px.Value.x * k + 14f), Mathf.Max(40f, px.Value.y * k + 14f));
    }

    private Vector2 _anchor;

    private void Layout()
    {
        bool has = TargetLocal(out Vector2 t);
        Vector2 half = _root.rect.size * 0.5f;
        if (!has) t = new Vector2(0f, -half.y * 0.1f);
        _anchor = t;

        Vector2 size = TargetSizeLocal();
        _ring.anchoredPosition = t;
        float pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 5f);
        float rs = Mathf.Clamp(Mathf.Max(size.x, size.y) * 0.9f, 44f, 130f);
        _ring.sizeDelta = new Vector2(rs, rs) * pulse;
        _ringImg.color = new Color(1f, 0.86f, 0.25f, 0.55f + 0.35f * Mathf.Sin(Time.unscaledTime * 6f));

        // balon: hedef ekranin alt kismindaysa ustunde, ust kismindaysa altinda
        Vector2 bs = _bubble.sizeDelta;
        bool above = t.y < half.y * 0.25f;
        float gap = Mathf.Max(size.y * 0.5f, 30f) + 24f + (above && _hand.gameObject.activeSelf ? 0f : 40f);
        Vector2 bp = t + new Vector2(0f, above ? gap + bs.y * 0.5f : -(gap + bs.y * 0.5f));
        if (!has) bp = new Vector2(0f, half.y * 0.15f);
        bp.x = Mathf.Clamp(bp.x, -half.x + bs.x * 0.5f + 8f, half.x - bs.x * 0.5f - 8f);
        bp.y = Mathf.Clamp(bp.y, -half.y + bs.y * 0.5f + 60f, half.y - bs.y * 0.5f - 60f);
        if (_step != null && _step.Banner)
        {
            // sabit serit: alt butonlarin ustu; hedef tam oradaysa ust bilgi satirinin alti
            float low = -half.y + 100f + UIKit.SafeBottom(_root) + bs.y * 0.5f;
            float high = half.y - 128f - UIKit.SafeTop(_root) - bs.y * 0.5f;
            bool top = has && Mathf.Abs(t.y - low) < bs.y * 0.5f + size.y * 0.5f + 30f;
            bp = new Vector2(0f, top ? high : low);
        }
        _bubble.anchoredPosition = bp;
        _continueText.rectTransform.anchoredPosition = bp + new Vector2(0f, -bs.y * 0.5f - 14f);

        // kuyruk hedefe baksin (hedef yoksa ya da serit modunda gizli)
        bool tailOn = has && _step != null && !_step.Banner && Mathf.Abs(t.y - bp.y) > bs.y * 0.5f + 8f;
        _tail.gameObject.SetActive(tailOn);
        if (tailOn)
        {
            bool down = t.y < bp.y;
            float tx = Mathf.Clamp(t.x - bp.x, -bs.x * 0.5f + 18f, bs.x * 0.5f - 18f);
            _tail.anchorMin = _tail.anchorMax = new Vector2(0.5f, down ? 0f : 1f);
            _tail.anchoredPosition = new Vector2(tx, down ? 2.2f : -2.2f);
            _tail.localEulerAngles = new Vector3(0f, 0f, down ? 0f : 180f);
        }

        if (_step != null && _step.Spotlight)
        {
            // hedefin cevresi: ust, alt, sol, sag
            Vector2 hs = has ? size * 0.5f + new Vector2(6f, 6f) : Vector2.zero;
            float W = _root.rect.width + 40f, H = _root.rect.height + 40f;
            PlaceDim(0, new Vector2(-W * 0.5f, t.y + hs.y), new Vector2(W * 0.5f, H * 0.5f));
            PlaceDim(1, new Vector2(-W * 0.5f, -H * 0.5f), new Vector2(W * 0.5f, t.y - hs.y));
            PlaceDim(2, new Vector2(-W * 0.5f, t.y - hs.y), new Vector2(t.x - hs.x, t.y + hs.y));
            PlaceDim(3, new Vector2(t.x + hs.x, t.y - hs.y), new Vector2(W * 0.5f, t.y + hs.y));
        }
    }

    private void PlaceDim(int i, Vector2 min, Vector2 max)
    {
        RectTransform r = _dim[i].rectTransform;
        r.pivot = new Vector2(0f, 0f);
        r.anchoredPosition = min;
        r.sizeDelta = new Vector2(Mathf.Max(0f, max.x - min.x), Mathf.Max(0f, max.y - min.y));
    }

    // ------------------------------------------------------------------ el animasyonu
    private IEnumerator Animate(GuideStep s, int version)
    {
        while (_step == s && version == _stepVersion)
        {
            switch (s.Gesture)
            {
                case GuideGesture.Tap:
                    yield return Press(0.16f, 0.2f, s);
                    yield return Wait(0.6f);
                    break;
                case GuideGesture.DoubleTap:
                    yield return Press(0.12f, 0.14f, s);
                    yield return Press(0.12f, 0.14f, s);
                    yield return Wait(0.7f);
                    break;
                case GuideGesture.Hold:
                    yield return Press(0.18f, 0f, s);
                    yield return HoldPulse(1.1f, s);
                    yield return Release(0.2f, s);
                    yield return Wait(0.4f);
                    break;
                case GuideGesture.Swipe:
                    yield return SwipeOnce(s, s.SwipeDir.normalized);
                    if (s.SwipeBothWays) yield return SwipeOnce(s, -s.SwipeDir.normalized);
                    yield return Wait(0.35f);
                    break;
                case GuideGesture.Point:
                    yield return Bob(1.2f, s);
                    break;
                default:
                    yield return null;
                    break;
            }
        }
    }

    /// <summary>Kaydirmada parmagin gectigi yol: arkaya dogru incelen, sonen serit.</summary>
    private void PlaceTrail(Vector2 from, Vector2 to, float alpha)
    {
        Vector2 d = to - from;
        RectTransform r = _trail.rectTransform;
        r.anchoredPosition = _anchor + to + d.normalized * TrailWidth * 0.5f;
        r.sizeDelta = new Vector2(d.magnitude + TrailWidth, TrailWidth);
        r.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        _trail.color = new Color(1f, 0.86f, 0.32f, 0.85f * alpha);
    }

    private void PlaceHand(Vector2 offset, float scale, float alpha)
    {
        _trail.color = Color.clear;
        _hand.anchoredPosition = _anchor + offset;
        _hand.localScale = new Vector3(scale, scale, 1f);
        Color c = _handImg.color;
        c.a = alpha;
        _handImg.color = c;
    }

    private static float PopCurve(float u)
    {
        if (u >= 1f) return 1f;
        // 0 -> 1.12 -> 0.97 -> 1 (yaylanarak)
        return 1f - Mathf.Exp(-6f * u) * Mathf.Cos(u * 9f);
    }

    /// <summary>Balonun yaylanarak acilmasi, yazinin akarak gelmesi ve kivilcimlar.</summary>
    private void AnimateExtras()
    {
        float now = Time.unscaledTime;
        if (_bubble.gameObject.activeSelf)
        {
            float u = Mathf.Clamp01((now - _bubbleShownAt) / 0.42f);
            float k = PopCurve(u) * (0.55f + 0.45f * Mathf.Min(1f, u * 4f));
            float bob = 2f * Mathf.Sin((now - _bubbleShownAt) * 2.4f);
            _bubbleBody.localScale = new Vector3(k, k, 1f);
            float by = bob * Mathf.Clamp01(u * 2f);
            _bubbleBody.offsetMin = new Vector2(0f, by);
            _bubbleBody.offsetMax = new Vector2(0f, by);
            int chars = _bubbleText.text.Length;
            float typed = Mathf.Clamp01((now - _bubbleShownAt - 0.08f) / Mathf.Clamp(chars * 0.018f, 0.2f, 0.6f));
            _bubbleText.maxVisibleCharacters = typed >= 1f ? 99999 : Mathf.CeilToInt(chars * typed);

            float su = (now - _sparkAt) / 0.6f;
            for (int i = 0; i < _sparks.Length; i++)
            {
                RectTransform sr = _sparks[i].rectTransform;
                bool on = su >= 0f && su < 1f;
                Vector2 corner = new Vector2(Mathf.Sign(_sparkVel[i].x) * _bubble.sizeDelta.x * 0.45f, Mathf.Sign(_sparkVel[i].y) * _bubble.sizeDelta.y * 0.4f);
                sr.anchoredPosition = corner + _sparkVel[i] * Mathf.Max(0f, su);
                float sc = on ? Mathf.Sin(Mathf.Clamp01(su) * Mathf.PI) : 0f;
                sr.localScale = new Vector3(sc, sc, 1f);
                sr.localEulerAngles = new Vector3(0f, 0f, su * 180f);
                _sparks[i].color = new Color(1f, 0.86f, 0.3f, on ? 1f - su * 0.6f : 0f);
            }
        }
    }

    private IEnumerator Press(float down, float up, GuideStep s)
    {
        float t = 0f;
        while (t < down && _step == s) { t += Time.unscaledDeltaTime; PlaceHand(Vector2.zero, Mathf.Lerp(1f, 0.8f, t / down), 1f); yield return null; }
        t = 0f;
        while (t < up && _step == s) { t += Time.unscaledDeltaTime; PlaceHand(Vector2.zero, Mathf.Lerp(0.8f, 1f, t / up), 1f); yield return null; }
        PlaceHand(Vector2.zero, up > 0f ? 1f : 0.8f, 1f);
    }

    private IEnumerator Release(float dur, GuideStep s)
    {
        float t = 0f;
        while (t < dur && _step == s) { t += Time.unscaledDeltaTime; PlaceHand(Vector2.zero, Mathf.Lerp(0.8f, 1f, t / dur), 1f); yield return null; }
    }

    private IEnumerator HoldPulse(float dur, GuideStep s)
    {
        float t = 0f;
        while (t < dur && _step == s)
        {
            t += Time.unscaledDeltaTime;
            PlaceHand(Vector2.zero, 0.8f + 0.02f * Mathf.Sin(t * 20f), 1f);
            yield return null;
        }
    }

    private IEnumerator SwipeOnce(GuideStep s, Vector2 dir)
    {
        Vector2 from = -dir * s.SwipeLength * 0.35f, to = dir * s.SwipeLength * 0.65f;
        float t = 0f;
        while (t < 0.2f && _step == s) { t += Time.unscaledDeltaTime; PlaceHand(from, Mathf.Lerp(1f, 0.82f, t / 0.2f), Mathf.Clamp01(t / 0.12f)); yield return null; }
        t = 0f;
        while (t < 0.5f && _step == s)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.5f));
            PlaceHand(Vector2.Lerp(from, to, u), 0.82f, 1f);
            PlaceTrail(from, Vector2.Lerp(from, to, u), Mathf.Clamp01(u * 4f));
            yield return null;
        }
        t = 0f;
        while (t < 0.22f && _step == s) { t += Time.unscaledDeltaTime; PlaceHand(to, Mathf.Lerp(0.82f, 1f, t / 0.22f), 1f - t / 0.22f); PlaceTrail(from, to, 1f - t / 0.22f); yield return null; }
    }

    private IEnumerator Bob(float dur, GuideStep s)
    {
        float t = 0f;
        while (t < dur && _step == s)
        {
            t += Time.unscaledDeltaTime;
            PlaceHand(new Vector2(0f, -8f * Mathf.Abs(Mathf.Sin(t * 5f))), 1f, 1f);
            yield return null;
        }
    }

    private static IEnumerator Wait(float sec)
    {
        float end = Time.unscaledTime + sec;
        while (Time.unscaledTime < end) yield return null;
    }

    private IEnumerator FadeGroup(float to, float dur)
    {
        float from = _group.alpha, t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            _group.alpha = Mathf.Lerp(from, to, t / dur);
            yield return null;
        }
        _group.alpha = to;
    }

    // ------------------------------------------------------------------ gorseller
    private const float TrailWidth = 15f;
    private static Sprite _handSprite, _ringSprite, _trailSprite;

    /// <summary>Kaydirma izi: sagda (parmak ucunda) dolgun ve yuvarlak, sola dogru incelip sonen serit.</summary>
    private static Sprite TrailSprite()
    {
        if (_trailSprite != null) return _trailSprite;
        const int w = 128, h = 32;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                float half = Mathf.Lerp(0.25f, 0.92f, u);
                float cap = Mathf.Clamp01((u - 0.87f) / 0.13f);
                half *= Mathf.Sqrt(Mathf.Max(0f, 1f - cap * cap));
                float a = Mathf.Clamp01((half - v) * h * 0.5f + 0.5f) * u * u;
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        _trailSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return _trailSprite;
    }

    private static Sprite HandSprite()
    {
        if (_handSprite != null) return _handSprite;
        _handSprite = Resources.Load<Sprite>("tutorial_hand");
        if (_handSprite == null)
        {
            Texture2D tex = Resources.Load<Texture2D>("tutorial_hand");
            if (tex != null) _handSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
        return _handSprite;
    }

    /// <summary>Yumusak kenarli halka (kod ile uretilir).</summary>
    public static Sprite RingSprite()
    {
        if (_ringSprite != null) return _ringSprite;
        const int n = 128;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.86f) / 0.1f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        _ringSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return _ringSprite;
    }
}

/// <summary>Kilavuz ilerlemesi ve acma/kapama ayari (PlayerPrefs).</summary>
public static class GuideProgress
{
    private const string EnabledKey = "guide_enabled";

    /// <summary>Ayarlar > TIPS: kapaliysa el / ipucu / bosta tepkiler gosterilmez (menu turu haric hic).</summary>
    public static bool Enabled
    {
        get => PlayerPrefs.GetInt(EnabledKey, 1) == 1;
        set { PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0); PlayerPrefs.Save(); if (!value) Guide.Hide(); }
    }

    /// <summary>Gelistirici: ogretici bolumler bitirilmis olsa bile her seferinde gosterilsin (DevTools).</summary>
    public static bool Force => DevTools.ForceTutorials;

    public static int Count(string id) => PlayerPrefs.GetInt("guide_" + id, 0);
    public static bool Seen(string id) => Count(id) > 0;

    public static void Mark(string id)
    {
        PlayerPrefs.SetInt("guide_" + id, Count(id) + 1);
        PlayerPrefs.Save();
    }
}

/// <summary>Kilavuz gorselleri (kodla cizilir): konusma balonu, kuyrugu, kivilcim ve hedef ignesi.</summary>
public static class GuideArt
{
    private static Sprite _bubble, _tail, _spark, _pin;
    private static readonly Color Navy = new Color32(36, 40, 82, 255);
    private static readonly Color Top = Color.white, Bottom = new Color32(230, 238, 252, 255);

    public static Sprite Bubble()
    {
        if (_bubble != null) return _bubble;
        const int n = 96; const float r = 30f, o = 5f;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f);
                float d = RoundBox(p, new Vector2(n * 0.5f - 1.5f, n * 0.5f - 1.5f), r);
                Color fill = Color.Lerp(Bottom, Top, Mathf.Clamp01((y - 30f) / 40f));
                Color c = Over(new Color(0f, 0f, 0f, 0f), Navy, Cover(d));
                c = Over(c, fill, Cover(d + o));
                // ustte ince parlak serit
                float hl = RoundBox(p - new Vector2(0f, n * 0.5f - 15f), new Vector2(n * 0.5f - 22f, 1.6f), 1.6f);
                c = Over(c, new Color(1f, 1f, 1f, 0.9f), Cover(hl) * Mathf.Clamp01(-(d + o) / 3f));
                px[y * n + x] = c;
            }
        _bubble = Make(px, n, n, new Vector4(40f, 40f, 40f, 40f));
        return _bubble;
    }

    /// <summary>Asagi bakan kuyruk; ust kenarinda cizgi yok ki balona dikissiz baglansin.</summary>
    public static Sprite Tail()
    {
        if (_tail != null) return _tail;
        const int w = 60, h = 40; const float o = 5f;
        Vector2 a = new Vector2(4f, h), b = new Vector2(w - 4f, h), tip = new Vector2(w * 0.5f, 3f);
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float d1 = Side(p, tip, a), d2 = Side(p, b, tip);
                float d = Mathf.Max(d1, d2);
                Color c = Over(new Color(0f, 0f, 0f, 0f), Navy, Cover(d));
                c = Over(c, Bottom, Cover(d + o));
                px[y * w + x] = c;
            }
        _tail = Make(px, w, h, Vector4.zero);
        return _tail;
    }

    public static Sprite Sparkle()
    {
        if (_spark != null) return _spark;
        const int n = 32;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - n * 0.5f) / (n * 0.5f), dy = Mathf.Abs(y + 0.5f - n * 0.5f) / (n * 0.5f);
                float v = Mathf.Sqrt(dx) + Mathf.Sqrt(dy);
                float a = Mathf.Clamp01((1f - v) * 8f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        _spark = Make(px, n, n, Vector4.zero);
        return _spark;
    }

    /// <summary>Yesil harita ignesi (oyuncunun gidecegi yer).</summary>
    public static Sprite Pin()
    {
        if (_pin != null) return _pin;
        const int w = 52, h = 68;
        Color green = new Color32(76, 217, 100, 255), light = new Color32(150, 240, 165, 255);
        Vector2 c = new Vector2(w * 0.5f, h - 24f);
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float head = (p - c).magnitude - 19f;
                float cone = Mathf.Max(Side(p, new Vector2(w * 0.5f, 3f), new Vector2(w * 0.5f - 15f, c.y - 8f)),
                                       Side(p, new Vector2(w * 0.5f + 15f, c.y - 8f), new Vector2(w * 0.5f, 3f)));
                cone = Mathf.Max(cone, p.y - c.y);
                float d = Mathf.Min(head, cone);
                Color col = Over(new Color(0f, 0f, 0f, 0f), Navy, Cover(d - 2.5f));
                col = Over(col, green, Cover(d + 2.5f));
                col = Over(col, light, Cover((p - c - new Vector2(-5f, 6f)).magnitude - 6f));
                col = Over(col, Color.white, Cover((p - c).magnitude - 7f));
                px[y * w + x] = col;
            }
        _pin = Make(px, w, h, Vector4.zero);
        return _pin;
    }

    private static Sprite Make(Color32[] px, int w, int h, Vector4 border)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
    }

    /// <summary>p'nin a-&gt;b dogrusuna isaretli uzakligi (soldaki taraf negatif).</summary>
    private static float Side(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 e = (b - a).normalized;
        Vector2 nrm = new Vector2(-e.y, e.x);
        return Vector2.Dot(p - a, nrm);
    }

    private static float Cover(float sdf) => Mathf.Clamp01(0.5f - sdf);

    private static Color Over(Color under, Color top, float a)
    {
        if (a <= 0f) return under;
        float ta = top.a * a;
        float oa = ta + under.a * (1f - ta);
        if (oa <= 0f) return new Color(0f, 0f, 0f, 0f);
        Color c = (top * ta + under * under.a * (1f - ta)) / oa;
        c.a = oa;
        return c;
    }

    private static float RoundBox(Vector2 p, Vector2 half, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + new Vector2(r, r);
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }
}
