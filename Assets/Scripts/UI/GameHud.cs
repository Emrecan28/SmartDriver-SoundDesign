using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Oyun ici ust bar (ortak stil): solda kalpler, ortada sure (altinda kucuk level yazisi), sagda kalan hamle ve pause.
/// Sahneye eklenmesi gerekmez; MobileBootstrap gameplay sahnelerinde kurar.
/// Son 10 saniyede sure kirmiziya doner ve atar.
/// </summary>
[DisallowMultipleComponent]
public sealed class GameHud : MonoBehaviour
{
    private const int SortingOrder = 50;
    private const float WarnSeconds = 10f;
    private static readonly Color PlateTint = new Color(0.05f, 0.07f, 0.13f, 0.72f);   // karda / buzda da okunur

    private RectTransform _bar;
    private RectTransform _timerPill;
    private TMP_Text _timeText;
    private TMP_Text _levelText;
    private int _lastShown = int.MinValue;
    private bool _warn;

    private RectTransform _movesPill;
    private TMP_Text _movesText;
    private int _lastMovesLeft = int.MinValue;
    private readonly Image[] _hearts = new Image[GameStats.MaxCrashes];
    private int _lastHearts = GameStats.MaxCrashes;

    public static void Ensure()
    {
        if (FindFirstObjectByType<GameHud>() != null) return;
        new GameObject("GameHud").AddComponent<GameHud>();
    }

    private void Awake()
    {
        UIKit.CreateCanvas(gameObject, SortingOrder);

        _bar = UIKit.NewRect("TopBar", transform);
        _bar.anchorMin = new Vector2(0f, 1f);
        _bar.anchorMax = new Vector2(1f, 1f);
        _bar.pivot = new Vector2(0.5f, 1f);
        _bar.sizeDelta = new Vector2(0f, 44f);
        _bar.anchoredPosition = Vector2.zero;

        // solda: carpisma haklari (kalkanlar; kalp artik oyunun canlarini gosterir)
        for (int i = 0; i < _hearts.Length; i++)
        {
            Image h = UIKit.NewImage("Shield" + i, _bar, MonetArt.Shield(true), Color.white);
            UIKit.Place(h.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 22f), new Vector2(11f + i * 23f, 0f));
            _hearts[i] = h;
        }

        // ortada: sure, altinda kucuk level yazisi
        Image timer = UIKit.NewImage("Timer", _bar, UIKit.GetSprite("ui_round"), PlateTint);
        timer.type = Image.Type.Sliced;
        timer.pixelsPerUnitMultiplier = 2f;
        _timerPill = timer.rectTransform;
        UIKit.Place(_timerPill, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(94f, 32f), Vector2.zero);
        Image clock = UIKit.NewIcon("Clock", _timerPill, "ui_icon_timer", 26f);
        _watch = clock.rectTransform;
        UIKit.Place(_watch, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(26f, 26f), WatchHome);
        _timeText = UIKit.NewText("Time", _timerPill, "00:00", 16f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Stretch(_timeText.rectTransform);
        _timeText.rectTransform.offsetMin = new Vector2(16f, 0f);

        Image lp = UIKit.NewImage("LevelPlate", _bar, UIKit.GetSprite("ui_round"), PlateTint);
        lp.type = Image.Type.Sliced;
        lp.pixelsPerUnitMultiplier = 4f;
        UIKit.Place(lp.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(84f, 14f), new Vector2(0f, -17f));
        _levelText = UIKit.NewText("Level", _bar, "LEVEL " + LevelProgression.GetCurrentLevel(), 10f,
            Color.white, TextAlignmentOptions.Center, true);
        UIKit.Place(_levelText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(120f, 14f), new Vector2(0f, -17f));

        // zor bolum / ambulans gorevi: seviye yazisinin altinda renkli etiket
        int lvl = LevelProgression.GetCurrentLevel();
        LevelTier.Kind tier = LevelTier.For(lvl);
        bool rescue = LevelTier.IsRescue(lvl);
        if (tier != LevelTier.Kind.Normal || rescue)
        {
            Image chip = UIKit.NewImage("Tier", _bar, UIKit.GetSprite("ui_round"), rescue ? LevelTier.RescueColor : LevelTier.TierColor(tier));
            chip.type = Image.Type.Sliced;
            chip.pixelsPerUnitMultiplier = 3f;
            UIKit.Place(chip.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(84f, 13f), new Vector2(0f, -32f));
            TMP_Text ct = UIKit.NewText("Text", chip.rectTransform, rescue ? "AMBULANCE" : LevelTier.Label(tier), 8.5f, Color.white, TextAlignmentOptions.Center, true);
            UIKit.Stretch(ct.rectTransform);
        }

        // sagda: kalan hamle + pause
        Image movesBg = UIKit.NewImage("Moves", _bar, UIKit.GetSprite("ui_round"), PlateTint);
        movesBg.type = Image.Type.Sliced;
        movesBg.pixelsPerUnitMultiplier = 2f;
        _movesPill = movesBg.rectTransform;
        UIKit.Place(_movesPill, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(54f, 32f), new Vector2(-56f, 0f));
        TMP_Text cap = UIKit.NewText("Caption", _movesPill, "MOVES", 8f, new Color(1f, 1f, 1f, 0.9f));
        UIKit.Place(cap.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(54f, 11f), new Vector2(0f, -3f));
        _movesText = UIKit.NewText("Count", _movesPill, "", 14f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Place(_movesText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(54f, 20f), new Vector2(0f, 2f));

        Button pause = UIKit.IconButton(_bar, "ui_btn_pause", 38f, OpenPause);
        UIKit.Place((RectTransform)pause.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(38f, 38f), new Vector2(-10f, 0f));

        // pause'un altinda: ipucu ampulu (takilinca yanip soner)
        _bulbGlow = UIKit.NewImage("HintGlow", _bar, WatchArt.Disc(), new Color(1f, 0.9f, 0.35f, 0f));
        UIKit.Place(_bulbGlow.rectTransform, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(46f, 46f), new Vector2(-29f, -42f));
        Image bulb = UIKit.NewImage("HintBulb", _bar, WatchArt.Bulb(), Color.white, true);
        bulb.preserveAspect = true;
        _bulb = bulb.rectTransform;
        UIKit.Place(_bulb, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(34f, 34f), new Vector2(-29f, -42f));
        Button hb = bulb.gameObject.AddComponent<Button>();
        hb.targetGraphic = bulb;
        bulb.gameObject.AddComponent<KitPress>().HandlesClickSound = true;
        hb.onClick.AddListener(() =>
        {
            UIKit.PlayClick();
            SetHintAttention(false);
            HintPressed?.Invoke();
        });
        _hintButton = _bulb;
        if (!HintStock.FreeAt(LevelProgression.GetCurrentLevel()))
        {
            Image cb = UIKit.NewImage("HintCount", _bulb, UIKit.GetSprite("ui_round"), new Color32(214, 44, 44, 255));
            cb.type = Image.Type.Sliced;
            cb.pixelsPerUnitMultiplier = 4f;
            UIKit.Place(cb.rectTransform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(17f, 15f), new Vector2(-3f, 4f));
            _hintCount = UIKit.NewText("N", cb.rectTransform, "", 10f, Color.white, TextAlignmentOptions.Center);
            UIKit.Stretch(_hintCount.rectTransform);
        }

        // kalplerin altinda: guclendirici cantasi
        Image tb = UIKit.NewImage("Boosters", _bar, BoosterArt.Toolbox(), Color.white, true);
        tb.preserveAspect = true;
        UIKit.Place(tb.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 36f), new Vector2(29f, -42f));
        Button bb = tb.gameObject.AddComponent<Button>();
        bb.targetGraphic = tb;
        tb.gameObject.AddComponent<KitPress>().HandlesClickSound = true;
        bb.onClick.AddListener(() =>
        {
            UIKit.PlayClick();
            PuzzleBoosters.Open();
        });
    }

    // ------------------------------------------------------------------ ipucu ampulu
    /// <summary>Ampule dokunuldu (CarPuzzleCoach dinler).</summary>
    public static event System.Action HintPressed;
    private static RectTransform _hintButton;
    private static bool _attention;
    private RectTransform _bulb;
    private Image _bulbGlow;
    private TMP_Text _hintCount;
    private float _hintAt;

    public static RectTransform HintButtonRect => _hintButton;

    /// <summary>Ampul dikkat ceksin mi (yanip soner, sallanir).</summary>
    public static void SetHintAttention(bool on) => _attention = on;

    private void UpdateBulb()
    {
        if (_bulb == null) return;
        float t = Time.unscaledTime;
        if (_hintCount != null && t >= _hintAt)
        {
            _hintAt = t + 0.25f;
            int n = HintStock.Left;
            string left = n > 0 ? n.ToString() : "+";
            if (_hintCount.text != left) _hintCount.text = left;
        }
        float a = _attention ? 0.25f + 0.3f * Mathf.Abs(Mathf.Sin(t * 4f)) : 0f;
        _bulbGlow.color = new Color(1f, 0.9f, 0.35f, Mathf.MoveTowards(_bulbGlow.color.a, a, Time.unscaledDeltaTime * 4f));
        float s = _attention ? 1f + 0.08f * Mathf.Abs(Mathf.Sin(t * 4f)) : 1f;
        _bulb.localScale = new Vector3(s, s, 1f);
        _bulb.localEulerAngles = new Vector3(0f, 0f, _attention ? 8f * Mathf.Sin(t * 7f) * Mathf.Max(0f, Mathf.Sin(t * 1.3f)) : 0f);
    }

    private void Start()
    {
        GameplayTimerAndLevelUI t = GameplayTimerAndLevelUI.Instance;
        if (t != null) t.HideLegacyUi();
        ApplySafeArea();
        // level baslangic afisi (ogretici el oynuyorsa gosterme)
        if (FindFirstObjectByType<TutorialHand>() == null) Fx.LevelIntro(LevelProgression.GetCurrentLevel());
    }

    private void ApplySafeArea()
    {
        Canvas.ForceUpdateCanvases();
        float top = UIKit.SafeTop((RectTransform)transform);
        _bar.anchoredPosition = new Vector2(0f, -(6f + top));
    }

    private void Update()
    {
        UpdateMovesAndHearts();
        UpdateBulb();

        GameplayTimerAndLevelUI t = GameplayTimerAndLevelUI.Instance;
        if (t == null || _timeText == null) return;

        float remaining = t.RemainingSeconds;
        UpdateWatch(t, remaining);
        int sec = Mathf.CeilToInt(remaining);
        if (sec != _lastShown)
        {
            bool first = _lastShown == int.MinValue;
            _lastShown = sec;
            _timeText.text = UIKit.FormatTime(remaining);
            bool warn = remaining <= WarnSeconds && !t.IsEnded;
            if (warn != _warn)
            {
                _warn = warn;
                _timeText.color = warn ? new Color(1f, 0.38f, 0.32f) : Color.white;
            }
            if (!first) OnSecond(t, sec);
        }
    }

    // ------------------------------------------------------------------ saat simgesi efektleri
    private static readonly Vector2 WatchHome = new Vector2(6f, 1f);
    private RectTransform _watch;
    private Coroutine _wobbleCo;
    private float _shake;
    private bool _tockNext;

    private void UpdateWatch(GameplayTimerAndLevelUI t, float remaining)
    {
        if (_watch == null) return;
        // titreme (son dakika)
        _shake = Mathf.MoveTowards(_shake, 0f, Time.unscaledDeltaTime * 6f);
        Vector2 j = _shake > 0f ? new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * _shake * 1.6f : Vector2.zero;
        _watch.anchoredPosition = WatchHome + j;
    }

    /// <summary>Her yeni saniyede: sakinken arada bir sallanir; sure azaldikca sallanir ve tik-tak sesi gelir.</summary>
    private void OnSecond(GameplayTimerAndLevelUI t, int sec)
    {
        if (t.IsEnded || Time.timeScale <= 0f || GameplayTimerAndLevelUI.Hold || !isActiveAndEnabled) return;
        int total = Mathf.Max(1, t.TotalSeconds);
        int warnAt = total >= 240 ? 120 : Mathf.Max(15, Mathf.RoundToInt(total * 0.4f));
        int hurryAt = total >= 240 ? 60 : Mathf.Max(10, Mathf.RoundToInt(total * 0.2f));

        if (sec <= WarnSeconds)
        {
            Sfx.ClockTick(true, 0.55f);
            Wobble(12f, 0.4f);
            _shake = 1.4f;
            StartCoroutine(KitPanel.Punch(_timerPill, 0.12f));
        }
        else if (sec <= hurryAt)
        {
            // game-audio final: calm background, no ticking until the last seconds
            // Sfx.ClockTick(_tockNext, 0.32f);
            _tockNext = !_tockNext;
            Wobble(6f, 0.3f);
            _shake = 0.7f;
        }
        else if (sec <= warnAt)
        {
            if (sec % 5 == 0)
            {
                // game-audio final: calm background, no ticking until the last seconds
            // Sfx.ClockTick(false, 0.22f);
                Wobble(9f, 0.5f);
            }
        }
        else if (sec % 20 == 0)
        {
            Wobble(8f, 0.6f);       // arada bir "ben buradayim" sallanmasi (sessiz)
        }
    }

    private void Wobble(float degrees, float duration)
    {
        if (_wobbleCo != null) StopCoroutine(_wobbleCo);
        _wobbleCo = StartCoroutine(WobbleRoutine(degrees, duration));
    }

    private System.Collections.IEnumerator WobbleRoutine(float degrees, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / duration);
            float a = Mathf.Sin(u * Mathf.PI * 5f) * degrees * (1f - u);
            float s = 1f + 0.08f * Mathf.Sin(u * Mathf.PI) * (degrees / 12f);
            _watch.localEulerAngles = new Vector3(0f, 0f, a);
            _watch.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        _watch.localEulerAngles = Vector3.zero;
        _watch.localScale = Vector3.one;
        _wobbleCo = null;
    }

    private void UpdateMovesAndHearts()
    {
        // sinirli levellerde kalan hamle, sinirsizlarda yapilan hamle gosterilir
        bool limited = GameStats.HasMoveLimit;
        int left = limited ? GameStats.MovesLeft : GameStats.Moves;
        if (left != _lastMovesLeft && _movesText != null)
        {
            bool first = _lastMovesLeft == int.MinValue;
            _lastMovesLeft = left;
            bool low = limited && left <= 3;
            _movesText.text = left.ToString();
            _movesText.color = low ? new Color(1f, 0.42f, 0.36f) : Color.white;
            if (!first && isActiveAndEnabled) StartCoroutine(PunchFromOne(_movesPill, low ? 0.16f : 0.08f));
        }

        int hearts = GameStats.HeartsLeft;
        if (hearts != _lastHearts)
        {
            for (int i = 0; i < _hearts.Length; i++)
            {
                if (_hearts[i] == null) continue;
                _hearts[i].sprite = MonetArt.Shield(i < hearts);
            }
            // kaybedilen kalbi salla
            if (hearts < _lastHearts && hearts >= 0 && hearts < _hearts.Length && _hearts[hearts] != null && isActiveAndEnabled)
                StartCoroutine(PunchFromOne(_hearts[hearts].rectTransform, 0.35f));
            _lastHearts = hearts;
        }
    }

    /// <summary>Ust uste binse de olcegi kaydirmayan kisa buyume (her zaman 1'e doner).</summary>
    private static System.Collections.IEnumerator PunchFromOne(RectTransform r, float amount)
    {
        const float dur = 0.18f;
        float t = 0f;
        while (t < dur && r != null)
        {
            t += Time.unscaledDeltaTime;
            float s = 1f + amount * Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);
            r.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        if (r != null) r.localScale = Vector3.one;
    }

    private void OpenPause()
    {
        PauseMenuController pause = FindFirstObjectByType<PauseMenuController>();
        if (pause != null) pause.Open();
    }
}

/// <summary>Kronometre gorselleri (kodla cizilir, dosya gerekmez).</summary>
public static class WatchArt
{
    private static Sprite _disc;

    private static Sprite _bulbSprite;

    /// <summary>Ipucu ampulu: lacivert kenarli sari ampul, gri vida, parlama.</summary>
    public static Sprite Bulb()
    {
        if (_bulbSprite != null) return _bulbSprite;
        const int n = 192;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        Color navy = new Color32(36, 40, 82, 255), yellow = new Color32(255, 214, 64, 255), deep = new Color32(245, 170, 40, 255);
        Color grey = new Color32(176, 186, 206, 255);
        Vector2 c = new Vector2(48f, 58f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f) * 0.5f;
                float glass = (p - c).magnitude - 27f;
                float neck = RoundBox(p - new Vector2(48f, 30f), new Vector2(13f, 10f), 4f);
                float body = Mathf.Min(glass, neck);
                float screw = RoundBox(p - new Vector2(48f, 17f), new Vector2(12f, 8f), 4f);
                float tip = RoundBox(p - new Vector2(48f, 7f), new Vector2(6f, 3f), 2.5f);
                Color col = new Color(0f, 0f, 0f, 0f);
                col = Over(col, navy, Cover(Mathf.Min(Mathf.Min(body, screw), tip) - 5f));
                col = Over(col, deep, Cover(body));
                col = Over(col, yellow, Cover((p - c - new Vector2(-3f, 3f)).magnitude - 23f));
                col = Over(col, grey, Cover(screw));
                col = Over(col, navy, Cover(Mathf.Abs(p.y - 17f) - 1.3f) * Cover(screw + 1f));
                col = Over(col, navy, Cover(tip));
                col = Over(col, new Color(1f, 1f, 1f, 0.9f), Cover(RoundBox(Rot(p - new Vector2(37f, 66f), 35f), new Vector2(3.5f, 8f), 3.5f)));
                px[y * n + x] = col;
            }
        tex.SetPixels32(px);
        tex.Apply();
        _bulbSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return _bulbSprite;
    }

    /// <summary>Yumusak kenarli dolu daire (dolum halkasi ve gobek icin).</summary>
    public static Sprite Disc()
    {
        if (_disc != null) return _disc;
        const int n = 192;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = (new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude - (n * 0.5f - 1.5f)) * 0.5f;
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Cover(d) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        _disc = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return _disc;
    }

    private static float Cover(float sdf) => Mathf.Clamp01(0.5f - sdf * 2f);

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

    private static Vector2 Rot(Vector2 v, float deg)
    {
        float a = deg * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
        return new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs);
    }
}
