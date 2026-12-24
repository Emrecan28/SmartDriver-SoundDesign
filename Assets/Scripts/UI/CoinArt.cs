using System;
using UnityEngine;

/// <summary>
/// Oyunun coin gorseli kodla cizilir (resim dosyasi yok, oyunun boyutu buyumez): duz, mat altin bir sikke,
/// kalin kenar + ince oyuk cizgi, ortasinda kabartma amblem: araba dunyasinda direksiyon, ucakta ucak, gemide gemi.
/// Parlak yildiz / 3B parilti yok.
/// Bakiye kapsulu de duz, yari saydam koyu bir zemin. Ilk kullanimda bir kez cizilir ve saklanir.
/// </summary>
public static class CoinArt
{
    private static readonly Sprite[] _coins = new Sprite[3];
    private static Sprite _pill, _pause;

    // y ekseni ASAGI dogru (ustten), cizerken cevrilir
    private sealed class Raster
    {
        private readonly int _w, _h;
        private readonly Color[] _px;
        public Raster(int w, int h) { _w = w; _h = h; _px = new Color[w * h]; }

        /// <summary>sdf(x, y) &lt; 0 icerisi; kenar 1 piksel yumusak.</summary>
        public void Fill(Func<float, float, float> sdf, Color c)
        {
            for (int y = 0; y < _h; y++)
            {
                float fy = y + 0.5f;
                int row = (_h - 1 - y) * _w;
                for (int x = 0; x < _w; x++)
                {
                    float d = sdf(x + 0.5f, fy);
                    if (d > 1f) continue;
                    float a = Mathf.Clamp01(0.5f - d) * c.a;
                    if (a <= 0f) continue;
                    Color dst = _px[row + x];
                    float oa = a + dst.a * (1f - a);
                    if (oa <= 0f) continue;
                    _px[row + x] = new Color(
                        (c.r * a + dst.r * dst.a * (1f - a)) / oa,
                        (c.g * a + dst.g * dst.a * (1f - a)) / oa,
                        (c.b * a + dst.b * dst.a * (1f - a)) / oa, oa);
                }
            }
        }

        public Sprite ToSprite(string name)
        {
            Texture2D t = new Texture2D(_w, _h, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            t.SetPixels(_px);
            t.Apply(false, true);
            Sprite s = Sprite.Create(t, new Rect(0, 0, _w, _h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.name = name;
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }
    }

    private static float Circle(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

    private static float Capsule(float x, float y, float ax, float ay, float bx, float by, float r)
    {
        float px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay;
        float h = Mathf.Clamp01((px * dx + py * dy) / (dx * dx + dy * dy));
        float qx = px - dx * h, qy = py - dy * h;
        return Mathf.Sqrt(qx * qx + qy * qy) - r;
    }

    private static float RoundRect(float x, float y, float cx, float cy, float hw, float hh, float r)
    {
        float qx = Mathf.Abs(x - cx) - hw + r, qy = Mathf.Abs(y - cy) - hh + r;
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    /// <summary>Dis bukey cokgen (noktalar ekranda saat yonunde, y asagi): kenarlara uzaklik.</summary>
    private static float Poly(float x, float y, float[] p)
    {
        float d = -1e9f;
        int n = p.Length / 2;
        for (int i = 0; i < n; i++)
        {
            float ax = p[i * 2], ay = p[i * 2 + 1];
            int j = (i + 1) % n;
            float ex = p[j * 2] - ax, ey = p[j * 2 + 1] - ay;
            float len = Mathf.Sqrt(ex * ex + ey * ey);
            if (len < 1e-4f) continue;
            d = Mathf.Max(d, ((x - ax) * ey - (y - ay) * ex) / len);
        }
        return d;
    }

    private static readonly float[] WingL = { 60f, 52f, 60f, 64f, 30f, 74f, 30f, 69f };
    private static readonly float[] WingR = { 68f, 52f, 98f, 69f, 98f, 74f, 68f, 64f };
    private static readonly float[] TailL = { 61f, 82f, 61f, 89f, 49f, 94f, 49f, 91f };
    private static readonly float[] TailR = { 67f, 82f, 79f, 91f, 79f, 94f, 67f, 89f };
    private static readonly float[] Hull = { 32f, 68f, 98f, 68f, 90f, 82f, 40f, 82f };

    /// <summary>Ucak amblemi (ustten, burnu yukari).</summary>
    private static float Plane(float x, float y, float ox, float oy)
    {
        x -= ox; y -= oy;
        float d = Capsule(x, y, 64f, 32f, 64f, 90f, 5.5f);
        d = Mathf.Min(d, Mathf.Min(Poly(x, y, WingL), Poly(x, y, WingR)));
        return Mathf.Min(d, Mathf.Min(Poly(x, y, TailL), Poly(x, y, TailR)));
    }

    /// <summary>Gemi amblemi (yandan): govde, kamara, kopru, baca ve altta dalga cizgisi.</summary>
    private static float Ship(float x, float y, float ox, float oy)
    {
        x -= ox; y -= oy;
        float d = Poly(x, y, Hull);
        d = Mathf.Min(d, RoundRect(x, y, 62f, 61f, 17f, 5.5f, 1.5f));
        d = Mathf.Min(d, RoundRect(x, y, 58f, 52f, 9f, 4.5f, 1.5f));
        d = Mathf.Min(d, RoundRect(x, y, 74f, 50f, 3.5f, 7f, 1f));
        float wave = Mathf.Max(Mathf.Abs(y - (91f + 1.8f * Mathf.Sin((x - 30f) / 4f))) - 1.6f, Mathf.Abs(x - 64f) - 26f);
        return Mathf.Min(d, wave);
    }

    private static Color C(int r, int g, int b, float a = 1f) => new Color(r / 255f, g / 255f, b / 255f, a);

    /// <summary>Direksiyon amblemi (simit + gobek + uc kol), (ox, oy) kadar kaydirilmis.</summary>
    private static float Wheel(float x, float y, float ox, float oy)
    {
        x -= ox; y -= oy;
        const float cx = 64f, cy = 62f;
        float ring = Mathf.Abs(Circle(x, y, cx, cy, 25f)) - 5f;
        float hub = Circle(x, y, cx, cy, 8.5f);
        float l = Capsule(x, y, cx - 6f, cy + 2f, cx - 22f, cy - 1f, 4f);
        float r = Capsule(x, y, cx + 6f, cy + 2f, cx + 22f, cy - 1f, 4f);
        float b = Capsule(x, y, cx, cy + 7f, cx, cy + 22f, 4.2f);
        return Mathf.Min(Mathf.Min(ring, hub), Mathf.Min(l, Mathf.Min(r, b)));
    }

    /// <summary>Secili dunyanin coin'i (araba: direksiyon, ucak: ucak, gemi: gemi).</summary>
    public static Sprite Coin => For(WorldState.Current);

    /// <summary>Coin (128 x 128): duz mat altin, altta kalinlik payi, kabartma amblem.</summary>
    public static Sprite For(GameWorld world)
    {
        int idx = Mathf.Clamp((int)world, 0, 2);
        if (_coins[idx] != null) return _coins[idx];
        Func<float, float, float, float, float> em = world == GameWorld.Plane ? Plane : world == GameWorld.Ship ? (Func<float, float, float, float, float>)Ship : Wheel;
        Raster c = new Raster(128, 128);
        const float cx = 64f, cy = 62f;
        c.Fill((x, y) => Circle(x, y, cx, cy + 2.5f, 61f), C(70, 42, 8, 0.55f));               // ince koyu kontur
        c.Fill((x, y) => Circle(x, y, cx, cy + 4f, 58f), C(160, 104, 24));                      // sikke kalinligi (alt kenar)
        c.Fill((x, y) => Circle(x, y, cx, cy, 58f), C(222, 158, 38));                           // kenar
        c.Fill((x, y) => Circle(x, y, cx, cy, 48f), C(244, 190, 60));                           // yuz
        c.Fill((x, y) => Mathf.Abs(Circle(x, y, cx, cy, 48f)) - 1.4f, C(190, 128, 26));         // oyuk cizgi
        c.Fill((x, y) => Mathf.Max(Mathf.Abs(Circle(x, y, cx, cy, 54f)) - 1.8f, (x - cx) + (y - cy) + 14f), C(255, 226, 140, 0.75f)); // ust-sol kenar isigi
        c.Fill((x, y) => em(x, y, -1.2f, -1.2f), C(255, 228, 150));                            // kabartma: isik tarafi
        c.Fill((x, y) => em(x, y, 0f, 0f), C(198, 136, 30));                                    // kabartma: amblem
        _coins[idx] = c.ToSprite("Coin_" + WorldState.Prefix(world));
        return _coins[idx];
    }

    /// <summary>
    /// Oyun ici duraklat butonu (160 x 160): yumusak, yari saydam koyu yuvarlak kare + ince acik kenar + iki beyaz
    /// yuvarlak cubuk. Eski parlak turuncu buton yerine; ekrandaki diger kucuk butonlarla (CAM vb.) ayni dilde.
    /// </summary>
    public static Sprite Pause
    {
        get
        {
            if (_pause != null) return _pause;
            Raster c = new Raster(160, 160);
            c.Fill((x, y) => RoundRect(x, y, 80f, 80f, 70f, 70f, 26f), C(13, 18, 33, 0.72f));
            c.Fill((x, y) => Mathf.Abs(RoundRect(x, y, 80f, 80f, 69f, 69f, 25f)) - 1.6f, C(255, 255, 255, 0.22f));
            c.Fill((x, y) => RoundRect(x, y, 62f, 80f, 9f, 30f, 6f), C(255, 255, 255, 0.95f));
            c.Fill((x, y) => RoundRect(x, y, 98f, 80f, 9f, 30f, 6f), C(255, 255, 255, 0.95f));
            _pause = c.ToSprite("PauseSoft");
            return _pause;
        }
    }

    /// <summary>Bakiye kapsulu (256 x 80, oran 3.2): duz yari saydam koyu zemin + ince acik kenar.</summary>
    public static Sprite Pill
    {
        get
        {
            if (_pill != null) return _pill;
            Raster c = new Raster(256, 80);
            c.Fill((x, y) => RoundRect(x, y, 128f, 40f, 126f, 38f, 38f), C(16, 20, 28, 0.6f));
            c.Fill((x, y) => Mathf.Abs(RoundRect(x, y, 128f, 40f, 125f, 37f, 37f)) - 1.1f, C(255, 255, 255, 0.2f));
            _pill = c.ToSprite("CoinPill");
            return _pill;
        }
    }
}
