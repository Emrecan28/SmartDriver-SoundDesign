using System.Collections.Generic;
using UnityEngine;

/// <summary>Ucus kariyeri prosedurel modelleri: apron otobusu, yolcu koprusu, cekici, kargo paleti + parasut, hedef drone, isaretler.</summary>
public static class FlPropMeshes
{
    /// <summary>
    /// Apron otobusu (havalimani ici, alcak tabanli genis govde): 13.4 x 3.0 x 3.05 m, iki yanda uc cift kapi,
    /// tavana kadar cam, yuvarlatilmis tavan kenarlari, klima kutusu, tepe lambasi, havalimani mavisi alt serit.
    /// </summary>
    public static Mesh Bus()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat body = new FlMat(238, 240, 242, 0.35f, 0.15f, 0.6f);
        FlMat livery = new FlMat(22, 96, 196, 0.4f, 0.15f, 0.5f);
        FlMat accent = new FlMat(250, 186, 30, 0.45f, 0.1f, 0.4f);
        FlMat glass = new FlMat(26, 40, 54, 0.04f, 0.1f, 1f, FlMat.Glass);
        FlMat doorGlass = new FlMat(34, 52, 68, 0.04f, 0.1f, 1f, FlMat.Glass);
        FlMat frame = new FlMat(34, 36, 40, 0.5f, 0.3f, 0.3f);
        FlMat rubber = new FlMat(18, 18, 20, 0.95f);
        FlMat rim = new FlMat(196, 200, 206, 0.3f, 0.8f, 0.4f);
        FlMat grey = new FlMat(150, 156, 164, 0.5f, 0.4f);
        FlMat lamp = new FlMat(255, 248, 225, 0.3f, 0f, 0f, FlMat.Emissive);
        FlMat red = new FlMat(255, 36, 24, 0.3f, 0f, 0f, FlMat.Emissive);
        FlMat amber = new FlMat(255, 150, 20, 0.3f, 0f, 0f, FlMat.Emissive);
        const float L = 13.4f, W = 3.0f, H = 3.05f, hw = W * 0.5f, hl = L * 0.5f;
        const float belt = 0.98f, roofY = 2.62f;

        // govde: alt panel, mavi etek + sari cizgi, cam bandi (hafif iceride), dikmeler, tavan
        b.Box(new Vector3(0f, 0.2f, 0f), new Vector3(W, belt - 0.2f, L), body);
        b.Box(new Vector3(0f, 0.2f, 0f), new Vector3(W + 0.02f, 0.32f, L + 0.02f), livery);
        b.Box(new Vector3(0f, 0.52f, 0f), new Vector3(W + 0.02f, 0.06f, L + 0.02f), accent);
        b.Box(new Vector3(0f, belt, 0f), new Vector3(W - 0.06f, roofY - belt, L - 0.12f), glass);
        float[] doors = { 3.4f, -0.2f, -3.6f };
        float[] pillars = { 5.6f, 4.35f, 2.45f, 1.55f, 0.75f, -1.15f, -2.05f, -2.65f, -4.55f, -5.4f, -6.2f };
        foreach (float z in pillars) b.Box(new Vector3(0f, belt, z), new Vector3(W, roofY - belt, 0.12f), body);
        b.Box(new Vector3(0f, roofY, 0f), new Vector3(W, 0.2f, L - 0.3f), body);
        b.Box(new Vector3(0f, roofY - 0.02f, 0f), new Vector3(W + 0.01f, 0.08f, L - 0.3f), livery);
        b.Box(new Vector3(0f, roofY + 0.2f, 0f), new Vector3(W - 0.4f, H - roofY - 0.2f, L - 0.3f), body);
        for (int s = -1; s <= 1; s += 2)
            b.Cylinder(new Vector3(s * (hw - 0.2f), roofY + 0.2f, -hl + 0.15f), new Vector3(s * (hw - 0.2f), roofY + 0.2f, hl - 0.15f), 0.2f, 0.2f, 10, body, true, true);
        // klima kutusu + tepe lambasi
        b.Box(new Vector3(0f, H, -1.6f), new Vector3(1.8f, 0.26f, 3.2f), grey);
        b.Box(new Vector3(0f, H + 0.26f, -1.6f), new Vector3(1.5f, 0.03f, 2.6f), new FlMat(110, 116, 124, 0.6f, 0.4f));
        b.Cylinder(new Vector3(0f, H, hl - 1.2f), new Vector3(0f, H + 0.2f, hl - 1.2f), 0.13f, 0.11f, 10, amber, true);

        // kapilar (iki yan): koyu cam, cerceve, orta ayrim cizgisi, kauçuk fitil
        for (int s = -1; s <= 1; s += 2)
            foreach (float z in doors)
            {
                float x = s * (hw + 0.012f);
                b.Box(new Vector3(x, 0.3f, z), new Vector3(0.03f, 2.28f, 1.62f), doorGlass);
                b.Box(new Vector3(x + s * 0.01f, 0.3f, z), new Vector3(0.03f, 2.28f, 0.05f), rubber);
                b.Box(new Vector3(x + s * 0.01f, 0.3f, z - 0.81f), new Vector3(0.03f, 2.28f, 0.07f), frame);
                b.Box(new Vector3(x + s * 0.01f, 0.3f, z + 0.81f), new Vector3(0.03f, 2.28f, 0.07f), frame);
                b.Box(new Vector3(x + s * 0.01f, 2.52f, z), new Vector3(0.03f, 0.08f, 1.7f), frame);
                b.Box(new Vector3(x + s * 0.01f, 1.05f, z), new Vector3(0.03f, 0.05f, 1.6f), frame);      // kol demiri
                b.Box(new Vector3(s * (hw + 0.005f), 2.66f, z), new Vector3(0.02f, 0.1f, 0.6f), amber);  // kapi lambasi
            }

        // on: buyuk on cam, A dikmeleri, silecekler, hat tabelasi, farlar, tampon
        b.Box(new Vector3(0f, belt - 0.2f, hl - 0.04f), new Vector3(W - 0.24f, roofY - belt + 0.38f, 0.1f), glass);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Box(new Vector3(s * (hw - 0.08f), belt - 0.2f, hl - 0.03f), new Vector3(0.16f, roofY - belt + 0.4f, 0.12f), frame);
            b.Box(new Vector3(s * 0.55f, belt - 0.12f, hl + 0.03f), new Vector3(0.04f, 0.04f, 0.04f), rubber);
            b.Cylinder(new Vector3(s * 0.55f, belt - 0.1f, hl + 0.04f), new Vector3(s * 0.15f, belt + 0.55f, hl + 0.04f), 0.012f, 0.012f, 4, rubber, false);
            b.Box(new Vector3(s * 1.05f, 0.62f, hl + 0.01f), new Vector3(0.5f, 0.17f, 0.04f), lamp);
            b.Box(new Vector3(s * 1.36f, 0.62f, hl + 0.01f), new Vector3(0.14f, 0.17f, 0.04f), amber);
            b.Box(new Vector3(s * 1.1f, 0.72f, -hl - 0.01f), new Vector3(0.4f, 0.28f, 0.04f), red);
            b.Box(new Vector3(s * 1.38f, 0.72f, -hl - 0.01f), new Vector3(0.12f, 0.28f, 0.04f), amber);
            // aynalar
            b.Box(new Vector3(s * (hw + 0.18f), 2.05f, hl - 0.25f), new Vector3(0.36f, 0.05f, 0.05f), frame);
            b.Box(new Vector3(s * (hw + 0.38f), 1.72f, hl - 0.25f), new Vector3(0.08f, 0.42f, 0.24f), frame);
            // yan isaret lambalari
            for (int k = -1; k <= 1; k++) b.Box(new Vector3(s * (hw + 0.012f), 0.42f, k * 4.8f), new Vector3(0.02f, 0.06f, 0.14f), amber);
        }
        b.Box(new Vector3(0f, roofY + 0.04f, hl - 0.01f), new Vector3(1.7f, 0.26f, 0.05f), new FlMat(255, 170, 40, 0.3f, 0f, 0f, FlMat.Emissive));
        b.Box(new Vector3(0f, roofY + 0.0f, hl - 0.03f), new Vector3(1.85f, 0.34f, 0.04f), rubber);
        b.Box(new Vector3(0f, 0.08f, hl - 0.06f), new Vector3(W + 0.04f, 0.3f, 0.26f), rubber);
        b.Box(new Vector3(0f, 0.08f, -hl + 0.06f), new Vector3(W + 0.04f, 0.3f, 0.26f), rubber);
        b.Box(new Vector3(0f, belt + 0.1f, -hl - 0.03f), new Vector3(W - 0.5f, 1.3f, 0.08f), glass);

        // tekerlekler: koyu davlumbaz + lastik + jant
        for (int i = 0; i < 4; i++)
        {
            int s = i % 2 == 0 ? -1 : 1;
            float z = i < 2 ? hl - 1.55f : -hl + 1.55f;
            b.Box(new Vector3(s * (hw + 0.006f), 0.2f, z), new Vector3(0.02f, 0.66f, 1.25f), rubber);
            b.Cylinder(new Vector3(s * (hw - 0.3f), 0.46f, z), new Vector3(s * (hw + 0.03f), 0.46f, z), 0.46f, 0.46f, 18, rubber, true, true);
            b.Disc(new Vector3(s * (hw + 0.035f), 0.46f, z), new Vector3(s, 0f, 0f), 0.27f, 14, rim);
            b.Disc(new Vector3(s * (hw + 0.04f), 0.46f, z), new Vector3(s, 0f, 0f), 0.09f, 8, grey);
        }
        b.Box(new Vector3(0f, 0.12f, 0f), new Vector3(W - 0.6f, 0.1f, L - 4.6f), rubber);     // sasi golgesi
        return b.ToMesh("Bus");
    }

    // ---------------------------------------------------------------- yolcu koprusu (koruk)
    private static void Beam(FlMeshBuilder b, Vector3 p0, Vector3 p1, float w, float h, FlMat side, FlMat top, FlMat bottom, bool ends = true)
    {
        Vector3 d = p1 - p0;
        Vector3 flat = new Vector3(d.x, 0f, d.z);
        if (flat.sqrMagnitude < 1e-6f) flat = Vector3.forward;
        Vector3 r = Vector3.Cross(Vector3.up, flat.normalized) * (w * 0.5f);
        Vector3 up = Vector3.up * h;
        Vector3 bl0 = p0 - r, br0 = p0 + r, bl1 = p1 - r, br1 = p1 + r;
        Vector3 tl0 = bl0 + up, tr0 = br0 + up, tl1 = bl1 + up, tr1 = br1 + up;
        b.QuadFacing(bl0, bl1, tl1, tl0, -r, side);
        b.QuadFacing(br0, tr0, tr1, br1, r, side);
        b.QuadFacing(tl0, tl1, tr1, tr0, Vector3.up, top);
        b.QuadFacing(bl0, br0, br1, bl1, Vector3.down, bottom);
        if (!ends) return;
        b.QuadFacing(bl0, tl0, tr0, br0, -d, side);
        b.QuadFacing(bl1, br1, tr1, tl1, d, side);
    }

    /// <summary>Egik seritli yan panel (iki ucta farkli yukseklik): from-to taban cizgisi, y0..y1 araligi.</summary>
    private static void SidePanel(FlMeshBuilder b, Vector3 from, Vector3 to, Vector3 outward, float y0, float y1, FlMat m)
    {
        b.QuadFacing(from + Vector3.up * y0, to + Vector3.up * y0, to + Vector3.up * y1, from + Vector3.up * y1, outward, m);
    }

    /// <summary>
    /// Yolcu koprusu (koruk): yerden kapali camli merdiven kulesi -> doner rotunda -> iki kademeli teleskopik tunel ->
    /// tekerlekli tahrik ayagi -> kabin + ucak govdesine dayanan koruk (akordeon kauçuk). Dunya koordinatlarinda kurulur.
    /// g: merdiven tabani (yerde), rot: rotunda merkezi (zemin kotu = tunel tabani), cabBack/cabFront: kabin tabani.
    /// solids: otobusun carpabilecegi kutular.
    /// </summary>
    public static Mesh JetBridge(Vector3 g, Vector3 rot, Vector3 cabBack, Vector3 cabFront, float elev, List<Bounds> solids)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat metal = new FlMat(206, 210, 214, 0.45f, 0.55f, 0.3f);
        FlMat rib = new FlMat(176, 181, 188, 0.5f, 0.55f, 0.2f);
        FlMat roof = new FlMat(170, 174, 180, 0.6f, 0.5f);
        FlMat under = new FlMat(70, 74, 80, 0.8f, 0.3f);
        FlMat glass = new FlMat(30, 48, 64, 0.04f, 0.1f, 1f, FlMat.Glass);
        FlMat dark = new FlMat(28, 30, 34, 0.85f);
        FlMat yel = new FlMat(246, 196, 30, 0.5f, 0.1f);
        FlMat blue = new FlMat(22, 96, 196, 0.4f, 0.15f, 0.5f);
        FlMat step = new FlMat(120, 124, 130, 0.7f, 0.5f);
        FlMat amber = new FlMat(255, 150, 20, 0.3f, 0f, 0f, FlMat.Emissive);

        // ---- merdiven kulesi (kapali, camli): g (yerde) -> top (rotunda kenari)
        const float rr = 2.2f;                 // rotunda yaricapi
        Vector3 top = new Vector3(rot.x - rr, rot.y, rot.z);
        Vector3 sAxis = new Vector3(top.x - g.x, 0f, top.z - g.z).normalized;
        Vector3 sSide = Vector3.Cross(Vector3.up, sAxis);
        float sw = 1.15f;
        int n = Mathf.Max(8, Mathf.RoundToInt((top.y - g.y) / 0.18f));
        float run = new Vector3(top.x - g.x, 0f, top.z - g.z).magnitude;
        for (int i = 0; i < n; i++)
        {
            float t = (i + 0.5f) / n;
            Vector3 p = Vector3.Lerp(g, top, t);
            p.y = g.y + (top.y - g.y) * (i + 1f) / n - 0.06f;
            b.Box(p, new Vector3(2.0f, 0.06f, run / n + 0.04f), step, Mathf.Atan2(sAxis.x, sAxis.z) * Mathf.Rad2Deg);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 o = sSide * (s * sw);
            Vector3 a = g + o, c = top + o;
            Vector3 outw = sSide * s;
            SidePanel(b, a, c, outw, -0.25f, 0.95f, metal);
            SidePanel(b, a, c, outw, 0.95f, 2.3f, glass);
            SidePanel(b, a, c, outw, 2.3f, 2.62f, metal);
            SidePanel(b, a - outw * 0.02f, c - outw * 0.02f, -outw, -0.25f, 2.62f, under);           // ic yuz
            for (int k = 0; k <= 6; k++)
            {
                Vector3 pp = Vector3.Lerp(a, c, k / 6f) + outw * 0.03f;
                b.Box(pp + Vector3.down * 0.25f, new Vector3(0.1f, 2.87f, 0.1f), rib, Mathf.Atan2(sAxis.x, sAxis.z) * Mathf.Rad2Deg);
            }
        }
        b.QuadFacing(g + sSide * sw + Vector3.up * 2.62f, top + sSide * sw + Vector3.up * 2.62f, top - sSide * sw + Vector3.up * 2.62f, g - sSide * sw + Vector3.up * 2.62f, Vector3.up, roof);
        // giris sacagi + mavi tabela
        b.Box(g + Vector3.up * 2.5f - sAxis * 0.6f, new Vector3(2.8f, 0.14f, 1.4f), roof, Mathf.Atan2(sAxis.x, sAxis.z) * Mathf.Rad2Deg);
        b.Box(g + Vector3.up * 2.1f - sAxis * 0.03f + sSide * 0f, new Vector3(1.5f, 0.32f, 0.04f), blue, Mathf.Atan2(sAxis.x, sAxis.z) * Mathf.Rad2Deg);
        solids.Add(new Bounds(new Vector3((g.x + top.x) * 0.5f, (g.y + top.y) * 0.5f + 1.3f, (g.z + top.z) * 0.5f), new Vector3(Mathf.Abs(top.x - g.x) + 0.4f, top.y - g.y + 2.8f, 2.6f)));

        // ---- rotunda: orta kolon + silindir govde + cam band + sapka
        Vector3 rg = new Vector3(rot.x, elev, rot.z);
        b.Cylinder(rg, new Vector3(rot.x, rot.y - 0.4f, rot.z), 0.55f, 0.5f, 14, rib, false);
        b.Cylinder(new Vector3(rot.x, elev, rot.z), new Vector3(rot.x, elev + 0.25f, rot.z), 1.1f, 1.0f, 14, under, true);
        b.Cylinder(new Vector3(rot.x, rot.y - 0.45f, rot.z), new Vector3(rot.x, rot.y + 2.75f, rot.z), rr, rr, 22, metal, false, true);
        b.Cylinder(new Vector3(rot.x, rot.y + 0.95f, rot.z), new Vector3(rot.x, rot.y + 2.2f, rot.z), rr + 0.02f, rr + 0.02f, 22, glass, false);
        b.Cylinder(new Vector3(rot.x, rot.y + 2.75f, rot.z), new Vector3(rot.x, rot.y + 2.95f, rot.z), rr + 0.15f, rr - 0.2f, 22, roof, true);
        solids.Add(new Bounds(new Vector3(rot.x, (elev + rot.y) * 0.5f, rot.z), new Vector3(1.4f, rot.y - elev, 1.4f)));

        // ---- teleskopik tunel (iki kademe), kaburgalar, cam seritler
        Vector3 tAxis = new Vector3(cabBack.x - rot.x, 0f, cabBack.z - rot.z).normalized;
        Vector3 tSide = Vector3.Cross(Vector3.up, tAxis);
        Vector3 s0 = rot + tAxis * (rr - 0.3f);
        Vector3 mid = Vector3.Lerp(s0, cabBack, 0.55f);
        Section(b, s0, mid + tAxis * 0.3f, 2.8f, 2.9f, tSide, metal, rib, roof, under, glass);
        Section(b, mid - tAxis * 0.2f + Vector3.up * 0.1f, cabBack - tAxis * 0.1f + Vector3.up * 0.1f, 2.56f, 2.7f, tSide, metal, rib, roof, under, glass);
        // havayolu paneli (rotunda tarafi)
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 o = tSide * (s * 1.42f);
            Vector3 a = s0 + tAxis * 0.6f + o, c = s0 + tAxis * 3.4f + o;
            float ya = 1.75f, yc = 1.75f;
            b.QuadFacing(a + Vector3.up * ya, c + Vector3.up * yc, c + Vector3.up * (yc + 0.45f), a + Vector3.up * (ya + 0.45f), tSide * s, blue);
        }

        // ---- tahrik ayagi: iki dikme, kiris, hidrolik, tekerlek bojisi
        Vector3 dp = cabBack - tAxis * 3.4f;
        float dy = Mathf.Lerp(rot.y, cabBack.y, 1f - 3.4f / Mathf.Max(4f, Vector3.Distance(rot, cabBack)));
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 lp = new Vector3(dp.x, elev, dp.z) + tSide * (s * 1.05f);
            b.Box(lp + Vector3.up * 0.65f, new Vector3(0.32f, dy - elev - 0.85f, 0.32f), metal);
            b.Cylinder(lp + Vector3.up * 0.6f, lp + Vector3.up * (dy - elev - 0.6f), 0.07f, 0.07f, 8, new FlMat(220, 224, 230, 0.2f, 0.9f, 0.5f), false);
            b.Box(lp + Vector3.up * 0.55f, new Vector3(0.36f, 0.12f, 0.36f), yel);
            b.Box(lp + Vector3.up * 0.79f, new Vector3(0.36f, 0.12f, 0.36f), dark);
            solids.Add(new Bounds(lp + Vector3.up * 1.5f, new Vector3(0.9f, 3f, 0.9f)));
        }
        b.Box(new Vector3(dp.x, dy - 0.75f, dp.z), new Vector3(2.6f, 0.3f, 0.5f), under, Mathf.Atan2(tAxis.x, tAxis.z) * Mathf.Rad2Deg);
        Vector3 bog = new Vector3(dp.x, elev, dp.z);
        b.Box(bog + Vector3.up * 0.3f, new Vector3(3f, 0.32f, 1.1f), yel, Mathf.Atan2(tAxis.x, tAxis.z) * Mathf.Rad2Deg);
        for (int s = -1; s <= 1; s += 2)
            b.Cylinder(bog + tSide * (s * 0.8f) - tAxis * 0.14f + Vector3.up * 0.42f, bog + tSide * (s * 0.8f) + tAxis * 0.14f + Vector3.up * 0.42f, 0.42f, 0.42f, 14, dark, true, true);
        solids.Add(new Bounds(bog + Vector3.up * 0.5f, new Vector3(3.2f, 1f, 3.2f)));

        // ---- kabin + koruk (akordeon) + sari-siyah tampon
        Vector3 cAxis = new Vector3(cabFront.x - cabBack.x, 0f, cabFront.z - cabBack.z).normalized;
        Vector3 cSide = Vector3.Cross(Vector3.up, cAxis);
        Vector3 cb = cabBack + Vector3.down * 0.35f, cf = cabFront - cAxis * 0.7f + Vector3.down * 0.35f;
        Beam(b, cb, cf, 3.2f, 3.05f, metal, roof, under);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 o = cSide * (s * 1.61f);
            b.QuadFacing(cb + o + cAxis * 0.25f + Vector3.up * 1.25f, cf + o - cAxis * 0.15f + Vector3.up * 1.25f, cf + o - cAxis * 0.15f + Vector3.up * 2.55f, cb + o + cAxis * 0.25f + Vector3.up * 2.55f, cSide * s, glass);
        }
        for (int k = 0; k < 5; k++)
        {
            Vector3 p0 = cf + cAxis * (k * 0.14f), p1 = p0 + cAxis * 0.12f;
            float grow = 0.06f * k;
            Beam(b, p0 + Vector3.down * grow * 0.5f, p1 + Vector3.down * grow * 0.5f, 3.3f + grow, 3.15f + grow, k % 2 == 0 ? dark : under, k % 2 == 0 ? dark : under, dark);
        }
        b.Box(cf + cAxis * 0.62f + Vector3.up * 0.25f, new Vector3(2.6f, 0.12f, 0.12f), yel, Mathf.Atan2(cAxis.x, cAxis.z) * Mathf.Rad2Deg);
        b.Cylinder(cb + Vector3.up * 3.05f + cAxis * 0.6f, cb + Vector3.up * 3.3f + cAxis * 0.6f, 0.12f, 0.1f, 10, amber, true);
        return b.ToMesh("JetBridge");
    }

    private static void Section(FlMeshBuilder b, Vector3 p0, Vector3 p1, float w, float h, Vector3 side, FlMat metal, FlMat rib, FlMat roof, FlMat under, FlMat glass)
    {
        Beam(b, p0 + Vector3.down * 0.35f, p1 + Vector3.down * 0.35f, w, h, metal, roof, under);
        float len = Vector3.Distance(new Vector3(p0.x, 0f, p0.z), new Vector3(p1.x, 0f, p1.z));
        Vector3 ax = (p1 - p0);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 o = side * (s * (w * 0.5f + 0.012f));
            // cam serit
            Vector3 a = p0 + ax.normalized * 0.4f + o, c = p1 - ax.normalized * 0.4f + o;
            b.QuadFacing(a + Vector3.up * 0.7f, c + Vector3.up * 0.7f, c + Vector3.up * 1.55f, a + Vector3.up * 1.55f, side * s, glass);
            // dikey kaburgalar
            int ribs = Mathf.Max(2, Mathf.RoundToInt(len / 1.15f));
            for (int k = 0; k <= ribs; k++)
            {
                Vector3 q = Vector3.Lerp(p0, p1, k / (float)ribs) + side * (s * (w * 0.5f + 0.02f));
                Vector3 along = ax.normalized * 0.05f;
                b.QuadFacing(q - along + Vector3.down * 0.35f, q + along + Vector3.down * 0.35f, q + along + Vector3.up * (h - 0.35f), q - along + Vector3.up * (h - 0.35f), side * s, rib);
            }
        }
    }

    /// <summary>Itme cekicisi + cekme kolu (+z ileri).</summary>
    public static Mesh Tug()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat yel = new FlMat(244, 196, 40, 0.5f);
        FlMat dark = new FlMat(30, 32, 36, 0.8f);
        b.Box(new Vector3(0f, 0.3f, 0f), new Vector3(2.6f, 0.9f, 5.2f), yel, 0f, new FlMat(60, 62, 66, 0.7f));
        b.Box(new Vector3(0f, 1.2f, -1.4f), new Vector3(1.6f, 0.9f, 1.6f), new FlMat(40, 70, 90, 0.05f, 0.1f, 1f, FlMat.Glass));
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 == 0 ? -1.3f : 1.3f), z = i < 2 ? 1.6f : -1.6f;
            b.Cylinder(new Vector3(x - 0.2f, 0.45f, z), new Vector3(x + 0.2f, 0.45f, z), 0.45f, 0.45f, 12, dark, true, true);
        }
        b.Box(new Vector3(0f, 0.55f, 4.2f), new Vector3(0.2f, 0.2f, 3.4f), dark);         // cekme kolu
        b.Box(new Vector3(0f, 1.3f, -0.2f), new Vector3(0.3f, 0.2f, 0.3f), new FlMat(255, 150, 20, 0.3f, 0f, 0f, FlMat.Emissive));
        return b.ToMesh("Tug");
    }

    public static Mesh Pallet()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        b.Box(new Vector3(0f, 0f, 0f), new Vector3(2.4f, 0.25f, 3f), new FlMat(150, 120, 80, 0.8f));
        b.Box(new Vector3(0f, 0.25f, 0f), new Vector3(2.2f, 1.6f, 2.8f), new FlMat(110, 120, 80, 0.85f));          // kargo + ag
        for (int k = -1; k <= 1; k++)
        {
            b.Box(new Vector3(0f, 0.24f, k * 1f), new Vector3(2.3f, 1.65f, 0.08f), new FlMat(40, 40, 36, 0.8f));
            b.Box(new Vector3(k * 0.8f, 0.24f, 0f), new Vector3(0.08f, 1.65f, 2.9f), new FlMat(40, 40, 36, 0.8f));
        }
        return b.ToMesh("Pallet");
    }

    public static Mesh Chute()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat a = new FlMat(240, 120, 40, 0.8f), c = new FlMat(240, 236, 226, 0.8f);
        for (int i = 0; i < 8; i++)
        {
            float a0 = i / 8f * Mathf.PI * 2f, a1 = (i + 1) / 8f * Mathf.PI * 2f;
            Vector3 p0 = new Vector3(Mathf.Cos(a0) * 5f, 8f, Mathf.Sin(a0) * 5f), p1 = new Vector3(Mathf.Cos(a1) * 5f, 8f, Mathf.Sin(a1) * 5f);
            Vector3 top = new Vector3(0f, 10.5f, 0f);
            b.QuadFacing(p0, top, top, p1, (p0 + p1) * 0.5f + Vector3.up, i % 2 == 0 ? a : c);
            b.QuadFacing(p0, top, top, p1, -((p0 + p1) * 0.5f + Vector3.up), i % 2 == 0 ? a : c);
            b.Cylinder(new Vector3(0f, 1.8f, 0f), p0, 0.02f, 0.02f, 3, new FlMat(220, 220, 220, 0.8f), false);
        }
        return b.ToMesh("Chute");
    }

    /// <summary>Hedef drone (turuncu-beyaz, ~6 m, +z ileri).</summary>
    public static Mesh Drone()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat o = new FlMat(250, 110, 30, 0.45f, 0.1f, 0.6f);
        FlMat w = new FlMat(240, 240, 236, 0.45f, 0.1f, 0.6f);
        FlMat d = new FlMat(30, 32, 36, 0.6f);
        b.Cylinder(new Vector3(0f, 0f, -3f), new Vector3(0f, 0f, 2.2f), 0.45f, 0.42f, 12, w, false, true);
        b.Cylinder(new Vector3(0f, 0f, 2.2f), new Vector3(0f, 0f, 3.4f), 0.42f, 0.05f, 12, o, true);
        for (int s = -1; s <= 1; s += 2)
        {
            b.QuadFacing(new Vector3(0f, 0f, 0.8f), new Vector3(s * 3.2f, 0f, -1.4f), new Vector3(s * 3.2f, 0f, -2.2f), new Vector3(0f, 0f, -2.4f), Vector3.up, s < 0 ? o : w);
            b.QuadFacing(new Vector3(0f, -0.02f, 0.8f), new Vector3(s * 3.2f, -0.02f, -1.4f), new Vector3(s * 3.2f, -0.02f, -2.2f), new Vector3(0f, -0.02f, -2.4f), Vector3.down, d);
        }
        b.QuadFacing(new Vector3(0f, 0f, -1.8f), new Vector3(0f, 1.4f, -2.8f), new Vector3(0f, 1.4f, -3.2f), new Vector3(0f, 0f, -3f), Vector3.right, o);
        b.QuadFacing(new Vector3(0f, 0f, -1.8f), new Vector3(0f, 1.4f, -2.8f), new Vector3(0f, 1.4f, -3.2f), new Vector3(0f, 0f, -3f), Vector3.left, o);
        b.Sphere(new Vector3(0f, 0f, -3.1f), new Vector3(0.3f, 0.3f, 0.3f), 8, 4, new FlMat(255, 200, 120, 0.3f, 0f, 0f, FlMat.Emissive));
        return b.ToMesh("Drone");
    }

    /// <summary>Yerde / suda hedef halkasi (atlama bolgesi) - yaricap 1, olceklenir.</summary>
    public static Mesh TargetRings()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat glow = new FlMat(255, 255, 255, 0.3f, 0f, 0f, FlMat.Emissive);
        foreach (float r in new[] { 1f, 0.66f, 0.33f })
            b.Torus(Vector3.zero, Quaternion.Euler(90f, 0f, 0f), r, 0.02f, 48, 4, glow);
        b.Flat(new Vector3(0f, 0f, 0f), 0.06f, 2.1f, 0f, glow);
        b.Flat(new Vector3(0f, 0f, 0f), 2.1f, 0.06f, 0f, glow);
        return b.ToMesh("Target");
    }

    /// <summary>Taksi isareti: yerde parlayan ok (+z ileri), 6 m.</summary>
    public static Mesh Chevron()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat glow = new FlMat(255, 255, 255, 0.3f, 0f, 0f, FlMat.Emissive);
        for (int k = -1; k <= 1; k++)
        {
            float z = k * 2.6f;
            b.Flat(new Vector3(-1.05f, 0.05f, z), 0.7f, 3f, 40f, glow);
            b.Flat(new Vector3(1.05f, 0.05f, z), 0.7f, 3f, -40f, glow);
        }
        return b.ToMesh("Chevron");
    }
}

/// <summary>
/// Apron yolcu otobusu: yerde kinematik arac (gaz / geri / direksiyon / fren), havalimani binalarina ve ucaga carpar.
/// Ses: arabalarin motor sentezi (dizel minibus karakteri).
/// </summary>
public sealed class FlBus : MonoBehaviour
{
    public const float MaxKmh = 40f;
    public float Speed;               // m/s (+ ileri)
    public float Steer;               // -1..1
    public float Drive;               // -1..1 (gaz / geri)
    public bool Brake;
    public bool Frozen;
    public int Bumps { get; private set; }
    public System.Action<float, string> OnBump;
    public FlAircraft Avoid;          // carpilmamasi gereken ucak
    public List<Bounds> ExtraSolids;  // gorev yapilari (yolcu koprusu ayaklari, merdiven kulesi)

    private FlHum _synth;
    private float _yaw, _lastBump = -9f;
    private const float Wheelbase = 7f, HalfLen = 6.7f, HalfW = 1.5f;

    public static FlBus Create(Transform parent, Vector3 pos, float yaw)
    {
        Mesh m = FlPropMeshes.Bus();
        MeshRenderer r = FlEnv.Spawn("Bus", parent, m, FlEnv.Lit, 3, true);
        FlBus bus = r.gameObject.AddComponent<FlBus>();
        bus._yaw = yaw;
        r.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        bus._synth = FlHum.Create(r.transform, 38f, 0.22f);
        return bus;
    }

    public float Kmh => Speed * 3.6f;
    public float Yaw => _yaw;
    public Vector3 DoorPoint => transform.TransformPoint(new Vector3(HalfW + 0.6f, 0f, 3.4f));

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (_synth != null) _synth.Set(Mathf.Clamp01(Mathf.Abs(Speed) / (MaxKmh / 3.6f)) * 0.7f + Mathf.Abs(Drive) * 0.3f, Frozen ? 0.4f : 1f);
        if (Frozen) { Speed = Mathf.MoveTowards(Speed, 0f, dt * 6f); return; }
        float vmax = MaxKmh / 3.6f;
        float acc = 0f;
        if (Brake) acc = -Mathf.Sign(Speed) * Mathf.Min(6f, Mathf.Abs(Speed) / dt);
        else if (Drive > 0.05f) acc = Speed < -0.2f ? 5f : Drive * 2.2f * (1f - Mathf.Clamp01(Speed / vmax));
        else if (Drive < -0.05f) acc = Speed > 0.2f ? -5f : Drive * 1.4f * (1f - Mathf.Clamp01(-Speed / 2.5f));
        else acc = -Mathf.Sign(Speed) * Mathf.Min(0.8f, Mathf.Abs(Speed) / dt);
        Speed += acc * dt;
        float steerDeg = Steer * Mathf.Lerp(34f, 12f, Mathf.Clamp01(Mathf.Abs(Speed) / vmax));
        _yaw += Speed * Mathf.Tan(steerDeg * Mathf.Deg2Rad) / Wheelbase * Mathf.Rad2Deg * dt;
        Quaternion rot = Quaternion.Euler(0f, _yaw, 0f);
        Vector3 pos = transform.position + rot * Vector3.forward * Speed * dt;
        pos.y = FlAirport.Elev;
        if (Blocked(pos, rot, out string what))
        {
            float hit = Mathf.Abs(Speed);
            Speed = -Speed * 0.25f;
            if (hit > 0.6f && Time.time - _lastBump > 0.8f)
            {
                _lastBump = Time.time;
                Bumps++;
                OnBump?.Invoke(hit, what);
            }
            return;
        }
        transform.SetPositionAndRotation(pos, rot);
    }

    /// <summary>Otobus kosesi bina / ucak govdesi / motor icine giriyor mu.</summary>
    private bool Blocked(Vector3 pos, Quaternion rot, out string what)
    {
        what = "";
        Vector3[] corners =
        {
            pos + rot * new Vector3(-HalfW, 1f, HalfLen), pos + rot * new Vector3(HalfW, 1f, HalfLen),
            pos + rot * new Vector3(-HalfW, 1f, -HalfLen), pos + rot * new Vector3(HalfW, 1f, -HalfLen),
            pos + rot * new Vector3(0f, 1f, HalfLen), pos + rot * new Vector3(0f, 1f, -HalfLen)
        };
        FlWorld w = FlWorld.Instance;
        if (w != null && w.Airport != null)
        {
            foreach (Bounds b in w.Airport.Solids)
                foreach (Vector3 c in corners)
                    if (b.Contains(c)) { what = "BUILDING"; return true; }
        }
        if (ExtraSolids != null)
        {
            foreach (Bounds b in ExtraSolids)
                foreach (Vector3 c in corners)
                    if (b.Contains(c)) { what = "BRIDGE"; return true; }
        }
        if (Avoid != null)
        {
            Transform t = Avoid.transform;
            Vector3 nose = t.TransformPoint(new Vector3(0f, 0f, 17f)), tail = t.TransformPoint(new Vector3(0f, 0f, -17f));
            Vector3 eL = t.TransformPoint(new Vector3(-6.8f, 0f, 4.5f)), eR = t.TransformPoint(new Vector3(6.8f, 0f, 4.5f));
            foreach (Vector3 c in corners)
            {
                Vector3 c2 = new Vector3(c.x, 0f, c.z);
                if (SegDist(c2, Flat(nose), Flat(tail)) < 2.3f) { what = "AIRCRAFT"; return true; }
                if ((c2 - Flat(eL)).magnitude < 1.9f || (c2 - Flat(eR)).magnitude < 1.9f) { what = "ENGINE"; return true; }
            }
        }
        return false;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private static float SegDist(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
        return (p - (a + ab * t)).magnitude;
    }
}

/// <summary>Parasutle inen kargo paleti: serbest dusus, parasut acilir, yere / suya iner.</summary>
public sealed class FlPallet : MonoBehaviour
{
    public Vector3 Vel;
    public bool Landed { get; private set; }
    public System.Action<Vector3> OnLand;
    private Transform _chute;
    private float _t;

    public static FlPallet Drop(Transform parent, Vector3 pos, Vector3 vel, Mesh pallet, Mesh chute)
    {
        MeshRenderer r = FlEnv.Spawn("Pallet", parent, pallet, FlEnv.Lit, 3, true);
        r.transform.position = pos;
        FlPallet p = r.gameObject.AddComponent<FlPallet>();
        p.Vel = vel;
        MeshRenderer c = FlEnv.Spawn("Chute", r.transform, chute, FlEnv.LitTwoSided, 3, false);
        p._chute = c.transform;
        p._chute.localScale = Vector3.one * 0.05f;
        return p;
    }

    /// <summary>Yaklasik dusus ani tahmini (CCIP): yer noktasi.</summary>
    public static Vector3 Predict(Vector3 pos, Vector3 vel, float groundY)
    {
        float h = Mathf.Max(0f, pos.y - groundY);
        float t = 1.2f + Mathf.Max(0f, h - 8f) / 7.5f;
        const float tau = 2.4f;
        Vector3 hv = new Vector3(vel.x, 0f, vel.z);
        Vector3 travel = hv * tau * (1f - Mathf.Exp(-t / tau));
        return new Vector3(pos.x + travel.x, groundY, pos.z + travel.z);
    }

    private void Update()
    {
        if (Landed) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        _t += dt;
        bool open = _t > 1.1f;
        Vector3 hv = new Vector3(Vel.x, 0f, Vel.z) * Mathf.Exp(-dt / 2.4f);
        float vy = open ? Mathf.Lerp(Vel.y, -7.5f, 1f - Mathf.Exp(-dt / 0.6f)) : Vel.y - 9.81f * dt;
        Vel = new Vector3(hv.x, vy, hv.z);
        transform.position += Vel * dt;
        if (_chute != null) _chute.localScale = Vector3.one * Mathf.MoveTowards(_chute.localScale.x, open ? 1f : 0.05f, dt * 1.6f);
        Vector3 fl = new Vector3(Vel.x, 0f, Vel.z);
        if (fl.sqrMagnitude > 0.5f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(fl), dt * 2f);
        FlWorld w = FlWorld.Instance;
        float g = w != null ? w.GroundHeight(transform.position.x, transform.position.z) : 0f;
        if (transform.position.y <= g)
        {
            transform.position = new Vector3(transform.position.x, g, transform.position.z);
            Landed = true;
            if (_chute != null) _chute.gameObject.SetActive(false);
            OnLand?.Invoke(transform.position);
        }
    }
}

/// <summary>
/// Savas ucagi efektleri (serbest ucus dahil her savas ucagi ucusunda):
/// art yakici = toplamali alev puskurmesi + mavi cekirdek + sok elmaslari + kizgin nozul; askeri gucte hafif egzoz izi;
/// yuksek G'de kanat ucu yogusma izleri; ses hizina yaklasirken govdeyi saran buhar konisi;
/// Mach 1'de ses patlamasi: parlama, genisleyen sok halkasi, disari savrulan yogusma bulutu, cift "bum" + gok gurultusu.
/// </summary>
public sealed class FlSonic : MonoBehaviour
{
    private FlAircraft _p;
    private FlCamera _cam;
    private FlHud _hud;
    private FlParticles _flame, _vapor, _air;
    private Transform _ring, _glowA, _glowB;
    private Mesh _ringMesh, _glowMesh;
    private bool _super, _havePrev;
    private float _ringT = -1f, _emitFlame, _emitVapor;
    private Vector3 _tail = new Vector3(0f, 0f, -9f);
    private float _nozzleX = 0.55f, _bodyR = 1.15f, _len = 15f, _halfSpan = 5.5f;
    private Vector3 _prevTipL, _prevTipR, _prevExA, _prevExB;
    public int Booms { get; private set; }
    public float MaxMach { get; private set; }
    public System.Action OnBoom;

    private static AudioClip _boomClip;
    private static readonly Color VaporA = new Color(0.97f, 0.98f, 1f, 0.55f), VaporB = new Color(0.92f, 0.94f, 0.98f, 0f);

    public static FlSonic Attach(FlAircraft plane, FlCamera cam, FlHud hud)
    {
        FlSonic s = plane.gameObject.AddComponent<FlSonic>();
        s._p = plane; s._cam = cam; s._hud = hud;
        s.Build();
        return s;
    }

    private void Build()
    {
        // kuyruk / govde / kanat olculeri: model sinirlarindan
        if (_p.Visual != null)
        {
            MeshFilter mf = _p.Visual.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                float s = _p.Visual.localScale.x;
                _tail = _p.Visual.localPosition + new Vector3(b.center.x * s, b.center.y * s, b.min.z * s + 0.6f);
                _len = Mathf.Max(8f, b.size.z * s);
                _halfSpan = Mathf.Clamp(b.extents.x * s * 0.94f, 3f, 9f);
            }
        }
        Transform root = transform.parent != null ? transform.parent : transform;
        _flame = FlParticles.Create(root, "AfterburnerFx", 260, true, transform);
        _vapor = FlParticles.Create(root, "VaporConeFx", 360, false, transform);
        _air = FlParticles.Create(root, "JetTrailFx", 900, false);

        FlMeshBuilder gb = new FlMeshBuilder();
        gb.Disc(Vector3.zero, Vector3.back, 0.42f, 18, new FlMat(255, 120, 50, 0.3f, 0f, 0f, FlMat.Emissive));
        gb.Disc(new Vector3(0f, 0f, -0.02f), Vector3.back, 0.24f, 14, new FlMat(255, 214, 160, 0.3f, 0f, 0f, FlMat.Emissive));
        _glowMesh = gb.ToMesh("NozzleGlow");
        _glowA = FlEnv.Spawn("NozzleA", transform, _glowMesh, FlEnv.Lit, 4, false).transform;
        _glowB = FlEnv.Spawn("NozzleB", transform, _glowMesh, FlEnv.Lit, 4, false).transform;
        _glowA.localPosition = _tail + new Vector3(-_nozzleX, 0f, 0.1f);
        _glowB.localPosition = _tail + new Vector3(_nozzleX, 0f, 0.1f);

        FlMeshBuilder rb = new FlMeshBuilder();
        rb.Torus(Vector3.zero, Quaternion.identity, 1f, 0.025f, 56, 6, new FlMat(255, 255, 255, 0.3f, 0f, 0f, FlMat.Emissive));
        _ringMesh = rb.ToMesh("Shock");
        _ring = FlEnv.Spawn("Shock", root, _ringMesh, FlEnv.Lit, 4, false).transform;
        _ring.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_glowMesh != null) Destroy(_glowMesh);
        if (_ringMesh != null) Destroy(_ringMesh);
        if (_ring != null) Destroy(_ring.gameObject);
        if (_flame != null) Destroy(_flame.gameObject);
        if (_vapor != null) Destroy(_vapor.gameObject);
        if (_air != null) Destroy(_air.gameObject);
    }

    private void Update()
    {
        if (_p == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        bool alive = !_p.Crashed && _p.Visual != null && _p.Visual.gameObject.activeSelf;
        Transform t = transform;
        Vector3 nozA = _tail + new Vector3(-_nozzleX, 0f, 0f), nozB = _tail + new Vector3(_nozzleX, 0f, 0f);

        // --- kizgin nozul + art yakici (%88 gaz ustu)
        float heat = alive ? Mathf.Clamp01((_p.N1 - 0.25f) / 0.6f) : 0f;
        float ab = alive ? Mathf.Clamp01((_p.N1 - 0.86f) / 0.12f) : 0f;
        float flick = 1f + 0.08f * Mathf.Sin(Time.time * 53f) + 0.05f * Mathf.Sin(Time.time * 91f);
        foreach (Transform g in new[] { _glowA, _glowB })
        {
            g.gameObject.SetActive(heat > 0.02f);
            float gs = (0.55f + 0.45f * heat + 0.35f * ab) * flick;
            g.localScale = new Vector3(gs, gs, 1f);
        }
        if (ab > 0.02f)
        {
            _emitFlame += dt * 300f * ab;
            while (_emitFlame >= 1f)
            {
                _emitFlame -= 1f;
                Vector3 noz = Random.value < 0.5f ? nozA : nozB;
                Vector3 v = new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(-0.7f, 0.7f), -Random.Range(34f, 58f) * (0.75f + 0.25f * ab));
                if (Random.value < 0.35f)
                    _flame.Emit(noz + Vector3.back * 0.1f, v * 0.55f, Random.Range(0.035f, 0.06f), 0.4f, 0.2f,
                        new Color(0.7f, 0.8f, 1f, 0.95f), new Color(1f, 0.72f, 0.42f, 0.5f), 0f, 0f, 2f);
                else
                    _flame.Emit(noz + Vector3.back * 0.2f, v, Random.Range(0.07f, 0.13f) * (0.7f + 0.5f * ab), 0.55f, 0.24f,
                        new Color(1f, 0.6f, 0.24f, 0.9f), new Color(0.85f, 0.16f, 0.04f, 0f), 0f, 0f, 3f);
            }
            // sok elmaslari: nozul arkasinda titreyen parlak dugumler
            for (int k = 0; k < 2; k++)
            {
                Vector3 noz = k == 0 ? nozA : nozB;
                for (int j = 1; j <= 4; j++)
                    if (Random.value < 0.8f)
                        _flame.Emit(noz + new Vector3(0f, 0f, -0.7f * j * (0.85f + 0.3f * ab)), Vector3.zero, dt * 1.7f,
                            0.36f - j * 0.05f, 0.3f - j * 0.05f, new Color(1f, 0.86f, 0.72f, 0.9f - j * 0.16f), new Color(1f, 0.7f, 0.5f, 0.5f), 0f, 0f, 0f);
            }
        }

        // --- dunya izleri: egzoz pusu (askeri guc) + kanat ucu yogusmasi (yuksek G)
        Vector3 exA = t.TransformPoint(nozA + Vector3.back * 1.2f), exB = t.TransformPoint(nozB + Vector3.back * 1.2f);
        Vector3 tipL = t.TransformPoint(new Vector3(-_halfSpan, _tail.y + 0.2f, _tail.z + _len * 0.28f));
        Vector3 tipR = t.TransformPoint(new Vector3(_halfSpan, _tail.y + 0.2f, _tail.z + _len * 0.28f));
        if (_havePrev && alive)
        {
            Vector3 drift = _p.Velocity * 0.04f + Vector3.up * 0.3f;
            float haze = Mathf.Clamp01((_p.N1 - 0.55f) / 0.3f) * (1f - ab * 0.7f);
            if (haze > 0.05f)
            {
                Color h0 = new Color(0.5f, 0.5f, 0.52f, 0.14f * haze), h1 = new Color(0.72f, 0.73f, 0.76f, 0f);
                _air.EmitAlong(_prevExA, exA, 2.6f, 6, drift, 1.4f, 0.7f, 3.2f, h0, h1, 0.8f, 0.2f, 0.15f);
                _air.EmitAlong(_prevExB, exB, 2.6f, 6, drift, 1.4f, 0.7f, 3.2f, h0, h1, 0.8f, 0.2f, 0.15f);
            }
            float g = _p.LoadFactor;
            float tipK = Mathf.Clamp01((g - 3.2f) / 3f) * Mathf.Clamp01((_p.Ias - 140f) / 80f);
            if (tipK > 0.02f)
            {
                Color w0 = new Color(0.98f, 0.98f, 1f, 0.6f * tipK), w1 = new Color(0.95f, 0.96f, 1f, 0f);
                _air.EmitAlong(_prevTipL, tipL, 1.1f, 16, Vector3.zero, 0.5f, 0.16f, 0.55f, w0, w1, 0f, 0f, 0.05f);
                _air.EmitAlong(_prevTipR, tipR, 1.1f, 16, Vector3.zero, 0.5f, 0.16f, 0.55f, w0, w1, 0f, 0f, 0.05f);
            }
        }
        _prevExA = exA; _prevExB = exB; _prevTipL = tipL; _prevTipR = tipR;
        _havePrev = alive;

        // --- buhar konisi: Mach 0.92 - 1.08 (yuksek G'de transonikte de belirir), govdeyi saran huni
        float m = _p.Mach;
        MaxMach = Mathf.Max(MaxMach, alive ? m : 0f);
        float cone = alive ? Mathf.Clamp01(1f - Mathf.Abs(m - 1.0f) / 0.08f) : 0f;
        if (alive && m > 0.82f && _p.LoadFactor > 3.5f) cone = Mathf.Max(cone, Mathf.Clamp01((_p.LoadFactor - 3.5f) / 3f) * 0.6f);
        if (cone > 0.03f)
        {
            _emitVapor += dt * 1100f * cone;
            float zF = _tail.z + _len * 0.66f, zA = _tail.z + _len * 0.12f;
            while (_emitVapor >= 1f)
            {
                _emitVapor -= 1f;
                float u = Mathf.Pow(Random.value, 0.8f);
                float a = Random.value * Mathf.PI * 2f;
                float r = _bodyR * (1.05f + 2.4f * u) * (0.92f + 0.16f * Random.value);
                Vector3 lp = new Vector3(Mathf.Cos(a) * r, _tail.y + 0.35f + Mathf.Sin(a) * r * 0.82f, Mathf.Lerp(zF, zA, u));
                Color c0 = VaporA; c0.a *= cone * (1f - 0.45f * u);
                _vapor.Emit(lp, new Vector3(0f, 0f, -5f - 8f * u), Random.Range(0.07f, 0.15f), 0.55f + 0.9f * u, 0.9f + 1.4f * u, c0, VaporB, 0f, 0f, 0.6f);
            }
        }

        // --- ses patlamasi
        if (alive && !_super && m >= 1.0f)
        {
            _super = true;
            Booms++;
            Boom();
        }
        else if (_super && m < 0.96f) _super = false;
        if (_ringT >= 0f)
        {
            _ringT += dt;
            float k = _ringT / 1.1f;
            if (k >= 1f) { _ringT = -1f; _ring.gameObject.SetActive(false); }
            else
            {
                float r = 6f + 160f * (1f - (1f - k) * (1f - k));
                _ring.localScale = new Vector3(r, r, r * (1f - k) * 0.6f + 0.4f);
            }
        }
    }

    private void Boom()
    {
        Transform t = _p.transform;
        Vector3 fwd = t.forward, up = t.up, right = t.right;
        Vector3 c = t.position - fwd * (_len * 0.25f);
        _ring.gameObject.SetActive(true);
        _ring.SetPositionAndRotation(c, Quaternion.LookRotation(fwd));
        _ringT = 0f;
        // parlama (ucaga bagli)
        _flame.Emit(new Vector3(0f, _tail.y + 0.4f, _tail.z + _len * 0.45f), Vector3.zero, 0.22f, 5f, 15f, new Color(1f, 0.96f, 0.88f, 0.9f), new Color(1f, 0.8f, 0.6f, 0f), 0f, 0f, 0f);
        // disari savrulan yogusma halkasi + govde boyunca asili kalan bulut
        Vector3 carry = _p.Velocity * 0.12f;
        for (int i = 0; i < 80; i++)
        {
            float a = i / 80f * Mathf.PI * 2f + Random.value * 0.08f;
            Vector3 radial = up * Mathf.Cos(a) + right * Mathf.Sin(a);
            Vector3 p = c + radial * (_bodyR * 2f + Random.value * 1.5f) - fwd * Random.Range(0f, 4f);
            _air.Emit(p, radial * Random.Range(32f, 70f) + carry, Random.Range(1.0f, 1.8f), Random.Range(1.6f, 2.6f), Random.Range(5f, 9f),
                new Color(0.97f, 0.98f, 1f, 0.6f), new Color(0.9f, 0.92f, 0.96f, 0f), 1.6f, 0f, 0.3f);
        }
        for (int i = 0; i < 26; i++)
        {
            float u = i / 25f;
            Vector3 p = t.position + fwd * Mathf.Lerp(_len * 0.4f, -_len * 0.9f, u) + Random.insideUnitSphere * _bodyR * 1.5f;
            _air.Emit(p, Random.insideUnitSphere * 3f, Random.Range(1.4f, 2.2f), 2.5f + u * 2f, 6f + u * 4f,
                new Color(0.97f, 0.98f, 1f, 0.5f), new Color(0.9f, 0.92f, 0.96f, 0f), 0.8f, 0f, 0.2f);
        }
        if (_cam != null) _cam.Impulse(1.6f);
        if (_hud != null) { _hud.Callout("SONIC BOOM!", FlUiKit.Amber, 1.6f); _hud.Big("MACH 1", "You broke the sound barrier", FlUiKit.Amber, 2.2f); }
        GameSettings.Vibrate();
        PlayBoom();
        OnBoom?.Invoke();
    }

    /// <summary>
    /// Ses patlamasi: N-dalgasi (on ve arka sok, iki keskin "cat"), govdeyi sarsan 38 Hz basinc darbesi,
    /// 3 sn suren yuvarlanan gok gurultusu + seyrek citirtilar, yerden iki yansima.
    /// </summary>
    private static void PlayBoom()
    {
        if (!GameSettings.Sound) return;
        if (_boomClip == null)
        {
            const int rate = 44100;
            const float dur = 3.4f;
            int n = (int)(rate * dur);
            float[] dry = new float[n];
            uint rng = 1357911u;
            float hi = 0f, hi2 = 0f, t1 = 0f, t2 = 0f, t3 = 0f, crack = 0f, crackLp = 0f;
            float aHi = 1f - Mathf.Exp(-6.2831853f * 5200f / rate);
            float aT = 1f - Mathf.Exp(-6.2831853f * 85f / rate), aT2 = 1f - Mathf.Exp(-6.2831853f * 32f / rate);
            float aC = 1f - Mathf.Exp(-6.2831853f * 2600f / rate);
            const float nLen = 0.135f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                float nz = (rng & 0xFFFFFF) / 8388608f - 1f;
                // N-dalgasi: ani +1, dogrusal -1'e iner, ani sifir (iki sok)
                float nw = t < nLen ? 1f - 2f * (t / nLen) : 0f;
                hi += (nw - hi) * aHi;
                hi2 += (hi - hi2) * aHi;
                // govde darbesi
                float thump = t < 0.7f ? Mathf.Sin(6.2831853f * 38f * t) * Mathf.Exp(-t * 7.5f) * 0.9f : 0f;
                // yuvarlanan gurultu: iki kademe alcak geciren gurultu, yavas genlik dalgasi
                t1 += (nz - t1) * aT;
                t2 += (t1 - t2) * aT;
                t3 += (t2 - t3) * aT2;
                float roll = 0.65f + 0.35f * Mathf.Sin(6.2831853f * 1.3f * t + 0.6f * Mathf.Sin(6.2831853f * 0.37f * t));
                float rumble = (t2 * 7f + t3 * 9f) * Mathf.Exp(-t * 1.05f) * Mathf.Clamp01((t - 0.04f) * 6f) * roll;
                // seyrek citirti (ilk 1.4 sn)
                if (t < 1.4f && (rng & 0xFFFF) < 9 * Mathf.Exp(-t * 2f)) crack = (nz > 0f ? 1f : -1f) * 0.7f;
                crackLp += (crack - crackLp) * aC;
                crack *= 0.995f;
                float s = hi2 * 1.25f + thump + rumble + crackLp * 0.35f;
                dry[i] = s;
            }
            float[] d = new float[n];
            int e1 = (int)(0.085f * rate), e2 = (int)(0.21f * rate);
            for (int i = 0; i < n; i++)
            {
                float s = dry[i] + (i >= e1 ? dry[i - e1] * 0.42f : 0f) + (i >= e2 ? dry[i - e2] * 0.22f : 0f);
                s = s / (1f + Mathf.Abs(s));
                float t = i / (float)rate;
                d[i] = s * Mathf.Clamp01((dur - t) / 0.5f);
            }
            _boomClip = AudioClip.Create("sonic_boom", n, 1, rate, false);
            _boomClip.SetData(d, 0);
        }
        GameObject go = new GameObject("SonicBoom");
        AudioSource src = go.AddComponent<AudioSource>();
        src.spatialBlend = 0f;
        src.clip = _boomClip;
        src.volume = 1f;
        src.Play();
        Destroy(go, _boomClip.length + 0.2f);
    }
}

/// <summary>
/// Motor yangini (cift motor arizasi gorevi): motor gondolunun arkasindan titreyen alevler, kalin siyah duman izi.
/// Yangin FireTime sonra sondurulur (alev biter, duman acik griye doner ve incelir).
/// </summary>
public sealed class FlEngineFire : MonoBehaviour
{
    public float FireTime = 32f;
    public System.Action OnExtinguished;

    private FlAircraft _p;
    private FlParticles _fire, _smoke;
    private Vector3[] _eng;
    private Vector3[] _prev;
    private float _t, _emit;
    private bool _out, _havePrev;

    public static FlEngineFire Attach(FlAircraft plane)
    {
        FlEngineFire f = plane.gameObject.AddComponent<FlEngineFire>();
        f._p = plane;
        Vector3[] hp = plane.Frame.HardPoints;
        // carpisma noktalari 3/4 = motor gondollarinin alti; egzoz biraz yukarida ve geride
        f._eng = new[] { hp[3] + new Vector3(0f, 0.95f, -2.3f), hp[4] + new Vector3(0f, 0.95f, -2.3f) };
        f._prev = new Vector3[2];
        Transform root = plane.transform.parent != null ? plane.transform.parent : plane.transform;
        f._fire = FlParticles.Create(root, "EngineFireFx", 240, true, plane.transform);
        f._smoke = FlParticles.Create(root, "EngineSmokeFx", 420, false);
        f.Burst();
        return f;
    }

    /// <summary>Ariza ani: kompresor "patlamasi" - kisa alev topu ve duman bulutu.</summary>
    private void Burst()
    {
        for (int e = 0; e < _eng.Length; e++)
        {
            for (int i = 0; i < 14; i++)
                _fire.Emit(_eng[e] + Random.insideUnitSphere * 0.6f + Vector3.forward * 1.2f, Random.insideUnitSphere * 6f + Vector3.back * 10f,
                    Random.Range(0.25f, 0.45f), 1.2f, 2.6f, new Color(1f, 0.8f, 0.4f, 1f), new Color(0.9f, 0.25f, 0.05f, 0f), 2f, 0f, 2f);
            Vector3 w = _p.transform.TransformPoint(_eng[e]);
            for (int i = 0; i < 12; i++)
                _smoke.Emit(w + Random.insideUnitSphere * 1.5f, _p.Velocity * 0.15f + Random.insideUnitSphere * 5f, Random.Range(3f, 5f), 2f, 9f,
                    new Color(0.1f, 0.09f, 0.08f, 0.8f), new Color(0.3f, 0.3f, 0.31f, 0f), 0.9f, 0.5f, 0.3f);
        }
    }

    private void OnDestroy()
    {
        if (_fire != null) Destroy(_fire.gameObject);
        if (_smoke != null) Destroy(_smoke.gameObject);
    }

    private void Update()
    {
        if (_p == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        _t += dt;
        bool alive = !_p.Crashed && _p.Visual != null && _p.Visual.gameObject.activeSelf;
        float fire = alive ? (_t < FireTime ? 1f : Mathf.Clamp01(1f - (_t - FireTime) / 2.5f)) : 0f;
        if (!_out && _t >= FireTime) { _out = true; OnExtinguished?.Invoke(); }
        float speed = _p.Velocity.magnitude;

        // alev: gondol arkasindan geriye savrulan dil dil alevler (yerel uzay, ruzgarla geriye)
        if (fire > 0.01f)
        {
            _emit += dt * 120f * fire;
            while (_emit >= 1f)
            {
                _emit -= 1f;
                Vector3 e = _eng[Random.Range(0, _eng.Length)];
                Vector3 v = new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(0.4f, 2f), -Random.Range(10f, 22f) - speed * 0.06f);
                bool core = Random.value < 0.3f;
                _fire.Emit(e + new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(-0.3f, 0.3f), Random.Range(-0.2f, 0.8f)), v,
                    Random.Range(0.16f, 0.32f), core ? 0.8f : 1.1f, core ? 0.5f : 0.35f,
                    core ? new Color(1f, 0.88f, 0.55f, 0.95f) : new Color(1f, 0.55f, 0.18f, 0.9f),
                    new Color(0.8f, 0.12f, 0.03f, 0f), 1.2f, 0f, 2.5f);
            }
        }

        // duman: kalin siyah iz (yanarken), sonra acik gri ve ince
        for (int k = 0; k < _eng.Length; k++)
        {
            Vector3 w = _p.transform.TransformPoint(_eng[k] + Vector3.back * 1.5f);
            if (_havePrev && alive)
            {
                float burnK = fire;
                float a0 = Mathf.Lerp(0.32f, 0.82f, burnK);
                Color c0 = Color.Lerp(new Color(0.42f, 0.42f, 0.43f, a0), new Color(0.08f, 0.075f, 0.07f, a0), burnK);
                Color c1 = Color.Lerp(new Color(0.62f, 0.63f, 0.65f, 0f), new Color(0.3f, 0.29f, 0.29f, 0f), burnK);
                float life = Mathf.Lerp(3.2f, 6f, burnK);
                float grow = Mathf.Lerp(4.5f, 8.5f, burnK);
                Vector3 drift = _p.Velocity * 0.05f + Vector3.up * 0.6f;
                _smoke.EmitAlong(_prev[k], w, Mathf.Lerp(3.4f, 2.4f, burnK), 8, drift, life, 1.1f, grow, c0, c1, 0.5f, 0.45f, 0.3f);
            }
            _prev[k] = w;
        }
        _havePrev = alive;
    }
}

/// <summary>Basit prosedurel motor ugultusu (dizel / pervane / gemi makinesi): dusuk frekans + harmonikler + gurultu.</summary>
[RequireComponent(typeof(AudioSource))]
public sealed class FlHum : MonoBehaviour
{
    private float _base = 38f, _vol = 0.2f;
    private volatile float _load, _gain;
    private double _ph;
    private float _lp, _cur;
    private uint _rng = 2463534242u;
    private int _rate = 44100;

    public static FlHum Create(Transform parent, float baseHz, float volume)
    {
        GameObject go = new GameObject("Hum");
        go.transform.SetParent(parent, false);
        AudioSource src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;
        src.spatialBlend = 0f;
        src.volume = 1f;
        FlHum h = go.AddComponent<FlHum>();
        h._base = baseHz;
        h._vol = volume;
        h._rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100;
        src.clip = AudioClip.Create("hum_silence", 1024, 1, h._rate, false);   // sessiz dongu: filtre zinciri calissin
        src.Play();
        return h;
    }

    /// <summary>load 0..1 (devir), level 0..1 (ses carpani).</summary>
    public void Set(float load, float level)
    {
        _load = Mathf.Clamp01(load);
        _gain = GameSettings.Sound ? _vol * Mathf.Clamp01(level) : 0f;
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        float target = _load, g = _gain;
        float a = 1f - Mathf.Exp(-6.2831853f * 160f / _rate);
        for (int i = 0; i < data.Length; i += channels)
        {
            _cur += (target - _cur) * 0.0004f;
            float f = _base * (1f + 1.6f * _cur);
            _ph += f / _rate;
            if (_ph > 1000.0) _ph -= 1000.0;
            float p = (float)(_ph % 1.0) * 6.2831853f;
            _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5;
            float nz = (_rng & 0xFFFF) / 32768f - 1f;
            _lp += (nz - _lp) * a;
            float s = Mathf.Sin(p) * 0.55f + Mathf.Sin(p * 2f) * 0.25f + Mathf.Sin(p * 3f + 0.4f) * 0.12f + _lp * 1.6f;
            s *= g * (0.75f + 0.5f * _cur);
            for (int c = 0; c < channels; c++) data[i + c] += s;
        }
    }
}
