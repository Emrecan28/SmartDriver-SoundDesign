using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Duz, yari saydam koyu kapsul icinde coin (CoinArt: kodla cizilen mat altin sikke) + bakiye.
/// - Coin sabit durur: kendi kendine donme, yildiz parlamasi, kivilcim yok.
/// - Bakiye artinca sayi kayarak artar ve kapsul bir kez hafifce buyuyup kuculur.
/// Sahneye kalici da yerlestirilebilir (MenuLayout); alanlari sahnede kayitlidir.
/// BindWallet kapaliysa (or. surus modundaki tur coinleri) deger SetValue ile verilir.
/// </summary>
[DisallowMultipleComponent]
public sealed class CoinCounter : MonoBehaviour
{
    public const string PillSprite = "Garage/UI/coin_pill";
    public const string SpinFolder = "Driver/CoinSpin";
    public const string GlintSprite = "Driver/sparkle";

    [SerializeField] private TMP_Text text;
    [SerializeField] private Image icon;
    [SerializeField] private Image glint;
    [SerializeField] private bool bindWallet = true;

    private RectTransform _rect;
    private float _shown;
    private int _target;
    private Sprite _face;
    private Sprite[] _spin;
    private float _spinT = -1f;
    private float _nextSpin;
    private float _glintT = -1f;
    private float _nextGlint;
    private Coroutine _pop;
    private static Sprite[] _spinCache;

    public RectTransform Rect => _rect != null ? _rect : (RectTransform)transform;
    public RectTransform IconRect => icon != null ? icon.rectTransform : Rect;

    /// <summary>parent icine (anchor/pivot/pos ile) bir coin kapsulu kurar. height: kapsul yuksekligi.</summary>
    public static CoinCounter Create(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, float height = 32f,
        TMP_FontAsset font = null, bool bindWallet = true)
    {
        float w = height * 3.2f;
        Sprite pill = Resources.Load<Sprite>(PillSprite);
        Image bg = UIKit.NewImage("Coins", parent, pill, Color.white);
        if (pill == null)
        {
            bg.sprite = UIKit.GetSprite("ui_round");
            bg.color = UIKit.DarkTint;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 2f * 32f / height;
        }
        UIKit.Place(bg.rectTransform, anchor, pivot, new Vector2(w, height), pos);

        // coin kapsulun sol ucunda, biraz disari tasarak durur
        float s = height * 1.32f;
        Image ic = UIKit.NewIcon("Coin", bg.rectTransform, "ui_icon_coin", s);
        UIKit.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(s, s), new Vector2(height * 0.12f, 0f));

        Image gl = UIKit.NewImage("Glint", ic.rectTransform, Resources.Load<Sprite>(GlintSprite), new Color(1f, 1f, 1f, 0f));
        UIKit.Place(gl.rectTransform, new Vector2(0.7f, 0.72f), new Vector2(0.5f, 0.5f), new Vector2(s * 0.75f, s * 0.75f), Vector2.zero);
        gl.rectTransform.localScale = Vector3.zero;

        TMP_Text t = UIKit.NewText("Amount", bg.rectTransform, bindWallet ? Wallet.Coins.ToString("N0") : "0", height * 0.58f, Color.white,
            TextAlignmentOptions.MidlineRight, false);
        if (font != null) t.font = font;
        t.enableAutoSizing = true;
        t.fontSizeMax = height * 0.58f;
        t.fontSizeMin = height * 0.3f;
        UIKit.Stretch(t.rectTransform);
        t.rectTransform.offsetMin = new Vector2(height * 0.85f, 0f);
        t.rectTransform.offsetMax = new Vector2(-height * 0.42f, height * 0.04f);

        CoinCounter c = bg.gameObject.AddComponent<CoinCounter>();
        c.text = t;
        c.icon = ic;
        c.glint = gl;
        c.bindWallet = bindWallet;
        c.Init(true);
        return c;
    }

    private void Awake() => Init(false);

    private bool _inited;
    private GameWorld _coinWorld;

    private void Init(bool force)
    {
        if (_inited && !force) return;
        _inited = true;
        _rect = (RectTransform)transform;
        // yeni gorunum: duz kapsul + kodla cizilen coin (sahnedeki eski gorseller yerine)
        Image pill = GetComponent<Image>();
        if (pill != null)
        {
            pill.sprite = CoinArt.Pill;
            pill.type = Image.Type.Simple;
            pill.color = Color.white;
        }
        _coinWorld = WorldState.Current;
        if (icon != null) icon.sprite = CoinArt.For(_coinWorld);
        if (glint != null) glint.gameObject.SetActive(false);
        _face = icon != null ? icon.sprite : null;
        _spin = null;
        _target = bindWallet ? Wallet.Coins : 0;
        _shown = _target;
        Show();
        // yazi konturu sadece oyunda eklenir (editorde malzeme kopyasi sahneye sizmasin)
        if (Application.isPlaying && text != null)
        {
            text.outlineWidth = 0.22f;
            text.outlineColor = new Color32(12, 14, 20, 255);
        }
        _nextSpin = float.PositiveInfinity;
        _nextGlint = float.PositiveInfinity;
    }

    private static Sprite[] LoadSpin()
    {
        if (_spinCache != null && _spinCache.Length > 0 && _spinCache[0] != null) return _spinCache;
        Sprite[] all = Resources.LoadAll<Sprite>(SpinFolder);
        System.Array.Sort(all, (a, b) => string.CompareOrdinal(a.name, b.name));
        _spinCache = all;
        return all;
    }

    private void OnEnable()
    {
        Wallet.Changed += OnWalletChanged;
        WorldState.Changed += OnWorldChanged;
        if (_inited && WorldState.Current != _coinWorld) OnWorldChanged(WorldState.Current);
    }

    /// <summary>Ana menude dunya degisince coin'in amblemi de degisir (direksiyon / ucak / gemi).</summary>
    private void OnWorldChanged(GameWorld w)
    {
        if (this == null) return;
        _coinWorld = w;
        if (icon == null) return;
        icon.sprite = CoinArt.For(w);
        _face = icon.sprite;
    }

    private void OnDisable()
    {
        Wallet.Changed -= OnWalletChanged;
        WorldState.Changed -= OnWorldChanged;
        if (_rect != null) _rect.localScale = Vector3.one;
        if (icon != null && _face != null) icon.sprite = _face;
        _spinT = -1f;
    }

    private void OnWalletChanged(int coins)
    {
        if (bindWallet && this != null) SetValue(coins, true);
    }

    /// <summary>Gosterilen degeri ayarlar. Artista kutlama efekti oynar.</summary>
    public void SetValue(int value, bool animate)
    {
        bool up = value > _target;
        _target = value;
        if (!animate)
        {
            _shown = value;
            Show();
            return;
        }
        if (up) Celebrate();
    }

    /// <summary>Kucuk zipla + coin donusu + parilti (or. ucan coin ulasinca).</summary>
    public void Bump()
    {
        if (!isActiveAndEnabled) return;
        if (_pop != null) StopCoroutine(_pop);
        _pop = StartCoroutine(Pop(0.06f));
    }

    private void Celebrate()
    {
        if (!isActiveAndEnabled) return;
        if (_pop != null) StopCoroutine(_pop);
        _pop = StartCoroutine(Pop(0.08f));
    }

    private IEnumerator Pop(float amount)
    {
        float t = 0f;
        const float dur = 0.22f;
        while (t < dur && _rect != null)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / dur);
            float s = 1f + amount * Mathf.Sin(u * Mathf.PI) * (1f - u * 0.3f);
            _rect.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        if (_rect != null) _rect.localScale = Vector3.one;
        _pop = null;
    }

    private void Burst(int count)
    {
        Sprite sp = Resources.Load<Sprite>(GlintSprite);
        if (sp == null || icon == null) return;
        for (int i = 0; i < count; i++)
        {
            Image p = UIKit.NewImage("Spark", icon.rectTransform, sp, new Color(1f, 0.92f, 0.55f, 1f));
            RectTransform r = p.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            float size = icon.rectTransform.rect.height * Random.Range(0.35f, 0.6f);
            r.sizeDelta = new Vector2(size, size);
            float a = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
            StartCoroutine(Spark(p, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * icon.rectTransform.rect.height * Random.Range(0.6f, 0.95f)));
        }
    }

    private static IEnumerator Spark(Image p, Vector2 to)
    {
        RectTransform r = p.rectTransform;
        float t = 0f;
        const float dur = 0.45f;
        float rot = Random.Range(-180f, 180f);
        while (t < dur && p != null)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / dur);
            float e = 1f - (1f - u) * (1f - u);
            r.anchoredPosition = to * e;
            float s = Mathf.Sin(u * Mathf.PI) * 1.1f;
            r.localScale = new Vector3(s, s, 1f);
            r.localRotation = Quaternion.Euler(0f, 0f, rot * u);
            yield return null;
        }
        if (p != null) Destroy(p.gameObject);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;

        // sayi kayarak yaklasir
        if (!Mathf.Approximately(_shown, _target))
        {
            float step = Mathf.Max(1f, Mathf.Abs(_target - _shown) * 7f * dt);
            _shown = Mathf.MoveTowards(_shown, _target, step);
            Show();
        }

        // arada bir tam tur donus (on yuz -> kenar -> arka -> kenar -> on)
        if (_spinT < 0f && now >= _nextSpin)
        {
            _spinT = 0f;
            _nextSpin = now + Random.Range(3.5f, 6f);
        }
        if (_spinT >= 0f && icon != null)
        {
            _spinT += dt;
            int frames = _spin != null ? _spin.Length : 0;
            const float frameTime = 0.032f;
            int total = frames * 2;
            int f = Mathf.FloorToInt(_spinT / frameTime);
            if (frames == 0 || f >= total)
            {
                _spinT = -1f;
                if (_face != null) icon.sprite = _face;
            }
            else
            {
                icon.sprite = _spin[f % frames];
            }
        }

        // yildiz parlamasi
        if (_glintT < 0f && now >= _nextGlint)
        {
            _glintT = 0f;
            _nextGlint = now + Random.Range(2.2f, 4.2f);
        }
        if (_glintT >= 0f && glint != null)
        {
            _glintT += dt;
            const float dur = 0.55f;
            float u = Mathf.Clamp01(_glintT / dur);
            float s = Mathf.Sin(u * Mathf.PI);
            glint.rectTransform.localScale = new Vector3(s, s, 1f);
            glint.rectTransform.localRotation = Quaternion.Euler(0f, 0f, u * 90f);
            glint.color = new Color(1f, 1f, 1f, s);
            if (u >= 1f)
            {
                _glintT = -1f;
                glint.rectTransform.localScale = Vector3.zero;
            }
        }
    }

    private void Show()
    {
        if (text != null) text.text = Mathf.RoundToInt(_shown).ToString("N0");
    }
}
