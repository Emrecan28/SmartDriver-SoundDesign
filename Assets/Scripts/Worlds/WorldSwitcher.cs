using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ana menude dunya degistirici: solda gemi oku (LIMAN), sagda ucak oku (HAVALIMANI). Siralama: GEMI - ARABA - UCAK.
/// Dunya degisince arka plan resmi yumusakca degisir, logonun altinda dunya seridi cikar ve DRIVE / GARAGE butonlari
/// o dunyanin gorselini alir. START ve MAP o dunyanin bolumlerini acar (WorldRouter).
/// Sahnede kalici kurulur (MenuLayout); alanlari sahnede kayitlidir.
/// </summary>
[DisallowMultipleComponent]
public sealed class WorldSwitcher : MonoBehaviour
{
    [SerializeField] private Button leftArrow;
    [SerializeField] private Button rightArrow;
    [SerializeField] private Image leftIcon;
    [SerializeField] private Image rightIcon;
    [SerializeField] private RectTransform ribbon;
    [SerializeField] private TMP_Text ribbonText;
    [SerializeField] private Image driveButton;
    [SerializeField] private Image garageButton;

    private Image _background;
    private Sprite _carBackground;
    private Sprite _carDrive, _carGarage;
    private bool _busy;
    private SignText _runSign, _garageSign, _leftSign, _rightSign;     // dugme resimlerinin ustundeki yazilar

    /// <summary>START, MAP ve dunya dugmelerinin yazilari (resimlerde yazi yok; dile gore oyun yazar).</summary>
    private void AddSigns()
    {
        Rect top = new Rect(0.07f, 0.68f, 0.86f, 0.25f), foot = new Rect(-0.12f, -0.03f, 1.24f, 0.23f);
        Transform start = MenuLayout.FindDeep(transform.root, MenuLayout.StartButtonName), map = MenuLayout.FindDeep(transform.root, MenuLayout.MapButtonName);
        if (start != null) SignText.Add(start, "START", new Rect(0.08f, 0.2f, 0.84f, 0.7f), ((RectTransform)start).rect.height * 0.52f);
        if (map != null) SignText.Add(map, "MAP", top, 19f);
        if (driveButton != null) _runSign = SignText.Add(driveButton.transform, "DRIVE", top, 19f);
        if (garageButton != null) _garageSign = SignText.Add(garageButton.transform, "GARAGE", top, 19f);
        if (leftArrow != null) _leftSign = SignText.Add(leftArrow.transform, "< HARBOR", foot, 14f);
        if (rightArrow != null) _rightSign = SignText.Add(rightArrow.transform, "AIRPORT >", foot, 14f);
    }

    public void Setup(Button left, Button right, Image leftIc, Image rightIc, RectTransform rib, TMP_Text ribText, Image drive, Image garage)
    {
        leftArrow = left;
        rightArrow = right;
        leftIcon = leftIc;
        rightIcon = rightIc;
        ribbon = rib;
        ribbonText = ribText;
        driveButton = drive;
        garageButton = garage;
    }

    private void Awake()
    {
        if (leftArrow != null) leftArrow.onClick.AddListener(GoLeft);
        if (rightArrow != null) rightArrow.onClick.AddListener(GoRight);
    }

    private void OnDestroy()
    {
        if (leftArrow != null) leftArrow.onClick.RemoveListener(GoLeft);
        if (rightArrow != null) rightArrow.onClick.RemoveListener(GoRight);
    }

    private Vector2 _leftBase, _rightBase;

    // logo: araba dunyasinda sahnedeki asil logo; ucak / gemide ayni logonun alt satiri "AIR TRAFFIC" / "SEA TRAFFIC"
    private Image _logo;
    private Sprite _carLogo;
    private Sprite _planeLogo, _shipLogo;
    // yeni logo resimleri, asil logo resminin (1408 x 768) bu bolgesini kaplar: x 128, y 216 (alttan), 1150 x 296
    private static readonly Rect LogoArea = new Rect(128f, 216f, 1150f, 296f);
    private const float LogoCanvasW = 1408f;

    private void Update()
    {
        // pencereler hafifce suzulur: dikkat ceker ama yormaz
        float t = Time.unscaledTime;
        if (leftArrow != null && leftArrow.gameObject.activeSelf)
        {
            RectTransform r = (RectTransform)leftArrow.transform;
            r.anchoredPosition = _leftBase + new Vector2(0f, Mathf.Sin(t * 1.7f) * 3.5f);
            r.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.3f) * 1.6f);
        }
        if (rightArrow != null && rightArrow.gameObject.activeSelf)
        {
            RectTransform r = (RectTransform)rightArrow.transform;
            r.anchoredPosition = _rightBase + new Vector2(0f, Mathf.Sin(t * 1.7f + 1.6f) * 3.5f);
            r.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.3f + 1.1f) * 1.6f);
        }
    }

    private void Start()
    {
        // logo ile cakismasin: gecis butonlari cok az asagida; dunya seridi (HAVALIMANI / LIMAN) biraz asagida ve bir tik kucuk
        Vector2 portalDrop = new Vector2(0f, -8f);
        if (leftArrow != null) _leftBase = ((RectTransform)leftArrow.transform).anchoredPosition + portalDrop;
        if (rightArrow != null) _rightBase = ((RectTransform)rightArrow.transform).anchoredPosition + portalDrop;
        if (ribbon != null)
        {
            ribbon.anchoredPosition += new Vector2(0f, -14f);
            ribbon.localScale = Vector3.one * 0.92f;
        }
        Transform lg = MenuLayout.FindDeep(transform.root, MenuLayout.LogoName);
        _logo = lg != null ? lg.GetComponent<Image>() : null;
        // kenardaki dunya dugmeleri ekran kenarina yapismasin
        if (leftArrow != null) ((RectTransform)leftArrow.transform).anchoredPosition += new Vector2(6f, 0f);
        if (rightArrow != null) ((RectTransform)rightArrow.transform).anchoredPosition -= new Vector2(6f, 0f);
        _carLogo = _logo != null ? _logo.sprite : null;
        Transform bg = MenuLayout.FindDeep(transform.root, "Background");
        _background = bg != null ? bg.GetComponent<Image>() : null;
        _carBackground = _background != null ? _background.sprite : null;
        _carDrive = driveButton != null ? driveButton.sprite : null;
        _carGarage = garageButton != null ? garageButton.sprite : null;
        AddSigns();
        Apply(WorldState.Current, false);
    }

    private void GoLeft()
    {
        GameWorld w = WorldState.Current;
        Switch(w == GameWorld.Plane ? GameWorld.Car : GameWorld.Ship);
    }

    private void GoRight()
    {
        GameWorld w = WorldState.Current;
        Switch(w == GameWorld.Ship ? GameWorld.Car : GameWorld.Plane);
    }

    private void Switch(GameWorld to)
    {
        if (_busy || to == WorldState.Current) return;
        UIKit.PlayClick();
        Sfx.Whoosh();
        WorldState.Current = to;
        Apply(to, true);
    }

    private Sprite BackgroundFor(GameWorld w)
    {
        if (w == GameWorld.Car) return _carBackground;
        Sprite s = Resources.Load<Sprite>("Worlds/UI/menu_bg_" + WorldState.Prefix(w));
        return s != null ? s : _carBackground;
    }

    private void Apply(GameWorld w, bool animate)
    {
        // oklar: solda gemi (ya da arabaya donus), sagda ucak (ya da arabaya donus)
        // game-audio final build: car world only (no ship / plane worlds)
        bool showLeft = false;
        bool showRight = false;
        if (leftArrow != null) leftArrow.gameObject.SetActive(showLeft);
        if (rightArrow != null) rightArrow.gameObject.SetActive(showRight);
        // ok gorseli: icinde gidilecek dunyanin ikonu
        if (leftArrow != null) SetSprite(leftArrow, w == GameWorld.Plane ? "Worlds/UI/portal_car_left" : "Worlds/UI/portal_ship");
        if (rightArrow != null) SetSprite(rightArrow, w == GameWorld.Ship ? "Worlds/UI/portal_car_right" : "Worlds/UI/portal_plane");
        if (leftIcon != null) leftIcon.gameObject.SetActive(false);
        if (rightIcon != null) rightIcon.gameObject.SetActive(false);

        // DRIVE / GARAGE gorselleri
        if (driveButton != null)
        {
            Sprite s = w == GameWorld.Car ? _carDrive : Resources.Load<Sprite>("Worlds/UI/btn_run_" + WorldState.Prefix(w));
            if (s != null) driveButton.sprite = s;
        }
        if (garageButton != null)
        {
            Sprite s = w == GameWorld.Car ? _carGarage : Resources.Load<Sprite>("Worlds/UI/btn_garage_" + WorldState.Prefix(w));
            if (s != null) garageButton.sprite = s;
        }

        if (_runSign != null) _runSign.Set(w == GameWorld.Plane ? "FLY" : w == GameWorld.Ship ? "SAIL" : "DRIVE");
        if (_garageSign != null) _garageSign.Set(w == GameWorld.Plane ? "HANGAR" : w == GameWorld.Ship ? "MARINA" : "GARAGE");
        if (_leftSign != null) _leftSign.Set(w == GameWorld.Plane ? "< CITY" : "< HARBOR");
        if (_rightSign != null) _rightSign.Set(w == GameWorld.Ship ? "CITY >" : "AIRPORT >");

        // logo
        if (_logo != null)
        {
            Sprite s = w == GameWorld.Car ? _carLogo : LogoFor(w);
            if (s != null) _logo.sprite = s;
        }

        // dunya seridi
        if (ribbon != null)
        {
            ribbon.gameObject.SetActive(w != GameWorld.Car);
            if (ribbonText != null) ribbonText.text = WorldState.Title(w);
            if (animate && w != GameWorld.Car) StartCoroutine(KitPanel.PopElement(ribbon, 0.05f, 0.3f));
        }

        Sprite bgSprite = BackgroundFor(w);
        if (_background != null && bgSprite != null)
        {
            if (animate) StartCoroutine(CrossFade(bgSprite));
            else _background.sprite = bgSprite;
        }

        if (animate)
        {
            if (driveButton != null) StartCoroutine(KitPanel.Punch(driveButton.rectTransform, 0.12f));
            if (garageButton != null) StartCoroutine(KitPanel.Punch(garageButton.rectTransform, 0.12f));
        }
    }

    /// <summary>
    /// Ucak / gemi logosu. Sahnedeki logo, asil resmin bir parcasini (sprite dilimi) gosterir; yeni resim ayni
    /// bolgeyi kapladigi icin ayni dilim yeni resimden kesilir: boyut, konum ve oran birebir ayni kalir.
    /// </summary>
    private Sprite LogoFor(GameWorld w)
    {
        if (w == GameWorld.Plane && _planeLogo != null) return _planeLogo;
        if (w == GameWorld.Ship && _shipLogo != null) return _shipLogo;
        Sprite src = Resources.Load<Sprite>("Worlds/UI/title_" + WorldState.Prefix(w));
        if (src == null || _carLogo == null || _carLogo.texture == null) return src;
        Sprite result = src;
        Rect r = _carLogo.rect;
        float sc = LogoCanvasW / _carLogo.texture.width;              // asil resim kucultulerek alindiysa
        Rect c = new Rect(r.x * sc, r.y * sc, r.width * sc, r.height * sc);
        bool same = Mathf.Abs(c.x - LogoArea.x) < 3f && Mathf.Abs(c.y - LogoArea.y) < 3f &&
                    Mathf.Abs(c.width - LogoArea.width) < 3f && Mathf.Abs(c.height - LogoArea.height) < 3f;
        if (!same)
        {
            Texture2D tex = src.texture;
            float k = tex.width / LogoArea.width;
            float x0 = Mathf.Clamp((c.x - LogoArea.x) * k, 0f, tex.width - 1f);
            float y0 = Mathf.Clamp((c.y - LogoArea.y) * k, 0f, tex.height - 1f);
            float x1 = Mathf.Clamp((c.xMax - LogoArea.x) * k, x0 + 1f, tex.width);
            float y1 = Mathf.Clamp((c.yMax - LogoArea.y) * k, y0 + 1f, tex.height);
            Vector2 pivot = new Vector2(_carLogo.pivot.x / Mathf.Max(1f, r.width), _carLogo.pivot.y / Mathf.Max(1f, r.height));
            float ppu = _carLogo.pixelsPerUnit * ((x1 - x0) / Mathf.Max(1f, r.width));
            result = Sprite.Create(tex, new Rect(x0, y0, x1 - x0, y1 - y0), pivot, ppu, 0, SpriteMeshType.FullRect);
            result.name = src.name;
        }
        if (w == GameWorld.Plane) _planeLogo = result; else _shipLogo = result;
        return result;
    }

    private static void SetSprite(Button b, string path)
    {
        Image img = b.GetComponent<Image>();
        Sprite s = Resources.Load<Sprite>(path);
        if (img != null && s != null) img.sprite = s;
    }

    private IEnumerator CrossFade(Sprite to)
    {
        _busy = true;
        // eski resmin ustune yenisini kopyalayip yavasca gorunur yap
        GameObject go = new GameObject("BgFade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(_background.transform.parent, false);
        r.SetSiblingIndex(_background.transform.GetSiblingIndex() + 1);
        RectTransform br = _background.rectTransform;
        r.anchorMin = br.anchorMin;
        r.anchorMax = br.anchorMax;
        r.pivot = br.pivot;
        r.anchoredPosition = br.anchoredPosition;
        r.sizeDelta = br.sizeDelta;
        r.localScale = br.localScale;
        Image img = go.GetComponent<Image>();
        img.sprite = to;
        img.preserveAspect = _background.preserveAspect;
        img.type = _background.type;
        img.raycastTarget = false;
        img.color = new Color(1f, 1f, 1f, 0f);
        float t = 0f;
        const float dur = 0.35f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            img.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t / dur));
            yield return null;
        }
        _background.sprite = to;
        Destroy(go);
        _busy = false;
    }
}

/// <summary>Ana menudeki START / MAP / DRIVE / GARAGE tiklamalarini secili dunyaya yonlendirir.</summary>
public static class WorldRouter
{
    private const string MenuSceneName = "Menuscenes";
    private const string LevelSceneName = "LevelScenes";

    /// <summary>
    /// LoadSceneOnClick cagirir: ucak / gemi dunyasindaysak MAP kariyer panosunu (gorevler), START siradaki
    /// kariyer gorevini acar. (Eski havalimani / liman bulmaca bolumleri kaldirildi.)
    /// </summary>
    public static bool TryHandleSceneButton(string sceneName)
    {
        GameWorld w = WorldState.Current;
        if (w == GameWorld.Car) return false;
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != MenuSceneName) return false;
        if (sceneName == LevelSceneName)
        {
            if (w == GameWorld.Plane) FlightGame3D.ShowBoard(); else SeGame.ShowBoard();
            return true;
        }
        if (w == GameWorld.Plane) FlightGame3D.LaunchNext(); else SeGame.LaunchNext();
        return true;
    }

    /// <summary>DRIVE: arabada surus; FLY: serbest ucus; SAIL: serbest seyir (garajdaki arac).</summary>
    public static void Run()
    {
        GameWorld w = WorldState.Current;
        if (w == GameWorld.Car) DriverGame.Launch();
        else if (w == GameWorld.Plane) FlightGame3D.LaunchFree();
        else SeGame.LaunchFree();
    }

    /// <summary>GARAGE: secili dunyanin araclari.</summary>
    public static void Garage()
    {
        GarageScreen.Show();
    }
}
