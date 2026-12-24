using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Garaj / hangar / marina ekrani (tam ekran, dikey). Duzen:
///  - ustte arac adi ve durumu,
///  - ortada 3D garajda arac (parmakla cevrilir, kendi kendine yavasca doner),
///  - altta, basparmagin ulastigi yerde: ozellik cubuklari (secili aracla karsilastirmali), tum araclarin seridi
///    ve tek buyuk SEC / SATIN AL butonu.
/// Ana menuden (MenuExtras) ve Driver modundan acilir. Secilen arac bolumlerde ve Driver'da kullanilir.
/// </summary>
[DisallowMultipleComponent]
public sealed class GarageScreen : MonoBehaviour
{
    private const int SortingOrder = 1040;          // konfeti (1050) ustte gorunsun
    private const float AutoSpin = 14f;             // kendi kendine donus (derece/sn)
    private const float SheetH = 268f;              // alt panel yuksekligi
    private const float CardW = 56f, CardH = 72f, CardGap = 8f, StripPad = 14f;

    private static readonly Color StatOff = new Color(1f, 1f, 1f, 0.12f);
    private static readonly Color32 Gold = new Color32(255, 205, 60, 255);
    private static readonly Color32 Better = new Color32(110, 225, 120, 255);
    private static readonly Color32 Worse = new Color32(255, 120, 100, 255);

    private static GarageScreen _open;
    public static bool IsOpen => _open != null;

    private System.Action _onClosed;
    private GameWorld _world;
    private System.Collections.Generic.List<CarDef> List => CarCatalog.ForWorld(_world);
    private Color _accent;
    private CanvasGroup _group;
    private RectTransform _root;
    private TMP_Text _name, _tagline, _badge, _count, _toast, _actionText;
    private RectTransform _badgeRect;
    private Image _lock;
    private Image _fallbackCar;                     // 3D yoksa 2D gorsel
    private readonly RectTransform[] _statFill = new RectTransform[3];
    private readonly RectTransform[] _statMark = new RectTransform[3];
    private readonly Image[] _statFillImg = new Image[3];
    private readonly Image[] _statArrow = new Image[3];
    private readonly float[] _statShown = new float[3];
    private readonly float[] _statTarget = new float[3];
    private ScrollRect _strip;
    private RectTransform _stripContent;
    private Image[] _cardFrame, _cardLock, _cardTick, _cardCar;
    private Button _action;
    private Image _actionImg, _actionIcon;
    private int _index;
    private float _spin, _spinBoost, _spinHold;
    private bool _closing;
    private Coroutine _stripCo, _toastCo;
    private CarShowroom3D _show3D;

    public static void Show(System.Action onClosed = null)
    {
        if (_open != null) return;
        GameObject go = new GameObject("GarageScreen");
        GarageScreen g = go.AddComponent<GarageScreen>();
        g._onClosed = onClosed;
        g._world = WorldState.Current;
        _open = g;
        g.Build();
    }

    public static void Hide()
    {
        if (_open != null) _open.Close();
    }

    private void OnDestroy()
    {
        if (_open == this) _open = null;
        if (_show3D != null) Destroy(_show3D.gameObject);
    }

    // ------------------------------------------------------------------ kurulum
    private void Build()
    {
        UIKit.CreateCanvas(gameObject, SortingOrder);
        _group = gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        _root = (RectTransform)transform;
        _accent = _world == GameWorld.Car ? (Color)new Color32(80, 196, 255, 255) : WorldState.Accent(_world);

        // arka plan; tum dokunuslari yakalar
        Image bg = UIKit.NewImage("Background", transform, Resources.Load<Sprite>("Garage/UI/garage_bg"), Color.white, true);
        UIKit.Stretch(bg.rectTransform);
        if (bg.sprite == null) bg.color = new Color32(16, 20, 34, 255);
        // 3D garaj: arka planin hemen ustunde (arayuz ustte kalir)
        _show3D = CarShowroom3D.Create(transform, bg.transform.GetSiblingIndex() + 1, _world);

        Canvas.ForceUpdateCanvases();
        float safeTop = UIKit.SafeTop(_root);
        float yb = UIKit.SafeBottom(_root);
        float h = _root.rect.height > 1f ? _root.rect.height : 640f;
        float w = _root.rect.width > 1f ? _root.rect.width : 360f;

        float sheetTop = yb + SheetH;
        float stageTop = h - safeTop - 116f;
        float stageH = Mathf.Max(120f, stageTop - sheetTop);
        float stageMid = sheetTop + stageH * 0.5f;

        // arac alani: parmakla cevirme
        Image drag = UIKit.NewImage("Stage", transform, null, new Color(0f, 0f, 0f, 0f), true);
        drag.rectTransform.anchorMin = new Vector2(0f, 0f);
        drag.rectTransform.anchorMax = new Vector2(1f, 0f);
        drag.rectTransform.pivot = new Vector2(0.5f, 0f);
        drag.rectTransform.sizeDelta = new Vector2(0f, stageH);
        drag.rectTransform.anchoredPosition = new Vector2(0f, sheetTop);
        drag.gameObject.AddComponent<StageDrag>().Owner = this;

        if (_show3D != null) _show3D.SetStageScreen((stageMid - stageH * 0.06f) / h);
        else
        {
            float side = Mathf.Min(stageH * 0.9f, w * 0.7f);
            _fallbackCar = UIKit.NewImage("Car", transform, null, Color.white);
            _fallbackCar.preserveAspect = true;
            UIKit.Place(_fallbackCar.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(side, side), new Vector2(0f, stageMid));
        }

        // ust yazilar her sahnede okunsun: yukaridan asagi eriyen yumusak golge
        Image shade = UIKit.NewImage("TopShade", transform, TopShade(), new Color(0.02f, 0.04f, 0.08f, 1f));
        shade.rectTransform.anchorMin = new Vector2(0f, 1f);
        shade.rectTransform.anchorMax = new Vector2(1f, 1f);
        shade.rectTransform.pivot = new Vector2(0.5f, 1f);
        shade.rectTransform.sizeDelta = new Vector2(0f, 150f + safeTop);
        shade.rectTransform.anchoredPosition = Vector2.zero;

        // ust bar
        Button back = UIKit.IconButton(transform, "ui_btn_back", 44f, Close);
        UIKit.Place((RectTransform)back.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, 44f), new Vector2(10f, -10f - safeTop));
        string titleText = _world == GameWorld.Plane ? "HANGAR" : _world == GameWorld.Ship ? "MARINA" : "GARAGE";
        TMP_Text title = UIKit.NewText("Title", transform, titleText, 18f, new Color(1f, 1f, 1f, 0.82f), TextAlignmentOptions.Center, true);
        UIKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(120f, 30f), new Vector2(0f, -17f - safeTop));
        CoinCounter.Create(transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -19f - safeTop), 26f);

        // arac adi (solda, buyuk) + durum rozeti ve sira (sagda)
        _name = UIKit.NewText("Name", transform, "", 30f, Color.white, TextAlignmentOptions.BottomLeft, true);
        _name.enableAutoSizing = true;
        _name.fontSizeMin = 18f;
        _name.fontSizeMax = 30f;
        _name.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.Place(_name.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(w - 130f, 38f), new Vector2(16f, -56f - safeTop));
        _tagline = UIKit.NewText("Tagline", transform, "", 12f, new Color(1f, 1f, 1f, 0.72f), TextAlignmentOptions.TopLeft, true);
        UIKit.Place(_tagline.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(w - 32f, 18f), new Vector2(16f, -95f - safeTop));

        Image badge = UIKit.NewImage("Badge", transform, UIKit.GetSprite("ui_round"), Gold);
        badge.type = Image.Type.Sliced;
        badge.pixelsPerUnitMultiplier = 3f;
        _badgeRect = badge.rectTransform;
        UIKit.Place(_badgeRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(92f, 20f), new Vector2(-16f, -62f - safeTop));
        _badge = UIKit.NewText("Text", _badgeRect, "", 11f, UIKit.TitleColor);
        UIKit.Stretch(_badge.rectTransform);
        _count = UIKit.NewText("Count", transform, "", 12f, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Right, true);
        UIKit.Place(_count.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(90f, 18f), new Vector2(-16f, -95f - safeTop));

        // oklar + kilit
        Button prev = ArrowButton(-1);
        UIKit.Place((RectTransform)prev.transform, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(44f, 44f), new Vector2(30f, stageMid));
        Button next = ArrowButton(1);
        UIKit.Place((RectTransform)next.transform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(44f, 44f), new Vector2(-30f, stageMid));
        _lock = UIKit.NewIcon("Lock", transform, "ui_icon_lock", 40f);
        UIKit.Place(_lock.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(40f, 40f), new Vector2(0f, sheetTop + 26f));

        _toast = UIKit.NewText("Toast", transform, "", 14f, new Color(1f, 0.55f, 0.45f, 0f), TextAlignmentOptions.Center, true);
        UIKit.Place(_toast.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(w - 20f, 22f), new Vector2(0f, sheetTop + 12f));

        // alt panel (ust koseleri yuvarlak; alt kosesi ekran disinda)
        Image sheet = UIKit.NewImage("Sheet", transform, UIKit.GetSprite("ui_round"), new Color(0.03f, 0.045f, 0.085f, 0.9f), true);
        sheet.type = Image.Type.Sliced;
        sheet.pixelsPerUnitMultiplier = 1.6f;
        sheet.rectTransform.anchorMin = new Vector2(0f, 0f);
        sheet.rectTransform.anchorMax = new Vector2(1f, 0f);
        sheet.rectTransform.pivot = new Vector2(0.5f, 0f);
        sheet.rectTransform.sizeDelta = new Vector2(0f, sheetTop + 40f);
        sheet.rectTransform.anchoredPosition = new Vector2(0f, -40f);

        BuildStats(yb);
        BuildStrip(yb, w);

        _action = UIKit.PillButton(transform, "ui_btn_green", "SELECT", new Vector2(300f, 54f), 20f, OnAction, null, false);
        _actionImg = _action.GetComponent<Image>();
        _actionText = _action.GetComponentInChildren<TMP_Text>();
        UIKit.Place((RectTransform)_action.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(Mathf.Min(300f, w - 40f), 54f), new Vector2(0f, yb + 40f));
        _actionIcon = UIKit.NewIcon("Coin", _action.transform, "ui_icon_coin", 30f);
        UIKit.Place(_actionIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 30f), new Vector2(22f, 1f));

        _index = CarCatalog.IndexOf(List, Garage.SelectedIdFor(_world));
        Refresh(false);
        CenterStrip(false);
        StartCoroutine(FadeIn());
    }

    private static Sprite _topShade;

    private static Sprite TopShade()
    {
        if (_topShade != null) return _topShade;
        const int H = 32;
        Texture2D t = new Texture2D(1, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        for (int y = 0; y < H; y++)
        {
            float k = y / (H - 1f);
            t.SetPixel(0, y, new Color(1f, 1f, 1f, 0.62f * k * k * (3f - 2f * k)));
        }
        t.Apply(false, true);
        _topShade = Sprite.Create(t, new Rect(0, 0, 1, H), new Vector2(0.5f, 0.5f));
        _topShade.hideFlags = HideFlags.DontSave;
        return _topShade;
    }

    private void BuildStats(float yb)
    {
        string[] labels = _world == GameWorld.Plane ? new[] { "SPEED", "AGILITY", "FUEL" }
            : _world == GameWorld.Ship ? new[] { "SPEED", "RUDDER", "POWER" }
            : new[] { "SPEED", "HANDLING", "ACCEL" };
        for (int r = 0; r < 3; r++)
        {
            float y = yb + 238f - r * 26f;
            TMP_Text l = UIKit.NewText(labels[r], transform, labels[r], 12f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.MidlineLeft);
            l.enableAutoSizing = true;
            l.fontSizeMin = 8f;
            l.fontSizeMax = 12f;
            l.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.Place(l.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(98f, 20f), new Vector2(18f, y));

            Image track = UIKit.NewImage("Bar", transform, UIKit.GetSprite("ui_round"), StatOff);
            track.type = Image.Type.Sliced;
            track.pixelsPerUnitMultiplier = 8f;
            RectTransform tr = track.rectTransform;
            tr.anchorMin = new Vector2(0f, 0f);
            tr.anchorMax = new Vector2(1f, 0f);
            tr.pivot = new Vector2(0.5f, 0.5f);
            tr.offsetMin = new Vector2(122f, y - 5f);
            tr.offsetMax = new Vector2(-48f, y + 5f);

            Image fill = UIKit.NewImage("Fill", tr, UIKit.GetSprite("ui_round"), _accent);
            fill.type = Image.Type.Sliced;
            fill.pixelsPerUnitMultiplier = 8f;
            RectTransform fr = fill.rectTransform;
            fr.anchorMin = Vector2.zero;
            fr.anchorMax = new Vector2(0f, 1f);
            fr.offsetMin = fr.offsetMax = Vector2.zero;
            _statFill[r] = fr;
            _statFillImg[r] = fill;

            // secili aracin degeri (karsilastirma cizgisi)
            Image mark = UIKit.NewImage("Mark", tr, null, new Color(1f, 1f, 1f, 0.9f));
            UIKit.Place(mark.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(2f, 16f), Vector2.zero);
            _statMark[r] = mark.rectTransform;

            // daha iyi / daha kotu oku
            Image arrow = UIKit.NewIcon("Delta", transform, "ui_g_next", 16f);
            UIKit.Place(arrow.rectTransform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(16f, 16f), new Vector2(-28f, y));
            _statArrow[r] = arrow;
        }
    }

    private void BuildStrip(float yb, float w)
    {
        GameObject sv = new GameObject("Strip", typeof(RectTransform));
        sv.transform.SetParent(transform, false);
        RectTransform svr = (RectTransform)sv.transform;
        svr.anchorMin = new Vector2(0f, 0f);
        svr.anchorMax = new Vector2(1f, 0f);
        svr.pivot = new Vector2(0.5f, 0f);
        svr.sizeDelta = new Vector2(0f, CardH + 12f);
        svr.anchoredPosition = new Vector2(0f, yb + 76f);
        Image catcher = sv.AddComponent<Image>();
        catcher.color = new Color(1f, 1f, 1f, 0.001f);
        sv.AddComponent<RectMask2D>();
        _strip = sv.AddComponent<ScrollRect>();
        _strip.vertical = false;
        _strip.horizontal = true;
        _strip.movementType = ScrollRect.MovementType.Elastic;
        _strip.scrollSensitivity = 30f;

        int n = List.Count;
        _stripContent = UIKit.NewRect("Content", svr);
        _stripContent.anchorMin = new Vector2(0f, 0.5f);
        _stripContent.anchorMax = new Vector2(0f, 0.5f);
        _stripContent.pivot = new Vector2(0f, 0.5f);
        float cw = StripPad * 2f + n * CardW + (n - 1) * CardGap;
        // az arac varsa serit ortalanir
        float lead = cw < w ? (w - cw) * 0.5f : 0f;
        _stripContent.sizeDelta = new Vector2(Mathf.Max(cw, w), CardH + 12f);
        _stripContent.anchoredPosition = Vector2.zero;
        _strip.content = _stripContent;
        _strip.viewport = svr;

        _cardFrame = new Image[n];
        _cardLock = new Image[n];
        _cardTick = new Image[n];
        _cardCar = new Image[n];
        for (int i = 0; i < n; i++)
        {
            float x = lead + StripPad + i * (CardW + CardGap) + CardW * 0.5f;
            Image frame = UIKit.NewImage("Frame" + i, _stripContent, UIKit.GetSprite("ui_round"), _accent);
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 3.2f;
            UIKit.Place(frame.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(CardW + 5f, CardH + 5f), new Vector2(x, 0f));
            _cardFrame[i] = frame;

            Image card = UIKit.NewImage("Card" + i, _stripContent, UIKit.GetSprite("ui_round"), new Color(0.1f, 0.13f, 0.2f, 1f), true);
            card.type = Image.Type.Sliced;
            card.pixelsPerUnitMultiplier = 3.2f;
            UIKit.Place(card.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(CardW, CardH), new Vector2(x, 0f));
            Button b = card.gameObject.AddComponent<Button>();
            b.targetGraphic = card;
            b.transition = Selectable.Transition.None;
            int idx = i;
            b.onClick.AddListener(() => Jump(idx));

            Image car = UIKit.NewImage("Car", card.rectTransform, CarCatalog.GetThumb(List[i]), Color.white);      // 3B gorunum (varsa)
            car.preserveAspect = true;
            car.rectTransform.anchorMin = Vector2.zero;
            car.rectTransform.anchorMax = Vector2.one;
            car.rectTransform.offsetMin = new Vector2(3f, 5f);
            car.rectTransform.offsetMax = new Vector2(-3f, -5f);
            _cardCar[i] = car;

            Image lk = UIKit.NewIcon("Lock", card.rectTransform, "ui_icon_lock", 18f);
            UIKit.Place(lk.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(18f, 18f), new Vector2(-3f, 3f));
            _cardLock[i] = lk;

            Image tick = UIKit.NewImage("Tick", card.rectTransform, UIKit.GetSprite("ui_round"), Better);
            tick.type = Image.Type.Sliced;
            tick.pixelsPerUnitMultiplier = 12f;
            UIKit.Place(tick.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(10f, 10f), new Vector2(-5f, -5f));
            _cardTick[i] = tick;
        }
    }

    private Button ArrowButton(int dir)
    {
        Button b = UIKit.IconButton(transform, "ui_round", 44f, () => Step(dir));
        Image img = b.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.45f);
        Image glyph = UIKit.NewIcon("Glyph", b.transform, "ui_g_next", 24f);
        UIKit.Place(glyph.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(24f, 24f), Vector2.zero);
        if (dir < 0) glyph.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        return b;
    }

    // ------------------------------------------------------------------ durum
    private CarDef Current => List[Mathf.Clamp(_index, 0, List.Count - 1)];

    private void Step(int dir)
    {
        int n = List.Count;
        Jump((_index + dir + n) % n, false);
    }

    private void Jump(int index, bool click = true)
    {
        if (_closing || index == _index) return;
        _index = Mathf.Clamp(index, 0, List.Count - 1);
        if (click) UIKit.PlayClick();
        Sfx.Whoosh();
        Refresh(true);
        CenterStrip(true);
    }

    private void Refresh(bool animate)
    {
        CarDef car = Current;
        CarDef mine = Garage.SelectedFor(_world);
        bool owned = Garage.IsOwned(car.Id);
        bool selected = mine != null && mine.Id == car.Id;

        if (_show3D != null) _show3D.Show(car, owned);
        if (_fallbackCar != null)
        {
            _fallbackCar.sprite = car.World == GameWorld.Car ? CarCatalog.GetSprite(car) : CarCatalog.GetThumb(car);
            _fallbackCar.color = owned ? Color.white : new Color(0.55f, 0.57f, 0.65f, 1f);
        }
        _lock.gameObject.SetActive(!owned);
        _name.text = car.Name;
        _tagline.text = Loc.T(car.Tagline);
        _count.text = (_index + 1) + " / " + List.Count;

        // ozellikler: dolgu = bu arac, beyaz cizgi = secili arac, ok = fark
        int[] vals = { car.Speed, car.Handling, car.Accel };
        int[] cur = mine != null ? new[] { mine.Speed, mine.Handling, mine.Accel } : vals;
        for (int r = 0; r < 3; r++)
        {
            _statTarget[r] = Mathf.Clamp01(vals[r] / 5f);
            if (!animate) _statShown[r] = _statTarget[r];
            int d = vals[r] - cur[r];
            _statMark[r].gameObject.SetActive(!selected);
            _statMark[r].anchorMin = _statMark[r].anchorMax = new Vector2(Mathf.Clamp01(cur[r] / 5f), 0.5f);
            _statMark[r].anchoredPosition = Vector2.zero;
            _statFillImg[r].color = selected || d == 0 ? _accent : d > 0 ? (Color)Better : (Color)Worse;
            _statArrow[r].gameObject.SetActive(!selected && d != 0);
            _statArrow[r].color = d > 0 ? Better : Worse;
            _statArrow[r].rectTransform.localRotation = Quaternion.Euler(0f, 0f, d > 0 ? 90f : -90f);
        }
        ApplyStats();

        // rozet
        string badge = selected ? "SELECTED" : owned ? "OWNED" : car.PriceType == CarPriceType.Premium ? "PREMIUM" : "";
        _badgeRect.gameObject.SetActive(badge.Length > 0);
        _badge.text = Loc.T(badge);
        _badgeRect.GetComponent<Image>().color = selected ? (Color)Better : owned ? (Color)new Color32(180, 200, 220, 255) : (Color)Gold;

        // buton
        _actionIcon.gameObject.SetActive(false);
        _actionText.rectTransform.offsetMin = Vector2.zero;
        if (selected)
        {
            SetAction("ui_btn_green", Loc.T("SELECTED"));
            _actionImg.color = new Color(1f, 1f, 1f, 0.6f);
        }
        else if (owned)
        {
            SetAction("ui_btn_blue", Loc.T("SELECT"));
        }
        else if (car.PriceType == CarPriceType.Coins)
        {
            SetAction("ui_btn_yellow", car.CoinPrice.ToString("N0"));
            _actionIcon.gameObject.SetActive(true);
            _actionText.rectTransform.offsetMin = new Vector2(30f, 0f);
            if (!Wallet.CanAfford(car.CoinPrice)) _actionImg.color = new Color(0.8f, 0.8f, 0.8f, 1f);
        }
        else if (PurchaseService.Store != null && PurchaseService.Store.IsReady)
        {
            SetAction("ui_btn_purple", Loc.T("BUY") + " " + PurchaseService.PriceText(car));
        }
        else
        {
            // magaza henuz bagli degil: basinca hata veren bir fiyat butonu yerine durust bir "YAKINDA"
            SetAction("ui_btn_purple", Loc.T("COMING SOON"));
            _actionImg.color = new Color(1f, 1f, 1f, 0.6f);
        }

        // serit
        for (int i = 0; i < _cardFrame.Length; i++)
        {
            bool own = Garage.IsOwned(List[i].Id);
            _cardFrame[i].enabled = i == _index;
            _cardLock[i].gameObject.SetActive(!own);
            _cardTick[i].gameObject.SetActive(mine != null && List[i].Id == mine.Id);
            _cardCar[i].color = own ? Color.white : new Color(0.5f, 0.52f, 0.6f, 0.85f);
        }

        if (animate) StartCoroutine(CarPop());
    }

    private void ApplyStats()
    {
        for (int r = 0; r < 3; r++)
            if (_statFill[r] != null) _statFill[r].anchorMax = new Vector2(_statShown[r], 1f);
    }

    private void SetAction(string sprite, string label)
    {
        _actionImg.sprite = UIKit.GetSprite(sprite);
        UIKit.SetSliced(_actionImg, 54f);
        _actionImg.color = Color.white;
        _actionText.text = label;
    }

    private void OnAction()
    {
        CarDef car = Current;
        if (Garage.SelectedIdFor(_world) == car.Id) return;

        if (Garage.IsOwned(car.Id))
        {
            UIKit.PlayClick();
            Garage.Select(car.Id);
            Sfx.CarPop();
            _spinBoost = 360f;
            Refresh(false);
            return;
        }

        if (car.PriceType == CarPriceType.Coins && !Wallet.CanAfford(car.CoinPrice))
        {
            Sfx.Blocked();
            ShowToast(Loc.T("NEED " + (car.CoinPrice - Wallet.Coins).ToString("N0") + " MORE COINS"));
            StartCoroutine(Shake((RectTransform)_action.transform));
            OfferFreeCoins();
            return;
        }

        UIKit.PlayClick();
        _action.interactable = false;
        PurchaseService.Buy(car, (ok, msg) =>
        {
            if (this == null) return;
            _action.interactable = true;
            if (!ok)
            {
                Sfx.Blocked();
                ShowToast(Loc.T(string.IsNullOrEmpty(msg) ? "PURCHASE FAILED" : msg));
                return;
            }
            Garage.Select(car.Id);
            Celebrate();
            Refresh(false);
        });
    }

    /// <summary>Coin yetmeyince istege bagli odullu teklif (limitli; hazir degilse hic gorunmez).</summary>
    private void OfferFreeCoins()
    {
        CoinOffer.Show(SortingOrder + 60, () => { if (this != null) Refresh(false); });
    }

    private void Celebrate()
    {
        Sfx.Celebrate();
        Fx.Confetti(60);
        GameSettings.Vibrate();
        _spinBoost = 720f;
        StartCoroutine(CarPop());
        string what = _world == GameWorld.Plane ? "PLANE" : _world == GameWorld.Ship ? "BOAT" : "CAR";
        ShowToast(Loc.T("NEW " + what + " UNLOCKED!"), new Color(0.55f, 1f, 0.6f, 1f));
    }

    // ------------------------------------------------------------------ animasyon / giris
    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float extra = Mathf.Min(_spinBoost, 900f * dt);
        _spinBoost -= extra;
        if (_spinHold > 0f) _spinHold -= dt;            // parmakla cevirdikten sonra kisa bir sure bekle
        else _spin += AutoSpin * dt;
        _spin += extra;
        if (_show3D != null) _show3D.SetSpin(_spin);

        bool moving = false;
        for (int r = 0; r < 3; r++)
        {
            if (Mathf.Approximately(_statShown[r], _statTarget[r])) continue;
            _statShown[r] = Mathf.MoveTowards(_statShown[r], _statTarget[r], dt * 2.2f);
            moving = true;
        }
        if (moving) ApplyStats();
    }

    /// <summary>Arac alaninda parmak hareketi: yatay surukleme araci cevirir.</summary>
    private void DragSpin(float deltaPixels)
    {
        if (_closing) return;
        _spin -= deltaPixels / Mathf.Max(1f, Screen.width) * 300f;
        _spinHold = 2.5f;
    }

    private sealed class StageDrag : MonoBehaviour, IDragHandler
    {
        public GarageScreen Owner;
        public void OnDrag(PointerEventData e)
        {
            if (Owner != null) Owner.DragSpin(e.delta.x);
        }
    }

    /// <summary>Seridi secili arac ortada kalacak sekilde kaydirir.</summary>
    private void CenterStrip(bool animate)
    {
        if (_stripContent == null) return;
        float viewW = _root.rect.width > 1f ? _root.rect.width : 360f;
        float cw = _stripContent.sizeDelta.x;
        float lead = cw <= viewW + 0.5f ? Mathf.Max(0f, (viewW - (StripPad * 2f + List.Count * CardW + (List.Count - 1) * CardGap)) * 0.5f) : 0f;
        float cx = lead + StripPad + _index * (CardW + CardGap) + CardW * 0.5f;
        float x = Mathf.Clamp(viewW * 0.5f - cx, Mathf.Min(0f, viewW - cw), 0f);
        if (_stripCo != null) StopCoroutine(_stripCo);
        _strip.StopMovement();
        if (!animate) { _stripContent.anchoredPosition = new Vector2(x, 0f); return; }
        _stripCo = StartCoroutine(StripTo(x));
    }

    private IEnumerator StripTo(float x)
    {
        float from = _stripContent.anchoredPosition.x, t = 0f;
        const float dur = 0.22f;
        while (t < dur && _stripContent != null)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
            _stripContent.anchoredPosition = new Vector2(Mathf.Lerp(from, x, k), 0f);
            yield return null;
        }
        _stripCo = null;
    }

    private IEnumerator CarPop()
    {
        float t = 0f;
        const float dur = 0.28f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float s = Mathf.LerpUnclamped(0.75f, 1f, UIPanelUtil.EaseOutBack(Mathf.Clamp01(t / dur)));
            if (_show3D != null) _show3D.SetPop(s);
            if (_fallbackCar != null) _fallbackCar.rectTransform.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        if (_show3D != null) _show3D.SetPop(1f);
        if (_fallbackCar != null) _fallbackCar.rectTransform.localScale = Vector3.one;
    }

    private static IEnumerator Shake(RectTransform r)
    {
        Vector2 basePos = r.anchoredPosition;
        float t = 0f;
        while (t < 0.3f && r != null)
        {
            t += Time.unscaledDeltaTime;
            r.anchoredPosition = basePos + new Vector2(Mathf.Sin(t * 60f) * 7f * (1f - t / 0.3f), 0f);
            yield return null;
        }
        if (r != null) r.anchoredPosition = basePos;
    }

    private void ShowToast(string msg) => ShowToast(msg, new Color(1f, 0.55f, 0.45f, 1f));

    private void ShowToast(string msg, Color col)
    {
        if (_toastCo != null) StopCoroutine(_toastCo);
        _toastCo = StartCoroutine(ToastRoutine(msg, col));
    }

    private IEnumerator ToastRoutine(string msg, Color col)
    {
        _toast.text = msg;
        float t = 0f;
        while (t < 2f)
        {
            t += Time.unscaledDeltaTime;
            float a = t < 0.15f ? t / 0.15f : t > 1.6f ? (2f - t) / 0.4f : 1f;
            _toast.color = new Color(col.r, col.g, col.b, a);
            yield return null;
        }
        _toast.color = new Color(col.r, col.g, col.b, 0f);
        _toastCo = null;
    }

    private IEnumerator FadeIn()
    {
        float t = 0f;
        while (t < 0.2f)
        {
            t += Time.unscaledDeltaTime;
            _group.alpha = Mathf.Clamp01(t / 0.2f);
            yield return null;
        }
        _group.alpha = 1f;
        yield return CarPop();
    }

    public void Close()
    {
        if (_closing) return;
        _closing = true;
        StartCoroutine(FadeOut());
    }

    private IEnumerator FadeOut()
    {
        _group.interactable = false;
        _group.blocksRaycasts = false;
        float t = 0f;
        while (t < 0.15f)
        {
            t += Time.unscaledDeltaTime;
            _group.alpha = 1f - Mathf.Clamp01(t / 0.15f);
            yield return null;
        }
        System.Action cb = _onClosed;
        _onClosed = null;
        Destroy(gameObject);
        cb?.Invoke();
    }
}
