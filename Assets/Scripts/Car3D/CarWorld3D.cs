using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bulmaca bolumunun 3D dunyasi: yol (2D duvar cizgilerinden), bordur / kaldirim, yol cizgileri, park yerleri,
/// baslangic ve bitis, temaya gore cevre (agac, bina, palmiye, kaktus, kar, deniz, otopark...).
/// Tum olculer metre (1 oyun birimi = CarView3D.K metre); yer duzlemi XZ, 2D (x, y) -> 3D (x, z).
/// Yuksek nesneler egik kamerada ekranda yukari kayar; yolun ve arabalarin onunu kapatmasinlar diye her
/// nesnenin "golge bolgesi" yola degmeyecek sekilde yerlestirilir (gerekirse alcaltilir / atlanir).
/// </summary>
public sealed partial class CarWorld3D : MonoBehaviour
{
    public enum Theme { Park, Autumn, City, Desert, Snow, Night, Water, Parking, Beach, Robot, Space, Volcano, Ice }

    private const float K = CarView3D.K;
    private const float Cell = 0.1f;                  // maske hucresi (oyun birimi)
    private const float X0 = -9f, X1 = 9f, Y0 = -13f, Y1 = 15f;

    public Color Background { get; private set; }
    /// <summary>Kamera kadraji icin: yolun yatay siniri (baslangic..bitis arasi) ve baslangic / bitis y (birim).</summary>
    public float RoadMinX { get; private set; } = -2.2f;
    public float RoadMaxX { get; private set; } = 2.2f;
    public float StartY => _startY;
    public float FinishY => _finishY;

    private Theme _theme;
    private int _nx, _ny;
    private bool[] _road;
    private float[] _dist;                            // yola uzaklik (hucre)
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private readonly List<Transform> _bob = new List<Transform>();
    private System.Random _rng;
    private readonly List<Rect> _taken = new List<Rect>();
    private readonly List<Rect> _islands = new List<Rect>();
    private bool _generated;     // 51+ bolum (kaldirim susleri daha cesitli)
    private float _finishY = 4.6f, _startY = -5f;
    private float _finishX, _startX;
    private float _topY = 5.7f;

    // ------------------------------------------------------------------ tema / modeller
    private static readonly Theme[] Themes =
    {
        Theme.Park, Theme.Autumn, Theme.City, Theme.Park, Theme.City, Theme.Desert, Theme.Autumn, Theme.Snow, Theme.Desert, Theme.City,
        Theme.Snow, Theme.Park, Theme.Desert, Theme.Autumn, Theme.City, Theme.Snow, Theme.Park, Theme.Desert, Theme.Autumn, Theme.Night,
        Theme.Water, Theme.Parking, Theme.Beach, Theme.Park, Theme.City, Theme.Desert, Theme.Autumn, Theme.Snow, Theme.Night, Theme.Water,
        Theme.Parking, Theme.Beach, Theme.Park, Theme.City, Theme.Desert, Theme.Autumn, Theme.Snow, Theme.Night, Theme.Water, Theme.Parking,
        Theme.Beach, Theme.Park, Theme.City, Theme.Desert, Theme.Autumn, Theme.Snow, Theme.Night, Theme.Water, Theme.Parking, Theme.Beach
    };

    public static Theme ThemeFor(int level) => Themes[Mathf.Clamp(level - 1, 0, Themes.Length - 1)];

    public static string PlayerModel()
    {
        string id = Garage.SelectedIdFor(GameWorld.Car);
        if (string.IsNullOrEmpty(id)) id = CarCatalog.DefaultId;
        return "c_" + id;
    }

    private static readonly string[] Hatches = { "t_hatch_red", "t_hatch_green", "t_sedan_blue", "t_sedan_grey" };

    public static string TrafficModel(string sprite, float lengthUnits, int seed)
    {
        string n = (sprite ?? "").ToLowerInvariant();
        int s = Mathf.Abs(seed);
        if (n.Contains("ambul")) return "t_ambulance";
        if (n.Contains("police")) return "t_police";
        if (n.Contains("taxi")) return "t_taxi";
        if (n.Contains("truck")) return s % 2 == 0 ? "t_boxtruck" : "t_pickup";
        if (n.Contains("van")) return "t_van";
        if (n.Contains("viper")) return "t_sport_black";
        if (n.Contains("audi")) return s % 2 == 0 ? "t_sedan_blue" : "t_sedan_grey";
        if (lengthUnits > 1.42f) return s % 3 == 0 ? "t_boxtruck" : "t_van";
        return Hatches[s % Hatches.Length];
    }

    public static void ApplyLighting(Theme t, bool golden, bool generated)
    {
        // gunes sag-on-ustten: golgeler sol-yukari duser, egik bakisla uyumlu
        Vector3 sun = new Vector3(0.5f, 0.8f, -0.33f).normalized;
        if (t == Theme.Robot)
        {
            // fabrika tavan isigi: notr, yumusak; arabalar net okunur
            sun = new Vector3(-0.32f, 0.86f, -0.28f).normalized;
            Shader.SetGlobalVector("_FlSunCol", new Color(1.95f, 1.92f, 1.85f));
            Shader.SetGlobalVector("_FlSkyCol", new Color(0.3f, 0.34f, 0.42f));
            Shader.SetGlobalVector("_FlHorizonCol", new Color(0.36f, 0.38f, 0.42f));
            Shader.SetGlobalVector("_FlGroundCol", new Color(0.17f, 0.17f, 0.18f));
            Shader.SetGlobalVector("_FlExposure", new Vector4(1.15f, 0f, 1f, 0f));
        }
        else if (t == Theme.Space)
        {
            // atmosfer yok: sert, beyaz gunes; golge tarafina gezegenden hafif mavi yansir
            sun = new Vector3(-0.46f, 0.8f, -0.24f).normalized;
            Shader.SetGlobalVector("_FlSunCol", new Color(2.05f, 1.96f, 1.84f));
            Shader.SetGlobalVector("_FlSkyCol", new Color(0.17f, 0.21f, 0.33f));
            Shader.SetGlobalVector("_FlHorizonCol", new Color(0.22f, 0.29f, 0.42f));
            Shader.SetGlobalVector("_FlGroundCol", new Color(0.13f, 0.18f, 0.28f));
            Shader.SetGlobalVector("_FlExposure", new Vector4(1.1f, 0f, 1f, 0f));
        }
        else if (t == Theme.Volcano)
        {
            // kul bulutlarinin altindan sicak isik, asagidan lav yansimasi
            sun = new Vector3(0.42f, 0.84f, -0.34f).normalized;
            Shader.SetGlobalVector("_FlSunCol", new Color(2f, 1.72f, 1.46f));
            Shader.SetGlobalVector("_FlSkyCol", new Color(0.33f, 0.28f, 0.29f));
            Shader.SetGlobalVector("_FlHorizonCol", new Color(0.46f, 0.31f, 0.25f));
            Shader.SetGlobalVector("_FlGroundCol", new Color(0.42f, 0.17f, 0.08f));
            Shader.SetGlobalVector("_FlExposure", new Vector4(1.12f, 0f, 1f, 0f));
        }
        else if (t == Theme.Night)
        {
            sun = new Vector3(-0.3f, 0.85f, 0.25f).normalized;
            Shader.SetGlobalVector("_FlSunCol", new Color(0.42f, 0.5f, 0.78f));
            Shader.SetGlobalVector("_FlSkyCol", new Color(0.05f, 0.08f, 0.16f));
            Shader.SetGlobalVector("_FlHorizonCol", new Color(0.12f, 0.14f, 0.24f));
            Shader.SetGlobalVector("_FlGroundCol", new Color(0.06f, 0.06f, 0.08f));
            Shader.SetGlobalVector("_FlExposure", new Vector4(1.25f, 0f, 2.6f, 0f));
        }
        else if (golden)
        {
            sun = new Vector3(0.62f, 0.62f, -0.3f).normalized;
        }
        else if (t == Theme.Ice)
        {
            // alcak kis gunesi: sicak isik, mavi golge; kar patlamadan kabartisi gorunsun
            sun = new Vector3(0.6f, 0.66f, -0.36f).normalized;
            Shader.SetGlobalVector("_FlSunCol", new Color(2f, 1.74f, 1.42f));
            Shader.SetGlobalVector("_FlSkyCol", new Color(0.27f, 0.4f, 0.68f));
            Shader.SetGlobalVector("_FlHorizonCol", new Color(0.42f, 0.54f, 0.74f));
            Shader.SetGlobalVector("_FlGroundCol", new Color(0.42f, 0.5f, 0.64f));
            Shader.SetGlobalVector("_FlExposure", new Vector4(0.74f, 0f, 0.9f, 0f));
        }
        else if (t == Theme.Snow || (generated && t == Theme.Beach))
        {
            Shader.SetGlobalVector("_FlExposure", new Vector4(0.82f, 0f, 0.35f, 0f));
        }
        Shader.SetGlobalVector("_FlSunDir", sun);
        Shader.SetGlobalVector("_FlFogParams", new Vector4(0f, 0f, 1e6f, 0f));
        if (RenderSettings.sun != null)
        {
            RenderSettings.sun.transform.rotation = Quaternion.LookRotation(-sun);
            RenderSettings.sun.shadowStrength = t == Theme.Night ? 0.55f : 0.78f;
            RenderSettings.sun.shadowBias = 0.08f;
            RenderSettings.sun.shadowNormalBias = 0.3f;
        }
    }

    // ------------------------------------------------------------------ kurulum
    public static CarWorld3D Build(Transform parent, Theme theme, int level)
    {
        GameObject go = new GameObject("World3D");
        go.transform.SetParent(parent, false);
        CarWorld3D w = go.AddComponent<CarWorld3D>();
        w._theme = theme;
        w._generated = level >= GeneratedLevels.FirstLevel;
        w._rng = new System.Random(level * 7919 + 13);
        w.Generate();
        return w;
    }

    private void OnDestroy()
    {
        RobotCleanup();
        ArtCleanup();
        for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
    }

    private MeshRenderer Spawn(string name, FlMeshBuilder b, Material m, bool cast)
    {
        if (b.Count == 0) return null;
        Mesh mesh = b.ToMesh(name);
        _meshes.Add(mesh);
        return FlEnv.Spawn(name, transform, mesh, m, 0, cast);
    }

    private float R01() => (float)_rng.NextDouble();
    private float Rr(float a, float b) => a + (b - a) * R01();

    private void Generate()
    {
        if (InSpace) SpacePalette();
        ReadMarkers();
        BuildMask();
        float mn = 99f, mx = -99f;
        for (int j = 0; j < _ny; j++)
        {
            float y = Cy(j);
            if (y < _startY - 0.3f || y > _finishY + 0.6f) continue;
            for (int i = 0; i < _nx; i++) if (_road[Idx(i, j)]) { mn = Mathf.Min(mn, Cx(i)); mx = Mathf.Max(mx, Cx(i)); }
        }
        if (Icy || Volcanic || InSpace) BindSurface();
        if (mx > mn) { RoadMinX = mn - Cell * 0.5f; RoadMaxX = mx + Cell * 0.5f; }

        FlMeshBuilder ground = new FlMeshBuilder();
        FlMeshBuilder road = new FlMeshBuilder();
        FlMeshBuilder curb = new FlMeshBuilder();
        FlMeshBuilder marks = new FlMeshBuilder();
        FlMeshBuilder props = new FlMeshBuilder();
        FlMeshBuilder plants = new FlMeshBuilder();
        FlMeshBuilder flat = new FlMeshBuilder();

        if (_theme == Theme.Beach)
        {
            float right = -9f;
            for (int j = 0; j < _ny; j++) for (int i = 0; i < _nx; i++) if (_road[Idx(i, j)]) right = Mathf.Max(right, Cx(i));
            _shoreX = right + 1.7f;
        }
        Ground(ground);
        Road(road);
        Curbs(curb);
        Markings(marks);
        Finish(props, marks);
        Decor(props, plants, flat);
        if (Robotic) { RobotDetail(marks, props); RobotBackdrop(); }

        Spawn("Ground", ground, _theme == Theme.Water || _theme == Theme.Beach ? FlEnv.Lit : FlEnv.Lit, false);
        Material ice = Icy ? IceSurface() : null;
        Spawn("Road", road, ice != null ? ice : FlEnv.Pavement, false);
        Spawn("Curbs", curb, FlEnv.Lit, true);
        Spawn("Markings", marks, FlEnv.Overlay, false);
        Spawn("GroundDecals", flat, FlEnv.Overlay, false);
        Spawn("Props", props, FlEnv.Lit, true);
        Spawn("Plants", plants, FlEnv.LitTwoSided, true);
        if (_theme == Theme.Water || _theme == Theme.Beach) Water();
        if (Volcanic) LavaSurface();
    }

    // ------------------------------------------------------------------ yol maskesi (2D duvarlardan)
    private int Idx(int i, int j) => j * _nx + i;
    private float Cx(int i) => X0 + (i + 0.5f) * Cell;
    private float Cy(int j) => Y0 + (j + 0.5f) * Cell;
    private int Ix(float x) => Mathf.FloorToInt((x - X0) / Cell);
    private int Iy(float y) => Mathf.FloorToInt((y - Y0) / Cell);

    public bool RoadAt(float x, float y)
    {
        int i = Ix(x), j = Iy(y);
        if (i < 0 || j < 0 || i >= _nx || j >= _ny) return false;
        return _road[Idx(i, j)];
    }

    private float DistAt(float x, float y)
    {
        int i = Ix(x), j = Iy(y);
        if (i < 0 || j < 0 || i >= _nx || j >= _ny) return 999f;
        return _dist[Idx(i, j)];
    }

    private void BuildMask()
    {
        _nx = Mathf.RoundToInt((X1 - X0) / Cell);
        _ny = Mathf.RoundToInt((Y1 - Y0) / Cell);
        _road = new bool[_nx * _ny];
        _dist = new float[_nx * _ny];

        List<List<Vector2>> lines = new List<List<Vector2>>();
        foreach (EdgeCollider2D e in FindObjectsByType<EdgeCollider2D>(FindObjectsSortMode.None))
        {
            if (!e.enabled || e.isTrigger || e.pointCount < 2) continue;
            if (e.name == GeneratedLevels.IslandName)
            {
                Vector2 a0 = e.transform.TransformPoint(e.points[0] + e.offset), a1 = e.transform.TransformPoint(e.points[2] + e.offset);
                _islands.Add(Rect.MinMaxRect(a0.x, a0.y, a1.x, a1.y));
                continue;
            }
            Vector2[] pts = e.points;
            List<Vector2> w = new List<Vector2>(pts.Length);
            for (int i = 0; i < pts.Length; i++) w.Add(e.transform.TransformPoint(pts[i] + e.offset));
            lines.Add(w);
        }
        lines.Sort((a, b) => Length(b).CompareTo(Length(a)));
        if (lines.Count >= 2)
        {
            List<Vector2> a = lines[0], b = lines[1];
            if (a[0].y > a[a.Count - 1].y) a.Reverse();
            if (b[0].y > b[b.Count - 1].y) b.Reverse();
            List<Vector2> poly = new List<Vector2>(a);
            for (int i = b.Count - 1; i >= 0; i--) poly.Add(b[i]);
            float top = Mathf.Max(a[a.Count - 1].y, b[b.Count - 1].y);
            float txl = Mathf.Min(a[a.Count - 1].x, b[b.Count - 1].x), txr = Mathf.Max(a[a.Count - 1].x, b[b.Count - 1].x);
            _topY = top;
            for (int j = 0; j < _ny; j++)
                for (int i = 0; i < _nx; i++)
                {
                    float x = Cx(i), y = Cy(j);
                    bool r = PointInPoly(poly, x, y);
                    // ust uc acik: yol bitisten sonra ekranin disina kadar devam eder
                    if (!r && y > top - 0.06f && x > txl && x < txr) r = true;
                    _road[Idx(i, j)] = r;
                }
        }
        else
        {
            // duvar bulunamazsa: oyuncu ile bitis arasinda duz bir yol
            for (int j = 0; j < _ny; j++)
                for (int i = 0; i < _nx; i++)
                    _road[Idx(i, j)] = Mathf.Abs(Cx(i)) < 1.2f && Cy(j) > -5.4f;
        }
        // ortadaki adaciklar yol degildir
        foreach (Rect r in _islands)
            for (int j = 0; j < _ny; j++)
                for (int i = 0; i < _nx; i++)
                    if (r.Contains(new Vector2(Cx(i), Cy(j)))) _road[Idx(i, j)] = false;
        // yol iki uctan da ekranin disina kadar surer: araba alttan girer, bitisten sonra ustten cikar (sadece gorunus)
        Extend(_startX, _startY - 0.05f, -1);
        Extend(_finishX, _finishY + 0.05f, 1);
        if (Robotic) RobotMask();
        DistanceField(_dist, true);
    }

    /// <summary>x,y noktasindaki yol genisligini dir yonunde haritanin sonuna kadar uzatir.</summary>
    private void Extend(float x, float y, int dir)
    {
        int i0 = Ix(x), j0 = Iy(y);
        if (i0 < 0 || i0 >= _nx || j0 < 0 || j0 >= _ny || !_road[Idx(i0, j0)]) return;
        int a = i0, b = i0;
        while (a > 0 && _road[Idx(a - 1, j0)]) a--;
        while (b < _nx - 1 && _road[Idx(b + 1, j0)]) b++;
        for (int j = j0; j >= 0 && j < _ny; j += dir)
            for (int i = a; i <= b; i++) _road[Idx(i, j)] = true;
    }

    private static float Length(List<Vector2> l)
    {
        float s = 0f;
        for (int i = 1; i < l.Count; i++) s += Vector2.Distance(l[i - 1], l[i]);
        return s;
    }

    private static bool PointInPoly(List<Vector2> p, float x, float y)
    {
        bool c = false;
        for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
        {
            if (((p[i].y > y) != (p[j].y > y)) && (x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y + 1e-9f) + p[i].x)) c = !c;
        }
        return c;
    }

    /// <summary>Uzaklik haritasi (hucre, 3-4 chamfer): toRoad ise yola, degilse (yolun icinde) yol kenarina.</summary>
    private void DistanceField(float[] _dist, bool toRoad)
    {
        const float big = 1e6f;
        for (int k = 0; k < _dist.Length; k++) _dist[k] = _road[k] == toRoad ? 0f : big;
        for (int j = 0; j < _ny; j++)
            for (int i = 0; i < _nx; i++)
            {
                float d = _dist[Idx(i, j)];
                if (i > 0) d = Mathf.Min(d, _dist[Idx(i - 1, j)] + 1f);
                if (j > 0) d = Mathf.Min(d, _dist[Idx(i, j - 1)] + 1f);
                if (i > 0 && j > 0) d = Mathf.Min(d, _dist[Idx(i - 1, j - 1)] + 1.414f);
                if (i < _nx - 1 && j > 0) d = Mathf.Min(d, _dist[Idx(i + 1, j - 1)] + 1.414f);
                _dist[Idx(i, j)] = d;
            }
        for (int j = _ny - 1; j >= 0; j--)
            for (int i = _nx - 1; i >= 0; i--)
            {
                float d = _dist[Idx(i, j)];
                if (i < _nx - 1) d = Mathf.Min(d, _dist[Idx(i + 1, j)] + 1f);
                if (j < _ny - 1) d = Mathf.Min(d, _dist[Idx(i, j + 1)] + 1f);
                if (i < _nx - 1 && j < _ny - 1) d = Mathf.Min(d, _dist[Idx(i + 1, j + 1)] + 1.414f);
                if (i > 0 && j < _ny - 1) d = Mathf.Min(d, _dist[Idx(i - 1, j + 1)] + 1.414f);
                _dist[Idx(i, j)] = d;
            }
    }

    private void ReadMarkers()
    {
        FinishLine fl = FindFirstObjectByType<FinishLine>();
        Collider2D fc = fl != null ? fl.GetComponentInChildren<Collider2D>() : null;
        if (fc != null) { _finishY = fc.bounds.min.y; _finishX = fc.bounds.center.x; }
        TopDownStepMove2D p = FindFirstObjectByType<TopDownStepMove2D>();
        Collider2D pc = p != null ? p.GetComponent<Collider2D>() : null;
        if (pc != null) { _startY = pc.bounds.min.y; _startX = pc.bounds.center.x; }
    }

    // ------------------------------------------------------------------ olcu yardimcilari
    private static Vector3 W(float x, float y, float h = 0f) => new Vector3(x * K, h, y * K);

    /// <summary>
    /// Nesne yolu / arabalari kapatmaz mi: taban dikdortgeni (birim) yoldan en az minD hucre uzakta olmali ve
    /// yuksekligi kadar ekranda yukari kayan bolge de yola degmemeli.
    /// </summary>
    private bool Clear(float x0, float x1, float y0, float y1, float heightM, float minD)
    {
        float y2 = y1 + CarView3D.Shear * heightM / K + 0.12f;
        for (float y = y0; y <= y2 + 1e-4f; y += Cell)
            for (float x = x0; x <= x1 + 1e-4f; x += Cell)
            {
                float d = DistAt(x, y);
                if (d < (y <= y1 ? minD : 1f)) return false;
            }
        return true;
    }

    /// <summary>Verilen tabana konabilecek en yuksek nesne (metre).</summary>
    private float MaxHeight(float x0, float x1, float y1)
    {
        for (float y = y1; y < y1 + 12f; y += Cell)
            for (float x = x0; x <= x1 + 1e-4f; x += Cell)
                if (DistAt(x, y) < 1.5f) return Mathf.Max(0f, (y - y1 - 0.15f) * K / CarView3D.Shear);
        return 60f;
    }

    private bool Overlaps(Rect r)
    {
        for (int i = 0; i < _taken.Count; i++) if (_taken[i].Overlaps(r)) return true;
        return false;
    }

    // ------------------------------------------------------------------ renk paleti
    private Color32 GroundCol
    {
        get
        {
            switch (_theme)
            {
                case Theme.Autumn: return new Color32(132, 122, 62, 255);
                case Theme.City: case Theme.Night: return new Color32(150, 148, 140, 255);
                case Theme.Desert: return new Color32(214, 180, 126, 255);
                case Theme.Snow: case Theme.Ice: return new Color32(236, 240, 246, 255);
                case Theme.Parking: return new Color32(104, 106, 108, 255);
                case Theme.Beach: return new Color32(232, 212, 166, 255);
                case Theme.Water: return new Color32(120, 116, 104, 255);
                default: return new Color32(86, 140, 62, 255);
            }
        }
    }

    private Color32 Asphalt
    {
        get
        {
            switch (_theme)
            {
                case Theme.Desert: return new Color32(98, 92, 86, 255);
                case Theme.Snow: return new Color32(78, 82, 90, 255);
                case Theme.Volcano: return new Color32(68, 64, 68, 255);
                case Theme.Night: return new Color32(54, 56, 62, 255);
                case Theme.City: return new Color32(62, 64, 68, 255);
                case Theme.Parking: return new Color32(66, 68, 72, 255);
                default: return new Color32(70, 72, 76, 255);
            }
        }
    }

    private bool Urban => _theme == Theme.City || _theme == Theme.Night || _theme == Theme.Parking || _theme == Theme.Water;

    // ------------------------------------------------------------------ zemin / yol
    private void Ground(FlMeshBuilder b)
    {
        if (Robotic) { RobotGround(b); return; }
        Color32 g = GroundCol;
        Background = g;
        FlMat m = new FlMat(g, 0.9f, 0f, 0f, FlMat.Ground);
        if (Volcanic) { Background = new Color32(44, 14, 8, 255); return; }      // yolun disi lav (LavaSurface)
        float gy = _theme == Theme.Water ? -1.2f : -0.02f;
        if (_theme == Theme.Water)
        {
            Background = new Color32(20, 70, 90, 255);
            return;     // su yuzeyi ayrica (Water)
        }
        // buyuk zemin + biraz renk lekesi (cim / kum dalgalanmasi)
        float gx1 = _theme == Theme.Beach ? _shoreX : X1 + 6f;
        b.Quad(W(X0 - 6f, Y0 - 6f, gy), W(X0 - 6f, Y1 + 6f, gy), W(gx1, Y1 + 6f, gy), W(gx1, Y0 - 6f, gy), m);
        if (_theme == Theme.Beach)
        {
            // kumsaldan denize inen egim + deniz tabani
            FlMat bed = new FlMat(new Color32(200, 180, 130, 255), 0.9f, 0f, 0f, FlMat.Ground);
            b.Quad(W(gx1, Y0 - 6f, gy), W(gx1, Y1 + 6f, gy), W(gx1 + 1.2f, Y1 + 6f, -1.4f), W(gx1 + 1.2f, Y0 - 6f, -1.4f), bed);
            b.Quad(W(gx1 + 1.2f, Y0 - 6f, -1.4f), W(gx1 + 1.2f, Y1 + 6f, -1.4f), W(X1 + 8f, Y1 + 6f, -1.4f), W(X1 + 8f, Y0 - 6f, -1.4f), bed);
        }
        if (_theme == Theme.Park || _theme == Theme.Autumn || _theme == Theme.Snow || Icy || _theme == Theme.Desert || _theme == Theme.Beach)
        {
            for (int k = 0; k < 40; k++)
            {
                float x = Rr(X0, X1), y = Rr(Y0, Y1);
                if (DistAt(x, y) < 6f || x > _shoreX - 0.5f) continue;
                Color32 c = FlMat.Mix(g, _theme == Theme.Snow || Icy ? new Color32(214, 222, 236, 255) : _theme == Theme.Desert || _theme == Theme.Beach ? new Color32(196, 160, 110, 255) : new Color32(70, 118, 50, 255), Rr(0.3f, 0.7f));
                Blob(b, x, y, Rr(0.5f, 1.4f), gy + 0.008f, new FlMat(c, 0.9f, 0f, 0f, FlMat.Ground));
            }
        }
    }

    private void Blob(FlMeshBuilder b, float x, float y, float r, float h, FlMat m)
    {
        int seg = 14;
        Vector3 c = W(x, y, h);
        int ci = b.Vert(c, Vector3.up, m);
        float ph = R01() * 6.28f;
        for (int k = 0; k <= seg; k++)
        {
            float a = k / (float)seg * Mathf.PI * 2f;
            float rr = r * K * (0.75f + 0.25f * Mathf.Sin(a * 3f + ph));
            b.Vert(c + new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr), Vector3.up, m);
        }
        for (int k = 0; k < seg; k++) b.Tri(ci, ci + 2 + k, ci + 1 + k);
    }

    private void Road(FlMeshBuilder b)
    {
        if (Robotic) { RobotRoad(b); return; }
        FlMat m = new FlMat(Asphalt, 0.85f, 0f, 0f, FlMat.Ground);
        for (int j = 0; j < _ny; j++)
        {
            int i = 0;
            while (i < _nx)
            {
                if (!_road[Idx(i, j)]) { i++; continue; }
                int s = i;
                while (i < _nx && _road[Idx(i, j)]) i++;
                float x0 = X0 + s * Cell, x1 = X0 + i * Cell, y0 = Y0 + j * Cell, y1 = y0 + Cell;
                b.Quad(W(x0, y0), W(x0, y1), W(x1, y1), W(x1, y0), m);
            }
        }
        if (Icy) return;                        // catlak, derinlik ve kar golgelendiricide (Ice.shader)
        // asfalt yamalari / lastik izleri (koyu, ince)
        FlMat patch = new FlMat(FlMat.Mix(Asphalt, new Color32(30, 30, 32, 255), 0.35f), 0.9f, 0f, 0f, FlMat.Ground);
        for (int k = 0; k < 26; k++)
        {
            float x = Rr(-3f, 3f), y = Rr(_startY, _topY);
            if (DistAt(x, y) > 0f || DistAt(x + 0.3f, y) > 0f || DistAt(x - 0.3f, y) > 0f || DistAt(x, y + 0.4f) > 0f || DistAt(x, y - 0.4f) > 0f) continue;
            Blob(b, x, y, Rr(0.12f, 0.3f), 0.003f, patch);
        }
    }

    /// <summary>Bordur (1 hucre) + kaldirim (sehir temalarinda 3 hucre daha); yukseltilmis bloklar ve yan yuzler.</summary>
    private void Curbs(FlMeshBuilder b)
    {
        int walk = Urban ? 4 : (_theme == Theme.Beach || Volcanic ? 2 : 1);
        float h = _theme == Theme.Water ? 0.22f : 0.15f;
        FlMat curb = new FlMat(_theme == Theme.Snow ? new Color32(206, 210, 216, 255) : new Color32(196, 194, 188, 255), 0.75f, 0f, 0f, FlMat.Ground);
        FlMat side = new FlMat(new Color32(168, 165, 158, 255), 0.85f, 0f, 0f, FlMat.Ground);
        FlMat walkM = new FlMat(_theme == Theme.Beach ? new Color32(226, 206, 168, 255) : _theme == Theme.Night ? new Color32(120, 118, 114, 255) : new Color32(172, 166, 156, 255), 0.85f, 0f, 0f, FlMat.Ground);
        if (Icy) { SnowField(b); return; }
        if (Robotic) { curb = InSpace ? new FlMat(166, 178, 202, 0.45f, 0.1f) : Steel; side = DarkSteel; }
        if (Volcanic) { curb = new FlMat(124, 112, 110, 0.9f, 0f, 0f, FlMat.Ground); side = BasaltDark; walkM = Basalt; }
        float bottom = _theme == Theme.Water ? -1.4f : Volcanic ? -4.2f : -0.02f;
        for (int j = 1; j < _ny - 1; j++)
            for (int i = 1; i < _nx - 1; i++)
            {
                float d = _dist[Idx(i, j)];
                if (Volcanic && d > walk + 0.5f && _islands.Exists(r => r.Contains(new Vector2(Cx(i), Cy(j)))))
                {
                    // adacigin ici: lav degil, kaya zemin
                    float ax = X0 + i * Cell, ay = Y0 + j * Cell;
                    b.Quad(W(ax, ay, 0.04f), W(ax, ay + Cell, 0.04f), W(ax + Cell, ay + Cell, 0.04f), W(ax + Cell, ay, 0.04f), BasaltDark);
                    continue;
                }
                if (d <= 0f || d > walk + 0.5f) continue;
                if (Robotic && OnRim(Cx(i), Cy(j))) continue;   // tablanin celik cemberi
                bool isCurb = d < 1.5f;
                float x0 = X0 + i * Cell, x1 = x0 + Cell, y0 = Y0 + j * Cell, y1 = y0 + Cell;
                FlMat top = Volcanic ? VolcanoStone(i, j, isCurb) : isCurb ? curb : walkM;
                b.Quad(W(x0, y0, h), W(x0, y1, h), W(x1, y1, h), W(x1, y0, h), top);
                // yan yuzler: komsu yol ise (bordur yuzu, 0..h), dis taraf ise (h..zemin)
                Side(b, i - 1, j, W(x0, y0, h), W(x0, y1, h), Vector3.left, side, bottom, walk);
                Side(b, i + 1, j, W(x1, y1, h), W(x1, y0, h), Vector3.right, side, bottom, walk);
                Side(b, i, j - 1, W(x1, y0, h), W(x0, y0, h), Vector3.back, side, bottom, walk);
                Side(b, i, j + 1, W(x0, y1, h), W(x1, y1, h), Vector3.forward, side, bottom, walk);
            }
    }

    private void Side(FlMeshBuilder b, int ni, int nj, Vector3 a, Vector3 c, Vector3 outward, FlMat m, float bottom, int walk)
    {
        float nd = _dist[Idx(ni, nj)];
        bool road = nd <= 0f;
        bool outside = nd > walk + 0.5f;
        if (!road && !outside) return;
        float lo = road ? 0f : bottom;
        Vector3 a0 = new Vector3(a.x, lo, a.z), c0 = new Vector3(c.x, lo, c.z);
        b.QuadFacing(a0, a, c, c0, outward, m);
    }

    // ------------------------------------------------------------------ yol cizgileri
    private void Markings(FlMeshBuilder b)
    {
        FlMat white = new FlMat(236, 236, 230, 0.6f);
        FlMat yellow = new FlMat(250, 206, 56, 0.6f);
        if (Icy) white = IceLine;
        FlMat center = Robotic ? Paint : white, park = Robotic ? PaintDim : white;
        float lift = 0.004f;

        // kenar cizgisi: bordurden 0.06 birim iceride
        for (int j = 1; j < _ny - 1; j++)
            for (int i = 1; i < _nx - 1; i++)
            {
                if (!_road[Idx(i, j)]) continue;
                float x0 = X0 + i * Cell, y0 = Y0 + j * Cell;
                if (Cy(j) > _finishY + 0.6f || Cy(j) < _startY - 0.4f) continue;
                if (Icy) continue;              // buzun kenarini kar cizer
                if (Robotic) { PlateEdge(b, i, j, lift, InSpace ? PaintDim : Paint); continue; }
                if (!_road[Idx(i - 1, j)]) Strip(b, x0 + 0.05f, y0, x0 + 0.085f, y0 + Cell, lift, white);
                if (!_road[Idx(i + 1, j)]) Strip(b, x0 + Cell - 0.085f, y0, x0 + Cell - 0.05f, y0 + Cell, lift, white);
                if (!_road[Idx(i, j - 1)]) Strip(b, x0, y0 + 0.05f, x0 + Cell, y0 + 0.085f, lift, white);
                if (!_road[Idx(i, j + 1)] && Cy(j) < _topY - 0.2f) Strip(b, x0, y0 + Cell - 0.085f, x0 + Cell, y0 + Cell - 0.05f, lift, white);
            }

        // orta kesik cizgi (dikey ana yol)
        for (float y = _startY + 0.5f - 0.75f * 10f; y < Y1 - 0.5f; y += 0.75f)
        {
            if ((y < _startY && y + 0.42f > _startY - 0.3f) || (y < _finishY + 0.1f && y + 0.42f > _finishY - 0.3f)) continue;   // damali cizgilerin ustune gelmesin
            if (!RoadAt(0f, y) || !RoadAt(0f, y + 0.45f) || DistAt(0.35f, y) > 0f || DistAt(-0.35f, y) > 0f) continue;
            if (Robotic && (OnRim(0f, y) || OnRim(0f, y + 0.42f))) continue;
            Strip(b, -0.018f, y, 0.018f, y + 0.42f, lift, center);
        }

        // park yerleri: arabalarin baslangic kutularinin etrafinda
        foreach (PuzzleCarController c in FindObjectsByType<PuzzleCarController>(FindObjectsSortMode.None))
        {
            BoxCollider2D box = c.GetComponent<BoxCollider2D>();
            if (box == null) continue;
            Bounds bb = box.bounds;
            // tum park yerleri ayni (beyaz): renkli cerceve oyuncuya "once bunu oyna" gibi yanlis bir ipucu veriyordu
            FlMat lm = park;
            float e = 0.07f, t = 0.028f;
            float x0 = bb.min.x - e, x1 = bb.max.x + e, y0 = bb.min.y - e, y1 = bb.max.y + e;
            Strip(b, x0, y0, x1, y0 + t, lift, lm);
            Strip(b, x0, y1 - t, x1, y1, lift, lm);
            Strip(b, x0, y0, x0 + t, y1, lift, lm);
            Strip(b, x1 - t, y0, x1, y1, lift, lm);
        }

        // baslangic cizgisi (dama)
        Checker(b, _startY - 0.2f, 0.08f, 2, lift);

        // rogar kapaklari (sehir)
        if (Urban)
        {
            FlMat cover = new FlMat(70, 70, 72, 0.5f, 0.5f);
            for (int k = 0; k < 6; k++)
            {
                float x = Rr(-1.8f, 1.8f), y = Rr(_startY + 1f, _finishY - 1f);
                if (DistAt(x, y) > 0f || DistAt(x + 0.2f, y) > 0f || DistAt(x - 0.2f, y) > 0f) continue;
                b.Disc(W(x, y, lift), Vector3.up, 0.28f, 14, cover);
            }
        }
    }

    private static void Strip(FlMeshBuilder b, float x0, float y0, float x1, float y1, float h, FlMat m)
    {
        b.Quad(W(x0, y0, h), W(x0, y1, h), W(x1, y1, h), W(x1, y0, h), m);
    }

    /// <summary>Yol genisliginde dama (siyah-beyaz) bant.</summary>
    private void Checker(FlMeshBuilder b, float y, float sq, int rows, float lift)
    {
        FlMat w = new FlMat(240, 240, 236, 0.6f), k = new FlMat(26, 26, 28, 0.6f);
        float yc = y + sq * rows * 0.5f;
        float xl = -9f, xr = 9f;
        for (float x = -3f; x < 3f; x += Cell) if (RoadAt(x, yc)) { xl = x; break; }
        for (float x = 3f; x > -3f; x -= Cell) if (RoadAt(x, yc)) { xr = x; break; }
        if (xr <= xl) return;
        xl = Mathf.Floor(xl / Cell) * Cell + 0.04f; xr = Mathf.Ceil(xr / Cell) * Cell - 0.04f;
        int n = Mathf.Max(2, Mathf.RoundToInt((xr - xl) / sq));
        float s = (xr - xl) / n;
        for (int r = 0; r < rows; r++)
            for (int i = 0; i < n; i++)
                Strip(b, xl + i * s, y + r * sq, xl + (i + 1) * s, y + (r + 1) * sq, lift, ((i + r) & 1) == 0 ? w : k);
    }

    // ------------------------------------------------------------------ bitis
    private void Finish(FlMeshBuilder props, FlMeshBuilder marks)
    {
        float y = _finishY - 0.2f;
        Checker(marks, y, 0.1f, 2, 0.004f);
        float yc = y + 0.1f;
        float xl = 0f, xr = 0f;
        for (float x = 0f; x > -4f; x -= Cell) { if (!RoadAt(x, yc)) break; xl = x; }
        for (float x = 0f; x < 4f; x += Cell) { if (!RoadAt(x, yc)) break; xr = x; }
        xl -= 0.22f; xr += 0.28f;
        // bitis kemeri: iki direk + ust kiris + dama afis
        float hgt = 4.6f;
        FlMat pole = new FlMat(230, 232, 236, 0.35f, 0.6f);
        FlMat w = new FlMat(244, 244, 240, 0.5f), k = new FlMat(22, 22, 24, 0.5f);
        FlMat red = new FlMat(220, 36, 30, 0.45f, 0f, 0.4f);
        if (Robotic) { pole = Steel; red = Orange; }
        foreach (float x in new[] { xl, xr })
        {
            props.Cylinder(W(x, yc, 0f), W(x, yc, hgt), 0.16f, 0.14f, 12, pole);
            props.Box(W(x, yc, 0f), new Vector3(0.7f, 0.25f, 0.7f), red);
        }
        float span = (xr - xl) * K;
        Vector3 mid = W((xl + xr) * 0.5f, yc, hgt - 0.9f);
        props.Box(mid, new Vector3(span + 0.4f, 1.0f, 0.22f), red);
        int n = Mathf.Max(4, Mathf.RoundToInt(span / 0.5f));
        float cw = span / n;
        for (int i = 0; i < n; i++)
            for (int r = 0; r < 2; r++)
            {
                Vector3 c = new Vector3(xl * K + (i + 0.5f) * cw, hgt - 0.85f + r * 0.4f, yc * K - 0.12f);
                props.Box(c, new Vector3(cw, 0.4f, 0.02f), ((i + r) & 1) == 0 ? w : k);
            }
        if (!Robotic) return;
        // tabla ters donunce kemerin arkasi one gelir: iki yuzu de ayni olsun
        for (int i = 0; i < n; i++)
            for (int r = 0; r < 2; r++)
                props.Box(new Vector3(xl * K + (i + 0.5f) * cw, hgt - 0.85f + r * 0.4f, yc * K + 0.12f), new Vector3(cw, 0.4f, 0.02f), ((i + r) & 1) == 0 ? w : k);
    }

    // ------------------------------------------------------------------ cevre (temaya gore)
    private void Decor(FlMeshBuilder props, FlMeshBuilder plants, FlMeshBuilder flat)
    {
        Islands(props, plants);
        switch (_theme)
        {
            case Theme.Robot:
            case Theme.Space:
                break;      // makineler RobotDetail icinde
            case Theme.City:
            case Theme.Night:
                Buildings(props);
                StreetTrees(plants, props);
                Lamps(props);
                if (_generated) Scatter(props, plants, flat, 0.9f, CityProp); else Scatter(props, plants, flat, 0.9f, Bench);
                break;
            case Theme.Parking:
                ParkingLot(props, flat);
                Lamps(props);
                break;
            case Theme.Volcano:
                VolcanoRim(props);
                Scatter(props, plants, flat, 0.62f, VolcanoProp);
                break;
            case Theme.Ice:
                IceLanterns(props);
                Scatter(props, plants, flat, 0.72f, IceProp);
                break;
            case Theme.Desert:
                Scatter(props, plants, flat, 1.0f, DesertProp);
                break;
            case Theme.Snow:
                SnowBanks(props);
                Scatter(props, plants, flat, 0.9f, SnowProp);
                break;
            case Theme.Beach:
                Scatter(props, plants, flat, 1.1f, BeachProp);
                break;
            case Theme.Water:
                Railings(props);
                Lamps(props);
                break;
            default:
                Scatter(props, plants, flat, 0.85f, ParkProp);
                Lamps(props);
                break;
        }
    }

    /// <summary>
    /// Yol ortasindaki adaciklarin susu (temaya gore). Nesneler, egik kamerada adacigin ustundeki yolu
    /// kapatmayacak kadar alcak tutulur.
    /// </summary>
    private void Islands(FlMeshBuilder props, FlMeshBuilder plants)
    {
        foreach (Rect r in _islands)
        {
            bool alongX = r.width > r.height;
            float len = Mathf.Max(r.width, r.height), wid = Mathf.Min(r.width, r.height);
            int n = Mathf.Max(1, Mathf.RoundToInt((len - 0.1f) / 0.36f));
            for (int k = 0; k < n; k++)
            {
                float t = -len * 0.5f + len * (k + 0.5f) / n;
                float x = r.center.x + (alongX ? t : 0f), y = r.center.y + (alongX ? 0f : t);
                float max = Mathf.Max(0.35f, (r.yMax - y) * K / CarView3D.Shear);   // en fazla yukseklik (m)
                Vector3 p = W(x, y, Urban ? 0.15f : Icy ? SnowH(x, y) - 0.08f : 0.02f);
                if (wid < 0.35f)
                {
                    // ince refuj: reflektorlu dubalar
                    float h = Mathf.Min(0.8f, max);
                    props.Cylinder(p, p + Vector3.up * h, 0.12f, 0.1f, 8, new FlMat(240, 120, 30, 0.5f));
                    props.Cylinder(p + Vector3.up * h * 0.55f, p + Vector3.up * h * 0.75f, 0.125f, 0.115f, 8, new FlMat(245, 245, 245, 0.4f));
                    continue;
                }
                IslandItem(props, plants, p, k, Mathf.Min(1.1f, wid * K * 0.32f), max);
            }
        }
    }

    private void IslandItem(FlMeshBuilder props, FlMeshBuilder plants, Vector3 p, int k, float rad, float max)
    {
        float s = Mathf.Min(rad, max * 0.55f);
        switch (_theme)
        {
            case Theme.Volcano:
                for (int q = 0; q < 3; q++)
                {
                    float a = q * 2.1f + k, h = Mathf.Min(1f, max * 0.8f) * (1f - q * 0.25f);
                    Rock(props, p + new Vector3(Mathf.Cos(a) * s * 0.42f, 0.05f, Mathf.Sin(a) * s * 0.42f), new Vector3(s * 0.62f, h, s * 0.6f), RockSide, RockTop, 0f, 6, 4);
                }
                return;
            case Theme.Robot:
            case Theme.Space:
                RobotIsland(props, p, k, s, max);
                return;
            case Theme.Desert:
                if ((k & 1) == 0)
                    props.Sphere(p + Vector3.up * s * 0.3f, new Vector3(s, s * 0.7f, s * 0.85f), 8, 5, new FlMat(176, 126, 84, 0.95f), 0.4f);
                else
                {
                    float h = Mathf.Min(2.2f, max * 0.9f);
                    FlMat g = new FlMat(new Color32(82, 128, 66, 255), 0.75f, 0f, 0f, FlMat.Plant);
                    plants.Cylinder(p, p + Vector3.up * h, 0.26f, 0.22f, 9, g);
                    plants.Sphere(p + Vector3.up * h, Vector3.one * 0.22f, 8, 5, g);
                }
                return;
            case Theme.Snow:
            case Theme.Ice:
                if ((k & 1) == 0)
                {
                    // kucuk cam
                    float th = Mathf.Min(2.4f, max * 0.95f);
                    if (Icy) { Fir(props, plants, p, Mathf.Min(th, s * 3.2f), FirCol, true); return; }
                    FlMat fir = new FlMat(new Color32(44, 96, 58, 255), 0.85f, 0f, 0f, FlMat.Plant);
                    plants.Cylinder(p, p + Vector3.up * th * 0.65f, s, s * 0.25f, 9, fir);
                    plants.Cylinder(p + Vector3.up * th * 0.45f, p + Vector3.up * th, s * 0.7f, 0.02f, 9, fir);
                    return;
                }
                props.Sphere(p, new Vector3(s * 1.1f, s * 0.7f, s), 10, 6, new FlMat(246, 248, 252, 0.7f), 0.3f);
                return;
            case Theme.Beach:
                if ((k & 1) == 0)
                {
                    props.Sphere(p + Vector3.up * s * 0.25f, new Vector3(s, s * 0.6f, s * 0.8f), 8, 5, new FlMat(188, 178, 160, 0.95f), 0.4f);
                    return;
                }
                break;
        }
        // calilar ve cicekler
        Color32 leaf = _theme == Theme.Autumn ? new Color32(206, 112, 36, 255) : _theme == Theme.Night ? new Color32(48, 92, 52, 255) : new Color32(66, 130, 48, 255);
        plants.Sphere(p + Vector3.up * s * 0.6f, new Vector3(s, s * 0.8f, s), 9, 6, new FlMat(leaf, 0.85f, 0f, 0f, FlMat.Plant), 0.5f);
        Color32[] cols = { new Color32(240, 70, 90, 255), new Color32(250, 210, 60, 255), new Color32(246, 246, 250, 255), new Color32(176, 96, 224, 255) };
        FlMat fm = new FlMat(cols[k % cols.Length], 0.7f, 0f, 0f, FlMat.Plant);
        for (int q = 0; q < 5; q++)
        {
            float a = q * 1.2566f + k;
            plants.Sphere(p + new Vector3(Mathf.Cos(a) * s * 0.8f, s * 0.85f, Mathf.Sin(a) * s * 0.8f), Vector3.one * s * 0.2f, 6, 4, fm);
        }
    }

    /// <summary>Kaldirim susu (51+): ciceklik, kucuk agac, bufe ve seyrek bank; bos yer de birakir.</summary>
    private void CityProp(FlMeshBuilder props, FlMeshBuilder plants, FlMeshBuilder flat, float x, float y)
    {
        float v = R01();
        if (v < 0.3f) return;
        if (v < 0.42f) { Bench(props, plants, flat, x, y); return; }
        if (v < 0.62f)
        {
            Tree(props, plants, x, y, Rr(0.5f, 0.75f), _theme == Theme.Night ? new Color32(52, 98, 56, 255) : new Color32(84, 146, 60, 255), 0);
            return;
        }
        if (v < 0.9f)
        {
            // ciceklik
            if (!Clear(x - 0.32f, x + 0.32f, y - 0.16f, y + 0.16f, 1.1f, 2f)) return;
            Vector3 p = W(x, y);
            props.Box(p, new Vector3(2.1f, 0.5f, 0.95f), new FlMat(150, 98, 66, 0.85f));
            props.Box(p + Vector3.up * 0.5f, new Vector3(1.85f, 0.05f, 0.7f), new FlMat(74, 52, 38, 0.95f));
            Color32[] cols = { new Color32(240, 70, 90, 255), new Color32(250, 210, 60, 255), new Color32(246, 246, 250, 255), new Color32(176, 96, 224, 255) };
            FlMat f = new FlMat(cols[_rng.Next(cols.Length)], 0.7f, 0f, 0f, FlMat.Plant), g = new FlMat(new Color32(66, 124, 48, 255), 0.85f, 0f, 0f, FlMat.Plant);
            for (int k = 0; k < 5; k++)
            {
                Vector3 c = p + new Vector3(-0.72f + k * 0.36f, 0.62f, (k & 1) == 0 ? 0.12f : -0.12f);
                plants.Sphere(c, Vector3.one * 0.25f, 6, 4, g);
                plants.Sphere(c + new Vector3(0f, 0.2f, -0.08f), Vector3.one * 0.14f, 6, 4, f);
            }
            _taken.Add(new Rect(x - 0.35f, y - 0.2f, 0.7f, 0.4f));
            return;
        }
        // bufe
        if (!Clear(x - 0.4f, x + 0.4f, y - 0.35f, y + 0.35f, 2.8f, 2f)) return;
        Vector3 q = W(x, y);
        Color32 roof = R01() < 0.5f ? new Color32(214, 60, 52, 255) : new Color32(38, 132, 150, 255);
        props.Box(q, new Vector3(2.1f, 2.1f, 1.7f), new FlMat(236, 228, 210, 0.8f));
        props.Box(q + new Vector3(0f, 0.9f, -0.86f), new Vector3(1.6f, 0.8f, 0.06f), new FlMat(60, 70, 84, 0.3f, 0.2f));
        props.Box(q + new Vector3(0f, 2.1f, -0.15f), new Vector3(2.6f, 0.22f, 2.3f), new FlMat(roof, 0.7f));
        for (int k = 0; k < 3; k++) props.Box(q + new Vector3(-0.87f + k * 0.87f, 2.33f, -0.15f), new Vector3(0.36f, 0.03f, 2.3f), new FlMat(246, 244, 238, 0.7f));
        _taken.Add(new Rect(x - 0.45f, y - 0.4f, 0.9f, 0.8f));
    }

    private delegate void PropFn(FlMeshBuilder props, FlMeshBuilder plants, FlMeshBuilder flat, float x, float y);

    /// <summary>Bos alanlara jitterli izgarayla nesne serpistirir (yol ve egik kamera kurallarina uyarak).</summary>
    private void Scatter(FlMeshBuilder props, FlMeshBuilder plants, FlMeshBuilder flat, float spacing, PropFn fn)
    {
        for (float y = Y0 + 0.5f; y < Y1 - 0.5f; y += spacing)
            for (float x = X0 + 0.5f; x < X1 - 0.5f; x += spacing)
            {
                float px = x + Rr(-0.35f, 0.35f) * spacing, py = y + Rr(-0.35f, 0.35f) * spacing;
                if ((Icy || Volcanic) && (Mathf.Abs(px) > 5f || py < _startY - 3.5f || py > _finishY + 6.5f)) continue;      // ekrana hic girmeyen yer: bosuna cizilmesin
                if (DistAt(px, py) < (Urban ? 6.5f : 3.5f)) continue;
                if (Overlaps(new Rect(px - 0.3f, py - 0.3f, 0.6f, 0.6f))) continue;
                fn(props, plants, flat, px, py);
            }
    }

    // --- agaclar
    private bool Tree(FlMeshBuilder props, FlMeshBuilder plants, float x, float y, float scale, Color32 leaf, int kind)
    {
        float r = 0.64f * scale;          // tac yaricapi (birim)
        float hgt = (kind == 1 ? 7.5f : 6.2f) * scale;
        if (!Clear(x - r, x + r, y - r, y + r, hgt, 2f))
        {
            scale *= 0.6f; r *= 0.6f; hgt *= 0.6f;
            if (!Clear(x - r, x + r, y - r, y + r, hgt, 2f)) return false;
        }
        _taken.Add(new Rect(x - r, y - r, 2f * r, 2f * r));
        Vector3 p = W(x, y);
        FlMat bark = new FlMat(96, 70, 48, 0.9f);
        FlMat lm = new FlMat(leaf, 0.8f, 0f, 0f, FlMat.Plant);
        if (kind == 1)
        {
            // cam (kozalakli): ust uste koniler, karli ise beyaz uclar
            props.Cylinder(p, p + Vector3.up * 1.2f * scale, 0.22f * scale, 0.18f * scale, 7, bark);
            for (int k = 0; k < 4; k++)
            {
                float y0 = (1.0f + k * 1.45f) * scale, rr = (2.2f - k * 0.45f) * scale;
                plants.Cylinder(p + Vector3.up * y0, p + Vector3.up * (y0 + 2.1f * scale), rr, 0.05f, 9, lm, false, true);
                if (_theme == Theme.Snow)
                    plants.Cylinder(p + Vector3.up * (y0 + 1.25f * scale), p + Vector3.up * (y0 + 2.12f * scale), rr * 0.42f, 0.04f, 9, new FlMat(244, 248, 252, 0.7f), false, true);
            }
        }
        else
        {
            props.Cylinder(p, p + Vector3.up * 2.4f * scale, 0.26f * scale, 0.18f * scale, 7, bark);
            int blobs = 4;
            for (int k = 0; k < blobs; k++)
            {
                float a = k * 2.1f + R01();
                Vector3 o = new Vector3(Mathf.Cos(a) * 0.9f, 3.3f + R01() * 1.1f, Mathf.Sin(a) * 0.9f) * scale;
                float s = Rr(1.3f, 1.8f) * scale;
                Color32 c = FlMat.Mix(leaf, new Color32(255, 255, 220, 255), Rr(0f, 0.12f));
                plants.Sphere(p + o, new Vector3(s, s * 0.85f, s), 9, 6, new FlMat(c, 0.8f, 0f, 0f, FlMat.Plant), 0.6f);
            }
            plants.Sphere(p + Vector3.up * 4.6f * scale, Vector3.one * 1.5f * scale, 9, 6, lm, 0.6f);
        }
        return true;
    }

    private bool Bush(FlMeshBuilder plants, float x, float y, Color32 c, float s)
    {
        if (!Clear(x - 0.42f * s, x + 0.42f * s, y - 0.38f * s, y + 0.38f * s, 1.3f * s, 2f)) return false;
        Vector3 p = W(x, y);
        for (int k = 0; k < 3; k++)
        {
            Vector3 o = new Vector3(Rr(-0.5f, 0.5f), 0.45f, Rr(-0.5f, 0.5f)) * s;
            float r = Rr(0.55f, 0.85f) * s;
            plants.Sphere(p + o, new Vector3(r, r * 0.8f, r), 8, 5, new FlMat(FlMat.Mix(c, new Color32(20, 40, 10, 255), Rr(0f, 0.25f)), 0.85f, 0f, 0f, FlMat.Plant), 0.5f);
        }
        _taken.Add(new Rect(x - 0.25f, y - 0.25f, 0.5f, 0.5f));
        return true;
    }

    private void ParkProp(FlMeshBuilder props, FlMeshBuilder plants, FlMeshBuilder flat, float x, float y)
    {
        float v = R01();
        bool autumn = _theme == Theme.Autumn;
        if (v < 0.55f)
        {
            Color32 leaf = autumn ? (R01() < 0.5f ? new Color32(214, 110, 30, 255) : (R01() < 0.5f ? new Color32(186, 52, 30, 255) : new Color32(226, 176, 40, 255)))
                                  : (R01() < 0.7f ? new Color32(66, 128, 44, 255) : new Color32(98, 150, 52, 255));
            if (Tree(props, plants, x, y, Rr(0.8f, 1.15f), leaf, R01() < 0.15f ? 1 : 0) && autumn)
                for (int k = 0; k < 5; k++) Blob(flat, x + Rr(-0.6f, 0.6f), y + Rr(-0.6f, 0.6f), Rr(0.1f, 0.22f), 0.004f, new FlMat(FlMat.Mix(new Color32(200, 96, 30, 255), new Color32(230, 170, 40, 255), R01()), 0.9f, 0f, 0f, FlMat.Ground));
        }
        else if (v < 0.8f) Bush(plants, x, y, autumn ? new Color32(150, 110, 40, 255) : new Color32(58, 116, 40, 255), Rr(0.8f, 1.2f));
        else if (v < 0.92f)
        {
            // cicek tarhi
            if (!Clear(x - 0.3f, x + 0.3f, y - 0.2f, y + 0.2f, 0.5f, 2f)) return;
            Color32[] cols = { new Color32(240, 70, 90, 255), new Color32(250, 210, 60, 255), new Color32(240, 240, 250, 255), new Color32(170, 90, 220, 255) };
            Color32 col = cols[_rng.Next(cols.Length)];
            for (int k = 0; k < 9; k++)
                plants.Sphere(W(x + Rr(-0.25f, 0.25f), y + Rr(-0.18f, 0.18f), 0.25f), Vector3.one * Rr(0.2f, 0.32f), 6, 4, new FlMat(col, 0.7f, 0f, 0f, FlMat.Plant));
            Blob(flat, x, y, 0.32f, 0.004f, new FlMat(92, 64, 44, 0.95f, 0f, 0f, FlMat.Ground));
        }
        else Bench(props, plants, flat, x, y);
    }

    /// <summary>Zemin lekesi; yola tasmayacak kadar kucultulur.</summary>
    private void Patch(FlMeshBuilder flat, float x, float y, float r, FlMat m)
    {
        r = Mathf.Min(r, (DistAt(x, y) - 2f) * Cell);
        if (r > 0.2f) Blob(flat, x, y, r, 0.004f, m);
    }

    private void Bench(FlMeshBuilder props, FlMeshBuilder plants, FlMeshBuilder flat, float x, float y)
    {
        if (!Clear(x - 0.25f, x + 0.25f, y - 0.1f, y + 0.1f, 1.0f, 2f)) return;
        Vector3 p = W(x, y);
        FlMat wood = new FlMat(150, 100, 60, 0.8f), iron = new FlMat(40, 42, 46, 0.5f, 0.5f);
        props.Box(p + new Vector3(0f, 0.42f, 0f), new Vector3(1.6f, 0.06f, 0.45f), wood);
        props.Box(p + new Vector3(0f, 0.6f, 0.22f), new Vector3(1.6f, 0.4f, 0.05f), wood);
        props.Box(p + new Vector3(-0.7f, 0f, 0f), new Vector3(0.06f, 0.45f, 0.45f), iron);
        props.Box(p + new Vector3(0.7f, 0f, 0f), new Vector3(0.06f, 0.45f, 0.45f), iron);
        _taken.Add(new Rect(x - 0.25f, y - 0.1f, 0.5f, 0.2f));
    }

    private void DesertProp(FlMeshBuilder props, FlMeshBuilder plants, FlMeshBuilder flat, float x, float y)
    {
        float v = R01();
        if (v < 0.35f)
        {
            // saguaro kaktus
            float hgt = Rr(2.8f, 4.6f);
            if (!Clear(x - 0.2f, x + 0.2f, y - 0.1f, y + 0.1f, hgt, 3f)) return;
            FlMat g = new FlMat(FlMat.Mix(new Color32(70, 120, 60, 255), new Color32(110, 140, 70, 255), R01()), 0.75f, 0f, 0f, FlMat.Plant);
            Vector3 p = W(x, y);
            plants.Cylinder(p, p + Vector3.up * hgt, 0.32f, 0.28f, 9, g);
            plants.Sphere(p + Vector3.up * hgt, Vector3.one * 0.28f, 8, 5, g);
            for (int s = -1; s <= 1; s += 2)
            {
                if (R01() < 0.3f) continue;
                float ay = Rr(1.1f, hgt * 0.65f), up = Rr(0.7f, 1.4f);
                Vector3 a0 = p + new Vector3(0f, ay, 0f), a1 = a0 + new Vector3(s * 0.75f, 0f, 0f);
                plants.Cylinder(a0, a1, 0.2f, 0.2f, 7, g);
                plants.Cylinder(a1, a1 + Vector3.up * up, 0.2f, 0.18f, 7, g);
                plants.Sphere(a1 + Vector3.up * up, Vector3.one * 0.18f, 6, 4, g);
            }
            _taken.Add(new Rect(x - 0.3f, y - 0.2f, 0.6f, 0.4f));
        }
        else if (v < 0.65f)
        {
            if (!Clear(x - 0.35f, x + 0.35f, y - 0.25f, y + 0.25f, 1.6f, 2f)) return;
            Vector3 p = W(x, y);
            int n = 1 + _rng.Next(3);
            for (int k = 0; k < n; k++)
            {
                float s = Rr(0.6f, 1.4f);
                props.Sphere(p + new Vector3(Rr(-0.7f, 0.7f), s * 0.3f, Rr(-0.5f, 0.5f)), new Vector3(s, s * 0.62f, s * 0.85f), 8, 5,
                    new FlMat(FlMat.Mix(new Color32(170, 120, 80, 255), new Color32(120, 90, 70, 255), R01()), 0.95f, 0f, 0f, FlMat.Ground), 0.4f);
            }
            _taken.Add(new Rect(x - 0.35f, y - 0.25f, 0.7f, 0.5f));
        }
        else if (v < 0.85f) Bush(plants, x, y, new Color32(140, 128, 70, 255), Rr(0.5f, 0.8f));
        else Patch(flat, x, y, Rr(0.4f, 0.9f), new FlMat(198, 160, 108, 0.95f, 0f, 0f, FlMat.Ground));
    }

    private void SnowProp(FlMeshBuilder props, FlMeshBuilder plants, FlMeshBuilder flat, float x, float y)
    {
        float v = R01();
        if (v < 0.6f) Tree(props, plants, x, y, Rr(0.8f, 1.15f), FlMat.Mix(new Color32(40, 80, 50, 255), new Color32(60, 100, 60, 255), R01()), 1);
        else if (v < 0.7f && Clear(x - 0.2f, x + 0.2f, y - 0.15f, y + 0.15f, 1.9f, 2f))
        {
            // kardan adam
            Vector3 p = W(x, y);
            FlMat snow = new FlMat(246, 248, 252, 0.7f);
            props.Sphere(p + Vector3.up * 0.5f, Vector3.one * 0.55f, 10, 7, snow);
            props.Sphere(p + Vector3.up * 1.2f, Vector3.one * 0.4f, 10, 7, snow);
            props.Sphere(p + Vector3.up * 1.72f, Vector3.one * 0.28f, 10, 7, snow);
            props.Cylinder(p + new Vector3(0f, 1.74f, -0.24f), p + new Vector3(0f, 1.74f, -0.48f), 0.05f, 0.01f, 6, new FlMat(240, 120, 30, 0.6f));
            props.Cylinder(p + Vector3.up * 1.95f, p + Vector3.up * 2.25f, 0.2f, 0.2f, 10, new FlMat(30, 30, 34, 0.5f));
            props.Box(p + new Vector3(0f, 1.42f, 0f), new Vector3(0.62f, 0.12f, 0.62f), new FlMat(200, 40, 40, 0.8f));
            _taken.Add(new Rect(x - 0.2f, y - 0.2f, 0.4f, 0.4f));
        }
        else if (v < 0.85f) Bush(plants, x, y, new Color32(232, 238, 246, 255), Rr(0.7f, 1.1f));
        else Patch(flat, x, y, Rr(0.4f, 1f), new FlMat(216, 226, 240, 0.8f, 0f, 0f, FlMat.Ground));
    }

    private void BeachProp(FlMeshBuilder props, FlMeshBuilder plants, FlMeshBuilder flat, float x, float y)
    {
        if (x > _shoreX - 0.6f) return;
        float v = R01();
        if (v < 0.45f) Palm(props, plants, x, y);
        else if (v < 0.75f && Clear(x - 0.35f, x + 0.35f, y - 0.35f, y + 0.35f, 2.6f, 2f))
        {
            // semsiye + havlu
            Vector3 p = W(x, y);
            Color32[] cols = { new Color32(230, 60, 50, 255), new Color32(40, 140, 220, 255), new Color32(250, 200, 40, 255), new Color32(60, 190, 120, 255) };
            Color32 c = cols[_rng.Next(cols.Length)];
            props.Cylinder(p, p + Vector3.up * 2.3f, 0.04f, 0.04f, 6, new FlMat(230, 230, 230, 0.4f));
            props.Cylinder(p + Vector3.up * 1.95f, p + Vector3.up * 2.55f, 1.3f, 0.06f, 12, new FlMat(c, 0.6f), false, true);
            float a = R01() * 360f;
            flat.Flat(p + new Vector3(0.9f, 0.006f, -0.3f), 0.8f, 1.8f, a, new FlMat(cols[_rng.Next(cols.Length)], 0.9f));
            _taken.Add(new Rect(x - 0.35f, y - 0.35f, 0.7f, 0.7f));
        }
        else if (v < 0.85f) Bush(plants, x, y, new Color32(110, 150, 70, 255), 0.6f);
        else
        {
            props.Sphere(W(x, y, 0.2f), Vector3.one * 0.2f, 10, 7, new FlMat(240, 240, 240, 0.4f, 0f, 0.6f));
            props.Sphere(W(x, y, 0.2f), new Vector3(0.205f, 0.06f, 0.205f), 10, 4, new FlMat(230, 50, 40, 0.4f));
        }
    }

    private void Palm(FlMeshBuilder props, FlMeshBuilder plants, float x, float y)
    {
        float hgt = Rr(5.5f, 7.5f);
        if (!Clear(x - 0.45f, x + 0.45f, y - 0.2f, y + 0.4f, hgt, 3f)) return;
        Vector3 p = W(x, y);
        FlMat bark = new FlMat(140, 112, 80, 0.9f);
        Vector3 lean = new Vector3(Rr(-1f, 1f), 0f, Rr(-0.6f, 0.6f));
        Vector3 prev = p;
        for (int k = 1; k <= 5; k++)
        {
            float u = k / 5f;
            Vector3 q = p + Vector3.up * hgt * u + lean * u * u;
            props.Cylinder(prev, q, 0.24f - u * 0.06f, 0.22f - u * 0.06f, 7, bark);
            prev = q;
        }
        FlMat frond = new FlMat(70, 130, 50, 0.75f, 0f, 0f, FlMat.Plant);
        for (int k = 0; k < 8; k++)
        {
            float a = k * Mathf.PI * 2f / 8f + R01() * 0.3f;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 mid = prev + d * 1.4f + Vector3.up * 0.3f, tip = prev + d * 2.6f - Vector3.up * 0.7f;
            Vector3 side = Vector3.Cross(Vector3.up, d) * 0.45f;
            plants.Quad(prev - side * 0.3f, mid - side, mid + side, prev + side * 0.3f, frond);
            plants.Quad(mid - side, tip, tip, mid + side, frond);
        }
        plants.Sphere(prev, Vector3.one * 0.35f, 6, 4, new FlMat(120, 90, 50, 0.8f));
        _taken.Add(new Rect(x - 0.45f, y - 0.3f, 0.9f, 0.6f));
    }

    private void SnowBanks(FlMeshBuilder props)
    {
        FlMat snow = new FlMat(244, 247, 252, 0.75f, 0f, 0f, FlMat.Ground);
        for (float y = Y0 + 0.4f; y < Y1; y += 0.55f)
            for (float x = X0 + 0.4f; x < X1; x += 0.55f)
            {
                float d = DistAt(x, y);
                if (d < 2.5f || d > 4.5f || R01() < 0.35f) continue;
                if (!Clear(x - 0.25f, x + 0.25f, y - 0.2f, y + 0.2f, 0.7f, 2f)) continue;
                props.Sphere(W(x, y, 0f), new Vector3(Rr(0.9f, 1.4f), Rr(0.45f, 0.7f), Rr(0.9f, 1.4f)), 9, 5, snow, 0.2f);
            }
    }

    // --- sehir: binalar
    private void Buildings(FlMeshBuilder b)
    {
        Color32[] walls = { new Color32(214, 200, 176, 255), new Color32(190, 120, 90, 255), new Color32(170, 180, 190, 255), new Color32(226, 220, 210, 255),
                            new Color32(130, 140, 150, 255), new Color32(200, 170, 120, 255), new Color32(120, 96, 84, 255), new Color32(236, 206, 150, 255) };
        for (int t = 0; t < 420; t++)
        {
            float w = Rr(1.6f, 3.0f), d = Rr(1.6f, 3.2f);
            float x = Rr(X0, X1 - w), y = Rr(Y0, Y1 - d);
            Rect r = new Rect(x, y, w, d);
            if (Overlaps(new Rect(x - 0.15f, y - 0.15f, w + 0.3f, d + 0.3f))) continue;
            bool ok = true;
            for (float yy = y; yy <= y + d && ok; yy += Cell)
                for (float xx = x; xx <= x + w; xx += Cell)
                    if (DistAt(xx, yy) < 6.5f) { ok = false; break; }
            if (!ok) continue;
            float maxH = MaxHeight(x, x + w, y + d);
            if (maxH < 4f) continue;
            float hgt = Mathf.Min(Rr(7f, 24f), maxH);
            _taken.Add(r);
            Color32 wc = walls[_rng.Next(walls.Length)];
            int pp = 2 + _rng.Next(14);
            FlMat facade = new FlMat(new Color32(wc.r, wc.g, wc.b, (byte)(5 * 32 + pp)), 0.7f, 0f, 0.1f, 128);
            FlMat roof = new FlMat(FlMat.Mix(wc, new Color32(60, 60, 64, 255), 0.55f), 0.85f, 0f, 0f, FlMat.Ground);
            Vector3 c = W(x + w * 0.5f, y + d * 0.5f);
            Vector3 size = new Vector3(w * K, hgt, d * K);
            b.Box(c, size, facade, 0f, roof);
            // cati detaylari: parapet + klima / su deposu
            FlMat trim = new FlMat(FlMat.Mix(wc, new Color32(255, 255, 255, 255), 0.25f), 0.8f);
            b.Box(c + new Vector3(0f, hgt, -size.z * 0.5f + 0.12f), new Vector3(size.x, 0.45f, 0.25f), trim);
            b.Box(c + new Vector3(-size.x * 0.5f + 0.12f, hgt, 0f), new Vector3(0.25f, 0.45f, size.z), trim);
            b.Box(c + new Vector3(size.x * 0.5f - 0.12f, hgt, 0f), new Vector3(0.25f, 0.45f, size.z), trim);
            if (R01() < 0.7f) b.Box(c + new Vector3(Rr(-0.3f, 0.3f) * size.x, hgt, Rr(-0.3f, 0.3f) * size.z), new Vector3(1.6f, 1.0f, 1.2f), new FlMat(180, 182, 186, 0.6f, 0.3f));
            // zemin kat tente
            if (R01() < 0.6f) b.Box(c + new Vector3(0f, 2.8f, -size.z * 0.5f - 0.6f), new Vector3(size.x * 0.8f, 0.12f, 1.2f), new FlMat(new Color32((byte)_rng.Next(80, 230), (byte)_rng.Next(40, 160), (byte)_rng.Next(40, 120), 255), 0.7f));
        }
    }

    private void StreetTrees(FlMeshBuilder plants, FlMeshBuilder props)
    {
        for (float y = Y0 + 0.5f; y < Y1; y += 1.5f)
            for (float x = X0 + 0.3f; x < X1; x += 0.3f)
            {
                float d = DistAt(x, y);
                if (d < 5.5f || d > 6.5f || R01() < 0.75f) continue;
                if (Overlaps(new Rect(x - 0.3f, y - 0.3f, 0.6f, 0.6f))) continue;
                if (Tree(props, plants, x, y, 0.7f, new Color32(70, 124, 46, 255), 0))
                    props.Box(W(x, y, 0f), new Vector3(1.2f, 0.18f, 1.2f), new FlMat(120, 116, 108, 0.8f));
                x += 1f;
            }
    }

    private void Lamps(FlMeshBuilder b)
    {
        FlMat pole = new FlMat(54, 58, 64, 0.45f, 0.6f);
        FlMat bulb = new FlMat(255, 236, 190, 0.3f, 0f, 0f, FlMat.Emissive);
        int walk = Urban ? 4 : 1;
        float want = _theme == Theme.Water ? 3.2f : walk + 1.6f;
        for (float y = _startY + 0.6f; y < _finishY + 3f; y += 2.4f)
            foreach (int s in new[] { -1, 1 })
            {
                // yol kenarini bul (yatayda)
                float x = 0f;
                bool found = false;
                for (float xx = 0.05f * s; Mathf.Abs(xx) < 6f; xx += 0.1f * s)
                {
                    float d = DistAt(xx, y);
                    if (d >= want && d < want + 1f) { x = xx; found = true; break; }
                }
                if (!found) continue;
                float hgt = 5.2f;
                if (!Clear(x - 0.06f, x + 0.06f, y - 0.06f, y + 0.06f, hgt, want - 0.5f)) continue;
                Vector3 p = W(x, y);
                b.Cylinder(p, p + Vector3.up * hgt, 0.09f, 0.07f, 7, pole);
                Vector3 arm = p + Vector3.up * hgt + new Vector3(-s * 0.9f, 0f, 0f);
                b.Cylinder(p + Vector3.up * hgt, arm, 0.05f, 0.05f, 5, pole);
                b.Box(arm + Vector3.down * 0.12f, new Vector3(0.5f, 0.14f, 0.24f), pole);
                b.Box(arm + Vector3.down * 0.18f, new Vector3(0.36f, 0.06f, 0.16f), bulb);
            }
    }

    private void Railings(FlMeshBuilder b)
    {
        FlMat post = new FlMat(220, 222, 226, 0.4f, 0.6f);
        for (int j = 1; j < _ny - 1; j++)
            for (int i = 1; i < _nx - 1; i++)
            {
                float d = _dist[Idx(i, j)];
                if (d < 3.5f || d > 4.5f) continue;
                if (((i + j) % 4) != 0) continue;
                float x = Cx(i), y = Cy(j);
                b.Cylinder(W(x, y, 0.22f), W(x, y, 1.15f), 0.04f, 0.04f, 5, post);
                b.Sphere(W(x, y, 1.15f), Vector3.one * 0.07f, 6, 4, post);
            }
    }

    private void ParkingLot(FlMeshBuilder props, FlMeshBuilder flat)
    {
        FlMat line = new FlMat(236, 236, 230, 0.6f);
        const float bw = 0.62f, bd = 1.4f;
        for (float y = Y0 + 0.4f; y < Y1 - bd; y += bd * 2f + 0.9f)
            for (int row = 0; row < 2; row++)
            {
                float yy = y + row * bd;
                for (float x = X0 + 0.3f; x < X1 - bw; x += bw)
                {
                    bool ok = true;
                    for (float a = 0f; a <= bd && ok; a += Cell)
                        for (float bb = 0f; bb <= bw; bb += Cell)
                            if (DistAt(x + bb, yy + a) < 4.5f) { ok = false; break; }
                    if (!ok) continue;
                    Strip(flat, x, yy, x + 0.03f, yy + bd, 0.004f, line);
                    if (R01() < 0.62f)
                    {
                        float hgt = 1.8f;
                        if (!Clear(x + 0.05f, x + bw - 0.05f, yy, yy + bd, hgt, 4f)) continue;
                        string id = TrafficModel("", 1.2f, _rng.Next(0, 1000));
                        if (R01() < 0.2f) id = "t_taxi";
                        if (R01() < 0.08f) id = "t_van";
                        FlModel m = FlModel.Load("Car3D/Models/" + id, false);
                        if (m == null) continue;
                        Bounds bnd = m.Mesh.bounds;
                        float s = (bd - 0.2f) * K / bnd.size.z;
                        MeshRenderer r = FlEnv.Spawn("Parked", transform, m.Mesh, FlEnv.LitTwoSided, 0, true);
                        float yaw = row == 0 ? 180f : 0f;
                        r.transform.localScale = Vector3.one * s;
                        r.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                        r.transform.position = W(x + bw * 0.5f, yy + bd * 0.5f) - r.transform.rotation * (new Vector3(bnd.center.x, bnd.min.y, bnd.center.z) * s);
                    }
                }
            }
    }

    // ------------------------------------------------------------------ su (kanal / deniz)
    private float _shoreX = 99f;

    private void Water()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        if (_theme == Theme.Water)
        {
            FlMat m = new FlMat(new Color32(24, 96, 120, 210), 0.05f, 0f, 0f, FlMat.Water);
            float y = -0.75f;
            b.Quad(W(X0 - 6f, Y0 - 6f, y), W(X0 - 6f, Y1 + 6f, y), W(X1 + 6f, Y1 + 6f, y), W(X1 + 6f, Y0 - 6f, y), m);
            // kiyiya vuran kopuk yerine koyu taslar
            FlMat rock = new FlMat(96, 92, 86, 0.95f, 0f, 0f, FlMat.Ground);
            for (int k = 0; k < 220; k++)
            {
                float x = Rr(X0, X1), yy = Rr(Y0, Y1);
                float d = DistAt(x, yy);
                if (d < 4.6f || d > 5.6f) continue;
                if (!Clear(x - 0.15f, x + 0.15f, yy - 0.1f, yy + 0.1f, 0.6f, 4f)) continue;
                float s = Rr(0.35f, 0.7f);
                b.Sphere(W(x, yy, -0.8f), new Vector3(s, s * 0.7f, s), 7, 4, rock);
            }
            Spawn("WaterSurface", b, FlEnv.Water, false);
            Boats();
        }
        else
        {
            // plaj: saga dogru deniz
            FlMat m = new FlMat(new Color32(30, 150, 170, 160), 0.05f, 0f, 0f, FlMat.Water);
            b.Quad(W(_shoreX, Y0 - 6f, -0.12f), W(_shoreX, Y1 + 6f, -0.12f), W(X1 + 8f, Y1 + 6f, -0.12f), W(X1 + 8f, Y0 - 6f, -0.12f), m);
            Spawn("Sea", b, FlEnv.Water, false);
            FlMeshBuilder foam = new FlMeshBuilder();
            FlMat wet = new FlMat(196, 176, 136, 0.4f, 0f, 0f, FlMat.Ground);
            Strip(foam, _shoreX - 0.45f, Y0 - 3f, _shoreX + 0.02f, Y1 + 3f, 0.002f, wet);
            FlMat white = new FlMat(244, 248, 250, 0.6f);
            for (float y = Y0; y < Y1; y += 0.35f)
                Strip(foam, _shoreX - 0.05f + Mathf.Sin(y * 3.1f) * 0.05f, y, _shoreX + 0.04f + Mathf.Sin(y * 2.3f) * 0.05f, y + 0.36f, 0.006f, white);
            Spawn("Shore", foam, FlEnv.Overlay, false);
        }
    }

    private void Boats()
    {
        string[] ids = { "n_dory", "n_rib", "s_coral", "s_rookie", "n_sailyacht" };
        List<Vector3> placed = new List<Vector3>();            // (x, y, yaricap) birim: tekneler ic ice girmesin
        for (int k = 0; k < 9; k++)
        {
            float x = Rr(X0 + 1f, X1 - 1f), y = Rr(Y0 + 1f, Y1 - 1f);
            if (DistAt(x, y) < 9f) continue;
            string id = ids[_rng.Next(ids.Length)];
            FlModel m = FlModel.Load("Sea/Models/" + id, false);
            if (m == null) continue;
            Bounds bb = m.Mesh.bounds;
            float rad = Mathf.Max(bb.size.x, bb.size.z) * 0.5f / K;   // donuk tekne de bu daireye sigar
            bool hit = false;
            for (int q = 0; q < placed.Count && !hit; q++)
                hit = (new Vector2(placed[q].x - x, placed[q].y - y)).magnitude < placed[q].z + rad + 0.6f;
            if (hit) continue;
            if (!Clear(x - rad, x + rad, y - rad, y + rad, bb.size.y, 8f)) continue;
            placed.Add(new Vector3(x, y, rad));
            MeshRenderer r = FlEnv.Spawn(id, transform, m.Mesh, FlEnv.LitTwoSided, 0, true);
            float yaw = Rr(0f, 360f);
            r.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            r.transform.position = W(x, y, -0.75f - Mathf.Clamp(bb.size.z * 0.03f, 0.2f, 0.5f));
            _bob.Add(r.transform);
        }
    }

    /// <summary>Kucuk canlilik: tekneler dalgada sallanir.</summary>
    public void Tick(float t)
    {
        if (Robotic) RobotTick(t);
        if (Volcanic) VolcanoTick();
        for (int i = 0; i < _bob.Count; i++)
        {
            Transform b = _bob[i];
            if (b == null) continue;
            Vector3 e = b.eulerAngles;
            b.rotation = Quaternion.Euler(Mathf.Sin(t * 0.9f + i) * 2.5f, e.y, Mathf.Cos(t * 0.7f + i * 1.3f) * 3.5f);
        }
    }
}
