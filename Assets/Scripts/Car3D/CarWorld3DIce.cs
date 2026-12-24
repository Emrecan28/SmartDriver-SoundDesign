using UnityEngine;

/// <summary>
/// BUZ PISTI temasi (levels.txt ortam: "ice"). Yol donmus bir goldur: oyuncunun arabasi kaydirilan yonde bir engele
/// degene kadar kayar (TopDownStepMove2D.Ice). Trafik arabalari normal gider. Buz Ice.shader ile cizilir (derinlik,
/// catlak, kiyida kar); cevresi yumusak kar yiginlari, karli camlar, fenerler, penguenler ve hafif kar yagisidir.
/// </summary>
public sealed partial class CarWorld3D
{
    public bool Icy => _theme == Theme.Ice;

    private static readonly FlMat IceTop = new FlMat(150, 206, 236, 0.12f, 0f, 0.6f), IceDeep = new FlMat(74, 150, 206, 0.12f, 0f, 0.6f), IceMilk = new FlMat(204, 232, 246, 0.25f, 0f, 0.4f);
    private static readonly FlMat IceLine = new FlMat(238, 247, 252, 0.6f), Snow = new FlMat(226, 234, 247, 0.85f);
    private static readonly Color32 SnowCol = new Color32(222, 231, 246, 255);
    private static readonly Color32 FirCol = new Color32(38, 104, 84, 255);

    private Material IceSurface() => Art("Ice");

    /// <summary>Karin yuksekligi (m): buzun kiyisindan yumusakca yukselir, sonra hafif dalgali duzluge iner.</summary>
    private float SnowH(float x, float y)
    {
        float fx = (x - X0) / Cell - 0.5f, fy = (y - Y0) / Cell - 0.5f;
        int i = Mathf.FloorToInt(fx), j = Mathf.FloorToInt(fy);
        fx -= i; fy -= j;
        float d = Mathf.Lerp(Mathf.Lerp(Signed(i, j), Signed(i + 1, j), fx), Mathf.Lerp(Signed(i, j + 1), Signed(i + 1, j + 1), fx), fy);
        if (d <= 0f) return 0f;
        float bank = 0.6f * (1f - Mathf.Exp(-d * 0.6f)) * (1f - 0.62f * Smooth(4f, 13f, d));
        float roll = (Mathf.PerlinNoise(x * 0.8f + 31f, y * 0.8f + 47f) - 0.42f) * 0.75f * Smooth(2f, 10f, d);
        float fine = (Mathf.PerlinNoise(x * 2.6f + 11f, y * 2.6f + 5f) - 0.5f) * 0.26f * Smooth(0.5f, 4f, d);
        return Mathf.Max(0.01f, bank + roll + fine);
    }

    /// <summary>Kar ortusu: bordur yerine yumusak, yuvarlak yiginlar.</summary>
    private void SnowField(FlMeshBuilder b)
    {
        int i0 = Mathf.Max(0, Ix(-5.6f)), i1 = Mathf.Min(_nx, Ix(5.6f)), w = i1 - i0 + 1;
        int[] id = new int[w * (_ny + 1)];
        for (int k = 0; k < id.Length; k++) id[k] = -1;
        int At(int i, int j)
        {
            int k = j * w + i - i0;
            if (id[k] >= 0) return id[k];
            float x = X0 + i * Cell, y = Y0 + j * Cell, h = SnowH(x, y);
            const float e = 0.07f;
            Vector3 n = new Vector3(SnowH(x - e, y) - SnowH(x + e, y), 2f * e * K, SnowH(x, y - e) - SnowH(x, y + e)).normalized;
            float foot = 1f - Smooth(0f, 1.5f, (Signed(i - 1, j - 1) + Signed(i, j) + Signed(i - 1, j) + Signed(i, j - 1)) * 0.25f);
            return id[k] = b.Vert(W(x, y, h), n, foot > 0f ? new FlMat(FlMat.Mix(SnowCol, new Color32(128, 164, 208, 255), foot), 0.85f) : Snow);
        }
        for (int j = 0; j < _ny; j++)
            for (int i = i0; i < i1; i++)
            {
                if (_road[Idx(i, j)]) continue;
                int a = At(i, j), c = At(i, j + 1), d = At(i + 1, j + 1), e = At(i + 1, j);
                b.Tri(a, c, d); b.Tri(a, d, e);
            }
    }

    /// <summary>Yol boyunca seyrek fenerler (kara sicak isik duser) ve kar yagisi.</summary>
    private void IceLanterns(FlMeshBuilder props)
    {
        FlMeshBuilder glow = new FlMeshBuilder();
        FlMat wood = new FlMat(104, 72, 52, 0.85f), iron = new FlMat(52, 56, 68, 0.5f, 0.3f), lamp = new FlMat(255, 196, 104, 0.5f, 0f, 0f, FlMat.Emissive);
        int side = 1;
        for (float y = _startY - 0.4f; y < _finishY + 1.6f; y += 0.95f)
        {
            side = -side;
            for (int k = 0; k < 40; k++)
            {
                float x = side * (0.9f + k * 0.08f), q = y + Rr(-0.15f, 0.15f);
                if (DistAt(x, q) < 3f || DistAt(x, q) > 5f || !Clear(x - 0.08f, x + 0.08f, q - 0.05f, q + 0.05f, 2f, 2.5f)) continue;
                Vector3 p = W(x, q, SnowH(x, q) - 0.1f), l = p + new Vector3(-side * 0.42f, 1.5f, 0f);
                props.Cylinder(p, p + Vector3.up * 2f, 0.09f, 0.07f, 7, wood);
                props.Cylinder(p + Vector3.up * 1.85f, l + Vector3.up * 0.35f, 0.05f, 0.045f, 6, wood);
                props.Sphere(p + Vector3.up * 2.02f, new Vector3(0.15f, 0.1f, 0.15f), 8, 5, Snow);
                props.Box(l - Vector3.up * 0.06f, new Vector3(0.3f, 0.06f, 0.3f), iron);
                props.Box(l, new Vector3(0.22f, 0.28f, 0.22f), lamp);
                props.Cylinder(l + Vector3.up * 0.28f, l + Vector3.up * 0.44f, 0.23f, 0.04f, 8, iron);
                Glow(glow, l + Vector3.up * 0.14f, Vector3.right * 0.8f, new Vector3(0f, 0.44f, 0.67f), new Color32(255, 170, 84, 255), 0.5f);
                GlowFlat(glow, new Vector3(l.x, 0.62f, l.z), 1.9f, new Color32(255, 158, 78, 255), 0.26f);
                _taken.Add(new Rect(x - 0.18f, q - 0.15f, 0.36f, 0.3f));
                break;
            }
        }
        SpawnGlow("LanternGlow", glow);
        Drift("Snowfall", 130, W(-4f, _startY - 2f), new Vector3(8f * K, 13f, (_finishY - _startY + 5f) * K), new Vector3(0.35f, -1.15f, -0.2f), 0.35f, new Vector4(0.085f, 0f, 0f, 2.2f), new Color(1f, 1f, 1f, 0.85f), false);
    }

    private void IceProp(FlMeshBuilder props, FlMeshBuilder plants, FlMeshBuilder flat, float x, float y)
    {
        float v = R01(), h = SnowH(x, y);
        if (v < 0.13f && Clear(x - 0.3f, x + 0.3f, y - 0.2f, y + 0.2f, 1.3f, 2f))
        {
            // penguen ailesi: atkili buyuk, yaninda bazen yavrusu
            Penguin(props, W(x, y, h), Rr(150f, 210f), Rr(1.05f, 1.25f), _rng.Next(4));
            if (R01() < 0.55f) { float dx = R01() < 0.5f ? -0.2f : 0.2f; Penguin(props, W(x + dx, y - 0.05f, SnowH(x + dx, y - 0.05f)), Rr(140f, 220f), 0.7f, -1); }
            _taken.Add(new Rect(x - 0.35f, y - 0.2f, 0.7f, 0.4f));
        }
        else if (v < 0.27f && Clear(x - 0.3f, x + 0.3f, y - 0.25f, y + 0.25f, 2.1f, 2f)) { Crystals(props, W(x, y, h - 0.1f)); _taken.Add(new Rect(x - 0.3f, y - 0.28f, 0.6f, 0.56f)); }
        else if (v < 0.34f && Clear(x - 0.45f, x + 0.45f, y - 0.45f, y + 0.4f, 1.6f, 2f) && !Overlaps(new Rect(x - 0.5f, y - 0.6f, 1f, 1.1f)))
        {
            Igloo(props, W(x, y, h - 0.12f));
            _taken.Add(new Rect(x - 0.5f, y - 0.6f, 1f, 1.1f));
        }
        else if (v < 0.42f && Clear(x - 0.22f, x + 0.22f, y - 0.15f, y + 0.15f, 2.1f, 2f)) { Snowman(props, W(x, y, h - 0.12f)); _taken.Add(new Rect(x - 0.25f, y - 0.2f, 0.5f, 0.4f)); }
        else if (v < 0.56f && Clear(x - 0.3f, x + 0.3f, y - 0.2f, y + 0.2f, 1f, 2f))
        {
            // karli kaya
            float s = Rr(0.6f, 1.05f);
            Rock(props, W(x, y, h), new Vector3(s, s * 0.75f, s * 0.8f), new Color32(104, 118, 142, 255), new Color32(234, 241, 250, 255));
            if (R01() < 0.6f) Rock(props, W(x + 0.25f, y - 0.08f, h - 0.05f), Vector3.one * s * 0.5f, new Color32(112, 126, 150, 255), new Color32(234, 241, 250, 255));
            _taken.Add(new Rect(x - 0.35f, y - 0.25f, 0.7f, 0.5f));
        }
        else
        {
            // karli cam: yer darsa kucugu
            for (float t = Rr(4.6f, 6.6f); t > 1.5f; t *= 0.68f)
            {
                float r = t * 0.3f / K;
                if (!Clear(x - r, x + r, y - r, y + r, t, 2f)) continue;
                Fir(props, plants, W(x, y, h - 0.1f), t, FlMat.Mix(FirCol, new Color32(58, 122, 82, 255), R01()), true);
                _taken.Add(new Rect(x - r, y - r, 2f * r, 2f * r));
                break;
            }
        }
    }

    private void Crystals(FlMeshBuilder b, Vector3 p)
    {
        for (int k = 0; k < 7; k++)
        {
            float a = k * 1.047f + Rr(-0.25f, 0.25f), h = k == 0 ? 2f : Rr(0.65f, 1.45f), r = k == 0 ? 0.24f : Rr(0.13f, 0.2f), lean = k == 0 ? 0.05f : 0.42f;
            Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), q = p + o * (k == 0 ? 0f : 0.34f), t = q + new Vector3(o.x * lean * h, h, o.z * lean * h);
            Vector3 u = Vector3.Cross(t - q, Vector3.forward).normalized, w = Vector3.Cross(u, (t - q).normalized), mid = Vector3.Lerp(q, t, 0.72f);
            for (int i = 0; i < 6; i++)
            {
                float a0 = i * Mathf.PI / 3f, a1 = (i + 1) * Mathf.PI / 3f;
                Vector3 d0 = u * Mathf.Cos(a0) + w * Mathf.Sin(a0), d1 = u * Mathf.Cos(a1) + w * Mathf.Sin(a1);
                FlMat side = i % 3 == 0 ? IceMilk : i % 3 == 1 ? IceTop : IceDeep, cap = i % 2 == 0 ? IceMilk : IceTop;
                b.QuadFacing(q + d0 * r * 0.85f, mid + d0 * r, mid + d1 * r, q + d1 * r * 0.85f, d0 + d1, side);
                Facet(b, mid + d0 * r, t, mid + d1 * r, d0 + d1, cap);
            }
        }
    }

    private static void Igloo(FlMeshBuilder b, Vector3 p)
    {
        // sira sira buz bloklari
        FlMat dark = new FlMat(46, 66, 104, 0.9f);
        const float R = 1.5f;
        const int rows = 5;
        for (int j = 0; j < rows; j++)
        {
            float a0 = j * Mathf.PI * 0.5f / rows, a1 = (j + 1) * Mathf.PI * 0.5f / rows - 0.02f;
            int n = Mathf.Max(5, Mathf.RoundToInt(16f * Mathf.Cos(a0)));
            for (int i = 0; i < n; i++)
            {
                float s = (j & 1) * 0.5f, b0 = (i + s) * Mathf.PI * 2f / n + 0.02f, b1 = (i + 1 + s) * Mathf.PI * 2f / n - 0.02f;
                Vector3 P(float a, float c, float r) => p + new Vector3(Mathf.Cos(c) * Mathf.Cos(a), Mathf.Sin(a) * 0.95f, Mathf.Sin(c) * Mathf.Cos(a)) * r;
                Color32 col = FlMat.Mix(new Color32(206, 222, 242, 255), new Color32(240, 245, 252, 255), ((i * 7 + j * 5) % 6) / 5f);
                b.QuadFacing(P(a0, b0, R), P(a1, b0, R), P(a1, b1, R), P(a0, b1, R), P((a0 + a1) * 0.5f, (b0 + b1) * 0.5f, 1f) - p, new FlMat(col, 0.7f));
            }
        }
        b.Sphere(p, new Vector3(R, R * 0.95f, R) * 0.985f, 16, 9, new FlMat(150, 178, 214, 0.9f), 0.1f);
        b.Cylinder(p + new Vector3(0f, 0.3f, -1.2f), p + new Vector3(0f, 0.3f, -1.95f), 0.62f, 0.62f, 14, Snow, true, true);
        b.Disc(p + new Vector3(0f, 0.3f, -1.96f), Vector3.back, 0.44f, 14, dark);
    }

    private static readonly Color32[] Knit = { new Color32(222, 58, 58, 255), new Color32(44, 128, 220, 255), new Color32(248, 186, 48, 255), new Color32(62, 176, 118, 255) };

    private void Snowman(FlMeshBuilder b, Vector3 p)
    {
        FlMat snow = new FlMat(238, 243, 252, 0.8f), coal = new FlMat(36, 36, 44, 0.6f), scarf = new FlMat(Knit[_rng.Next(Knit.Length)], 0.9f), wood = new FlMat(96, 68, 50, 0.9f);
        b.Sphere(p + Vector3.up * 0.52f, new Vector3(0.62f, 0.56f, 0.6f), 14, 9, snow);
        b.Sphere(p + Vector3.up * 1.24f, Vector3.one * 0.44f, 14, 9, snow);
        b.Sphere(p + Vector3.up * 1.84f, Vector3.one * 0.32f, 14, 9, snow);
        b.Cylinder(p + Vector3.up * 1.53f, p + Vector3.up * 1.66f, 0.35f, 0.33f, 14, scarf);
        b.Box(p + new Vector3(0.18f, 1.1f, -0.44f), new Vector3(0.14f, 0.46f, 0.06f), scarf, 8f);
        b.Cylinder(p + new Vector3(0f, 1.84f, -0.28f), p + new Vector3(0f, 1.78f, -0.66f), 0.06f, 0.01f, 7, new FlMat(244, 128, 36, 0.6f));
        foreach (float x in new[] { -1f, 1f })
        {
            b.Sphere(p + new Vector3(x * 0.12f, 1.95f, -0.27f), Vector3.one * 0.04f, 6, 4, coal);
            Vector3 s = p + new Vector3(x * 0.4f, 1.3f, 0f), e = s + new Vector3(x * 0.55f, 0.35f, -0.1f);
            b.Cylinder(s, e, 0.035f, 0.025f, 5, wood);
            b.Cylinder(Vector3.Lerp(s, e, 0.7f), Vector3.Lerp(s, e, 0.7f) + new Vector3(x * 0.05f, 0.2f, 0f), 0.025f, 0.015f, 5, wood);
        }
        for (int k = 0; k < 3; k++) b.Sphere(p + new Vector3(0f, 1.0f + k * 0.17f, -0.41f - 0.015f * k), Vector3.one * 0.04f, 6, 4, coal);
        b.Cylinder(p + Vector3.up * 2.08f, p + Vector3.up * 2.13f, 0.38f, 0.38f, 14, coal);
        b.Cylinder(p + Vector3.up * 2.13f, p + Vector3.up * 2.48f, 0.24f, 0.25f, 14, coal);
        b.Cylinder(p + Vector3.up * 2.13f, p + Vector3.up * 2.21f, 0.25f, 0.25f, 14, scarf);
    }

    /// <summary>scarf: atki rengi; -1 = gri tuylu yavru.</summary>
    private static void Penguin(FlMeshBuilder b, Vector3 p, float yaw, float s, int scarf)
    {
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        FlMeshBuilder m = new FlMeshBuilder();
        bool chick = scarf < 0;
        FlMat coat = chick ? new FlMat(134, 144, 162, 0.9f) : new FlMat(44, 54, 78, 0.6f), belly = new FlMat(246, 247, 248, 0.7f), beak = new FlMat(248, 164, 44, 0.5f), eye = new FlMat(18, 18, 22, 0.2f);
        m.Sphere(new Vector3(0f, 0.46f, 0f), new Vector3(0.33f, 0.45f, 0.3f), 14, 10, coat);
        m.Sphere(new Vector3(0f, 0.42f, 0.085f), new Vector3(0.25f, 0.37f, 0.25f), 14, 10, belly);
        m.Sphere(new Vector3(0f, 0.95f, 0.02f), Vector3.one * (chick ? 0.27f : 0.24f), 14, 9, coat);
        foreach (float x in new[] { -1f, 1f })
        {
            m.Sphere(new Vector3(x * 0.085f, 0.95f, 0.135f), new Vector3(0.1f, 0.12f, 0.125f), 10, 7, belly);
            m.Sphere(new Vector3(x * 0.1f, 0.98f, 0.25f), Vector3.one * 0.034f, 6, 5, eye);
            m.Sphere(new Vector3(x * 0.34f, 0.5f, -0.02f), new Vector3(0.06f, 0.28f, 0.13f), 8, 6, coat);
            m.Sphere(new Vector3(x * 0.13f, 0.03f, 0.14f), new Vector3(0.11f, 0.04f, 0.16f), 8, 5, beak);
        }
        m.Cylinder(new Vector3(0f, 0.9f, 0.22f), new Vector3(0f, 0.87f, 0.4f), 0.065f, 0.008f, 8, beak);
        if (!chick)
        {
            FlMat k = new FlMat(Knit[scarf % Knit.Length], 0.9f);
            m.Cylinder(new Vector3(0f, 0.7f, 0.01f), new Vector3(0f, 0.81f, 0.01f), 0.27f, 0.25f, 14, k);
            m.Box(new Vector3(0.13f, 0.42f, 0.29f), new Vector3(0.11f, 0.32f, 0.05f), k, 14f);
        }
        b.Append(m, p, q, s);
    }
}
