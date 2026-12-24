using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Taksi modunun sehri: N x N kavsakli izgara, cift yonlu iki seritli caddeler, isiklar, adi olan binalar (OTEL,
/// HASTANE...). Yol geometrisi de burada: bir arac "dugum + yon + mesafe" ile tanimlanir, kavsaklar yumusak yaydir.
/// Yon: 0 kuzey (+z), 1 dogu (+x), 2 guney, 3 bati. Serit ofseti: orta cizginin sagina metre.
/// </summary>
public sealed class TaxiCity
{
    public const int N = 6;                      // kavsak sayisi (bir kenarda)
    public const float S = 64f;                  // kavsaklar arasi (m)
    public const float RoadHalf = 7f;            // yol yari genisligi
    public const float B = 11f;                  // kavsak kutusunun yarisi: yay burada baslar
    public const float Inner = 1.85f, Outer = 5.15f;   // iki seridin ofseti
    public const float StopLine = S - B - 1.2f;  // kirmizida durulacak yer (kenar uzerinde mesafe)
    public const float SideWalk = RoadHalf + 1.5f;     // yolcunun bekledigi yer

    // isik: 14 sn'lik dongu, komsu kavsaklar ters fazda
    private const float Cycle = 14f, Green = 5.2f, Amber = 1.3f;
    public enum Lamp { Green, Amber, Red }

    public static readonly string[] PlaceNames =
    {
        "HOTEL", "HOSPITAL", "MALL", "STATION", "CINEMA", "UNIVERSITY", "STADIUM", "MUSEUM", "RESTAURANT", "BANK", "THEATER", "MARKET", "SCHOOL", "LIBRARY", "PARK"
    };

    public struct Spot { public int Node, Dir; public float At; public string Place; }

    public readonly Transform Root;
    private readonly System.Random _rng;
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private readonly string[] _place = new string[(N + 1) * (N + 1)];     // blok adi (ic bloklar)
    private readonly GameObject[] _lamps = new GameObject[2 * 2 * 3];     // parite, eksen, renk
    private float _t;

    private float R01() => (float)_rng.NextDouble();
    private float Rr(float a, float b) => a + (b - a) * R01();

    // ------------------------------------------------------------------ izgara
    public static Vector3 Dir(int d) => d == 0 ? Vector3.forward : d == 1 ? Vector3.right : d == 2 ? Vector3.back : Vector3.left;
    public static Vector3 Right(int d) => Dir((d + 1) & 3);
    public static Vector3 NodePos(int n) => new Vector3(n % N * S, 0f, n / N * S);
    public static Vector3 Center => new Vector3((N - 1) * S * 0.5f, 0f, (N - 1) * S * 0.5f);

    /// <summary>Komsu kavsak; sehir disina cikiyorsa -1.</summary>
    public static int Next(int n, int d)
    {
        int x = n % N + (d == 1 ? 1 : d == 3 ? -1 : 0), z = n / N + (d == 0 ? 1 : d == 2 ? -1 : 0);
        return x < 0 || z < 0 || x >= N || z >= N ? -1 : z * N + x;
    }

    public static Vector3 OnEdge(int n, int d, float s, float off) => NodePos(n) + Dir(d) * s + Right(d) * off;

    /// <summary>Kavsak yayi: d yonunden gelip d2 yonune cikis, u 0..1.</summary>
    public static void Junction(int n, int d, int d2, float off, float u, out Vector3 pos, out Vector3 vel)
    {
        Vector3 c = NodePos(n), a = c - Dir(d) * B + Right(d) * off, e = c + Dir(d2) * B + Right(d2) * off;
        if (d == d2) { pos = Vector3.Lerp(a, e, u); vel = e - a; return; }
        bool right = d2 == ((d + 1) & 3);
        Vector3 m = c + Right(d) * off + Dir(d) * (right ? -off : off);
        float k = 1f - u;
        pos = a * (k * k) + m * (2f * k * u) + e * (u * u);
        vel = (m - a) * (2f * k) + (e - m) * (2f * u);
    }

    public Lamp LampFor(int node, int dir)
    {
        int parity = (node % N + node / N) & 1, axis = dir & 1;
        float t = Mathf.Repeat(_t + parity * Cycle * 0.5f + axis * Cycle * 0.5f, Cycle);
        return t < Green ? Lamp.Green : t < Green + Amber ? Lamp.Amber : Lamp.Red;
    }

    public void Tick(float dt)
    {
        _t += dt;
        for (int p = 0; p < 2; p++)
            for (int a = 0; a < 2; a++)
            {
                int on = (int)LampFor(p, a);              // 0 ve 1 numarali kavsaklar iki pariteyi temsil eder
                for (int c = 0; c < 3; c++)
                {
                    GameObject g = _lamps[(p * 2 + a) * 3 + c];
                    if (g != null && g.activeSelf != (c == on)) g.SetActive(c == on);
                }
            }
    }

    // ------------------------------------------------------------------ yolcu / varis noktalari ve rota
    /// <summary>Verilen uzaklik araliginda (kavsak sayisi) rastgele bir kaldirim noktasi. named: adi olan bir yer olsun.</summary>
    public Spot RandomSpot(System.Random rng, int fromNode, int min, int max, bool named, string not = null)
    {
        for (int k = 0; k < 400; k++)
        {
            int n = rng.Next(N * N), d = rng.Next(4);
            if (Next(n, d) < 0) continue;
            int dist = Mathf.Abs(n % N - fromNode % N) + Mathf.Abs(n / N - fromNode / N);
            string place = PlaceAt(n, d);
            bool loose = k > 200;
            if (!loose && (dist < min || dist > max)) continue;
            if (named && (place == null || place == not)) continue;
            return new Spot { Node = n, Dir = d, At = S * 0.5f + (float)(rng.NextDouble() * 12.0 - 6.0), Place = place };
        }
        return new Spot { Node = 0, Dir = 0, At = S * 0.5f, Place = PlaceAt(0, 0) };
    }

    /// <summary>Bu caddenin sagindaki blogun adi.</summary>
    public string PlaceAt(int n, int d)
    {
        int x = n % N + (d == 0 || d == 1 ? 1 : 0), z = n / N + (d == 0 || d == 3 ? 1 : 0);     // blok (i, j): dugum (i-1, j-1) ile (i, j) arasi
        if (d == 1) z = n / N;
        if (d == 2) x = n % N;
        if (d == 3) x = n % N;
        return _place[z * (N + 1) + x];
    }

    /// <summary>
    /// (node, dir) kenarinda giden aracin hedef kenara varmasi icin sirayla kavsaklarda alacagi yonler (U donusu yok).
    /// Arac zaten hedef kenarindaysa ve henuz gecmediyse bos liste.
    /// </summary>
    public static List<int> Route(int node, int dir, float s, Spot to)
    {
        List<int> path = new List<int>();
        if (node == to.Node && dir == to.Dir && s < to.At - 14f) return path;
        const int M = N * N * 4;
        float[] cost = new float[M];
        int[] prev = new int[M];
        bool[] done = new bool[M];
        for (int i = 0; i < M; i++) { cost[i] = float.MaxValue; prev[i] = -2; }
        // durum = kenar (baslangic dugumu, yon); baslangic: su anki kenar
        int start = node * 4 + dir, goal = to.Node * 4 + to.Dir;
        List<int> open = new List<int>();
        void Push(int from, float c)
        {
            int at = Next(from / 4, from & 3);
            if (at < 0) return;
            for (int nd = 0; nd < 4; nd++)
            {
                if (nd == ((from + 2) & 3) || Next(at, nd) < 0) continue;
                int st = at * 4 + nd;
                float nc = c + 1f + (nd == (from & 3) ? 0f : 0.35f);
                if (nc >= cost[st]) continue;
                cost[st] = nc; prev[st] = from;
                if (!open.Contains(st)) open.Add(st);
            }
        }
        Push(start, 0f);
        while (open.Count > 0)
        {
            int bi = 0;
            for (int i = 1; i < open.Count; i++) if (cost[open[i]] < cost[open[bi]]) bi = i;
            int cur = open[bi];
            open.RemoveAt(bi);
            if (done[cur]) continue;
            done[cur] = true;
            if (cur == goal) break;
            Push(cur, cost[cur]);
        }
        if (prev[goal] == -2) return path;
        int walk = goal, guard = 0;
        while (guard++ < M)
        {
            path.Insert(0, walk & 3);
            walk = prev[walk];
            if (walk == start) break;
        }
        return path;
    }

    // ------------------------------------------------------------------ kurulum
    public TaxiCity(Transform parent, int seed)
    {
        _rng = new System.Random(seed);
        Root = new GameObject("City").transform;
        Root.SetParent(parent, false);
        NameBlocks();
        Roads();
        for (int j = 0; j <= N; j++)
            for (int i = 0; i <= N; i++) Block(i, j);
        Lights();
        Tick(0f);
    }

    public void Dispose()
    {
        foreach (Mesh m in _meshes) if (m != null) Object.Destroy(m);
        _meshes.Clear();
    }

    private MeshRenderer Spawn(string name, FlMeshBuilder b, Material m, bool cast)
    {
        if (b.Count == 0) return null;
        Mesh mesh = b.ToMesh(name);
        _meshes.Add(mesh);
        return FlEnv.Spawn(name, Root, mesh, m, 0, cast);
    }

    private void NameBlocks()
    {
        List<int> inner = new List<int>();
        for (int j = 1; j < N; j++) for (int i = 1; i < N; i++) inner.Add(j * (N + 1) + i);
        foreach (string p in PlaceNames)
        {
            int k = _rng.Next(inner.Count);
            _place[inner[k]] = p;
            inner.RemoveAt(k);
        }
    }

    private void Roads()
    {
        FlMeshBuilder ground = new FlMeshBuilder(), road = new FlMeshBuilder(), marks = new FlMeshBuilder();
        float len = (N - 1) * S;
        Vector3 c = Center;
        ground.Flat(c + Vector3.down * 0.06f, len + 700f, len + 700f, 0f, new FlMat(104, 146, 82, 0.95f, 0f, 0f, FlMat.Ground));
        FlMat asphalt = new FlMat(64, 66, 72, 0.85f, 0f, 0f, FlMat.Ground), white = new FlMat(236, 236, 230, 0.6f), yellow = new FlMat(248, 196, 44, 0.55f);
        for (int k = 0; k < N; k++)
        {
            float p = k * S;
            road.Flat(new Vector3(p, 0f, len * 0.5f), RoadHalf * 2f, len + RoadHalf * 2f, 0f, asphalt);
            for (int q = 0; q < N - 1; q++) road.Flat(new Vector3(q * S + S * 0.5f, 0f, p), S - RoadHalf * 2f, RoadHalf * 2f, 0f, asphalt);
        }
        for (int n = 0; n < N * N; n++)
            for (int d = 0; d < 4; d++)
            {
                if (Next(n, d) < 0) continue;
                float yaw = d * 90f;
                if (d < 2)
                {
                    foreach (float o in new[] { -0.16f, 0.16f }) marks.Flat(OnEdge(n, d, S * 0.5f, o) + Vector3.up * 0.004f, 0.13f, S - B * 2f, yaw, yellow);
                }
                for (float s = B + 2f; s < S - B - 3f; s += 6f) marks.Flat(OnEdge(n, d, s + 1.3f, 3.5f) + Vector3.up * 0.004f, 0.13f, 2.6f, yaw, white);
                marks.Flat(OnEdge(n, d, S - B - 0.1f, 3.5f) + Vector3.up * 0.004f, 6.4f, 0.4f, yaw, white);
                // yaya gecidi (kenarin iki ucunda)
                foreach (float s in new[] { 9f, S - 9f })
                    for (float o = 0.5f; o < RoadHalf - 0.3f; o += 1.1f) marks.Flat(OnEdge(n, d, s, o) + Vector3.up * 0.004f, 0.55f, 2.6f, yaw, white);
            }
        Spawn("Ground", ground, FlEnv.Lit, false);
        Spawn("Road", road, FlEnv.Pavement, false);
        Spawn("Marks", marks, FlEnv.Overlay, false);
    }

    private static readonly Color32[] Walls =
    {
        new Color32(226, 196, 160, 255), new Color32(206, 120, 96, 255), new Color32(168, 192, 208, 255), new Color32(232, 214, 184, 255),
        new Color32(150, 164, 186, 255), new Color32(214, 160, 120, 255), new Color32(188, 204, 186, 255), new Color32(222, 222, 216, 255)
    };
    private static readonly Color32[] Signs = { new Color32(222, 62, 66, 255), new Color32(36, 120, 214, 255), new Color32(32, 158, 110, 255), new Color32(236, 146, 30, 255), new Color32(132, 78, 190, 255) };

    private void Block(int i, int j)
    {
        const float half = S * 0.5f - RoadHalf;
        Vector3 c = new Vector3((i - 0.5f) * S, 0f, (j - 0.5f) * S);
        bool ring = i == 0 || j == 0 || i == N || j == N;
        string place = _place[j * (N + 1) + i];
        FlMeshBuilder b = new FlMeshBuilder(), plants = new FlMeshBuilder(), flat = new FlMeshBuilder();
        FlMat walk = new FlMat(176, 172, 164, 0.85f, 0f, 0f, FlMat.Ground), curb = new FlMat(206, 204, 198, 0.8f), grass = new FlMat(98, 156, 74, 0.95f, 0f, 0f, FlMat.Ground);
        b.Box(c, new Vector3(half * 2f, 0.16f, half * 2f), curb, 0f, walk);
        bool park = place == "PARK" || (place == null && !ring && R01() < 0.35f);
        if (park)
        {
            b.Flat(c + Vector3.up * 0.18f, half * 2f - 10f, half * 2f - 10f, 0f, grass);
            b.Flat(c + Vector3.up * 0.19f, 3f, half * 2f - 10f, 0f, walk);
            b.Flat(c + Vector3.up * 0.19f, half * 2f - 10f, 3f, 0f, walk);
            FlMat stone = new FlMat(206, 206, 202, 0.6f), water = new FlMat(86, 168, 214, 0.12f, 0f, 0.5f);
            b.Cylinder(c, c + Vector3.up * 0.8f, 4f, 4f, 20, stone);
            b.Disc(c + Vector3.up * 0.82f, Vector3.up, 3.5f, 20, water);
            b.Cylinder(c, c + Vector3.up * 2.2f, 0.5f, 0.35f, 10, stone);
            for (int k = 0; k < 14; k++)
            {
                Vector3 p = c + new Vector3(Rr(4f, half - 7f) * (R01() < 0.5f ? -1f : 1f), 0.16f, Rr(4f, half - 7f) * (R01() < 0.5f ? -1f : 1f));
                Tree(b, plants, p, Rr(0.8f, 1.25f));
            }
        }
        else
        {
            // 3 x 3 hucre: koseler acik (kavsakta gorus), kenarlar ve orta bina
            const float cell = 13.2f;
            for (int u = -1; u <= 1; u++)
                for (int v = -1; v <= 1; v++)
                {
                    Vector3 p = c + new Vector3(u * cell, 0.16f, v * cell);
                    if (u != 0 && v != 0)
                    {
                        if (R01() < 0.7f) Tree(b, plants, p + new Vector3(Rr(-1f, 1f), 0f, Rr(-1f, 1f)), Rr(0.75f, 1f));
                        continue;
                    }
                    bool mid = u == 0 && v == 0;
                    float h = mid ? Rr(20f, 38f) : Rr(8f, 17f), w = cell - (mid ? 0f : Rr(0.6f, 2f));
                    Color32 w0 = Walls[_rng.Next(Walls.Length)];
                    // 128: pencereli duvar (alfa pencere duzeni)
                    b.Box(p, new Vector3(w, h, w), new FlMat(new Color32(w0.r, w0.g, w0.b, (byte)(5 * 32 + _rng.Next(2, 14))), 0.7f, 0f, 0.1f, 128), 0f, new FlMat(FlMat.Mix(w0, new Color32(70, 70, 76, 255), 0.55f), 0.85f));
                    b.Box(p + new Vector3(Rr(-3f, 3f), h, Rr(-3f, 3f)), new Vector3(2.4f, 1.3f, 1.8f), new FlMat(150, 154, 160, 0.6f));
                    if (!mid) ShopFront(b, p, u, v, w, place);
                }
        }
        // sokak lambalari ve kaldirim agaclari
        FlMat pole = new FlMat(88, 94, 104, 0.45f, 0.4f), lamp = new FlMat(255, 240, 204, 0.3f);
        for (int d = 0; d < 4; d++)
        {
            Vector3 o = Dir(d), r = Right(d);
            foreach (float a in new[] { -12f, 12f })
            {
                Vector3 p = c + o * (half - 0.7f) + r * a;
                b.Cylinder(p, p + Vector3.up * 6.4f, 0.09f, 0.07f, 6, pole);
                b.Cylinder(p + Vector3.up * 6.4f, p + Vector3.up * 6.6f + o * 1.4f, 0.06f, 0.05f, 5, pole);
                b.Box(p + Vector3.up * 6.5f + o * 1.6f, new Vector3(0.35f, 0.12f, 0.35f), lamp);
            }
            if (place == "PARK") Sign(b, c + o * (half - 6f), o, r, place, 9f, 0.4f);
        }
        Spawn("Block", b, FlEnv.Lit, true);
        Spawn("Plants", plants, FlEnv.LitTwoSided, true);
        Spawn("Flat", flat, FlEnv.Overlay, false);
    }

    private void ShopFront(FlMeshBuilder b, Vector3 p, int u, int v, float w, string place)
    {
        Vector3 o = new Vector3(u, 0f, v), r = new Vector3(o.z, 0f, -o.x);
        float yaw = Mathf.Atan2(o.x, o.z) * Mathf.Rad2Deg;
        Color32 sc = Signs[place != null ? SignIndex(place) : _rng.Next(Signs.Length)];
        Vector3 f = p + o * (w * 0.5f);
        b.Box(f + o * 0.04f, new Vector3(w * 0.86f, 2.7f, 0.1f), new FlMat(44, 62, 82, 0.15f, 0.2f, 0.6f), yaw);                  // vitrin
        b.Box(f + o * 0.09f, new Vector3(1.6f, 2.4f, 0.1f), new FlMat(206, 214, 220, 0.3f), yaw);                                // kapi
        b.Box(f + o * 0.9f + Vector3.up * 2.9f, new Vector3(w * 0.9f, 0.22f, 1.8f), new FlMat(sc, 0.6f), yaw);                   // tente
        if (place != null) Sign(b, f + Vector3.up * 3.6f, o, r, place, w * 0.92f, 0f);
    }

    private void Sign(FlMeshBuilder b, Vector3 at, Vector3 o, Vector3 r, string place, float width, float post)
    {
        float yaw = Mathf.Atan2(o.x, o.z) * Mathf.Rad2Deg;
        Color32 sc = Signs[SignIndex(place)];
        if (post > 0f) foreach (float s in new[] { -0.42f, 0.42f }) b.Cylinder(at + r * width * s, at + r * width * s + Vector3.up * 2.4f, 0.12f, 0.12f, 6, new FlMat(90, 96, 106, 0.5f));
        Vector3 bc = at + Vector3.up * (post > 0f ? 2.2f : 0f) + o * 0.2f;
        b.Box(bc, new Vector3(width, 2.2f, 0.25f), new FlMat(sc, 0.5f), yaw);
        GameObject g = new GameObject("Sign_" + place);
        g.transform.SetParent(Root, false);
        g.transform.SetPositionAndRotation(bc + Vector3.up * 1.1f + o * 0.16f, Quaternion.LookRotation(-o));
        TextMeshPro t = g.AddComponent<TextMeshPro>();
        TMP_FontAsset font = UIKit.Font;
        if (font != null) t.font = font;
        t.text = Loc.T(place, font);
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.enableAutoSizing = true;
        t.fontSizeMin = 4f;
        t.fontSizeMax = 17f;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(width - 0.8f, 2f);
    }

    public static int SignIndex(string place) => Mathf.Max(0, System.Array.IndexOf(PlaceNames, place)) % Signs.Length;
    public static Color32 PlaceColor(string place) => Signs[SignIndex(place)];

    private void Tree(FlMeshBuilder b, FlMeshBuilder plants, Vector3 p, float s)
    {
        b.Cylinder(p, p + Vector3.up * 2.2f * s, 0.2f * s, 0.14f * s, 6, new FlMat(104, 76, 52, 0.9f));
        FlMat leaf = new FlMat(FlMat.Mix(new Color32(70, 136, 56, 255), new Color32(112, 164, 66, 255), R01()), 0.85f, 0f, 0f, FlMat.Plant);
        for (int k = 0; k < 3; k++)
        {
            float a = k * 2.1f + s * 5f;
            plants.Sphere(p + new Vector3(Mathf.Cos(a) * 0.7f, 2.9f + k * 0.35f, Mathf.Sin(a) * 0.7f) * s, Vector3.one * 1.35f * s, 9, 6, leaf);
        }
    }

    /// <summary>Isik direkleri tek agda; yanan lambalar 12 ortak agda (parite x eksen x renk) acilip kapanir.</summary>
    private void Lights()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMeshBuilder[] on = new FlMeshBuilder[12];
        for (int k = 0; k < 12; k++) on[k] = new FlMeshBuilder();
        FlMat pole = new FlMat(74, 80, 90, 0.45f, 0.4f), box = new FlMat(30, 34, 42, 0.6f), off = new FlMat(54, 56, 62, 0.5f);
        FlMat[] col = { new FlMat(70, 255, 120, 0.4f, 0f, 0f, FlMat.Emissive), new FlMat(255, 186, 40, 0.4f, 0f, 0f, FlMat.Emissive), new FlMat(255, 62, 48, 0.4f, 0f, 0f, FlMat.Emissive) };
        for (int n = 0; n < N * N; n++)
            for (int d = 0; d < 4; d++)
            {
                if (Next(n, (d + 2) & 3) < 0) continue;             // bu yonden gelen yol yok
                Vector3 c = NodePos(n), f = Dir(d), r = Right(d);
                int g = (((n % N + n / N) & 1) * 2 + (d & 1)) * 3;
                // karsi kosede, yolun ustune uzanan kol
                Vector3 foot = c + f * (RoadHalf + 1.2f) + r * (RoadHalf + 1.2f), head = c + f * (RoadHalf + 1.2f) + r * 3.5f + Vector3.up * 5.2f;
                b.Cylinder(foot, foot + Vector3.up * 6.6f, 0.15f, 0.12f, 8, pole);
                b.Cylinder(foot + Vector3.up * 6.4f, head + Vector3.up * 1.2f, 0.09f, 0.08f, 6, pole);
                Housing(b, on, g, head, f, 1f, box, off, col);
                // durma cizgisinin yaninda alcak ikinci isik
                Vector3 near = c - f * (B + 0.4f) + r * (RoadHalf + 0.6f);
                b.Cylinder(near, near + Vector3.up * 2.4f, 0.08f, 0.08f, 6, pole);
                Housing(b, on, g, near + Vector3.up * 2.4f, f, 0.72f, box, off, col);
            }
        Spawn("LightPoles", b, FlEnv.Lit, true);
        for (int k = 0; k < 12; k++)
        {
            MeshRenderer m = Spawn("Lamp" + k, on[k], FlEnv.Lit, false);
            _lamps[k] = m != null ? m.gameObject : null;
        }
    }

    private static void Housing(FlMeshBuilder b, FlMeshBuilder[] on, int g, Vector3 p, Vector3 fwd, float s, FlMat box, FlMat off, FlMat[] col)
    {
        float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        b.Box(p, new Vector3(0.62f, 1.75f, 0.4f) * s, box, yaw);
        for (int c = 0; c < 3; c++)
        {
            Vector3 l = p + Vector3.up * (0.33f + c * 0.54f) * s - fwd * 0.2f * s;
            b.Disc(l - fwd * 0.01f, -fwd, 0.2f * s, 12, off);
            on[g + c].Sphere(l - fwd * 0.02f, new Vector3(0.25f, 0.25f, 0.25f) * s, 10, 7, col[c]);
        }
    }
}
