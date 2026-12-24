using UnityEngine;

/// <summary>
/// Level sahnelerinde oyuncunun arabasini garajda secilen arac ile gosterir.
/// Carpisma kutusu ve hareket hic degismez: sadece gorunus degisir. Orijinal sprite gizlenir,
/// yerine carpisma kutusuna birebir oturan bir "Skin" cocuk objesi konur.
/// MobileBootstrap gameplay sahnelerinde Apply() cagirir.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerCarSkin : MonoBehaviour
{
    private SpriteRenderer _skin;
    private SpriteRenderer _original;
    private BoxCollider2D _box;

    public static void Apply()
    {
        TopDownStepMove2D player = FindFirstObjectByType<TopDownStepMove2D>();
        if (player == null) return;
        PlayerCarSkin s = player.GetComponent<PlayerCarSkin>();
        if (s == null) s = player.gameObject.AddComponent<PlayerCarSkin>();
        s.Refresh();
    }

    private void OnEnable() { Garage.SelectedChanged += OnSelected; }
    private void OnDisable() { Garage.SelectedChanged -= OnSelected; }
    private void OnSelected(string id) => Refresh();

    public void Refresh()
    {
        CarDef car = Garage.Selected;
        Sprite sprite = CarCatalog.GetSprite(car);
        if (_original == null) _original = GetComponent<SpriteRenderer>();
        if (_box == null) _box = GetComponent<BoxCollider2D>();

        if (sprite == null || _box == null)
        {
            // gorsel bulunamazsa eski gorunus kalsin
            if (_original != null) _original.enabled = true;
            if (_skin != null) _skin.enabled = false;
            return;
        }

        if (_skin == null)
        {
            GameObject go = new GameObject("Skin");
            go.transform.SetParent(transform, false);
            _skin = go.AddComponent<SpriteRenderer>();
            GameObject mark = new GameObject("Mark");
            mark.transform.SetParent(go.transform, false);
            _mark = mark.AddComponent<SpriteRenderer>();
            _mark.sprite = MarkSprite();
            _mark.color = new Color(1f, 0.93f, 0.72f, 0f);
        }

        _skin.enabled = true;
        _skin.sprite = sprite;
        if (_original != null)
        {
            _skin.sharedMaterial = _original.sharedMaterial;
            _skin.sortingLayerID = _original.sortingLayerID;
            _skin.sortingOrder = _original.sortingOrder;
            _skin.color = Color.white;
            _mark.sharedMaterial = _original.sharedMaterial;
            _mark.sortingLayerID = _original.sortingLayerID;
            _mark.sortingOrder = _original.sortingOrder - 1;
            _original.enabled = false;
        }
        Fit();
    }

    /// <summary>Skin'i carpisma kutusunun dunya boyutuna ve merkezine oturtur; araba hep yukari bakar.</summary>
    private void Fit()
    {
        if (_skin == null || _box == null) return;
        Bounds b = _box.bounds;
        float k = b.size.y / CarCatalog.BodyLength;            // govde boyu = kutu boyu
        Transform t = _skin.transform;
        t.position = new Vector3(b.center.x, b.center.y, transform.position.z);
        t.rotation = Quaternion.identity;
        Vector3 ls = transform.lossyScale;
        float sx = Mathf.Abs(ls.x) > 0.0001f ? Mathf.Abs(ls.x) : 1f;
        float sy = Mathf.Abs(ls.y) > 0.0001f ? Mathf.Abs(ls.y) : 1f;
        t.localScale = new Vector3(k / sx, k / sy, 1f);
        _skinHome = t.localPosition;
        // hale: kutudan her yana 0.26 birim tasar (3D gorunumdeki isikla ayni)
        Vector2 ms = _mark.sprite.bounds.size;
        _mark.transform.localScale = new Vector3((b.size.x + 0.52f) / (k * ms.x), (b.size.y + 0.52f) / (k * ms.y), 1f);
    }

    private SpriteRenderer _mark;
    private readonly PlayerGlow _glow = new PlayerGlow();
    private static Sprite _markSprite;

    /// <summary>Kendi arabamizin altindaki soluk isik (3D gorunum kapaliyken; 3D'de CarView3D cizer).</summary>
    private static Sprite MarkSprite()
    {
        if (_markSprite != null) return _markSprite;
        const int w = 64, h = 104;
        const float spread = 14f, radius = 11f;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float qx = Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - spread) + radius, qy = Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - spread) + radius;
                float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                float a = Mathf.Clamp01(1f - Mathf.Max(d, 0f) / spread);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        _markSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return _markSprite;
    }

    private Vector3 _skinHome;

    private void LateUpdate()
    {
        if (_mark != null && _skin.enabled)
        {
            GameplayTimerAndLevelUI ui = GameplayTimerAndLevelUI.Instance;
            _mark.color = new Color(1f, 0.93f, 0.72f, 0.45f * _glow.Tick(ui == null || !ui.IsEnded));
        }
        // bolum acilisi: araba asagidan gelir (3D gorunumde CarView3D yapar)
        if (_skin != null) _skin.transform.localPosition = _skinHome + transform.InverseTransformVector(new Vector3(0f, GameplayStartSfx.OffsetY, 0f));
        // kutu ile birlikte hareket eder (cocuk obje); donus olursa yine dik kalsin
        if (_skin != null && _skin.transform.rotation != Quaternion.identity) _skin.transform.rotation = Quaternion.identity;
    }
}
