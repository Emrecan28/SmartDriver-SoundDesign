using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class LevelSelectController : MonoBehaviour
{
    [SerializeField] private string gameplaySceneName = "Gameplayscene";

    [SerializeField] private string emptyStarName0 = "Image";
    [SerializeField] private string emptyStarName1 = "Image (1)";
    [SerializeField] private string emptyStarName2 = "Image (2)";

    [SerializeField] private string fullStarName0 = "doluyıldız";
    [SerializeField] private string fullStarName1 = "doluyıldız2";
    [SerializeField] private string fullStarName2 = "doluyıldız3";

    [SerializeField] private Color lockedColor = new Color(0.45f, 0.45f, 0.45f, 1f);
    [SerializeField] private Color unlockedColor = Color.white;
    [SerializeField] private Color currentColor = Color.white;
    [SerializeField] private float currentPulse = 0.12f;
    [SerializeField] private float currentPulseSpeed = 2.2f;

    [Header("Kaydirmali level haritasi")]
    [Tooltip("Level ekraninda gosterilecek toplam level sayisi. Eksik butonlar level1 butonundan kopyalanir.")]
    [SerializeField] private int totalLevels = 50;
    [SerializeField] private string backgroundObjectName = "bACKGROUN";
    [SerializeField] private float pathTopMargin = 150f;
    [SerializeField] private float pathSpacing = 78f;
    [SerializeField] private float pathBottomMargin = 120f;
    [SerializeField] private float pathAmplitude = 115f;

    // Havalimani / liman: ayni harita ekrani, o dunyanin arka plani ve bolumleriyle.
    // Arka plan resmi dikey olarak kesintisiz tekrar eder; icindeki kivrimli yol bir resim boyunda 8 level icin cizildi.
    private const float WorldPathAmp = 0.318f;     // yol genligi / ekran genisligi (resimdeki yolla ayni)
    private const int WorldLevelsPerTile = 8;
    private GameWorld _world = GameWorld.Car;

    /// <summary>
    /// Ucak / gemi haritasinda bolum butonlari araba haritasindaki gibi temiz cizilir: golge ve kontur yok.
    /// (Eskiden eklenen golge + beyaz kontur, butonlari "golgeli / cift goruntu" gosteriyordu; sahnede kalmis
    /// olanlar da burada kaldirilir.)
    /// </summary>
    private static void DecorateWorldButton(Button b)
    {
        Graphic g = b != null ? b.targetGraphic : null;
        if (g == null) return;
        Shadow[] fx = g.GetComponents<Shadow>();       // Outline da bir Shadow turudur
        for (int i = 0; i < fx.Length; i++)
        {
            fx[i].enabled = false;
            Destroy(fx[i]);
        }
    }

    private bool IsWorld => _world != GameWorld.Car;

    private RectTransform _scrollViewport;
    private RectTransform _scrollContent;
    private readonly List<RectTransform> _bgTiles = new();
    private readonly SortedDictionary<int, RectTransform> _levelRects = new();

    private readonly List<LevelUi> _levels = new();
    private LevelUi _current;
    private bool _loading;

    private void Awake()
    {
        // ucak / gemi dunyasinda MAP artik kariyer panosunu acar; harita sahnesi yalniz araba bolumleri icin
        _world = GameWorld.Car;
        totalLevels = GameSettings.TotalLevels; // game-audio final build: 5 levels
        BuildScrollHierarchy();
        CacheLevels();
        Refresh();
    }

    private void Start()
    {
        LayoutScroll();
        ReplaceBackButton();
    }

    /// <summary>
    /// Sahnedeki buyuk "BACK TO MENU" butonunun yerine sol uste kucuk bir geri oku koyar (araba, havalimani ve liman
    /// haritalarinin ucunde de). Eski buton ekran disina alinir ve gorunmez olur; yeni ok onun islevini cagirir.
    /// </summary>
    private void ReplaceBackButton()
    {
        if (_scrollViewport == null) return;
        RectTransform root = _scrollViewport.parent as RectTransform;
        if (root == null) return;
        Button old = null;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform c = root.GetChild(i);
            if (c == _scrollViewport) continue;
            Button b = c.GetComponent<Button>();
            if (b == null) continue;
            Image im = c.GetComponent<Image>();
            string n = (c.name + " " + (im != null && im.sprite != null ? im.sprite.name : "")).ToLowerInvariant();
            if (old == null || n.Contains("back")) old = b;
        }
        if (old == null) return;
        CanvasGroup g = old.GetComponent<CanvasGroup>();
        if (g == null) g = old.gameObject.AddComponent<CanvasGroup>();
        g.alpha = 0f;
        g.interactable = false;
        g.blocksRaycasts = false;
        ((RectTransform)old.transform).anchoredPosition += new Vector2(0f, -20000f);

        float k = Mathf.Max(0.5f, root.rect.width / 360f);          // kanvas olcegi ne olursa olsun ayni gorunen boyut
        Button back = UIKit.IconButton(root, "ui_btn_back", 42f * k, () => { if (old != null) old.onClick.Invoke(); });
        UIKit.Place((RectTransform)back.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(42f * k, 42f * k),
            new Vector2(10f * k, -10f * k - UIKit.SafeTop(root)));
        // sag ust: canlar (haritadan bolume girerken kac can oldugu gorunsun)
        if (WorldState.Current == GameWorld.Car && Economy.C.livesEnabled)
            LivesPill.Create(root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f * k, -21f * k - UIKit.SafeTop(root)), 20f * k);

        // baslik: resim yerine secili dilde yazi, geri dugmesi ve canlarla ayni satirda
        for (int i = 0; i < root.childCount; i++)
            if (root.GetChild(i).name.StartsWith("lEVELSELEC")) root.GetChild(i).gameObject.SetActive(false);
        RectTransform title = UIKit.NewImage("Title", root, null, Color.clear).rectTransform;
        UIKit.Place(title, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(150f * k, 40f * k), new Vector2(0f, -31f * k - UIKit.SafeTop(root)));
        SignText.Add(title, "LEVELS", new Rect(0f, 0f, 1f, 1f), 27f * k);
    }

    private float _lastLayoutWidth = -1f;

    private void LateUpdate()
    {
        // ekran boyutu degisirse (or. editorde Game penceresi) yeniden diz
        if (_scrollViewport != null && Mathf.Abs(_scrollViewport.rect.width - _lastLayoutWidth) > 0.5f) LayoutScroll(keepScroll: true);
        FadeUnderHeader();
    }

    // ---------------- Baslik / geri butonu altinda kalan bolumler ----------------

    private List<RectTransform> _obstacles;
    private readonly Dictionary<RectTransform, CanvasGroup> _fade = new();
    private static readonly Vector3[] CornersA = new Vector3[4];
    private static readonly Vector3[] CornersB = new Vector3[4];

    /// <summary>
    /// Harita kayarken bolum butonlari sabit duran basligin ("LEVEL SELECTION") ya da geri butonunun altina girince
    /// ust uste binmesin: o an altta kalan buton yumusakca kaybolur ve tiklanamaz, cikinca geri gelir.
    /// </summary>
    private void FadeUnderHeader()
    {
        if (_scrollViewport == null || _levelRects.Count == 0) return;
        if (_obstacles == null)
        {
            _obstacles = new List<RectTransform>();
            Transform root = _scrollViewport.parent;
            float viewArea = Mathf.Max(1f, _scrollViewport.rect.width * _scrollViewport.rect.height);
            for (int i = 0; root != null && i < root.childCount; i++)
            {
                RectTransform c = root.GetChild(i) as RectTransform;
                if (c == null || c == _scrollViewport || c.GetComponent<Graphic>() == null) continue;
                Vector3 ls = c.localScale;
                float area = Mathf.Abs(c.rect.width * ls.x * c.rect.height * ls.y);
                if (area > viewArea * 0.35f) continue;          // tam ekran katmanlar engel sayilmaz
                _obstacles.Add(c);
            }
        }
        if (_obstacles.Count == 0) return;

        float step = Time.unscaledDeltaTime * 9f;
        foreach (KeyValuePair<int, RectTransform> kv in _levelRects)
        {
            RectTransform rt = kv.Value;
            if (rt == null) continue;
            rt.GetWorldCorners(CornersA);
            float x0 = CornersA[0].x, y0 = CornersA[0].y, x1 = CornersA[2].x, y1 = CornersA[2].y;
            y1 += (y1 - y0) * 0.85f;                            // yildizlar butonun ustunde durur
            bool hidden = false;
            for (int i = 0; i < _obstacles.Count && !hidden; i++)
            {
                RectTransform o = _obstacles[i];
                if (o == null || !o.gameObject.activeInHierarchy) continue;
                o.GetWorldCorners(CornersB);
                hidden = x0 < CornersB[2].x && x1 > CornersB[0].x && y0 < CornersB[2].y && y1 > CornersB[0].y;
            }

            CanvasGroup g;
            if (!_fade.TryGetValue(rt, out g) || g == null)
            {
                if (!hidden) continue;                          // hic gizlenmemis butona bilesen ekleme
                g = rt.GetComponent<CanvasGroup>();
                if (g == null) g = rt.gameObject.AddComponent<CanvasGroup>();
                _fade[rt] = g;
            }
            float target = hidden ? 0f : 1f;
            if (!Mathf.Approximately(g.alpha, target)) g.alpha = Mathf.MoveTowards(g.alpha, target, step);
            if (g.blocksRaycasts == hidden) g.blocksRaycasts = !hidden;
        }
    }

    // ---------------- Kaydirmali harita ----------------

    private void BuildScrollHierarchy()
    {
        RectTransform root = transform as RectTransform;
        if (root == null) return;

        Dictionary<int, Button> existing = new();
        Button[] all = GetComponentsInChildren<Button>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && TryParseLevelButtonName(all[i].gameObject.name, out int n) && !existing.ContainsKey(n)) existing[n] = all[i];
        }
        if (existing.Count == 0) return;

        Button template = existing.ContainsKey(1) ? existing[1] : null;
        if (template == null) foreach (var kv in existing) { template = kv.Value; break; }

        Transform bg = null;
        for (int i = 0; i < root.childCount; i++)
        {
            if (root.GetChild(i).name.Trim() == backgroundObjectName) { bg = root.GetChild(i); break; }
        }

        GameObject scrollGo = new GameObject("LevelScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        _scrollViewport = (RectTransform)scrollGo.transform;
        _scrollViewport.SetParent(root, false);
        Stretch(_scrollViewport);
        _scrollViewport.SetSiblingIndex(bg != null ? bg.GetSiblingIndex() : 0);
        Image catcher = scrollGo.GetComponent<Image>();
        catcher.color = new Color(0f, 0f, 0f, 0f); // surukleme icin dokunma alani

        GameObject contentGo = new GameObject("Content", typeof(RectTransform));
        _scrollContent = (RectTransform)contentGo.transform;
        _scrollContent.SetParent(_scrollViewport, false);
        _scrollContent.anchorMin = new Vector2(0f, 1f);
        _scrollContent.anchorMax = new Vector2(1f, 1f);
        _scrollContent.pivot = new Vector2(0.5f, 1f);
        _scrollContent.anchoredPosition = Vector2.zero;
        _scrollContent.sizeDelta = new Vector2(0f, 1000f);

        ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
        sr.content = _scrollContent;
        sr.viewport = _scrollViewport;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Elastic;
        sr.inertia = true;
        sr.decelerationRate = 0.135f;
        sr.scrollSensitivity = 25f;

        if (bg != null)
        {
            bg.SetParent(_scrollContent, false);
            _bgTiles.Add((RectTransform)bg);
            Image bgImg = bg.GetComponent<Image>();
            if (bgImg != null) bgImg.raycastTarget = false;
            if (bgImg != null && IsWorld)
            {
                Sprite ws = Resources.Load<Sprite>("Worlds/UI/map_bg_" + WorldState.Prefix(_world));
                if (ws != null) bgImg.sprite = ws;
            }
        }

        // 1..totalLevels butonlarini icerige tasi, eksikleri kopyala
        for (int n = 1; n <= Mathf.Max(totalLevels, 1); n++)
        {
            Button b;
            if (!existing.TryGetValue(n, out b))
            {
                GameObject clone = Instantiate(template.gameObject, _scrollContent);
                clone.name = "level" + n + "buton";
                b = clone.GetComponent<Button>();
                TMP_Text label = clone.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = n.ToString();
            }
            else
            {
                b.transform.SetParent(_scrollContent, false);
            }
            _levelRects[n] = (RectTransform)b.transform;
            if (IsWorld) DecorateWorldButton(b);
        }

        // listede olmayan (totalLevels ustu) butonlari gizle
        foreach (var kv in existing)
        {
            if (kv.Key > totalLevels) kv.Value.gameObject.SetActive(false);
        }
    }

    private void LayoutScroll(bool keepScroll = false)
    {
        if (_scrollViewport == null || _scrollContent == null) return;
        Canvas.ForceUpdateCanvases();
        float width = _scrollViewport.rect.width;
        float viewH = _scrollViewport.rect.height;
        if (width <= 1f) return;
        _lastLayoutWidth = width;

        int n = _levelRects.Count;
        float top = pathTopMargin, spacing = pathSpacing, bottom = pathBottomMargin;
        if (IsWorld && _bgTiles.Count > 0)
        {
            // levelleri arka plandaki yola oturt: bir resim boyu = 8 level, ilk level resmin %25'inde
            Image bi = _bgTiles[0].GetComponent<Image>();
            float r = (bi != null && bi.sprite != null) ? bi.sprite.rect.height / Mathf.Max(1f, bi.sprite.rect.width) : 1.69f;
            float th = width * r;
            spacing = th / WorldLevelsPerTile;
            top = th * 0.25f;
            bottom = spacing * 1.5f;
        }
        float contentH = top + Mathf.Max(0, n - 1) * spacing + bottom;
        contentH = Mathf.Max(contentH, viewH);

        // arka plani en-boy oranini koruyarak alt alta dose (her ikinci kopya ters cevrilir ki dikis gorunmesin)
        if (_bgTiles.Count > 0)
        {
            RectTransform first = _bgTiles[0];
            Image img = first.GetComponent<Image>();
            float ratio = (img != null && img.sprite != null) ? img.sprite.rect.height / Mathf.Max(1f, img.sprite.rect.width) : 1.7f;
            float tileH = width * ratio;
            int tiles = Mathf.Max(1, Mathf.CeilToInt(contentH / tileH));
            while (_bgTiles.Count < tiles)
            {
                GameObject c = Instantiate(first.gameObject, _scrollContent);
                c.name = first.name + " (" + _bgTiles.Count + ")";
                RectTransform crt = (RectTransform)c.transform;
                crt.SetSiblingIndex(_bgTiles.Count);
                _bgTiles.Add(crt);
            }
            for (int k = 0; k < _bgTiles.Count; k++)
            {
                RectTransform t = _bgTiles[k];
                t.gameObject.SetActive(k < tiles);
                t.anchorMin = new Vector2(0f, 1f);
                t.anchorMax = new Vector2(1f, 1f);
                t.pivot = new Vector2(0.5f, 0.5f);
                t.sizeDelta = new Vector2(0f, tileH);
                t.anchoredPosition = new Vector2(0f, -(k + 0.5f) * tileH);
                t.localScale = new Vector3(1f, (!IsWorld && k % 2 == 1) ? -1f : 1f, 1f);
                t.SetSiblingIndex(k);
            }
            contentH = Mathf.Max(contentH, Mathf.Min(contentH, tiles * tileH));
        }

        _scrollContent.sizeDelta = new Vector2(0f, contentH);

        // levelleri yilan gibi kivrilan bir yol boyunca diz (1 en ustte)
        float amp = Mathf.Min(pathAmplitude, width * 0.5f - 45f);
        int idx = 0;
        foreach (var kv in _levelRects)
        {
            RectTransform rt = kv.Value;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            float y = top + idx * spacing;
            float x = IsWorld
                ? width * WorldPathAmp * Mathf.Sin(idx * 2f * Mathf.PI / WorldLevelsPerTile)
                : amp * Mathf.Sin(idx * 0.9f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.SetAsLastSibling();
            idx++;
        }

        if (!keepScroll)
        {
            // mevcut levele kaydir
            int cur = Mathf.Clamp(LevelProgression.GetCurrentLevel(), 1, Mathf.Max(1, n));
            float targetY = top + (cur - 1) * spacing - viewH * 0.5f;
            float maxY = Mathf.Max(0f, contentH - viewH);
            _scrollContent.anchoredPosition = new Vector2(0f, Mathf.Clamp(targetY, 0f, maxY));
        }
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        rt.localScale = Vector3.one;
    }

    private void OnEnable()
    {
        Refresh();
    }

    private void Update()
    {
        if (_current == null || _current.TargetGraphic == null) return;
        if (currentPulse <= 0f) return;

        float a = 1f - currentPulse + Mathf.Abs(Mathf.Sin(Time.unscaledTime * currentPulseSpeed)) * currentPulse;
        Color c = _current.TargetGraphic.color;
        c.a = a;
        _current.TargetGraphic.color = c;
    }

    public void Refresh()
    {
        int currentLevel = LevelProgression.GetCurrentLevel();
        // Kilit durumu sadece kayitli "acilmis en yuksek level"e gore belirlenir.
        // (Eskiden "su anki level"in ustu de kilitleniyordu; Start'a basmak veya
        // eski bir leveli tekrar oynamak ilerlemeyi ekranda kilitliyordu.)
        int maxUnlocked = LevelProgression.GetMaxUnlockedLevel();

        _current = null;

        for (int i = 0; i < _levels.Count; i++)
        {
            LevelUi ui = _levels[i];
            if (ui == null) continue;

            bool unlocked = ui.LevelNumber <= maxUnlocked;
            bool isCurrent = ui.LevelNumber == currentLevel;
            bool completed = LevelProgression.IsCompleted(ui.LevelNumber);
            int earnedStars = LevelProgression.GetStars(ui.LevelNumber);

            if (ui.Button != null)
            {
                ui.Button.interactable = unlocked;
                ui.Button.onClick.RemoveListener(ui.ClickHandler);
                if (unlocked) ui.Button.onClick.AddListener(ui.ClickHandler);

                ColorBlock cb = ui.Button.colors;
                if (!unlocked)
                {
                    cb.normalColor = lockedColor;
                    cb.highlightedColor = lockedColor;
                    cb.pressedColor = lockedColor;
                    cb.selectedColor = lockedColor;
                    cb.disabledColor = lockedColor;
                }
                else if (isCurrent)
                {
                    Color c = currentColor;
                    c.a = 1f;
                    cb.normalColor = c;
                    cb.highlightedColor = c;
                    cb.selectedColor = c;
                    cb.disabledColor = c;
                }
                else
                {
                    Color c = unlockedColor;
                    c.a = 1f;
                    cb.normalColor = c;
                    cb.highlightedColor = c;
                    cb.selectedColor = c;
                    cb.disabledColor = c;
                }
                ui.Button.colors = cb;
            }

            if (ui.TargetGraphic != null)
            {
                if (!unlocked)
                {
                    ui.TargetGraphic.color = lockedColor;
                }
                else if (isCurrent)
                {
                    Color c = currentColor;
                    c.a = 1f;
                    ui.TargetGraphic.color = c;
                }
                else
                {
                    Color c = unlockedColor;
                    c.a = 1f;
                    ui.TargetGraphic.color = c;
                }
            }

            if (!unlocked)
            {
                ui.SetStarsVisible(true, false);
                ui.SetStarTint(lockedColor);
            }
            else if (completed)
            {
                ui.SetStars(earnedStars);
                ui.SetStarTint(Color.white);
            }
            else
            {
                ui.SetStarsVisible(true, false);
                ui.SetStarTint(Color.white);
            }

            if (isCurrent && unlocked) _current = ui;
        }
    }

    private void CacheLevels()
    {
        _levels.Clear();

        Button[] buttons = GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button b = buttons[i];
            if (b == null) continue;

            string n = b.gameObject.name;
            if (!TryParseLevelButtonName(n, out int level)) continue;

            Image target = b.targetGraphic as Image;

            LevelUi ui = new LevelUi(level, b, target, b.transform, this);
            _levels.Add(ui);
        }

        _levels.Sort((a, b) => a.LevelNumber.CompareTo(b.LevelNumber));
    }

    private void LoadLevel(int levelNumber) => Lives.Gate(levelNumber, () => EnterLevel(levelNumber));

    private void EnterLevel(int levelNumber)
    {
        if (_loading) return;
        _loading = true;
        Time.timeScale = 1f;
        LevelProgression.SetCurrentLevel(levelNumber);
        string sceneToLoad = GameplaySceneResolver.ResolveGameplaySceneName(levelNumber, gameplaySceneName);
        if (!string.IsNullOrWhiteSpace(sceneToLoad)) SceneManager.LoadScene(sceneToLoad, LoadSceneMode.Single);
    }

    private bool TryParseLevelButtonName(string name, out int levelNumber)
    {
        levelNumber = 0;
        if (string.IsNullOrWhiteSpace(name)) return false;

        string s = name.Trim().ToLowerInvariant();
        if (!s.StartsWith("level", StringComparison.Ordinal)) return false;
        int idx = 5;

        int start = idx;
        while (idx < s.Length && char.IsDigit(s[idx])) idx++;
        if (idx == start) return false;

        if (!int.TryParse(s.Substring(start, idx - start), out levelNumber)) return false;
        if (levelNumber < 1) return false;

        if (idx >= s.Length) return false;
        string tail = s.Substring(idx);
        if (!tail.Contains("buton", StringComparison.Ordinal) &&
            !tail.Contains("button", StringComparison.Ordinal) &&
            !tail.Contains("btn", StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }

    private sealed class LevelUi
    {
        public readonly int LevelNumber;
        public readonly Button Button;
        public readonly Image TargetGraphic;
        public readonly UnityEngine.Events.UnityAction ClickHandler;

        private readonly GameObject _empty0;
        private readonly GameObject _empty1;
        private readonly GameObject _empty2;
        private readonly GameObject _full0;
        private readonly GameObject _full1;
        private readonly GameObject _full2;
        private readonly Image _empty0Img;
        private readonly Image _empty1Img;
        private readonly Image _empty2Img;
        private readonly Image _full0Img;
        private readonly Image _full1Img;
        private readonly Image _full2Img;

        public LevelUi(int levelNumber, Button button, Image targetGraphic, Transform root, LevelSelectController owner)
        {
            LevelNumber = levelNumber;
            Button = button;
            TargetGraphic = targetGraphic;

            _empty0 = FindChild(root, owner.emptyStarName0);
            _empty1 = FindChild(root, owner.emptyStarName1);
            _empty2 = FindChild(root, owner.emptyStarName2);

            _full0 = FindChild(root, owner.fullStarName0);
            _full1 = FindChild(root, owner.fullStarName1);
            _full2 = FindChild(root, owner.fullStarName2);

            _empty0Img = _empty0 != null ? _empty0.GetComponent<Image>() : null;
            _empty1Img = _empty1 != null ? _empty1.GetComponent<Image>() : null;
            _empty2Img = _empty2 != null ? _empty2.GetComponent<Image>() : null;

            _full0Img = _full0 != null ? _full0.GetComponent<Image>() : null;
            _full1Img = _full1 != null ? _full1.GetComponent<Image>() : null;
            _full2Img = _full2 != null ? _full2.GetComponent<Image>() : null;

            ClickHandler = () => owner.LoadLevel(LevelNumber);
        }

        public void SetStarsVisible(bool emptyVisible, bool fullVisible)
        {
            if (_empty0 != null) _empty0.SetActive(emptyVisible);
            if (_empty1 != null) _empty1.SetActive(emptyVisible);
            if (_empty2 != null) _empty2.SetActive(emptyVisible);

            if (_full0 != null) _full0.SetActive(fullVisible);
            if (_full1 != null) _full1.SetActive(fullVisible);
            if (_full2 != null) _full2.SetActive(fullVisible);
        }

        public void SetStars(int earnedStars)
        {
            int count = Mathf.Clamp(earnedStars, 0, 3);

            if (_empty0 != null) _empty0.SetActive(count < 1);
            if (_empty1 != null) _empty1.SetActive(count < 2);
            if (_empty2 != null) _empty2.SetActive(count < 3);

            if (_full0 != null) _full0.SetActive(count >= 1);
            if (_full1 != null) _full1.SetActive(count >= 2);
            if (_full2 != null) _full2.SetActive(count >= 3);
        }

        public void SetStarTint(Color c)
        {
            if (_empty0Img != null) _empty0Img.color = c;
            if (_empty1Img != null) _empty1Img.color = c;
            if (_empty2Img != null) _empty2Img.color = c;

            if (_full0Img != null) _full0Img.color = Color.white;
            if (_full1Img != null) _full1Img.color = Color.white;
            if (_full2Img != null) _full2Img.color = Color.white;
        }

        private static GameObject FindChild(Transform root, string childName)
        {
            if (root == null || string.IsNullOrWhiteSpace(childName)) return null;

            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == childName) return all[i].gameObject;
            }

            return null;
        }
    }
}

