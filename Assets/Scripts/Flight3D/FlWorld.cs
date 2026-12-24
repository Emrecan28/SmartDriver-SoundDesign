using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SKY CAREER 3D dunyasi: tropik ada (dag sirti, kumsallar, ormanlar, kasaba), cevre adacıklar, okyanus,
/// gokyuzu kubbesi ve kumulus bulutlari. Arazi yuksekligi bir izgarada tutulur; fizik ayni izgaradan okur
/// (gorunen zemin ile tekerlek temasi birebir ayni).
/// </summary>
public sealed class FlWorld : MonoBehaviour
{
    public const float Cell = 64f;
    public const int Cells = 288;                 // 288 * 64 = 18.4 km
    public const float Half = Cells * Cell * 0.5f;
    public const int ChunkCells = 32;

    // Ince izgara: oyunun gectigi bolge (havalimani, liman, kiyilar, kasabalar) 16 m'lik izgarayla kurulur.
    // Kiyilar, kumsallar ve rihtimlar keskin ve dogru cikar; fizik (tekerlek / tekne) ayni ince izgaradan okur.
    public const float FineCell = 16f;
    public const int FineCI0 = 2, FineCI1 = 6, FineCJ0 = 3, FineCJ1 = 6;            // kaba parca araligi (x: 2..5, z: 3..5)
    public const int FinePerChunk = 128;                                           // 2048 m / 16 m
    public const float FX0 = -Half + FineCI0 * ChunkCells * Cell, FX1 = -Half + FineCI1 * ChunkCells * Cell;
    public const float FZ0 = -Half + FineCJ0 * ChunkCells * Cell, FZ1 = -Half + FineCJ1 * ChunkCells * Cell;
    private const float FineBlend = 192f;                                          // kenarda kaba araziye yumusak gecis
    private float[] _hf;
    private int _fnx, _fnz;

    public static FlWorld Instance { get; private set; }

    public FlAirport Airport { get; private set; }

    private float[] _h;                          // (Cells+1)^2
    private Transform _sky;
    private bool _harborBoats;
    public SeHarbor Harbor { get; private set; }
    private Camera _cam;
    private readonly List<Mesh> _meshes = new List<Mesh>();

    // ------------------------------------------------------------------ kurulum
    public static FlWorld Build(Transform parent, Camera cam, bool harborBoats = false)
    {
        GameObject go = new GameObject("FlWorld");
        go.transform.SetParent(parent, false);
        FlWorld w = go.AddComponent<FlWorld>();
        Instance = w;
        w._cam = cam;
        w._harborBoats = harborBoats;
        w.Generate();
        return w;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        FlSea.Set(0f, 0f);                // menu vb. sahnelerde su sakin (dalga saati artik ilerlemiyor)
        for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
    }

    private void Generate()
    {
        Random.State old = Random.state;
        Random.InitState(7341);
        FlSea.Set(0.35f, 0.25f);
        FlSea.Tick();
        BuildHeights();
        BuildFineHeights();
        BuildTerrainMeshes();
        BuildOcean();
        Airport = FlAirport.Build(transform, this);
        Harbor = SeHarbor.Build(transform, this, _harborBoats);
        // yerlesim once (agaclar evlerin icine dusmesin): iki kasaba buyutuldu, adaciklara koyler, kiyiya villa obalari
        BuildTown(new Vector2(2300f, -2900f), 110, 0.0f);
        BuildTown(new Vector2(-1700f, 2600f), 64, 25f);
        BuildIsletVillages();
        BuildCoastHamlets();
        BuildVegetation();
        BuildBeaches();
        BuildClouds();
        BuildSky();
        FlLife.Create(transform, this, _cam);
        Random.state = old;
    }

    private Mesh Keep(Mesh m) { _meshes.Add(m); return m; }

    // ------------------------------------------------------------------ yukseklik
    private static float Fbm(float x, float z, int oct, float lac = 2.03f, float gain = 0.5f)
    {
        float a = 1f, f = 1f, s = 0f, n = 0f;
        for (int i = 0; i < oct; i++)
        {
            s += a * (Mathf.PerlinNoise(x * f + 31.7f * i, z * f - 17.3f * i) - 0.5f);
            n += a;
            a *= gain; f *= lac;
        }
        return s / n * 2f;                                    // ~[-1,1]
    }

    private static float Ridged(float x, float z, int oct)
    {
        float a = 1f, f = 1f, s = 0f, n = 0f;
        for (int i = 0; i < oct; i++)
        {
            float v = 1f - Mathf.Abs(Mathf.PerlinNoise(x * f + 11.1f * i, z * f + 5.7f * i) * 2f - 1f);
            s += a * v * v; n += a;
            a *= 0.5f; f *= 2.1f;
        }
        return s / n;                                        // [0,1]
    }

    private static float Blob(float x, float z, float cx, float cz, float rx, float rz, float rotDeg)
    {
        float r = rotDeg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        float dx = x - cx, dz = z - cz;
        float u = (dx * c - dz * s) / rx, v = (dx * s + dz * c) / rz;
        return Mathf.Sqrt(u * u + v * v);
    }

    /// <summary>Analitik arazi (izgaraya orneklenmeden once).</summary>
    private static float RawHeight(float x, float z)
    {
        float wob = Fbm(x * 0.00035f, z * 0.00035f, 4) * 0.22f;
        // ana ada
        float d = Blob(x, z, 600f, 700f, 3500f, 6300f, 14f) + wob;
        float h = Mathf.Lerp(-55f, 4f, Mathf.InverseLerp(1.18f, 0.93f, d));
        float land = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.96f, 0.62f, d));
        h += land * (18f + 70f * (Fbm(x * 0.0011f, z * 0.0011f, 5) * 0.5f + 0.5f));
        // dag sirti (dogu)
        float m1 = Blob(x, z, 2500f, 2900f, 1400f, 3300f, 18f);
        h += Mathf.Exp(-m1 * m1 * 2.2f) * 900f * (0.55f + 0.6f * Ridged(x * 0.0009f, z * 0.0009f, 5));
        float m2 = Blob(x, z, -1900f, 5000f, 900f, 1300f, -10f);
        h += Mathf.Exp(-m2 * m2 * 2.5f) * 240f * (0.6f + 0.5f * Ridged(x * 0.0012f + 3f, z * 0.0012f, 4));
        // cevre adaciklari
        h = Mathf.Max(h, Islet(x, z, -6200f, -2600f, 1900f, 330f));
        h = Mathf.Max(h, Islet(x, z, 5600f, -6100f, 1300f, 190f));
        h = Mathf.Max(h, Islet(x, z, -3600f, 7900f, 950f, 26f));
        h = Mathf.Max(h, Islet(x, z, 6900f, 5200f, 800f, 120f));
        // yaklasma koridorlari (her iki pist ucu): suzulus yolunun altinda arazi alcak kalsin
        float cx = Mathf.Abs(x);
        if (cx < 1500f && Mathf.Abs(z) > FlAirport.RwyHalfLen)
        {
            float along = Mathf.Abs(z) - FlAirport.RwyHalfLen;
            float cap = 2f + along * Mathf.Tan(1.6f * Mathf.Deg2Rad) + cx * 0.06f;
            float k = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(500f, 1500f, cx));
            if (h > cap) h = Mathf.Lerp(h, cap, k);
        }
        // liman: rihtim duzlugu, liman havuzu ve giris kanali
        h = SeHarbor.ShapeTerrain(x, z, h);
        // havalimani duzlugu
        float f = AirportMask(x, z);
        h = Mathf.Lerp(h, FlAirport.Elev - 0.25f, f);
        return h;
    }

    private static float Islet(float x, float z, float cx, float cz, float r, float peak)
    {
        if (Blob(x, z, cx, cz, r, r * 0.8f, 30f) > 1.6f) return -55f;          // uzak: hesap yok (hiz)
        float d = Blob(x, z, cx, cz, r, r * 0.8f, 30f) + Fbm(x * 0.0009f + 7f, z * 0.0009f, 3) * 0.25f;
        float h = Mathf.Lerp(-55f, 3f, Mathf.InverseLerp(1.2f, 0.95f, d));
        float inner = Mathf.Clamp01(1f - d);
        return h + inner * inner * peak * (0.7f + 0.5f * Ridged(x * 0.002f, z * 0.002f, 3));
    }

    /// <summary>Havalimani duzlestirme bolgesi (1 = tam duz).</summary>
    public static float AirportMask(float x, float z)
    {
        float dx = Mathf.Max(0f, Mathf.Max(-260f - x, x - 760f));
        float dz = Mathf.Max(0f, Mathf.Abs(z) - 1750f);
        float d = Mathf.Sqrt(dx * dx + dz * dz);
        return 1f - Mathf.SmoothStep(0f, 1f, d / 450f);
    }

    private void BuildHeights()
    {
        int n = Cells + 1;
        _h = new float[n * n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
                _h[j * n + i] = RawHeight(-Half + i * Cell, -Half + j * Cell);
    }

    private void BuildFineHeights()
    {
        _fnx = (FineCI1 - FineCI0) * FinePerChunk;
        _fnz = (FineCJ1 - FineCJ0) * FinePerChunk;
        int n = _fnx + 1;
        _hf = new float[n * (_fnz + 1)];
        for (int j = 0; j <= _fnz; j++)
            for (int i = 0; i <= _fnx; i++)
            {
                float x = FX0 + i * FineCell, z = FZ0 + j * FineCell;
                float coarse = CoarseHeight(x, z);
                float edge = Mathf.Min(Mathf.Min(x - FX0, FX1 - x), Mathf.Min(z - FZ0, FZ1 - z));
                float w = Mathf.SmoothStep(0f, 1f, edge / FineBlend);
                _hf[j * n + i] = w <= 0f ? coarse : Mathf.Lerp(coarse, RawHeight(x, z), w);
            }
    }

    private static bool InFine(float x, float z) => x >= FX0 && x < FX1 && z >= FZ0 && z < FZ1;

    /// <summary>Zemin yuksekligi (ciftdogrusal, cizilen ucgenlerle birebir): oyun bolgesinde ince izgara.</summary>
    public float TerrainHeight(float x, float z)
    {
        if (_hf != null && InFine(x, z))
        {
            float gx = (x - FX0) / FineCell, gz = (z - FZ0) / FineCell;
            int fi = Mathf.Min((int)gx, _fnx - 1), fj = Mathf.Min((int)gz, _fnz - 1);
            float ftx = gx - fi, ftz = gz - fj;
            int fn = _fnx + 1;
            float a00 = _hf[fj * fn + fi], a10 = _hf[fj * fn + fi + 1], a01 = _hf[(fj + 1) * fn + fi], a11 = _hf[(fj + 1) * fn + fi + 1];
            if (ftx >= ftz) return a00 + (a10 - a00) * ftx + (a11 - a10) * ftz;
            return a00 + (a11 - a01) * ftx + (a01 - a00) * ftz;
        }
        return CoarseHeight(x, z);
    }

    /// <summary>Kaba izgaradan (64 m) zemin yuksekligi; okyanus tabani dahil.</summary>
    private float CoarseHeight(float x, float z)
    {
        float fx = (x + Half) / Cell, fz = (z + Half) / Cell;
        if (fx < 0f || fz < 0f || fx >= Cells || fz >= Cells) return -60f;
        int i = (int)fx, j = (int)fz;
        float tx = fx - i, tz = fz - j;
        int n = Cells + 1;
        // izgara ucgenleri ile ayni bolme (kosegen i,j -> i+1,j+1)
        float h00 = _h[j * n + i], h10 = _h[j * n + i + 1], h01 = _h[(j + 1) * n + i], h11 = _h[(j + 1) * n + i + 1];
        if (tx >= tz) return h00 + (h10 - h00) * tx + (h11 - h10) * tz;
        return h00 + (h11 - h01) * tx + (h01 - h00) * tz;
    }

    /// <summary>Tekerlek / carpisma icin yuzey: pist ve apron, arazi veya deniz (su = 0).</summary>
    public float GroundHeight(float x, float z, out FlSurface surface)
    {
        if (Airport != null && Airport.Paved(x, z, out surface)) return FlAirport.Elev;
        float h = TerrainHeight(x, z);
        if (h < 0f) { surface = FlSurface.Water; return 0f; }
        surface = h < 3f ? FlSurface.Sand : FlSurface.Grass;
        return h;
    }

    public float GroundHeight(float x, float z) => GroundHeight(x, z, out _);

    private Vector3 GridNormal(int i, int j)
    {
        int n = Cells + 1;
        int i0 = Mathf.Max(0, i - 1), i1 = Mathf.Min(Cells, i + 1), j0 = Mathf.Max(0, j - 1), j1 = Mathf.Min(Cells, j + 1);
        float dx = (_h[j * n + i1] - _h[j * n + i0]) / ((i1 - i0) * Cell);
        float dz = (_h[j1 * n + i] - _h[j0 * n + i]) / ((j1 - j0) * Cell);
        return new Vector3(-dx, 1f, -dz).normalized;
    }

    // ------------------------------------------------------------------ arazi mesh
    private static readonly Color32 CSand = new Color32(218, 202, 154, 255);
    private static readonly Color32 CSandWet = new Color32(178, 160, 114, 255);
    private static readonly Color32 CGrass = new Color32(86, 124, 52, 255);
    private static readonly Color32 CGrass2 = new Color32(68, 104, 42, 255);
    private static readonly Color32 CForest = new Color32(38, 76, 34, 255);
    private static readonly Color32 CRock = new Color32(116, 106, 94, 255);
    private static readonly Color32 CRockHi = new Color32(142, 134, 124, 255);
    private static readonly Color32 CFieldDry = new Color32(150, 140, 84, 255);
    private static readonly Color32 CFieldLush = new Color32(104, 140, 56, 255);
    private static readonly Color32 CAirGrass = new Color32(92, 130, 56, 255);

    private Color32 GroundColor(float x, float z, float h, Vector3 n)
    {
        float slope = 1f - n.y;
        float var = Mathf.PerlinNoise(x * 0.0021f + 3.3f, z * 0.0021f) ;
        Color32 c;
        if (h < 0.8f) c = CSandWet;
        else if (h < 4.5f) c = FlMat.Mix(CSand, CGrass, Mathf.InverseLerp(3f, 4.5f, h));
        else
        {
            c = FlMat.Mix(CGrass, CGrass2, var);
            // tarla / cayir yamalari (havadan bakinca gercekci doku)
            if (h < 160f)
            {
                float fx = x * 0.0042f + Mathf.PerlinNoise(x * 0.0007f, z * 0.0007f) * 2.2f;
                float fz = z * 0.0042f + Mathf.PerlinNoise(z * 0.0007f + 4f, x * 0.0007f) * 2.2f;
                float cell = Mathf.PerlinNoise(Mathf.Floor(fx) * 7.13f + 0.5f, Mathf.Floor(fz) * 3.71f + 0.5f);
                Color32 patch = cell < 0.33f ? CFieldDry : (cell < 0.55f ? CFieldLush : CGrass2);
                c = FlMat.Mix(c, patch, 0.55f * Mathf.InverseLerp(160f, 60f, h));
            }
            float forest = Mathf.InverseLerp(30f, 90f, h) * Mathf.InverseLerp(0.45f, 0.62f, Mathf.PerlinNoise(x * 0.0016f, z * 0.0016f + 9f) + h * 0.0006f);
            c = FlMat.Mix(c, CForest, forest);
            float rock = Mathf.Max(Mathf.InverseLerp(0.32f, 0.55f, slope), Mathf.InverseLerp(560f, 760f, h));
            c = FlMat.Mix(c, h > 700f ? CRockHi : CRock, rock);
        }
        float air = AirportMask(x, z);
        if (air > 0f && h > 3f) c = FlMat.Mix(c, CAirGrass, air);
        return c;
    }

    private void BuildTerrainMeshes()
    {
        int n = Cells + 1;
        int chunks = Cells / ChunkCells;
        FlMeshBuilder b = new FlMeshBuilder();
        Transform root = new GameObject("Terrain").transform;
        root.SetParent(transform, false);
        for (int cj = 0; cj < chunks; cj++)
            for (int ci = 0; ci < chunks; ci++)
            {
                int i0 = ci * ChunkCells, j0 = cj * ChunkCells;
                float maxH = -999f;
                for (int j = j0; j <= j0 + ChunkCells; j++)
                    for (int i = i0; i <= i0 + ChunkCells; i++) maxH = Mathf.Max(maxH, _h[j * n + i]);
                if (maxH < -1.5f) continue;          // tamamen su alti: opak deniz zaten ortuyor
                bool fine = _hf != null && ci >= FineCI0 && ci < FineCI1 && cj >= FineCJ0 && cj < FineCJ1;
                b.Clear();
                for (int j = j0; j <= j0 + ChunkCells; j++)
                    for (int i = i0; i <= i0 + ChunkCells; i++)
                    {
                        float x = -Half + i * Cell, z = -Half + j * Cell, h = _h[j * n + i];
                        Vector3 nn = GridNormal(i, j);
                        b.Vert(new Vector3(x, h, z), nn, new FlMat(GroundColor(x, z, h, nn), 0.95f, 0f, 0f, FlMat.Ground));
                    }
                int row = ChunkCells + 1;
                for (int j = 0; j < ChunkCells; j++)
                    for (int i = 0; i < ChunkCells; i++)
                    {
                        int a = j * row + i, bb = a + 1, c = a + row, d = c + 1;
                        // kosegen a -> d (TerrainHeight ile ayni)
                        b.Tri(a, c, d);
                        b.Tri(a, d, bb);
                    }
                if (!fine)
                {
                    MeshRenderer r = FlEnv.Spawn("T" + ci + "_" + cj, root, Keep(b.ToMesh("Terrain")), FlEnv.Lit);
                    r.gameObject.isStatic = true;
                    continue;
                }
                // oyun bolgesi: yakinda 16 m'lik ayrintili arazi, uzakta kaba arazi (LOD); parca kenarlarinda etek (catlak gorunmez)
                // uzak gorunum: ayni ince izgaranin 32 m'lik seyreltilmisi (kiyi cizgisi yakindakiyle ayni yerde kalir,
                // LOD degisirken kumsal / kiyi "ziplamaz")
                BuildFineChunk(b, ci - FineCI0, cj - FineCJ0, 2);
                Mesh coarseMesh = Keep(b.ToMesh("TerrainLod1"));
                BuildFineChunk(b, ci - FineCI0, cj - FineCJ0, 1);
                Mesh fineMesh = Keep(b.ToMesh("TerrainFine"));
                GameObject g = new GameObject("TF" + ci + "_" + cj);
                g.transform.SetParent(root, false);
                g.isStatic = true;
                MeshRenderer r0 = FlEnv.Spawn("L0", g.transform, fineMesh, FlEnv.Lit);
                MeshRenderer r1 = FlEnv.Spawn("L1", g.transform, coarseMesh, FlEnv.Lit);
                LODGroup lg = g.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.34f, new Renderer[] { r0 }), new LOD(0f, new Renderer[] { r1 }) });
                lg.RecalculateBounds();
            }
    }

    /// <summary>Ince izgaradan bir parca (128 x 128 hucre, 16 m) arazi; stride 2 = uzak gorunum (64 x 64, 32 m).</summary>
    private void BuildFineChunk(FlMeshBuilder b, int lci, int lcj, int stride)
    {
        b.Clear();
        int fn = _fnx + 1;
        int i0 = lci * FinePerChunk, j0 = lcj * FinePerChunk;
        int cells = FinePerChunk / stride;
        for (int jj = 0; jj <= cells; jj++)
            for (int ii = 0; ii <= cells; ii++)
            {
                int i = i0 + ii * stride, j = j0 + jj * stride;
                float x = FX0 + i * FineCell, z = FZ0 + j * FineCell, h = _hf[j * fn + i];
                Vector3 nn = FineNormal(i, j);
                b.Vert(new Vector3(x, h, z), nn, new FlMat(GroundColor(x, z, h, nn), 0.95f, 0f, 0f, FlMat.Ground));
            }
        int row = cells + 1;
        for (int j = 0; j < cells; j++)
            for (int i = 0; i < cells; i++)
            {
                int a = j * row + i, bb = a + 1, c = a + row, d = c + 1;
                b.Tri(a, c, d);
                b.Tri(a, d, bb);
            }
        Skirt(b, cells, stride == 1 ? 4f : 6f);
    }

    private Vector3 FineNormal(int i, int j)
    {
        int n = _fnx + 1;
        int i0 = Mathf.Max(0, i - 1), i1 = Mathf.Min(_fnx, i + 1), j0 = Mathf.Max(0, j - 1), j1 = Mathf.Min(_fnz, j + 1);
        float dx = (_hf[j * n + i1] - _hf[j * n + i0]) / ((i1 - i0) * FineCell);
        float dz = (_hf[j1 * n + i] - _hf[j0 * n + i]) / ((j1 - j0) * FineCell);
        return new Vector3(-dx, 1f, -dz).normalized;
    }

    /// <summary>
    /// Kare izgara parcasinin (cells x cells, ilk (cells+1)^2 kose) dort kenarina asagi sarkan etek ekler: komsu parca
    /// farkli ayrintida cizilse bile aradaki ince catlaktan gokyuzu gorunmez. Iki yuzlu (her yonden gorunur).
    /// </summary>
    private static void Skirt(FlMeshBuilder b, int cells, float drop)
    {
        int row = cells + 1;
        int[] edge = new int[cells * 4 + 1];
        int k = 0;
        for (int i = 0; i < cells; i++) edge[k++] = i;                                   // alt kenar
        for (int j = 0; j < cells; j++) edge[k++] = j * row + cells;                     // sag kenar
        for (int i = cells; i > 0; i--) edge[k++] = cells * row + i;                     // ust kenar
        for (int j = cells; j > 0; j--) edge[k++] = j * row;                             // sol kenar
        edge[k] = edge[0];
        int first = b.V.Count;
        for (int e = 0; e < edge.Length - 1; e++)
        {
            int src = edge[e];
            b.V.Add(b.V[src] + Vector3.down * drop); b.N.Add(b.N[src]); b.C.Add(b.C[src]); b.U.Add(b.U[src]);
        }
        int cnt = edge.Length - 1;
        for (int e = 0; e < cnt; e++)
        {
            int a = edge[e], c = edge[e + 1];
            int a2 = first + e, c2 = first + (e + 1) % cnt;
            b.Tri(a, c, c2); b.Tri(a, c2, a2);
            b.Tri(a, c2, c); b.Tri(a, a2, c2);
        }
    }

    // ------------------------------------------------------------------ deniz
    private static readonly Color32 WShallow = new Color32(70, 200, 200, 255), WReef = new Color32(38, 160, 172, 255),
        WMid = new Color32(22, 108, 146, 255), WDeep = new Color32(12, 58, 116, 255);

    /// <summary>Su rengi (derinlige gore) + alfa = derinlik / 12 (kiyi kopugu, dalga sonumu). Liman ici sakin.</summary>
    public Color32 WaterColor(float x, float z)
    {
        float depth = -TerrainHeight(x, z);
        Color32 c = depth < 3f ? FlMat.Mix(WShallow, WReef, Mathf.InverseLerp(0f, 3f, depth))
            : depth < 14f ? FlMat.Mix(WReef, WMid, Mathf.InverseLerp(3f, 14f, depth)) : FlMat.Mix(WMid, WDeep, Mathf.InverseLerp(14f, 50f, depth));
        if (SeHarbor.Near(x, z, 0f)) c = FlMat.Mix(c, new Color32(20, 92, 112, 255), 0.6f);     // liman suyu: koyu yesil-mavi
        c.a = (byte)(FlSea.WaterAlpha(this, x, z) * 255f);
        return c;
    }

    private FlSeaPatch _seaPatch;

    private void BuildOcean()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        const int res = 72;
        float step = Cells * Cell / res;
        Color32 shallow = new Color32(70, 200, 200, 255), reef = new Color32(38, 160, 172, 255), mid = new Color32(22, 108, 146, 255), deep = new Color32(12, 58, 116, 255);
        System.Func<float, float, FlMat> water = (x, z) => new FlMat(WaterColor(x, z), 0.05f, 0f, 0f, FlMat.Water);
        for (int j = 0; j <= res; j++)
            for (int i = 0; i <= res; i++)
            {
                float x = -Half + i * step, z = -Half + j * step;
                b.Vert(new Vector3(x, 0f, z), Vector3.up, water(x, z));
            }
        int row = res + 1;
        for (int j = 0; j < res; j++)
            for (int i = 0; i < res; i++)
            {
                float cx = -Half + (i + 0.5f) * step, cz = -Half + (j + 0.5f) * step;
                if (_hf != null && InFine(cx, cz)) continue;                  // oyun bolgesi asagida ince izgarayla
                int a = j * row + i;
                b.Tri(a, a + row, a + row + 1);
                b.Tri(a, a + row + 1, a + 1);
            }
        // oyun bolgesi: 32 m'lik su izgarasi (kiyi kopugu ve sig su rengi kiyiyi tam izler)
        if (_hf != null)
        {
            const float fs = 32f;
            int nx = Mathf.RoundToInt((FX1 - FX0) / fs), nz = Mathf.RoundToInt((FZ1 - FZ0) / fs);
            int baseV = b.V.Count;
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float x = FX0 + i * fs, z = FZ0 + j * fs;
                    b.Vert(new Vector3(x, 0f, z), Vector3.up, water(x, z));
                }
            int frow = nx + 1;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = FX0 + (i + 0.5f) * fs, z = FZ0 + (j + 0.5f) * fs;
                    // tamamen karada kalan hucreler cizilmez
                    if (TerrainHeight(x, z) > 6f && TerrainHeight(x - 16f, z - 16f) > 6f && TerrainHeight(x + 16f, z + 16f) > 6f
                        && TerrainHeight(x - 16f, z + 16f) > 6f && TerrainHeight(x + 16f, z - 16f) > 6f) continue;
                    int a = baseV + j * frow + i;
                    b.Tri(a, a + frow, a + frow + 1);
                    b.Tri(a, a + frow + 1, a + 1);
                }
        }
        // dis halka: ufka kadar derin deniz
        FlMat dm = new FlMat(deep, 0.05f, 0f, 0f, FlMat.Water);
        float H = Half, F = 60000f;
        b.Quad(new Vector3(-F, 0, -F), new Vector3(-F, 0, -H), new Vector3(F, 0, -H), new Vector3(F, 0, -F), dm);
        b.Quad(new Vector3(-F, 0, H), new Vector3(-F, 0, F), new Vector3(F, 0, F), new Vector3(F, 0, H), dm);
        b.Quad(new Vector3(-F, 0, -H), new Vector3(-F, 0, H), new Vector3(-H, 0, H), new Vector3(-H, 0, -H), dm);
        b.Quad(new Vector3(H, 0, -H), new Vector3(H, 0, H), new Vector3(F, 0, H), new Vector3(F, 0, -H), dm);
        FlEnv.Spawn("Ocean", transform, Keep(b.ToMesh("Ocean")), FlEnv.Water, 0, false);
        // kameranin yakininda gercekten kabaran dalgalar
        _seaPatch = FlSeaPatch.Create(transform, this);
    }

    // ------------------------------------------------------------------ bitki ortusu
    /// <summary>Bir bitki / kaya ornegi: ayrintili model (yakin) + az koseli surumu (uzak). Model yoksa eski cizim.</summary>
    private static void Plant(FlScenery.Bins bins, string name, FlMeshBuilder fallback, Vector3 p, Quaternion q, float s)
    {
        FlMeshBuilder hi = FlScenery.Proto(name);
        if (hi == null) { bins.Add(null, fallback, p, q, s); return; }
        bins.Add(hi, FlScenery.Proto(name + "_lo") ?? fallback, p, q, s);
    }

    private bool FreeSpot(float x, float z, float infra, float harbor)
    {
        if (AirportMask(x, z) > 0.02f) return false;
        if (Airport != null && Airport.NearInfrastructure(x, z, infra)) return false;
        if (SeHarbor.Near(x, z, harbor)) return false;
        return true;
    }

    private void BuildVegetation()
    {
        FlMeshBuilder palmProto = PalmProto();
        FlMeshBuilder treeProto = TreeProto(new Color32(70, 118, 52, 255));
        FlMeshBuilder treeProto2 = TreeProto(new Color32(88, 132, 58, 255));
        string[] broad = { "tree_a", "tree_b", "tree_c" };
        string[] palmsN = { "palm_a", "palm_b" };
        FlScenery.Bins veg = new FlScenery.Bins(512f);          // agac + palmiye (iki yuzlu)
        FlScenery.Bins small = new FlScenery.Bins(512f);        // calilar (yakinda gorunur, uzakta cizilmez)
        FlScenery.Bins stone = new FlScenery.Bins(512f);        // kayalar (tek yuzlu)
        int placed = 0, palmCount = 0, tries = 0;
        while ((placed < 3400 || palmCount < 560) && tries < 110000)
        {
            tries++;
            float x = Random.Range(-Half * 0.8f, Half * 0.8f), z = Random.Range(-Half * 0.8f, Half * 0.8f);
            float h = TerrainHeight(x, z);
            if (h < 1.2f) continue;
            if (!FreeSpot(x, z, 60f, 80f) || InVillage(x, z, 0.8f)) continue;
            Vector3 nrm = SampleNormal(x, z);
            if (nrm.y < 0.82f) continue;
            float cluster = Mathf.PerlinNoise(x * 0.0016f, z * 0.0016f + 9f) + h * 0.0006f;
            if (h < 9f)
            {
                if (palmCount >= 560 || Random.value > 0.6f) continue;
                Quaternion q = Quaternion.Euler(Random.Range(-5f, 5f), Random.Range(0f, 360f), Random.Range(-5f, 5f));
                Plant(veg, palmsN[Random.Range(0, 2)], palmProto, new Vector3(x, h - 0.3f, z), q, Random.Range(0.85f, 1.12f));
                palmCount++;
            }
            else if (placed < 3400 && h < 640f && cluster > 0.45f)
            {
                Quaternion q = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                Vector3 p = new Vector3(x, h - 0.4f, z);
                // yukseklige gore tur: alcakta genis yaprakli, yamacta fistik cami, yuksekte servi
                float r = Random.value;
                if (h > 380f && r < 0.6f) Plant(veg, "cypress", treeProto, p, q, Random.Range(0.85f, 1.25f));
                else if (h > 140f && r < 0.45f) Plant(veg, "pine", treeProto2, p, q, Random.Range(0.85f, 1.2f));
                else Plant(veg, broad[Random.Range(0, broad.Length)], Random.value < 0.5f ? treeProto : treeProto2, p, q, Random.Range(0.95f, 1.5f));
                placed++;
            }
        }
        // oyun bolgesi: calilar (yol ve kiyi kenarlari, agac kumelerinin cevresi) ve kiyi kayaliklari
        bool haveBush = FlScenery.Exists("bush_a");
        int bushes = 0, rocks = 0;
        tries = 0;
        while (haveBush && bushes < 3400 && tries < 50000)
        {
            tries++;
            float x = Random.Range(FX0 + 100f, FX1 - 100f), z = Random.Range(FZ0 + 100f, FZ1 - 100f);
            float h = TerrainHeight(x, z);
            if (h < 2.5f || h > 300f) continue;
            if (!FreeSpot(x, z, 25f, 40f) || InVillage(x, z, 0.75f)) continue;
            if (SampleNormal(x, z).y < 0.8f) continue;
            if (Mathf.PerlinNoise(x * 0.004f + 3f, z * 0.004f) < 0.42f) continue;
            string n = Random.value < 0.2f ? "bush_f" : "bush_a";
            small.Add(FlScenery.Proto(n), null, new Vector3(x, h - 0.15f, z), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), Random.Range(0.7f, 1.6f));
            bushes++;
        }
        tries = 0;
        while (haveBush && rocks < 900 && tries < 60000)
        {
            tries++;
            bool coast = rocks < 600;
            float x = coast ? Random.Range(FX0 + 60f, FX1 - 60f) : Random.Range(-Half * 0.8f, Half * 0.8f);
            float z = coast ? Random.Range(FZ0 + 60f, FZ1 - 60f) : Random.Range(-Half * 0.8f, Half * 0.8f);
            float h = TerrainHeight(x, z);
            if (!FreeSpot(x, z, 30f, 30f)) continue;
            if (coast) { if (h < -1.5f || h > 2.5f || Mathf.PerlinNoise(x * 0.01f, z * 0.01f + 5f) < 0.5f) continue; }
            else if (h < 40f || SampleNormal(x, z).y > 0.86f) continue;
            float s = coast ? Random.Range(0.8f, 3.2f) : Random.Range(2f, 6f);
            Quaternion q = Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(0f, 360f), Random.Range(-8f, 8f));
            Plant(stone, Random.value < 0.5f ? "rock_a" : "rock_b", null, new Vector3(x, h - 0.3f * s, z), q, s);
            rocks++;
        }
        // havalimani cevresi palmiyeler (terminal onu ve cevre yolu) + liman rihtimi palmiyeleri
        if (Airport != null)
            foreach (Vector3 p in Airport.PalmSpots())
                Plant(veg, palmsN[Random.Range(0, 2)], palmProto, p + Vector3.down * 0.3f, Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(0f, 360f), Random.Range(-4f, 4f)), Random.Range(0.9f, 1.08f));
        if (Harbor != null)
            foreach (Vector3 p in Harbor.PalmSpots())
                Plant(veg, palmsN[Random.Range(0, 2)], palmProto, p + Vector3.down * 0.3f, Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(0f, 360f), Random.Range(-4f, 4f)), Random.Range(0.9f, 1.08f));
        // yakin: ~1.5 km icinde ayrintili; uzak: az koseli; calilar ~3 km sonra cizilmez
        veg.Build(transform, "Veg", FlEnv.LitTwoSided, 0.24f, 0.006f, _meshes);
        small.Build(transform, "Bush", FlEnv.LitTwoSided, 0.14f, 0.14f, _meshes, false);
        stone.Build(transform, "Rock", FlEnv.Lit, 0.22f, 0.01f, _meshes);
    }

    // ------------------------------------------------------------------ koyler, villa obalari, kumsallar
    private readonly List<Vector3> _villages = new List<Vector3>();   // x, z, yaricap

    private bool InVillage(float x, float z, float k)
    {
        for (int i = 0; i < _villages.Count; i++)
        {
            Vector3 v = _villages[i];
            float dx = x - v.x, dz = z - v.y;
            if (dx * dx + dz * dz < v.z * v.z * k * k) return true;
        }
        return false;
    }

    /// <summary>Duz, kiyiya yakin (3-35 m) bir yer; yoksa null.</summary>
    private Vector2? FlatSpot(float cx, float cz, float r0, float r1, float minH, float maxH)
    {
        Vector2? best = null;
        float bestScore = float.MaxValue;
        for (int i = 0; i < 40; i++)
        {
            float a = Random.value * 6.283f, r = Random.Range(r0, r1);
            float x = cx + Mathf.Cos(a) * r, z = cz + Mathf.Sin(a) * r;
            float h = TerrainHeight(x, z);
            if (h < minH || h > maxH) continue;
            if (!FreeSpot(x, z, 300f, 500f) || InVillage(x, z, 1.6f)) continue;
            float score = 0f;
            for (int k = 0; k < 6; k++)
            {
                float b = k * 1.047f;
                float hk = TerrainHeight(x + Mathf.Cos(b) * 70f, z + Mathf.Sin(b) * 70f);
                score += Mathf.Abs(hk - h);
            }
            if (SampleNormal(x, z).y < 0.95f) continue;
            if (score < bestScore) { bestScore = score; best = new Vector2(x, z); }
        }
        return bestScore < 60f ? best : null;
    }

    /// <summary>Her adacikta kiyiya yakin duzlukte kucuk bir koy (villalar, apartman yok).</summary>
    private void BuildIsletVillages()
    {
        Vector4[] islets = { new Vector4(-6200f, -2600f, 1900f, 22f), new Vector4(5600f, -6100f, 1300f, 18f), new Vector4(-3600f, 7900f, 950f, 16f), new Vector4(6900f, 5200f, 800f, 12f) };
        for (int i = 0; i < islets.Length; i++)
        {
            Vector2? c = FlatSpot(islets[i].x, islets[i].y, islets[i].z * 0.3f, islets[i].z * 0.85f, 3f, 35f);
            if (c.HasValue) BuildTown(c.Value, (int)islets[i].w, Random.Range(0f, 90f));
        }
    }

    /// <summary>Ana adanin kiyilarina dagilmis villa obalari (birbirinden ve kasabalardan uzak).</summary>
    private void BuildCoastHamlets()
    {
        int made = 0;
        for (int t = 0; t < 400 && made < 7; t++)
        {
            float x = Random.Range(-3200f, 4400f), z = Random.Range(-5600f, 7200f);
            float h = TerrainHeight(x, z);
            if (h < 4f || h > 16f) continue;
            if (!FreeSpot(x, z, 600f, 900f) || InVillage(x, z, 3f)) continue;
            if (Mathf.Abs(x) < 1700f && Mathf.Abs(z) > FlAirport.RwyHalfLen - 600f) continue;   // pist yaklasma koridorlari bos
            if (SampleNormal(x, z).y < 0.96f) continue;
            // denize yakin olsun (300 m icinde su)
            bool sea = false;
            for (int k = 0; k < 8 && !sea; k++)
            {
                float b = k * 0.785f;
                if (TerrainHeight(x + Mathf.Cos(b) * 300f, z + Mathf.Sin(b) * 300f) < 0f) sea = true;
            }
            if (!sea) continue;
            BuildTown(new Vector2(x, z), Random.Range(9, 15), Random.Range(0f, 90f));
            made++;
        }
    }

    /// <summary>Koy / kasaba onundeki kumsallarda semsiye + sezlong kumeleri.</summary>
    private void BuildBeaches()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        Color32[] cloth = { new Color32(236, 72, 60, 255), new Color32(250, 250, 246, 255), new Color32(40, 140, 220, 255), new Color32(255, 196, 40, 255), new Color32(40, 180, 120, 255) };
        FlMat pole = new FlMat(226, 222, 214, 0.6f), bed = new FlMat(246, 244, 236, 0.7f);
        for (int v = 0; v < _villages.Count; v++)
        {
            Vector3 vc = _villages[v];
            int placed = 0;
            for (int t = 0; t < 160 && placed < 14; t++)
            {
                float a = Random.value * 6.283f, r = Random.Range(vc.z * 0.6f, vc.z * 2.2f);
                float x = vc.x + Mathf.Cos(a) * r, z = vc.y + Mathf.Sin(a) * r;
                float h = TerrainHeight(x, z);
                if (h < 0.7f || h > 2.4f || SampleNormal(x, z).y < 0.96f) continue;
                if (!FreeSpot(x, z, 80f, 150f)) continue;
                // ayni kumsalda 3-4 semsiyelik sira
                for (int k = 0; k < 4; k++)
                {
                    float px = x + k * 6f, pz = z + Random.Range(-1f, 1f);
                    float ph = TerrainHeight(px, pz);
                    if (ph < 0.5f || ph > 2.6f) continue;
                    Vector3 p = new Vector3(px, ph - 0.1f, pz);
                    FlMat c = new FlMat(cloth[(v + placed + k) % cloth.Length], 0.75f);
                    b.Cylinder(p, p + Vector3.up * 2.4f, 0.05f, 0.05f, 6, pole, false);
                    b.Cylinder(p + Vector3.up * 2.0f, p + Vector3.up * 2.55f, 1.35f, 0.06f, 10, c, false, true);
                    b.Box(p + new Vector3(0.9f, 0f, 0f), new Vector3(0.7f, 0.35f, 1.9f), bed);
                    b.Box(p + new Vector3(-0.9f, 0f, 0f), new Vector3(0.7f, 0.35f, 1.9f), bed);
                }
                placed++;
            }
        }
        if (b.Count == 0) return;
        MeshRenderer mr = FlEnv.Spawn("Beaches", transform, Keep(b.ToMesh("Beaches")), FlEnv.LitTwoSided, 0, true);
        mr.gameObject.isStatic = true;
    }

    public Vector3 SampleNormal(float x, float z)
    {
        float e = Cell * 0.5f;
        float hx = TerrainHeight(x + e, z) - TerrainHeight(x - e, z);
        float hz = TerrainHeight(x, z + e) - TerrainHeight(x, z - e);
        return new Vector3(-hx / (2f * e), 1f, -hz / (2f * e)).normalized;
    }

    private static FlMeshBuilder TreeProto(Color32 leaf)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat trunk = new FlMat(96, 70, 48, 0.9f);
        FlMat lm = new FlMat(leaf, 0.85f, 0f, 0f, FlMat.Plant);
        b.Cylinder(Vector3.zero, new Vector3(0, 5f, 0), 0.6f, 0.45f, 4, trunk, false);
        b.Sphere(new Vector3(0, 8.5f, 0), new Vector3(5.2f, 4.6f, 5.2f), 6, 4, lm, 0.6f);
        b.Sphere(new Vector3(2.2f, 11f, 1f), new Vector3(3.2f, 2.8f, 3.2f), 5, 3, lm.WithCol(FlMat.Mix(leaf, new Color32(140, 180, 80, 255), 0.3f)));
        return b;
    }

    private static FlMeshBuilder PalmProto()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat trunk = new FlMat(140, 112, 80, 0.9f);
        FlMat frond = new FlMat(72, 132, 56, 0.7f, 0f, 0f, FlMat.Plant);
        Vector3 p = Vector3.zero;
        Vector3 lean = new Vector3(0.18f, 1f, 0f).normalized;
        float r = 0.42f;
        for (int k = 0; k < 4; k++)
        {
            Vector3 dir = Vector3.Slerp(Vector3.up, lean, k / 3f).normalized;
            Vector3 q = p + dir * 3.2f;
            b.Cylinder(p, q, r, r * 0.88f, 5, trunk, false);
            p = q; r *= 0.88f;
        }
        Vector3 top = p;
        for (int f = 0; f < 8; f++)
        {
            float a = f / 8f * Mathf.PI * 2f + 0.3f;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 side = Vector3.Cross(Vector3.up, d).normalized;
            Vector3 p0 = top;
            Vector3 p1 = top + d * 3.2f + Vector3.up * 1.0f;
            Vector3 p2 = top + d * 6.4f + Vector3.down * 1.6f;
            float w1 = 1.3f, w2 = 0.1f;
            Vector3 n1 = Vector3.Cross(p1 - p0, side).normalized;
            if (n1.y < 0f) n1 = -n1;
            int i0 = b.Vert(p0, Vector3.up, frond);
            int i1 = b.Vert(p1 + side * w1, n1, frond);
            int i2 = b.Vert(p1 - side * w1, n1, frond);
            int i3 = b.Vert(p2 + side * w2, n1, frond);
            int i4 = b.Vert(p2 - side * w2, n1, frond);
            b.FrontTri(i0, i1, i2, n1);
            b.FrontTri(i1, i3, i4, n1);
            b.FrontTri(i1, i4, i2, n1);
        }
        b.Sphere(top + Vector3.down * 0.3f, new Vector3(0.6f, 0.6f, 0.6f), 5, 3, new FlMat(110, 84, 50, 0.8f));
        return b;
    }

    // ------------------------------------------------------------------ kasaba
    private static readonly string[] Houses = { "house_0", "house_1", "house_2", "house_3", "house_4", "house_5" };
    private static readonly string[] Apts = { "apt_0", "apt_1", "apt_2" };

    /// <summary>
    /// Sahil kasabasi: 30 m'lik sokak izgarasi; merkezde apartmanlar (dukkanli zemin kat, balkonlar, cati ustu gunes
    /// enerjili su isiticilari), kenarlarda kiremit catili / duz catili evler. Sokaklar araziye oturan asfalt seritler.
    /// Ayrintili modeller yoksa eski kutu evler cizilir.
    /// </summary>
    private void BuildTown(Vector2 center, int count, float yaw)
    {
        if (!FlScenery.Exists("house_0")) { BuildTownSimple(center, count, yaw); return; }
        const float step = 30f;
        Quaternion q0 = Quaternion.Euler(0f, yaw, 0f);
        Vector3 ax = q0 * Vector3.right, az = q0 * Vector3.forward;
        int R = Mathf.CeilToInt(Mathf.Sqrt(count)) + 3;
        // merkezden disari: once yakin parseller
        List<Vector2Int> cells = new List<Vector2Int>();
        for (int j = -R; j <= R; j++)
            for (int i = -R; i <= R; i++) cells.Add(new Vector2Int(i, j));
        cells.Sort((a, b) => (a.x * a.x + a.y * a.y).CompareTo(b.x * b.x + b.y * b.y));
        FlScenery.Bins bins = new FlScenery.Bins(256f);
        HashSet<Vector2Int> used = new HashSet<Vector2Int>();
        int made = 0;
        float coreR = Mathf.Sqrt(count) * 0.45f;
        foreach (Vector2Int c in cells)
        {
            if (made >= count) break;
            Vector3 p = new Vector3(center.x, 0f, center.y) + ax * (c.x * step + Random.Range(-1.5f, 1.5f)) + az * (c.y * step + Random.Range(-1.5f, 1.5f));
            float h = TerrainHeight(p.x, p.z);
            if (h < 2f || h > 140f || SampleNormal(p.x, p.z).y < 0.9f || AirportMask(p.x, p.z) > 0f) continue;
            if (Airport != null && Airport.NearInfrastructure(p.x, p.z, 80f)) continue;
            if (SeHarbor.Near(p.x, p.z, 120f)) continue;
            // parselin dort kosesi de karada ve egim az olmali (bina havada / gomulu kalmasin)
            float hmin = h, hmax = h;
            for (int k = 0; k < 4; k++)
            {
                Vector3 e = p + ax * ((k & 1) == 0 ? -10f : 10f) + az * ((k & 2) == 0 ? -10f : 10f);
                float he = TerrainHeight(e.x, e.z);
                hmin = Mathf.Min(hmin, he); hmax = Mathf.Max(hmax, he);
            }
            if (hmin < 1.5f || hmax - hmin > 3.2f) continue;
            float dc = Mathf.Sqrt(c.x * c.x + c.y * c.y);
            string n = dc < coreR && Random.value < 0.7f ? Apts[Random.Range(0, Apts.Length)] : Houses[Random.Range(0, Houses.Length)];
            Quaternion q = q0 * Quaternion.Euler(0f, 90f * Random.Range(0, 4), 0f);
            bins.Add(FlScenery.Proto(n), FlScenery.Proto(n + "_lo"), new Vector3(p.x, hmin - 0.05f, p.z), q, 1f);
            used.Add(c);
            made++;
        }
        bins.Build(transform, "Town", FlEnv.Lit, 0.16f, 0.004f, _meshes);
        BuildStreets(center, ax, az, step, used);
        if (made > 0) _villages.Add(new Vector3(center.x, center.y, (R + 1) * step));
    }

    /// <summary>Kullanilan parsellerin arasindan gecen sokaklar: araziye oturan asfalt seritler + kaldirim kenari.</summary>
    private void BuildStreets(Vector2 center, Vector3 ax, Vector3 az, float step, HashSet<Vector2Int> used)
    {
        if (used.Count == 0) return;
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat asphalt = new FlMat(70, 72, 76, 0.9f, 0f, 0f, FlMat.Ground);
        FlMat curb = new FlMat(196, 194, 186, 0.85f, 0f, 0f, FlMat.Ground);
        Vector3 c0 = new Vector3(center.x, 0f, center.y);
        // her parselin dogu ve kuzey kenarindaki sokak parcasi (parsel kullaniliyorsa ya da komsusu kullaniliyorsa)
        foreach (Vector2Int c in used)
        {
            for (int dir = 0; dir < 4; dir++)
            {
                Vector3 mid, along;
                if (dir == 0) { mid = c0 + ax * ((c.x + 0.5f) * step) + az * (c.y * step); along = az; }
                else if (dir == 1) { mid = c0 + ax * ((c.x - 0.5f) * step) + az * (c.y * step); along = az; if (used.Contains(new Vector2Int(c.x - 1, c.y))) continue; }
                else if (dir == 2) { mid = c0 + ax * (c.x * step) + az * ((c.y + 0.5f) * step); along = ax; }
                else { mid = c0 + ax * (c.x * step) + az * ((c.y - 0.5f) * step); along = ax; if (used.Contains(new Vector2Int(c.x, c.y - 1))) continue; }
                Vector3 side = Vector3.Cross(Vector3.up, along);
                Strip(b, mid - along * (step * 0.5f + 3f), mid + along * (step * 0.5f + 3f), side, 3.0f, asphalt, 0.08f);
                Strip(b, mid - along * (step * 0.5f + 3f) + side * 3.25f, mid + along * (step * 0.5f + 3f) + side * 3.25f, side, 0.25f, curb, 0.16f);
                Strip(b, mid - along * (step * 0.5f + 3f) - side * 3.25f, mid + along * (step * 0.5f + 3f) - side * 3.25f, side, 0.25f, curb, 0.16f);
            }
        }
        MeshRenderer r = FlEnv.Spawn("Streets", transform, Keep(b.ToMesh("Streets")), FlEnv.Pavement, 0, false);
        r.gameObject.isStatic = true;
    }

    /// <summary>a -> b arasinda araziye oturan serit (8 m'de bir orneklenir).</summary>
    private void Strip(FlMeshBuilder b, Vector3 a, Vector3 e, Vector3 side, float halfW, FlMat m, float lift)
    {
        float len = Vector3.Distance(a, e);
        int n = Mathf.Max(1, Mathf.CeilToInt(len / 8f));
        int prevL = -1, prevR = -1;
        for (int i = 0; i <= n; i++)
        {
            Vector3 p = Vector3.Lerp(a, e, i / (float)n);
            Vector3 l = p - side * halfW, r = p + side * halfW;
            l.y = TerrainHeight(l.x, l.z) + lift; r.y = TerrainHeight(r.x, r.z) + lift;
            int il = b.Vert(l, Vector3.up, m), ir = b.Vert(r, Vector3.up, m);
            if (prevL >= 0)
            {
                // ustten bakinca saat yonu (Unity on yuz)
                b.Tri(prevL, il, ir);
                b.Tri(prevL, ir, prevR);
            }
            prevL = il; prevR = ir;
        }
    }

    private void BuildTownSimple(Vector2 center, int count, float yaw)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        Color32[] walls = { new Color32(244, 238, 226, 255), new Color32(250, 226, 190, 255), new Color32(214, 236, 244, 255), new Color32(246, 214, 206, 255), new Color32(236, 236, 236, 255) };
        Color32[] roofs = { new Color32(196, 92, 60, 255), new Color32(176, 72, 52, 255), new Color32(70, 110, 160, 255), new Color32(214, 120, 70, 255) };
        int made = 0, tries = 0;
        while (made < count && tries < count * 20)
        {
            tries++;
            float x = center.x + Random.Range(-650f, 650f), z = center.y + Random.Range(-650f, 650f);
            float h = TerrainHeight(x, z);
            if (h < 2f || h > 140f || SampleNormal(x, z).y < 0.9f || AirportMask(x, z) > 0f) continue;
            if (Airport != null && Airport.NearInfrastructure(x, z, 80f)) continue;
            if (SeHarbor.Near(x, z, 120f)) continue;
            float w = Random.Range(8f, 16f), d = Random.Range(8f, 14f), ht = Random.Range(5f, 9f) * (Random.value < 0.15f ? 2f : 1f);
            float ry = yaw + (Random.value < 0.5f ? 0f : 90f) + Random.Range(-8f, 8f);
            FlMat wall = new FlMat(walls[Random.Range(0, walls.Length)], 0.8f);
            FlMat roof = new FlMat(roofs[Random.Range(0, roofs.Length)], 0.7f);
            b.Box(new Vector3(x, h - 1f, z), new Vector3(w, ht + 1f, d), wall, ry, roof);
            // pencere bandi
            b.Box(new Vector3(x, h + ht * 0.45f, z), new Vector3(w + 0.1f, 1.2f, d + 0.1f), new FlMat(60, 80, 100, 0.2f, 0f, 0.6f), ry, roof);
            made++;
        }
        FlEnv.Spawn("Town", transform, Keep(b.ToMesh("Town")), FlEnv.Lit);
    }

    // ------------------------------------------------------------------ bulutlar
    private void BuildClouds()
    {
        Transform root = new GameObject("Clouds").transform;
        root.SetParent(transform, false);
        for (int c = 0; c < 42; c++)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f), dist = Random.Range(1800f, 17000f);
            Vector3 center = new Vector3(Mathf.Cos(ang) * dist, Random.Range(1250f, 1900f), Mathf.Sin(ang) * dist);
            float w = Random.Range(500f, 1500f);
            float hgt = w * Random.Range(0.35f, 0.6f);
            int puffs = Mathf.RoundToInt(Mathf.Lerp(18f, 42f, Mathf.InverseLerp(500f, 1500f, w)));
            FlMeshBuilder b = new FlMeshBuilder();
            float maxSize = 0f;
            for (int p = 0; p < puffs; p++)
            {
                // kumulus: duz taban, ortasi kabarik kubbe
                float u = Random.Range(-1f, 1f), v = Random.Range(-1f, 1f);
                float r2 = Mathf.Clamp01(u * u + v * v * 1.4f);
                float dome = Mathf.Sqrt(1f - r2);
                float y = Random.Range(0f, 1f) * dome * hgt;
                Vector3 pos = new Vector3(u * w * 0.5f, y, v * w * 0.32f);
                float size = Random.Range(0.14f, 0.24f) * w * (0.7f + 0.5f * dome);
                maxSize = Mathf.Max(maxSize, size);
                float shade = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(y / Mathf.Max(1f, hgt) * 1.2f + 0.1f));
                Color32 col = new Color32((byte)(shade * 255f), 255, 255, (byte)(Random.Range(0.75f, 0.95f) * 255f));
                int variant = Random.Range(0, 4);
                int i0 = b.V.Count;
                for (int k = 0; k < 4; k++)
                {
                    float kx = (k == 0 || k == 3) ? -1f : 1f, ky = k < 2 ? -1f : 1f;
                    b.V.Add(pos); b.N.Add(Vector3.up); b.C.Add(col); b.U.Add(new Vector4(kx, ky, size, variant));
                }
                b.Tri(i0, i0 + 1, i0 + 2); b.Tri(i0, i0 + 2, i0 + 3);
            }
            // tabandaki puflar once cizilsin (yukaridan bakinca dogru gorunur)
            Mesh m = Keep(b.ToMesh("Cloud"));
            m.bounds = new Bounds(new Vector3(0f, hgt * 0.5f, 0f), new Vector3(w + maxSize * 2f, hgt + maxSize * 2f, w + maxSize * 2f));
            MeshRenderer r = FlEnv.Spawn("Cloud" + c, root, m, FlEnv.Cloud, 6, false);
            r.transform.position = center;
        }
    }

    // ------------------------------------------------------------------ gokyuzu
    private void BuildSky()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        b.Sphere(Vector3.zero, Vector3.one, 32, 16, new FlMat(255, 255, 255));
        MeshRenderer r = FlEnv.Spawn("Sky", transform, Keep(b.ToMesh("Sky")), FlEnv.Sky, -100, false);
        _sky = r.transform;
        _sky.localScale = Vector3.one * 24000f;
    }

    private void LateUpdate()
    {
        if (_sky != null && _cam != null) _sky.position = _cam.transform.position;
        FlSea.Tick();
        if (_seaPatch != null) _seaPatch.Follow(_cam);
    }
}

public enum FlSurface { Runway, Taxi, Apron, Grass, Sand, Water }
