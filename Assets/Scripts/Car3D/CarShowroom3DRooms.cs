using UnityEngine;

/// <summary>Ucak hangari ve yat limani sahneleri. Hepsi kod + oyunda zaten olan modeller: dosya boyutu eklemez.</summary>
public sealed partial class CarShowroom3D
{
    private const float ViewYaw = -28f;                 // kameranin baktigi yon: hangar bu eksene gore kurulur

    /// <summary>
    /// Gercek bir ucak hangari (platform yaricapi biriminde, +z kameradan uzaga): kemerli celik makaslar, isikli cati
    /// pencereleri, oluklu sac duvarlar, sonuna kadar acik dev surgulu kapi; disarida apron, pist, kule ve gokyuzu.
    /// </summary>
    private void HangarRoom(FlMeshBuilder floor, FlMeshBuilder glow)
    {
        const float W = 1.95f, zb = -4f, zd = 11f, wall = 1.45f, ridge = 2.95f, dw = 1.6f, dh = 2.05f;
        FlMeshBuilder f = new FlMeshBuilder(), g = new FlMeshBuilder();
        FlMat conc = new FlMat(116, 119, 122, 0.42f, 0f, 0.55f), joint = new FlMat(84, 87, 90, 0.7f);
        FlMat skinA = new FlMat(176, 182, 188, 0.6f, 0.2f), skinB = new FlMat(158, 165, 172, 0.6f, 0.2f), band = new FlMat(30, 86, 150, 0.5f, 0.1f);
        FlMat roofA = new FlMat(128, 134, 141, 0.7f, 0.2f), roofB = new FlMat(114, 120, 127, 0.7f, 0.2f), steel = new FlMat(62, 72, 84, 0.55f, 0.4f);
        FlMat leafA = new FlMat(66, 96, 132, 0.5f, 0.3f), leafB = new FlMat(54, 82, 116, 0.5f, 0.3f);
        FlMat yellow = new FlMat(244, 192, 36, 0.5f), white = new FlMat(236, 238, 240, 0.55f), black = new FlMat(18, 19, 22, 0.6f), red = new FlMat(198, 36, 32, 0.4f, 0.1f, 0.4f);
        FlMat day = new FlMat(228, 238, 246, 0.3f, 0f, 0f, FlMat.Emissive), lamp = new FlMat(255, 250, 236, 0.3f, 0f, 0f, FlMat.Emissive);

        // cilali beton zemin, derzler, taksi cizgisi, park alani isaretleri
        f.Quad(new Vector3(-W, 0f, zb - 4f), new Vector3(-W, 0f, zd), new Vector3(W, 0f, zd), new Vector3(W, 0f, zb - 4f), conc);
        for (float z = 1.8f; z < zd; z += 1.3f) f.Box(new Vector3(0f, -0.004f, z), new Vector3(W * 2f, 0.006f, 0.012f), joint);
        foreach (float x in new[] { -1.3f, 1.3f }) f.Box(new Vector3(x, -0.004f, (zd + zb) * 0.5f), new Vector3(0.012f, 0.006f, zd - zb), joint);
        f.Box(new Vector3(0f, -0.003f, (1.12f + zd) * 0.5f), new Vector3(0.05f, 0.008f, zd - 1.12f), yellow);
        for (int i = 0; i < 36; i += 2)
        {
            float a = i / 36f * Mathf.PI * 2f;
            f.Flat(new Vector3(Mathf.Cos(a) * 1.16f, 0.006f, Mathf.Sin(a) * 1.16f), 0.045f, 0.13f, -a * Mathf.Rad2Deg, yellow);
        }
        // kapidan giren gun isigi: zeminde aciliyor
        for (int i = 0; i < 6; i++)
        {
            float z0 = zd - 0.75f * i, z1 = z0 - 0.75f, k = 1f - i / 6f;
            byte c = (byte)(118 + 92 * k * k);
            float w0 = dw - 0.05f * i, w1 = dw - 0.05f * (i + 1);
            f.Quad(new Vector3(-w1, 0.001f, z1), new Vector3(-w0, 0.001f, z0), new Vector3(w0, 0.001f, z0), new Vector3(w1, 0.001f, z1), new FlMat(c, c, (byte)(c - 4), 0.4f, 0f, 0.55f));
        }

        // yan duvarlar: oluklu sac + mavi kusak + gun isigi pencereleri + celik kolonlar
        for (int s = -1; s <= 1; s += 2)
        {
            float x = s * W;
            Vector3 inw = Vector3.left * s;
            for (int i = 0; i < 60; i++)
            {
                float z0 = zb + i * 0.25f, z1 = z0 + 0.25f, off = i % 2 == 0 ? 0f : 0.03f * s;
                f.QuadFacing(new Vector3(x - off, 0f, z0), new Vector3(x - off, wall, z0), new Vector3(x - off, wall, z1), new Vector3(x - off, 0f, z1), inw, i % 2 == 0 ? skinA : skinB);
            }
            f.Box(new Vector3(x - 0.035f * s, 0.40f, (zb + zd) * 0.5f), new Vector3(0.012f, 0.10f, zd - zb), band);
            for (float z = 2.2f; z < zd - 0.8f; z += 1.6f)
                g.QuadFacing(new Vector3(x - 0.05f * s, 0.92f, z), new Vector3(x - 0.05f * s, 1.26f, z), new Vector3(x - 0.05f * s, 1.26f, z + 1.1f), new Vector3(x - 0.05f * s, 0.92f, z + 1.1f), inw, day);
            for (float z = 1.8f; z < zd; z += 1.6f) f.Box(new Vector3(x - 0.07f * s, 0f, z), new Vector3(0.09f, wall, 0.09f), steel);
        }

        // kemerli cati: sac kaplama, uzunlamasina isik seritleri, makaslar
        const int N = 14;
        Vector2 Arc(float t, float r) { float a = Mathf.PI * (1f - t); return new Vector2(Mathf.Cos(a) * W * r, wall + Mathf.Sin(a) * (ridge - wall) * r); }
        for (int i = 0; i < N; i++)
        {
            Vector2 a = Arc(i / (float)N, 1f), b = Arc((i + 1) / (float)N, 1f);
            Vector3 dn = new Vector3(-(a.x + b.x), 2f * wall - (a.y + b.y) - 0.3f, 0f);
            bool light = i == 4 || i == 9;
            (light ? g : f).QuadFacing(new Vector3(a.x, a.y, zb), new Vector3(a.x, a.y, zd), new Vector3(b.x, b.y, zd), new Vector3(b.x, b.y, zb), dn, light ? day : i % 2 == 0 ? roofA : roofB);
        }
        for (float z = 1.8f; z < zd + 0.1f; z += 1.6f)
        {
            for (int i = 0; i < N; i++)
            {
                Vector2 a = Arc(i / (float)N, 0.985f), b = Arc((i + 1) / (float)N, 0.985f), c = Arc(i / (float)N, 0.90f), d = Arc((i + 1) / (float)N, 0.90f);
                f.Cylinder(new Vector3(a.x, a.y, z), new Vector3(b.x, b.y, z), 0.022f, 0.022f, 5, steel, false);
                f.Cylinder(new Vector3(c.x, c.y, z), new Vector3(d.x, d.y, z), 0.020f, 0.020f, 5, steel, false);
                Vector2 p = i % 2 == 0 ? a : c, q = i % 2 == 0 ? d : b;
                f.Cylinder(new Vector3(p.x, p.y, z), new Vector3(q.x, q.y, z), 0.011f, 0.011f, 4, steel, false);
            }
            // sarkan yuvarlak hangar lambalari
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 l = new Vector3(s * 0.85f, 2.18f, z);
                f.Cylinder(l + Vector3.up * 0.06f, l + Vector3.up * 0.5f, 0.006f, 0.006f, 4, black, false);
                f.Cylinder(l, l + Vector3.up * 0.07f, 0.085f, 0.03f, 12, steel, true);
                g.Cylinder(l - Vector3.up * 0.006f, l, 0.074f, 0.074f, 12, lamp, false, true);
            }
        }

        // on duvar + acik surgulu kapi
        for (int i = 0; i < N; i++)
        {
            Vector2 a = Arc(i / (float)N, 1f), b = Arc((i + 1) / (float)N, 1f);
            f.QuadFacing(new Vector3(a.x, Mathf.Min(a.y, dh), zd), new Vector3(a.x, Mathf.Max(a.y, dh), zd), new Vector3(b.x, Mathf.Max(b.y, dh), zd), new Vector3(b.x, Mathf.Min(b.y, dh), zd), Vector3.back, skinB);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            for (int k = 0; k < 4; k++)
                f.Box(new Vector3(s * (dw - 0.10f + k * 0.12f), 0f, zd - 0.05f - 0.03f * (k % 2)), new Vector3(0.118f, dh, 0.04f), k % 2 == 0 ? leafA : leafB);
            for (int i = 0; i < 9; i++)
                f.Box(new Vector3(s * (dw - 0.19f), i * dh / 9f, zd - 0.1f), new Vector3(0.06f, dh / 9f, 0.06f), i % 2 == 0 ? yellow : black);
        }
        f.Box(new Vector3(0f, dh, zd - 0.08f), new Vector3(W * 2f, 0.10f, 0.12f), steel);
        for (int i = 0; i < 5; i++) g.Box(new Vector3(-1.2f + i * 0.6f, dh - 0.02f, zd - 0.12f), new Vector3(0.16f, 0.018f, 0.03f), lamp);

        // --- disarisi: apron, cim, piste acilan taksi yolu, pist esigi, kule, uzak tepeler, gokyuzu
        FlMat apron = new FlMat(188, 190, 188, 0.9f), grass = new FlMat(104, 142, 72, 0.95f), asph = new FlMat(84, 87, 92, 0.9f), hill = new FlMat(120, 150, 150, 1f), hillN = new FlMat(96, 134, 98, 1f);
        f.Quad(new Vector3(-30f, -0.006f, zd), new Vector3(-30f, -0.006f, 24f), new Vector3(30f, -0.006f, 24f), new Vector3(30f, -0.006f, zd), apron);
        f.Quad(new Vector3(-90f, -0.012f, 24f), new Vector3(-90f, -0.012f, 170f), new Vector3(90f, -0.012f, 170f), new Vector3(90f, -0.012f, 24f), grass);
        f.Quad(new Vector3(-2.6f, -0.004f, 24f), new Vector3(-2.6f, -0.004f, 160f), new Vector3(2.6f, -0.004f, 160f), new Vector3(2.6f, -0.004f, 24f), asph);
        f.Box(new Vector3(0f, -0.004f, 17.5f), new Vector3(0.07f, 0.006f, 13f), yellow);
        for (int i = 0; i < 8; i++) f.Quad(P3(-2.2f + i * 0.58f, 25.5f), P3(-2.2f + i * 0.58f, 31f), P3(-1.88f + i * 0.58f, 31f), P3(-1.88f + i * 0.58f, 25.5f), white);
        for (float z = 35f; z < 150f; z += 7f) f.Quad(P3(-0.09f, z), P3(-0.09f, z + 4f), P3(0.09f, z + 4f), P3(0.09f, z), white);
        foreach (float x in new[] { -2.45f, 2.45f }) f.Quad(P3(x - 0.05f, 25f), P3(x - 0.05f, 160f), P3(x + 0.05f, 160f), P3(x + 0.05f, 25f), white);
        for (float z = 26f; z < 90f; z += 6f) for (int s = -1; s <= 1; s += 2) g.Sphere(new Vector3(s * 2.75f, 0.06f, z), Vector3.one * 0.05f, 6, 4, lamp);
        for (int i = 0; i < 7; i++)
        {
            f.Sphere(new Vector3(-54f + i * 18f, -0.5f, 172f), new Vector3(15f, 4.2f + (i * 5 % 3) * 1.3f, 4f), 20, 8, hill);
            f.Sphere(new Vector3(-45f + i * 15f, -0.5f, 150f), new Vector3(11f, 2.2f + (i * 7 % 3) * 0.5f, 4f), 18, 8, hillN);
        }
        // kontrol kulesi
        Vector3 tw = new Vector3(3.5f, 0f, 38f);
        f.Cylinder(tw, tw + Vector3.up * 2.3f, 0.34f, 0.26f, 14, white, false);
        f.Cylinder(tw + Vector3.up * 2.3f, tw + Vector3.up * 2.75f, 0.42f, 0.56f, 14, new FlMat(40, 70, 92, 0.1f, 0f, 1f, FlMat.Glass), false);
        f.Cylinder(tw + Vector3.up * 2.75f, tw + Vector3.up * 2.85f, 0.6f, 0.5f, 14, white, true, true);
        f.Box(tw + new Vector3(0.9f, 0f, 0f), new Vector3(2.4f, 0.6f, 1f), white, 0f, steel);
        Sky(g, 176f, new[] { -2f, 6f, 16f, 34f, 200f }, new[] { new Color32(172, 192, 204, 255), new Color32(138, 172, 200, 255), new Color32(88, 138, 188, 255), new Color32(54, 108, 172, 255), new Color32(38, 86, 152, 255) });
        FlMat cloud = new FlMat(204, 212, 220, 1f, 0f, 0f, FlMat.Emissive);
        foreach (Vector4 c in new[] { new Vector4(-13f, 9.4f, 5.5f, 0.7f), new Vector4(-8f, 9.9f, 4f, 0.9f), new Vector4(9f, 11.5f, 6f, 0.6f), new Vector4(14f, 12f, 4f, 0.8f) })
            g.Sphere(new Vector3(c.x, c.y, 170f), new Vector3(c.z, c.w, 0.5f), 16, 6, cloud);

        // --- hangar ekipmani (duvar diplerinde; ucagin onunu kapatmaz)
        FlMat tire = new FlMat(20, 21, 24, 0.85f), alu = new FlMat(184, 190, 198, 0.35f, 0.6f), orange = new FlMat(246, 108, 22, 0.55f);
        Vector3 tg = new Vector3(-1.42f, 0f, 5.2f);                                      // cekici
        f.Box(tg + Vector3.up * 0.05f, new Vector3(0.30f, 0.12f, 0.55f), yellow); f.Box(tg + new Vector3(0f, 0.17f, 0.10f), new Vector3(0.24f, 0.13f, 0.20f), new FlMat(40, 60, 80, 0.1f, 0f, 1f, FlMat.Glass)); f.Box(tg + new Vector3(0f, 0.30f, 0.10f), new Vector3(0.27f, 0.02f, 0.24f), yellow);
        for (int i = 0; i < 4; i++) { Vector3 w = tg + new Vector3((i & 1) == 0 ? -0.17f : 0.13f, 0.065f, (i & 2) == 0 ? -0.17f : 0.17f); f.Cylinder(w, w + Vector3.right * 0.04f, 0.065f, 0.065f, 12, tire, true, true); }
        Vector3 st = new Vector3(1.42f, 0f, 6.6f);                                       // yolcu merdiveni
        for (int i = 0; i < 8; i++) f.Box(st + new Vector3(0f, 0.06f + i * 0.085f, -0.42f + i * 0.10f), new Vector3(0.30f, 0.03f, 0.11f), alu);
        for (int s = -1; s <= 1; s += 2) { f.Cylinder(st + new Vector3(s * 0.16f, 0.26f, -0.46f), st + new Vector3(s * 0.16f, 0.90f, 0.34f), 0.012f, 0.012f, 5, yellow, false); f.Cylinder(st + new Vector3(s * 0.15f, 0.04f, -0.46f), st + new Vector3(s * 0.15f, 0.66f, 0.34f), 0.020f, 0.020f, 5, steel, false); f.Cylinder(st + new Vector3(s * 0.14f, 0f, 0.34f), st + new Vector3(s * 0.14f, 0.68f, 0.34f), 0.018f, 0.018f, 5, steel, false); }
        Vector3 en = new Vector3(1.38f, 0.30f, 4.3f);                                    // sehpada yedek motor
        f.Cylinder(en + Vector3.back * 0.26f, en + Vector3.forward * 0.26f, 0.17f, 0.12f, 20, alu, true, true); f.Cylinder(en + Vector3.back * 0.262f, en + Vector3.back * 0.27f, 0.15f, 0.15f, 20, black, true, true); f.Cylinder(en + Vector3.back * 0.30f, en + Vector3.back * 0.262f, 0.005f, 0.05f, 12, alu, true, true); f.Box(new Vector3(1.38f, 0f, 4.3f), new Vector3(0.34f, 0.12f, 0.44f), orange);
        for (int k = 0; k < 2; k++)                                                      // takim dolaplari
        {
            Vector3 tc = new Vector3(-1.62f, 0f, 7.2f + k * 0.62f);
            f.Box(tc, new Vector3(0.24f, 0.44f, 0.54f), k == 0 ? red : band, 0f, black);
            for (int i = 1; i < 5; i++) f.Box(tc + new Vector3(0.122f, i * 0.085f, 0f), new Vector3(0.006f, 0.008f, 0.48f), black);
        }
        for (int i = 0; i < 3; i++) { Vector3 b = new Vector3(1.60f - (i == 2 ? 0.11f : 0f), 0f, 8.2f + (i == 2 ? 0.1f : i * 0.21f)); f.Cylinder(b, b + Vector3.up * 0.26f, 0.095f, 0.095f, 14, i == 1 ? red : band, true); }
        foreach (Vector3 c in new[] { new Vector3(-0.42f, 0f, 3.2f), new Vector3(0.42f, 0f, 3.2f), new Vector3(-0.42f, 0f, 5.4f), new Vector3(0.42f, 0f, 5.4f), new Vector3(-0.42f, 0f, 7.6f), new Vector3(0.42f, 0f, 7.6f) })
        {
            f.Box(c, new Vector3(0.10f, 0.01f, 0.10f), black); f.Cylinder(c, c + Vector3.up * 0.15f, 0.04f, 0.01f, 10, orange, true); f.Cylinder(c + Vector3.up * 0.06f, c + Vector3.up * 0.09f, 0.029f, 0.022f, 10, white, false);
        }

        Quaternion yaw = Quaternion.Euler(0f, ViewYaw, 0f);
        floor.Append(f, Vector3.zero, yaw);
        glow.Append(g, Vector3.zero, yaw);

        // apronda park etmis ucaklar (oyundaki modellerin kopyasi)
        Parked("Flight/Models/p_sunset", new Vector3(-2.7f, 0f, 19.5f), 118f, 3.0f, yaw);
        Parked("Flight/Models/p_rookie", new Vector3(3.1f, 0f, 22.5f), -128f, 3.6f, yaw);
    }

    private static Vector3 P3(float x, float z) => new Vector3(x, -0.001f, z);

    private void Parked(string path, Vector3 pos, float yawDeg, float length, Quaternion room)
    {
        FlModel m = FlModel.Load(path, false);
        if (m == null || m.Mesh == null) return;
        Mesh copy = Instantiate(m.Mesh);                 // garajda gezerken asil model bellekten atilabilir
        _meshes.Add(copy);
        Bounds b = copy.bounds;
        float k = length / Mathf.Max(b.size.z, 0.01f);
        MeshRenderer r = FlEnv.Spawn("Parked", _env, copy, FlEnv.LitTwoSided, 0, false);
        r.gameObject.layer = Car3DSettings.Layer;
        r.transform.localRotation = room * Quaternion.Euler(0f, yawDeg, 0f);
        r.transform.localPosition = room * pos + Vector3.up * (-b.min.y * k);
        r.transform.localScale = Vector3.one * k;
    }

    /// <summary>Ufukta acik, yukari dogru yumusak mavi gokyuzu perdesi.</summary>
    private static void Sky(FlMeshBuilder glow, float z, float[] ys, Color32[] cs)
    {
        for (int i = 0; i < ys.Length - 1; i++)
        {
            FlMat a = new FlMat(cs[i], 1f, 0f, 0f, FlMat.Emissive), b = new FlMat(cs[i + 1], 1f, 0f, 0f, FlMat.Emissive);
            int v0 = glow.Vert(new Vector3(-z * 2.4f, ys[i], z), Vector3.back, a), v1 = glow.Vert(new Vector3(-z * 2.4f, ys[i + 1], z), Vector3.back, b);
            int v2 = glow.Vert(new Vector3(z * 2.4f, ys[i + 1], z), Vector3.back, b), v3 = glow.Vert(new Vector3(z * 2.4f, ys[i], z), Vector3.back, a);
            glow.FrontTri(v0, v1, v2, Vector3.back); glow.FrontTri(v0, v2, v3, Vector3.back);
        }
    }

    /// <summary>
    /// Yat limani: sakin ve ferah. Onde ahsap iskele, iki yanda birer bagli tekne, uzakta pus icinde tek sira kasaba ve
    /// tepeler. Secili tekne sahnedeki tek canli / keskin nesne olsun diye arkasi bos birakildi.
    /// </summary>
    private void MarinaScene(FlMeshBuilder floor, FlMeshBuilder glow, FlMeshBuilder sea)
    {
        const float K = 1f / 7f;
        FlMeshBuilder f = new FlMeshBuilder(), g = new FlMeshBuilder();
        FlMat wood = new FlMat(186, 150, 108, 0.75f), woodD = new FlMat(170, 134, 94, 0.8f), pile = new FlMat(104, 108, 112, 0.6f, 0.3f);
        FlMat white = new FlMat(240, 240, 236, 0.5f), dark = new FlMat(38, 42, 48, 0.5f), steel = new FlMat(200, 204, 210, 0.3f, 0.8f), blue = new FlMat(24, 92, 170, 0.5f);
        FlMat warm = new FlMat(255, 236, 190, 0.3f, 0f, 0f, FlMat.Emissive);

        // berrak, sakin su (derinlik alfasi: kiyi kopugu lekesi cikmaz)
        sea.Disc(Vector3.zero, Vector3.up, 90f, 64, new FlMat(new Color32(16, 112, 138, 44), 0.05f, 0f, 0f, FlMat.Water));

        // teknenin arkasinda sade ahsap iskele
        const float zp = 1.75f, zd = 2.15f, x0 = -7f, x1 = 7f;
        f.Box(new Vector3(0f, -0.05f, (zp + zd) * 0.5f), new Vector3(x1 - x0, 0.09f, zd - zp - 0.03f), dark);
        int n = Mathf.RoundToInt((x1 - x0) / 0.12f);
        for (int i = 0; i < n; i++) f.Box(new Vector3(x0 + (i + 0.5f) * 0.12f, 0.04f, (zp + zd) * 0.5f), new Vector3(0.113f, 0.022f, zd - zp - 0.05f), i % 3 == 0 ? woodD : wood);
        foreach (float z in new[] { zp, zd }) f.Box(new Vector3(0f, 0.015f, z), new Vector3(x1 - x0, 0.055f, 0.03f), white);
        for (float x = -6.3f; x < 6f; x += 1.8f)
        {
            f.Cylinder(new Vector3(x, -0.05f, zd + 0.03f), new Vector3(x, 0.30f, zd + 0.03f), 0.028f, 0.028f, 10, pile, true);
            f.Cylinder(new Vector3(x, 0.30f, zd + 0.03f), new Vector3(x, 0.34f, zd + 0.03f), 0.031f, 0.005f, 10, white, true);
            f.Box(new Vector3(x + 0.9f, 0.06f, zd - 0.08f), new Vector3(0.05f, 0.14f, 0.04f), white, 0f, blue);
            g.Box(new Vector3(x + 0.9f, 0.17f, zd - 0.102f), new Vector3(0.034f, 0.012f, 0.004f), warm);
            f.Box(new Vector3(x + 0.45f, 0.062f, zp + 0.06f), new Vector3(0.08f, 0.018f, 0.018f), steel);
        }

        // uzak kiyi: alcak rihtim, seyrek palmiye, tek sira ev, tepeler; hepsi pus icinde
        FlMeshBuilder far = new FlMeshBuilder();
        const float zq = 13f;
        far.Box(new Vector3(0f, -0.05f, zq + 1.5f), new Vector3(60f, 0.30f, 3f), new FlMat(126, 118, 104, 0.9f), 0f, new FlMat(146, 138, 122, 0.9f));
        far.Box(new Vector3(0f, 0f, zq + 7f), new Vector3(70f, 0.27f, 8f), new FlMat(76, 102, 56, 0.95f));
        string[] houses = { "house_1", "house_3", "house_4", "house_0", "house_2", "house_5" };
        for (int i = 0; i < 12; i++)
        {
            float x = -13f + i * 2.3f;
            FlMeshBuilder h = FlScenery.Proto(houses[i * 5 % houses.Length]);
            if (h != null) far.Append(h, new Vector3(x, 0.25f, zq + 4.4f + (i * 3 % 4) * 0.35f), Quaternion.Euler(0f, 180f + (i * 37 % 13 - 6), 0f), K * 0.72f);
        }
        FlMeshBuilder palm = FlScenery.Proto("palm_a"), cyp = FlScenery.Proto("cypress");
        for (int i = 0; i < 7; i++)
        {
            float x = -11.5f + i * 3.9f;
            if (palm != null) far.Append(palm, new Vector3(x, 0.25f, zq + 0.9f), Quaternion.Euler(0f, i * 77f, 0f), K * 0.95f);
            if (cyp != null) far.Append(cyp, new Vector3(x + 1.7f, 0.25f, zq + 3.4f), Quaternion.Euler(0f, i * 50f, 0f), K * 0.7f);
        }
        for (int i = 0; i < 9; i++)
        {
            far.Sphere(new Vector3(-30f + i * 7.6f, -0.4f, 30f + (i % 2) * 2f), new Vector3(7f, 2.0f + (i * 5 % 3) * 0.5f, 3f), 20, 8, new FlMat(70, 98, 66, 1f));
            far.Sphere(new Vector3(-52f + i * 13f, -0.5f, 52f), new Vector3(12f, 4.2f + (i * 7 % 4) * 0.7f, 4f), 20, 8, new FlMat(84, 108, 122, 1f));
        }
        Color32 haze = new Color32(104, 138, 162, 255);
        for (int i = 0; i < far.V.Count; i++)
        {
            Color32 c = Color32.Lerp(far.C[i], haze, Mathf.Clamp01(0.36f + (far.V[i].z - zq) * 0.012f));
            c.a = far.C[i].a;
            far.C[i] = c;
        }
        f.Append(far, Vector3.zero, Quaternion.identity);
        Sky(g, 80f, new[] { -2f, 3f, 8f, 16f, 90f }, new[] { new Color32(170, 194, 206, 255), new Color32(144, 180, 202, 255), new Color32(98, 150, 192, 255), new Color32(58, 116, 176, 255), new Color32(36, 86, 150, 255) });

        Quaternion yaw = Quaternion.Euler(0f, ViewYaw, 0f);
        floor.Append(f, Vector3.zero, yaw);
        glow.Append(g, Vector3.zero, yaw);

        // iki yanda birer bagli tekne: cerceve olusturur, ortasi bos kalir
        Berth("s_orca", new Vector3(-1.42f, 0f, 4.3f), 14f, yaw, K);
        Berth("s_lemon", new Vector3(1.62f, 0f, 5.0f), -12f, yaw, K);
    }

    private void Berth(string id, Vector3 pos, float yawDeg, Quaternion room, float k)
    {
        FlModel m = FlModel.Load("Sea/Models/" + id, false);
        if (m == null || m.Mesh == null) return;
        Bounds b = m.Mesh.bounds;
        MeshRenderer r = FlEnv.Spawn("Berth", _env, m.Mesh, FlEnv.LitTwoSided, 0, true);
        r.gameObject.layer = Car3DSettings.Layer;
        r.transform.localPosition = room * pos + Vector3.up * (-0.05f - b.min.y * k);
        r.transform.localRotation = room * Quaternion.Euler(0f, yawDeg, 0f);
        r.transform.localScale = Vector3.one * k;
    }
}
