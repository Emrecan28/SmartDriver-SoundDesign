using UnityEngine;

/// <summary>
/// Arabanin altina yumusak bir golge ve ince acik renkli bir kontur ekler; araba
/// hangi zeminde olursa olsun haritadan ayrisir. Arabayla birlikte hareket eder.
/// MobileBootstrap her gameplay sahnesinde arabalara ve oyuncuya otomatik ekler.
/// </summary>
[DisallowMultipleComponent]
public sealed class CarHighlight : MonoBehaviour
{
    [SerializeField] private Color shadowColor = new Color(0f, 0f, 0f, 0.55f);
    [SerializeField] private Color rimColor = new Color(1f, 1f, 1f, 0.75f);
    [Tooltip("Golgenin araba kenarindan tasma miktari (dunya birimi).")]
    [SerializeField] private float shadowSpread = 0.11f;
    [SerializeField] private Vector2 shadowOffset = new Vector2(0.05f, -0.07f);
    [Tooltip("Konturun araba kenarindan tasma miktari (dunya birimi).")]
    [SerializeField] private float rimSpread = 0.035f;

    private static Sprite _soft;
    private static Sprite _hard;

    private void Start()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        if (sr == null || box == null) return;

        Vector3 ls = transform.lossyScale;
        float sx = Mathf.Max(0.0001f, Mathf.Abs(ls.x));
        float sy = Mathf.Max(0.0001f, Mathf.Abs(ls.y));

        // golge: yumusak kenarli koyu dikdortgen, hafif kaydirilmis
        Vector2 offLocal = transform.InverseTransformVector(new Vector3(shadowOffset.x, shadowOffset.y, 0f));
        Create("CarShadow", SoftSprite(), shadowColor, sr, -2,
               box.offset + offLocal,
               new Vector2(box.size.x + 2f * shadowSpread / sx, box.size.y + 2f * shadowSpread / sy) * 1.18f);

        // kontur: arabanin hemen arkasinda ince acik renkli kenar
        Create("CarRim", HardSprite(), rimColor, sr, -1,
               box.offset,
               new Vector2(box.size.x + 2f * rimSpread / sx, box.size.y + 2f * rimSpread / sy));
    }

    private void Create(string name, Sprite sprite, Color color, SpriteRenderer car, int orderOffset, Vector2 localCenter, Vector2 localSize)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(localCenter.x, localCenter.y, 0f);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(localSize.x, localSize.y, 1f);

        SpriteRenderer r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.color = color;
        r.sortingLayerID = car.sortingLayerID;
        r.sortingOrder = car.sortingOrder + orderOffset;
    }

    // 1x1 birimlik, kenarlari yumusak yuvarlak dikdortgen
    private static Sprite SoftSprite()
    {
        if (_soft == null) _soft = MakeRounded(64, 0.32f, 0.30f);
        return _soft;
    }

    private static Sprite HardSprite()
    {
        if (_hard == null) _hard = MakeRounded(64, 0.22f, 0.04f);
        return _hard;
    }

    private static Sprite MakeRounded(int res, float radius, float feather)
    {
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[res * res];
        float half = 0.5f;
        float r = Mathf.Clamp(radius, 0.01f, 0.5f);
        float f = Mathf.Max(0.001f, feather);
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float u = (x + 0.5f) / res - half;
                float v = (y + 0.5f) / res - half;
                // isaretli mesafe: yuvarlak dikdortgen (yari boyut 0.5 - f)
                float hx = half - f, hy = half - f;
                float qx = Mathf.Abs(u) - (hx - r), qy = Mathf.Abs(v) - (hy - r);
                float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                float a = 1f - Mathf.Clamp01((outside + f) / (2f * f));
                px[y * res + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), res);
    }
}
