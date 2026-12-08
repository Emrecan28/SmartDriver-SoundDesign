using System;
using UnityEngine;

/// <summary>
/// Kumanda gorselleri, oyunun icinde kodla cizilir (resim dosyasi yok, oyunun boyutu buyumez):
/// yolcu ucagi yoke'u, savas ucagi kumanda kolu, kaptan dumeni. Kenarlari yumusak (SDF), acik tonlar.
/// Ilk kullanimda bir kez cizilir ve saklanir.
/// </summary>
public static class FlControlArt
{
    private static Sprite _yoke, _grip, _helm;

    // y ekseni ASAGI dogru (ustten), cizerken cevrilir
    private sealed class Raster
    {
        public readonly int W, H;
        public readonly Color[] Px;
        public Raster(int w, int h) { W = w; H = h; Px = new Color[w * h]; }

        /// <summary>sdf(x, y) &lt; 0 icerisi. Kenar 1 piksel yumusak; 'grow' ile sekil buyutulur (kontur icin).</summary>
        public void Fill(Func<float, float, float> sdf, Color c, float grow = 0f)
        {
            for (int y = 0; y < H; y++)
            {
                float fy = y + 0.5f;
                int row = (H - 1 - y) * W;
                for (int x = 0; x < W; x++)
                {
                    float d = sdf(x + 0.5f, fy) - grow;
                    if (d > 1f) continue;
                    float a = Mathf.Clamp01(0.5f - d) * c.a;
                    if (a <= 0f) continue;
                    Color dst = Px[row + x];
                    float oa = a + dst.a * (1f - a);
                    if (oa <= 0f) continue;
                    Px[row + x] = new Color(
                        (c.r * a + dst.r * dst.a * (1f - a)) / oa,
                        (c.g * a + dst.g * dst.a * (1f - a)) / oa,
                        (c.b * a + dst.b * dst.a * (1f - a)) / oa, oa);
                }
            }
        }

        public Sprite ToSprite(string name)
        {
            Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixels(Px);
            t.Apply(false, true);
            Sprite s = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            s.name = name;
            return s;
        }
    }

    // --- isaretli mesafe fonksiyonlari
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

    private static Color C(int r, int g, int b, float a = 1f) => new Color(r / 255f, g / 255f, b / 255f, a);

    private static float Ring(float x, float y, float cx, float cy, float r, float w) => Mathf.Abs(Circle(x, y, cx, cy, r)) - w;

    /// <summary>n esit aralikli kol (a0: ilk kolun acisi, 0 = yukari).</summary>
    private static float Spokes(float x, float y, int n, float r0, float r1, float w, float a0)
    {
        float d = 1e9f;
        for (int i = 0; i < n; i++)
        {
            float a = a0 + i * 2f * Mathf.PI / n;
            float sx = Mathf.Sin(a), sy = -Mathf.Cos(a);
            d = Mathf.Min(d, Capsule(x, y, 128f + sx * r0, 128f + sy * r0, 128f + sx * r1, 128f + sy * r1, w));
        }
        return d;
    }

    /// <summary>Tekne turune gore dumen tasarimi.</summary>
    public enum HelmStyle { Classic, Sport, Runabout, Race, Work, Sail }

    private static readonly Sprite[] _helmStyles = new Sprite[6];

    /// <summary>
    /// Gercek teknelerdeki gibi: gezi / spor teknelerinde paslanmaz kollu, siyah kaplamali kucuk spor direksiyon (hiz topuzlu);
    /// klasik ahsap teknede fildisi simitli krom "banjo" direksiyon; yaris teknesinde karbon yoke; romorkorde siyah celik
    /// 6 kollu dumen; yelkenlide buyuk deri kapli paslanmaz dumen; yuk gemisi ve yatlarda ahsap kaptan dumeni.
    /// </summary>
    public static HelmStyle StyleFor(string boatId)
    {
        switch (boatId)
        {
            case "s_rookie": return HelmStyle.Runabout;
            case "s_coral": case "s_lemon": case "s_grape": case "s_orca": return HelmStyle.Sport;
            case "s_neon": case "s_gold": return HelmStyle.Race;
            case "s_bulldog": case "n_tug": return HelmStyle.Work;
            case "s_mistral": return HelmStyle.Sail;
            default: return HelmStyle.Classic;           // s_titan, s_aurora, s_empress, n_container, n_carferry, n_superyacht
        }
    }

    public static Sprite HelmFor(HelmStyle s)
    {
        if (s == HelmStyle.Classic) return Helm;
        int k = (int)s;
        if (_helmStyles[k] != null) return _helmStyles[k];
        Raster c = new Raster(256, 256);
        const float cx = 128f, cy = 128f;
        switch (s)
        {
            case HelmStyle.Sport:
            {
                float kx = cx + 92f * Mathf.Cos(-0.5f), ky = cy + 92f * Mathf.Sin(-0.5f);
                Func<float, float, float> rim = (x, y) => Ring(x, y, cx, cy, 92f, 9.5f);
                Func<float, float, float> sp = (x, y) => Spokes(x, y, 3, 20f, 90f, 6.5f, Mathf.PI);
                c.Fill((x, y) => Mathf.Min(Mathf.Min(rim(x, y), sp(x, y)), Mathf.Min(Circle(x, y, cx, cy, 24f), Circle(x, y, kx, ky, 13f))), C(10, 14, 20, 0.55f), 3f);
                c.Fill(sp, C(196, 202, 210));
                c.Fill(sp, C(236, 240, 244), -3.2f);
                c.Fill(rim, C(34, 36, 40));
                c.Fill((x, y) => Ring(x, y, cx, cy, 92f, 2.2f), C(58, 60, 66));
                for (int i = 0; i < 36; i++)
                {
                    float a = i / 36f * 2f * Mathf.PI, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    c.Fill((x, y) => Capsule(x, y, cx + ca * 85f, cy + sa * 85f, cx + ca * 99f, cy + sa * 99f, 0.9f), C(20, 22, 26, 0.8f));
                }
                c.Fill((x, y) => Circle(x, y, cx, cy, 24f), C(170, 176, 186));
                c.Fill((x, y) => Circle(x, y, cx, cy, 17f), C(40, 44, 52));
                c.Fill((x, y) => Circle(x, y, cx, cy, 9f), C(210, 216, 224));
                c.Fill((x, y) => Circle(x, y, kx, ky, 12f), C(214, 220, 228));
                c.Fill((x, y) => Circle(x, y, kx, ky, 7f), C(250, 252, 255));
                break;
            }
            case HelmStyle.Runabout:
            {
                Func<float, float, float> rim = (x, y) => Ring(x, y, cx, cy, 96f, 7.5f);
                Func<float, float, float> sp = (x, y) => Spokes(x, y, 3, 22f, 94f, 4.5f, 0f);
                Func<float, float, float> wires = (x, y) =>
                {
                    float d = 1e9f;
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 2f * Mathf.PI / 3f;
                        for (int sgn = -1; sgn <= 1; sgn += 2)
                            for (int q = 0; q < 2; q++)
                            {
                                float b = a + sgn * (q == 0 ? 0.18f : 0.33f);
                                d = Mathf.Min(d, Capsule(x, y, cx + Mathf.Sin(a) * 24f, cy - Mathf.Cos(a) * 24f, cx + Mathf.Sin(b) * 92f, cy - Mathf.Cos(b) * 92f, 1.1f));
                            }
                    }
                    return d;
                };
                c.Fill((x, y) => Mathf.Min(Mathf.Min(rim(x, y), sp(x, y)), Mathf.Min(Circle(x, y, cx, cy, 26f), wires(x, y))), C(30, 24, 16, 0.5f), 2.5f);
                c.Fill(wires, C(206, 210, 216));
                c.Fill(sp, C(214, 218, 224));
                c.Fill(sp, C(246, 248, 250), -2.4f);
                c.Fill(rim, C(238, 230, 206));
                c.Fill((x, y) => Ring(x, y, cx, cy, 93f, 1.6f), C(252, 248, 236));
                c.Fill((x, y) => Circle(x, y, cx, cy, 26f), C(200, 204, 210));
                c.Fill((x, y) => Circle(x, y, cx, cy, 19f), C(150, 30, 36));
                c.Fill((x, y) => Circle(x, y, cx, cy, 11f), C(226, 192, 96));
                break;
            }
            case HelmStyle.Race:
            {
                Func<float, float, float> body = (x, y) => Mathf.Min(RoundRect(x, y, cx, cy + 6f, 92f, 30f, 26f),
                    Mathf.Min(Capsule(x, y, cx - 80f, cy - 30f, cx - 80f, cy + 40f, 22f), Capsule(x, y, cx + 80f, cy - 30f, cx + 80f, cy + 40f, 22f)));
                c.Fill(body, C(10, 12, 16, 0.55f), 3f);
                c.Fill(body, C(46, 50, 58));
                for (int k2 = -10; k2 <= 10; k2++)
                {
                    float o = k2 * 16f;
                    c.Fill((x, y) => Mathf.Max(Capsule(x, y, cx + o - 40f, cy - 40f, cx + o + 40f, cy + 60f, 0.8f), body(x, y)), C(70, 76, 88, 0.7f));
                }
                c.Fill((x, y) => Capsule(x, y, cx - 80f, cy - 24f, cx - 80f, cy + 36f, 15f), C(28, 30, 34));
                c.Fill((x, y) => Capsule(x, y, cx + 80f, cy - 24f, cx + 80f, cy + 36f, 15f), C(28, 30, 34));
                c.Fill((x, y) => RoundRect(x, y, cx, cy + 2f, 34f, 20f, 6f), C(14, 18, 24));
                c.Fill((x, y) => RoundRect(x, y, cx, cy + 2f, 30f, 16f, 4f), C(30, 120, 170));
                c.Fill((x, y) => RoundRect(x, y, cx, cy - 4f, 22f, 2f, 1f), C(200, 240, 255));
                c.Fill((x, y) => RoundRect(x, y, cx - 6f, cy + 8f, 16f, 2f, 1f), C(200, 240, 255, 0.7f));
                c.Fill((x, y) => Circle(x, y, cx - 52f, cy - 4f, 7f), C(220, 50, 40));
                c.Fill((x, y) => Circle(x, y, cx + 52f, cy - 4f, 7f), C(240, 190, 40));
                c.Fill((x, y) => RoundRect(x, y, cx, cy - 30f, 10f, 3f, 2f), C(240, 190, 40));
                break;
            }
            case HelmStyle.Work:
            {
                Func<float, float, float> rim = (x, y) => Ring(x, y, cx, cy, 78f, 8f);
                Func<float, float, float> sp = (x, y) => Spokes(x, y, 6, 22f, 104f, 6f, 0f);
                Func<float, float, float> knobs = (x, y) =>
                {
                    float d = 1e9f;
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        d = Mathf.Min(d, Capsule(x, y, cx + Mathf.Sin(a) * 96f, cy - Mathf.Cos(a) * 96f, cx + Mathf.Sin(a) * 114f, cy - Mathf.Cos(a) * 114f, 8.5f));
                    }
                    return d;
                };
                c.Fill((x, y) => Mathf.Min(Mathf.Min(rim(x, y), sp(x, y)), Mathf.Min(knobs(x, y), Circle(x, y, cx, cy, 26f))), C(10, 12, 14, 0.55f), 3f);
                c.Fill(sp, C(58, 62, 68));
                c.Fill(knobs, C(44, 46, 50));
                c.Fill(rim, C(52, 56, 62));
                c.Fill((x, y) => Ring(x, y, cx, cy, 80f, 2f), C(92, 98, 106));
                c.Fill((x, y) => Capsule(x, y, cx, cy - 96f, cx, cy - 114f, 8.5f), C(240, 190, 40));
                c.Fill((x, y) => Circle(x, y, cx, cy, 26f), C(70, 74, 80));
                c.Fill((x, y) => Circle(x, y, cx, cy, 15f), C(110, 116, 124));
                c.Fill((x, y) => Circle(x, y, cx, cy, 5f), C(30, 32, 36));
                break;
            }
            default:        // Sail
            {
                Func<float, float, float> rim = (x, y) => Ring(x, y, cx, cy, 104f, 6f);
                Func<float, float, float> sp = (x, y) => Spokes(x, y, 5, 18f, 102f, 3.8f, 0f);
                c.Fill((x, y) => Mathf.Min(Mathf.Min(rim(x, y), sp(x, y)), Circle(x, y, cx, cy, 20f)), C(16, 18, 22, 0.5f), 3f);
                c.Fill(sp, C(200, 206, 214));
                c.Fill(sp, C(244, 247, 250), -2f);
                c.Fill(rim, C(104, 70, 46));
                for (int i = 0; i < 48; i++)
                {
                    float a = i / 48f * 2f * Mathf.PI;
                    float x0 = cx + Mathf.Cos(a) * 99f, y0 = cy + Mathf.Sin(a) * 99f, x1 = cx + Mathf.Cos(a + 0.06f) * 109f, y1 = cy + Mathf.Sin(a + 0.06f) * 109f;
                    c.Fill((x, y) => Capsule(x, y, x0, y0, x1, y1, 0.9f), C(70, 46, 30, 0.8f));
                }
                c.Fill((x, y) => Ring(x, y, cx, cy, 104f, 1.4f), C(140, 100, 70));
                c.Fill((x, y) => RoundRect(x, y, cx, cy - 104f, 7f, 9f, 3f), C(236, 236, 236));
                c.Fill((x, y) => Circle(x, y, cx, cy, 20f), C(206, 212, 220));
                c.Fill((x, y) => Circle(x, y, cx, cy, 12f), C(150, 156, 166));
                break;
            }
        }
        _helmStyles[k] = c.ToSprite("FlHelm" + s);
        return _helmStyles[k];
    }

    /// <summary>Yolcu ucagi yoke'u (256 x 160): iki kulp, yatay kol, ortada gobek. Acik gri, koyu tutma yerleri.</summary>
    public static Sprite Yoke
    {
        get
        {
            if (_yoke != null) return _yoke;
            Raster c = new Raster(256, 160);
            Func<float, float, float> body = (x, y) => Mathf.Min(Mathf.Min(
                RoundRect(x, y, 128f, 52f, 98f, 13f, 13f),
                Capsule(x, y, 36f, 52f, 30f, 128f, 18f)),
                Mathf.Min(Capsule(x, y, 220f, 52f, 226f, 128f, 18f), Circle(x, y, 128f, 56f, 32f)));
            c.Fill(body, C(24, 30, 40, 0.55f), 3f);                         // kontur: gokyuzunde de seciliyor
            c.Fill(body, C(226, 231, 238));
            c.Fill((x, y) => RoundRect(x, y, 128f, 46f, 92f, 4f, 4f), C(246, 248, 251));     // ust parlama
            c.Fill((x, y) => Capsule(x, y, 30f, 92f, 29f, 128f, 12f), C(92, 102, 116));       // tutma yerleri
            c.Fill((x, y) => Capsule(x, y, 226f, 92f, 227f, 128f, 12f), C(92, 102, 116));
            c.Fill((x, y) => Circle(x, y, 128f, 56f, 21f), C(70, 80, 94));
            c.Fill((x, y) => Circle(x, y, 128f, 56f, 6f), C(255, 176, 32));
            c.Fill((x, y) => Circle(x, y, 40f, 50f, 6f), C(217, 71, 61));                      // otopilot ayir dugmesi
            c.Fill((x, y) => RoundRect(x, y, 216f, 48f, 7f, 4f, 2f), C(140, 150, 164));          // trim anahtari
            _yoke = c.ToSprite("FlYoke");
            return _yoke;
        }
    }

    /// <summary>Savas ucagi kumanda kolu (128 x 176, ustten): govde, sapka anahtari, kirmizi atis dugmesi, tetik.</summary>
    public static Sprite Grip
    {
        get
        {
            if (_grip != null) return _grip;
            Raster c = new Raster(128, 176);
            Func<float, float, float> body = (x, y) => Mathf.Min(Capsule(x, y, 64f, 56f, 64f, 128f, 36f), Capsule(x, y, 30f, 92f, 24f, 116f, 9f));
            c.Fill(body, C(24, 30, 40, 0.55f), 3f);
            c.Fill(body, C(222, 227, 234));
            c.Fill((x, y) => Capsule(x, y, 64f, 100f, 64f, 136f, 26f), C(196, 203, 212));
            c.Fill((x, y) => RoundRect(x, y, 60f, 50f, 15f, 13f, 5f), C(70, 80, 94));          // sapka anahtari
            c.Fill((x, y) => RoundRect(x, y, 60f, 50f, 2.5f, 9f, 1f), C(200, 206, 214));
            c.Fill((x, y) => RoundRect(x, y, 60f, 50f, 9f, 2.5f, 1f), C(200, 206, 214));
            c.Fill((x, y) => Circle(x, y, 88f, 64f, 8f), C(217, 71, 61));
            _grip = c.ToSprite("FlGrip");
            return _grip;
        }
    }

    /// <summary>
    /// Kaptan dumeni (256 x 256): sekiz kollu ahsap dumen, yuvarlak tutamaklar, pirinc gobek;
    /// en ustteki tutamak pirinc (orta konumu gosterir). Acik ahsap tonlari.
    /// </summary>
    public static Sprite Helm
    {
        get
        {
            if (_helm != null) return _helm;
            Raster c = new Raster(256, 256);
            const float cx = 128f, cy = 128f;
            Func<float, float, float> spokes = (x, y) =>
            {
                float d = 1e9f;
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    float sx = Mathf.Sin(a), sy = -Mathf.Cos(a);
                    d = Mathf.Min(d, Capsule(x, y, cx + sx * 24f, cy + sy * 24f, cx + sx * 104f, cy + sy * 104f, 6f));
                    d = Mathf.Min(d, Capsule(x, y, cx + sx * 102f, cy + sy * 102f, cx + sx * 116f, cy + sy * 116f, 9f));
                    d = Mathf.Min(d, Circle(x, y, cx + sx * 117f, cy + sy * 117f, 10f));
                }
                return d;
            };
            Func<float, float, float> rim = (x, y) => Mathf.Abs(Circle(x, y, cx, cy, 86f)) - 7.5f;
            Func<float, float, float> all = (x, y) => Mathf.Min(Mathf.Min(spokes(x, y), rim(x, y)), Circle(x, y, cx, cy, 28f));
            c.Fill(all, C(70, 40, 18, 0.8f), 2.5f);
            c.Fill(spokes, C(184, 122, 68));
            c.Fill(rim, C(166, 106, 56));
            c.Fill((x, y) => Mathf.Abs(Circle(x, y, cx, cy, 88f)) - 1.6f, C(204, 146, 88));          // kenar parlamasi
            // ustteki tutamak pirinc
            c.Fill((x, y) => Mathf.Min(Capsule(x, y, cx, cy - 102f, cx, cy - 116f, 9f), Circle(x, y, cx, cy - 117f, 10f)), C(226, 190, 104));
            c.Fill((x, y) => Circle(x, y, cx, cy, 28f), C(214, 176, 92));
            c.Fill((x, y) => Circle(x, y, cx, cy, 17f), C(240, 214, 150));
            c.Fill((x, y) => Circle(x, y, cx, cy, 5f), C(120, 88, 30));
            _helm = c.ToSprite("FlHelm");
            return _helm;
        }
    }
}
