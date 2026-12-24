using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// UZAY ISTASYONU temasi (levels.txt ortam: "space spin"). Robotik platformla ayni donus (BoardSpin) ama tabla dolu
/// degil: yolu dar bir guverte tasir, dista celik bir halka vardir, aradan asagida yavasca donen Dunya ve yildizlar
/// gorunur. Gunes panelleri ve moduller guvertenin altinda kalir, yolu hicbir yonden kapatmaz.
/// </summary>
public sealed partial class CarWorld3D
{
    private bool InSpace => _theme == Theme.Space;

    private const float DeckCells = 3f;          // yolun kenarindan guvertenin kenarina (hucre)
    private const float RingWidth = 0.85f;       // dis halka (birim)
    private Transform _planet;
    private Material _planetMat, _airMat;
    private readonly List<Transform> _floaters = new List<Transform>();      // yavasca suzulen astronot ve uydular
    private readonly List<Vector3> _floatHome = new List<Vector3>();
    private readonly FlMeshBuilder _lamps = new FlMeshBuilder();

    private void SpacePalette()
    {
        Steel = new FlMat(214, 220, 230, 0.4f, 0.1f, 0.2f);
        DarkSteel = new FlMat(92, 102, 124, 0.5f, 0.2f);
        Seam = new FlMat(44, 51, 68, 0.8f);
        Table = new FlMat(122, 132, 154, 0.55f, 0.15f);
        Plate = new FlMat(52, 60, 80, 0.55f, 0.1f);
        Paint = new FlMat(228, 234, 242, 0.6f);
        PaintDim = new FlMat(150, 164, 188, 0.6f);
        Orange = new FlMat(240, 138, 44, 0.45f, 0.05f);
        Hazard = new FlMat(232, 158, 46, 0.6f);
        Black = new FlMat(38, 45, 62, 0.7f);
    }

    private bool Deck(float x, float y)
    {
        float d = DistAt(x, y);
        return d > 0f && d <= DeckCells && Radius(x, y) < _discR - RingWidth;
    }

    private void SpaceGround(FlMeshBuilder b)
    {
        Background = new Color32(7, 10, 22, 255);
        const float top = -0.02f, low = -1.7f;
        for (int j = 1; j < _ny - 1; j++)
            for (int i = 1; i < _nx - 1; i++)
            {
                float x = Cx(i), y = Cy(j);
                if (!Deck(x, y) && !(DistAt(x, y) <= 0f && Radius(x, y) < _discR)) continue;
                float x0 = X0 + i * Cell, x1 = x0 + Cell, y0 = Y0 + j * Cell, y1 = y0 + Cell;
                b.Quad(W(x0, y0, top), W(x0, y1, top), W(x1, y1, top), W(x1, y0, top), DeckPanel(i, j));
                bool Open(int di, int dj) => DistAt(Cx(i + di), Cy(j + dj)) > DeckCells;
                if (Open(-1, 0)) HullSide(b, W(x0, y0), W(x0, y1), Vector3.left, low, top, j);
                if (Open(1, 0)) HullSide(b, W(x1, y0), W(x1, y1), Vector3.right, low, top, j);
                if (Open(0, -1)) HullSide(b, W(x0, y0), W(x1, y0), Vector3.back, low, top, i);
                if (Open(0, 1)) HullSide(b, W(x0, y1), W(x1, y1), Vector3.forward, low, top, i);
                // guverte kenarinda alcak yol gosterici lambalar
                bool edge = Open(-1, 0) || Open(1, 0) || Open(0, -1) || Open(0, 1);
                if (edge && DistAt(x, y) > 2f && (i + j) % 14 == 0)
                {
                    Vector3 l = W(x, y, top);
                    b.Cylinder(l, l + Vector3.up * 0.1f, 0.13f, 0.1f, 8, DarkSteel);
                    b.Sphere(l + Vector3.up * 0.1f, new Vector3(0.075f, 0.06f, 0.075f), 8, 5, Lamp);
                    GlowFlat(_lamps, l + Vector3.up * 0.2f, 0.7f, new Color32(255, 160, 56, 255), 0.5f);
                }
            }
        // dis halka: ust yuz + ic ve dis duvar
        Ring(b, _discR - RingWidth, _discR, top, 96, Table, false);
        Vector3 c = W(Pivot.x, Pivot.y);
        for (int k = 0; k < 96; k++)
        {
            float a0 = k * Mathf.PI * 2f / 96f, a1 = (k + 1) * Mathf.PI * 2f / 96f;
            Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)), d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));
            foreach (float r in new[] { _discR - RingWidth, _discR })
                b.QuadFacing(c + d0 * r * K + Vector3.up * low, c + d0 * r * K + Vector3.up * top, c + d1 * r * K + Vector3.up * top, c + d1 * r * K + Vector3.up * low, r < _discR ? -d0 : d0, DarkSteel);
        }
        // kafes kirisler: guverteden halkaya
        for (int k = 0; k < 12; k++)
        {
            float a = (k + 0.5f) * Mathf.PI / 6f;
            Vector2 d = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            float r0 = -1f;
            for (float r = _discR - RingWidth; r > 0.3f; r -= 0.1f)
                if (DistAt(Pivot.x + d.x * r, Pivot.y + d.y * r) <= DeckCells) { r0 = r; break; }
            if (r0 < 0f || _discR - RingWidth - r0 < 0.4f) continue;
            Vector3 s = W(Pivot.x + d.x * r0, Pivot.y + d.y * r0, -0.45f), e = W(Pivot.x + d.x * (_discR - RingWidth), Pivot.y + d.y * (_discR - RingWidth), -0.45f);
            Vector3 side = new Vector3(d.y, 0f, -d.x) * 0.42f;
            b.Cylinder(s - side, e - side, 0.09f, 0.09f, 6, Steel);
            b.Cylinder(s + side, e + side, 0.09f, 0.09f, 6, Steel);
            int n = Mathf.Max(1, Mathf.RoundToInt((e - s).magnitude / 1.1f));
            for (int q = 0; q < n; q++)
            {
                Vector3 p0 = Vector3.Lerp(s, e, q / (float)n), p1 = Vector3.Lerp(s, e, (q + 1f) / n);
                b.Cylinder(p0 + (q % 2 == 0 ? side : -side), p1 + (q % 2 == 0 ? -side : side), 0.055f, 0.055f, 5, DarkSteel);
            }
        }
    }

    private static readonly FlMat Lamp = new FlMat(255, 190, 84, 0.5f, 0f, 0f, FlMat.Emissive), Window = new FlMat(255, 190, 104, 0.4f, 0f, 0f, FlMat.Emissive);

    /// <summary>Guverte kaplamasi: iri paneller, seyrek koyu bakim kapaklari.</summary>
    private FlMat DeckPanel(int i, int j)
    {
        float h = Hash2(i / 5, j / 7);
        if (h > 0.86f) return DarkSteel;
        return new FlMat(FlMat.Mix(new Color32(104, 114, 138, 255), new Color32(146, 156, 178, 255), h), 0.55f, 0.15f);
    }

    /// <summary>Istasyonun yan duvari: acik ust serit, koyu govde, sicak isikli pencereler.</summary>
    private void HullSide(FlMeshBuilder b, Vector3 p, Vector3 q, Vector3 o, float low, float top, int n)
    {
        Vector3 H(Vector3 v, float h) => new Vector3(v.x, h, v.z);
        b.QuadFacing(H(p, top - 0.22f), H(p, top), H(q, top), H(q, top - 0.22f), o, Steel);
        b.QuadFacing(H(p, low), H(p, top - 0.22f), H(q, top - 0.22f), H(q, low), o, n % 10 == 0 ? Seam : DarkSteel);
        if (n % 5 == 1 || n % 5 == 2)
        {
            Vector3 e = o * 0.012f;
            b.QuadFacing(H(p, top - 0.72f) + e, H(p, top - 0.46f) + e, H(q, top - 0.46f) + e, H(q, top - 0.72f) + e, o, Window);
        }
    }

    /// <summary>Guverte panellerinin derz cizgileri.</summary>
    private void DeckSeams(FlMeshBuilder marks)
    {
        for (int j = 1; j < _ny - 1; j++)
            for (int i = 1; i < _nx - 1; i++)
            {
                float x = Cx(i), y = Cy(j);
                if (!Deck(x, y) || DistAt(x, y) < 1.5f) continue;
                float x0 = X0 + i * Cell, y0 = Y0 + j * Cell;
                if (i % 5 == 0) Strip(marks, x0 - 0.007f, y0, x0 + 0.007f, y0 + Cell, -0.012f, Seam);
                if (j % 7 == 0) Strip(marks, x0, y0 - 0.007f, x0 + Cell, y0 + 0.007f, -0.012f, Seam);
            }
    }

    /// <summary>Guvertenin yanindaki bosluklara gunes panelleri ve basincli moduller; hepsi yol seviyesinin altinda.</summary>
    private void SpaceProps(FlMeshBuilder b)
    {
        FlMat cell = new FlMat(26, 58, 140, 0.2f, 0.2f, 0.8f), frame = new FlMat(222, 186, 112, 0.35f, 0.4f), white = new FlMat(232, 234, 238, 0.5f), foil = new FlMat(214, 168, 74, 0.35f, 0.5f);
        int panels = 0, mods = 0;
        for (int k = 0; k < 2600 && (panels < 9 || mods < 7); k++)
        {
            bool panel = k < 1500;
            if ((panel && panels >= 9) || (!panel && mods >= 7)) continue;
            float reach = k % 3 == 0 ? _discR : 2.9f;                 // cogu ekranda gorunen seritte
            float x = Rr(Pivot.x - reach, Pivot.x + reach), y = Rr(Pivot.y - _discR, Pivot.y + _discR);
            float hx = panel ? 0.5f : 0.3f, hy = panel ? 0.62f : 0.55f;
            Rect r = new Rect(x - hx, y - hy, hx * 2f, hy * 2f);
            if (Overlaps(r)) continue;
            bool ok = true;
            for (int q = 0; q < 9 && ok; q++)
            {
                float qx = x + (q % 3 - 1) * hx, qy = y + (q / 3 - 1) * hy;
                ok = DistAt(qx, qy) > DeckCells + 0.5f && Radius(qx, qy) < _discR - RingWidth - 0.05f;
            }
            if (!ok) continue;
            _taken.Add(r);
            if (panel)
            {
                panels++;
                Vector3 p = W(x, y, -1.25f);
                b.Box(p, new Vector3(hx * 2f * K, 0.08f, hy * 2f * K), frame);
                const int nx = 3, ny = 5;
                float cw = (hx * 2f * K - 0.2f) / nx, ch = (hy * 2f * K - 0.2f) / ny;
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < ny; j++)
                        b.Box(p + new Vector3((i - (nx - 1) * 0.5f) * cw, 0.08f, (j - (ny - 1) * 0.5f) * ch), new Vector3(cw - 0.1f, 0.03f, ch - 0.1f), cell.WithCol(FlMat.Mix(new Color32(22, 48, 122, 255), new Color32(52, 108, 196, 255), (i + j) / (float)(nx + ny - 2))));
                b.Cylinder(p + Vector3.down * 0.5f, p + Vector3.up * 0.1f, 0.14f, 0.14f, 8, DarkSteel);
            }
            else
            {
                mods++;
                float R = hx * K * 0.78f, L = hy * K * 0.8f;
                Vector3 p = W(x, y, -1.1f - R);
                b.Cylinder(p + Vector3.back * L, p + Vector3.forward * L, R, R, 20, mods % 3 == 0 ? foil : white, true, true);
                foreach (float s in new[] { -0.92f, 0f, 0.92f }) b.Cylinder(p + Vector3.forward * (s * L - 0.09f), p + Vector3.forward * (s * L + 0.09f), R * 1.05f, R * 1.05f, 20, DarkSteel, true, true);
                b.Cylinder(p + Vector3.up * R * 0.7f, p + Vector3.up * R * 1.12f, R * 0.42f, R * 0.36f, 14, Steel);
                b.Disc(p + Vector3.up * R * 1.125f, Vector3.up, R * 0.24f, 14, Window);
                foreach (float s in new[] { -0.55f, 0.45f })
                    foreach (float a in new[] { -0.8f, 0.8f })
                    {
                        Vector3 n = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                        b.Cylinder(p + Vector3.forward * s * L + n * R * 0.97f, p + Vector3.forward * s * L + n * R * 1.03f, R * 0.17f, R * 0.15f, 10, DarkSteel);
                        b.Disc(p + Vector3.forward * s * L + n * R * 1.035f, n, R * 0.11f, 10, Window);
                    }
            }
        }
    }

    /// <summary>Asagida Dunya, bulutsu ve yildizlar (donuste ekranda sabit kalir).</summary>
    private void SpaceBackdrop()
    {
        Material sky = Art("SpaceSky");
        if (sky != null)
        {
            FlMeshBuilder q = new FlMeshBuilder();
            q.Quad(new Vector3(-420f, -300f, -260f), new Vector3(-420f, -300f, 620f), new Vector3(420f, -300f, 620f), new Vector3(420f, -300f, -260f), Table);
            Attach(Spawn("SpaceSky", q, sky, false));
        }
        _planetMat = Art("Planet");
        if (_planetMat == null) return;
        _planetMat.SetTexture("_Map", Resources.Load<Texture2D>("Car3D/earth_map"));
        const float R = 88f;
        FlMeshBuilder b = new FlMeshBuilder();
        b.Sphere(Vector3.zero, Vector3.one * R, 96, 60, Table);
        MeshRenderer m = Spawn("Planet", b, _planetMat, false);
        Attach(m);
        _planet = m.transform;
        _planet.localPosition = PlanetAt;
        // kenardan disari tasan hava isigi
        _airMat = Art("Planet");
        _airMat.SetFloat("_Halo", 1f);
        _airMat.SetFloat("_Dst", 1f);
        _airMat.SetFloat("_ZW", 0f);
        _airMat.renderQueue = 2100;
        FlMeshBuilder a = new FlMeshBuilder();
        a.Sphere(Vector3.zero, Vector3.one * R * 1.075f, 96, 60, Table);
        MeshRenderer h = Spawn("Air", a, _airMat, false);
        Attach(h);
        h.transform.localPosition = PlanetAt;
    }

    private static readonly Vector3 PlanetAt = new Vector3(26f, -207f, 66f);      // ekranin alt yarisini doldurur, ufuk cizgisi capraz gecer

    /// <summary>Boslukta suzulen astronot ve kucuk uydular; yolun ve guvertenin ustune gelmez.</summary>
    private void SpaceFloaters()
    {
        for (int k = 0; k < 500 && _floaters.Count < 5; k++)
        {
            float reach = k < 350 ? 2.9f : _discR, x = Rr(Pivot.x - reach, Pivot.x + reach), y = Rr(_startY, _finishY);
            Rect r = new Rect(x - 0.34f, y - 0.34f, 0.68f, 0.68f);
            if (Overlaps(r) || Radius(x, y) > _discR - RingWidth - 0.4f) continue;
            bool ok = true;
            for (int q = 0; q < 9 && ok; q++) ok = DistAt(x + (q % 3 - 1) * 0.34f, y + (q / 3 - 1) * 0.34f) > DeckCells + 0.6f;
            if (!ok) continue;
            _taken.Add(r);
            FlMeshBuilder b = new FlMeshBuilder();
            if (_floaters.Count % 2 == 0) Astronaut(b); else Satellite(b);
            MeshRenderer m = Spawn("Floater", b, FlEnv.Lit, false);
            m.transform.localPosition = W(x, y, -0.5f);
            m.transform.localRotation = Quaternion.Euler(-58f + Rr(-14f, 14f), Rr(-35f, 35f), Rr(-30f, 30f));
            _floaters.Add(m.transform);
            _floatHome.Add(m.transform.localPosition);
        }
        SpawnGlow("DeckLamps", _lamps);
    }

    /// <summary>Ayakta, -z yonune bakan sevimli astronot (basi buyuk, gogsunde kumanda).</summary>
    private static void Astronaut(FlMeshBuilder b)
    {
        FlMat suit = new FlMat(240, 242, 246, 0.6f), grey = new FlMat(150, 158, 174, 0.6f), gold = new FlMat(236, 160, 52, 0.08f, 0.5f, 1f), red = new FlMat(226, 74, 58, 0.6f), blue = new FlMat(62, 134, 226, 0.5f);
        b.Sphere(new Vector3(0f, 0.95f, 0f), Vector3.one * 0.4f, 16, 11, suit);
        b.Sphere(new Vector3(0f, 0.95f, -0.13f), new Vector3(0.31f, 0.25f, 0.31f), 16, 10, gold);
        b.Sphere(new Vector3(0f, 0.36f, 0f), new Vector3(0.32f, 0.38f, 0.25f), 14, 9, suit);
        b.Box(new Vector3(0f, 0.12f, 0.3f), new Vector3(0.5f, 0.62f, 0.24f), grey);
        b.Box(new Vector3(0f, 0.32f, -0.25f), new Vector3(0.24f, 0.17f, 0.07f), grey);
        b.Box(new Vector3(-0.05f, 0.37f, -0.29f), new Vector3(0.06f, 0.06f, 0.03f), red);
        b.Box(new Vector3(0.05f, 0.37f, -0.29f), new Vector3(0.06f, 0.06f, 0.03f), blue);
        Limb(new Vector3(-0.27f, 0.5f, 0f), new Vector3(-0.55f, 0.72f, -0.12f), new Vector3(-0.62f, 1.05f, -0.16f), 0.115f);      // el salliyor
        Limb(new Vector3(0.27f, 0.5f, 0f), new Vector3(0.52f, 0.3f, -0.08f), new Vector3(0.62f, 0.08f, -0.22f), 0.115f);
        Limb(new Vector3(-0.14f, 0.08f, 0f), new Vector3(-0.2f, -0.24f, -0.12f), new Vector3(-0.2f, -0.56f, 0f), 0.14f);
        Limb(new Vector3(0.14f, 0.08f, 0f), new Vector3(0.24f, -0.2f, -0.05f), new Vector3(0.3f, -0.5f, 0.12f), 0.14f);
        void Limb(Vector3 p, Vector3 q, Vector3 r, float w)
        {
            b.Cylinder(p, q, w, w, 9, suit);
            b.Sphere(q, Vector3.one * w, 9, 6, suit);
            b.Cylinder(q, r, w, w * 0.95f, 9, suit);
            b.Cylinder(Vector3.Lerp(q, r, 0.62f), Vector3.Lerp(q, r, 0.8f), w * 1.08f, w * 1.08f, 9, red);
            b.Sphere(r, Vector3.one * w * 1.15f, 9, 6, grey);
        }
    }

    private static void Satellite(FlMeshBuilder b)
    {
        FlMat foil = new FlMat(226, 172, 76, 0.3f, 0.45f, 0.3f), cell = new FlMat(38, 84, 176, 0.2f, 0.2f, 0.8f), frame = new FlMat(208, 214, 224, 0.4f, 0.2f);
        b.Box(new Vector3(0f, -0.3f, 0f), new Vector3(0.52f, 0.62f, 0.5f), foil);
        foreach (float x in new[] { -1f, 1f })
        {
            b.Cylinder(new Vector3(x * 0.26f, 0f, 0f), new Vector3(x * 0.46f, 0f, 0f), 0.04f, 0.04f, 6, frame);
            for (int k = 0; k < 2; k++)
            {
                b.Box(new Vector3(x * (0.68f + k * 0.44f), -0.3f, 0f), new Vector3(0.42f, 0.6f, 0.04f), frame);
                b.Box(new Vector3(x * (0.68f + k * 0.44f), -0.26f, -0.015f), new Vector3(0.35f, 0.52f, 0.04f), cell);
            }
        }
        b.Cylinder(new Vector3(0f, 0.3f, -0.1f), new Vector3(0f, 0.46f, -0.24f), 0.07f, 0.3f, 14, frame, false);
        b.Disc(new Vector3(0f, 0.45f, -0.235f), new Vector3(0f, 0.75f, -0.66f), 0.28f, 14, frame);
        b.Cylinder(new Vector3(0f, 0.45f, -0.235f), new Vector3(0f, 0.6f, -0.37f), 0.02f, 0.02f, 5, DarkRod);
        b.Sphere(new Vector3(0f, 0.61f, -0.38f), Vector3.one * 0.045f, 6, 5, DarkRod);
    }

    private static readonly FlMat DarkRod = new FlMat(60, 66, 84, 0.5f);

    private void SpaceTick(float t)
    {
        for (int i = 0; i < _floaters.Count; i++)
        {
            Transform f = _floaters[i];
            f.localPosition = _floatHome[i] + new Vector3(Mathf.Sin(t * 0.31f + i * 2f) * 0.22f, Mathf.Sin(t * 0.47f + i) * 0.18f, Mathf.Cos(t * 0.27f + i * 1.7f) * 0.25f);
            f.Rotate(0f, 0f, Mathf.Sin(t * 0.2f + i * 1.3f) * 5f * Mathf.Min(Time.unscaledDeltaTime, 0.05f), Space.Self);
        }
        if (_planet == null) return;
        _planet.localRotation = Quaternion.Euler(48f, 0f, -16f) * Quaternion.Euler(0f, 24f + t * 0.35f, 0f);
        _planetMat.SetFloat("_Drift", t * 0.00035f);
        Vector4 sun = Quaternion.Euler(0f, _spinYaw, 0f) * new Vector3(-0.72f, 0.6f, 0.22f);
        _planetMat.SetVector("_Sun", sun);
        _airMat.SetVector("_Sun", sun);
    }
}
