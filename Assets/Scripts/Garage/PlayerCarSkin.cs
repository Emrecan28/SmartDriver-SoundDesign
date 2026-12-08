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
        }

        _skin.enabled = true;
        _skin.sprite = sprite;
        if (_original != null)
        {
            _skin.sharedMaterial = _original.sharedMaterial;
            _skin.sortingLayerID = _original.sortingLayerID;
            _skin.sortingOrder = _original.sortingOrder;
            _skin.color = Color.white;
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
    }

    private void LateUpdate()
    {
        // kutu ile birlikte hareket eder (cocuk obje); donus olursa yine dik kalsin
        if (_skin != null && _skin.transform.rotation != Quaternion.identity) _skin.transform.rotation = Quaternion.identity;
    }
}
