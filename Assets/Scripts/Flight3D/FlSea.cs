using UnityEngine;

/// <summary>
/// Deniz dalgalari: dort yonlu, derin su dagilimli (dalga boyu 41 / 26 / 15 / 9.5 m) dalga toplami. Ayni formul
/// golgelendiricide (FlightLitCore.hlsl FlWaveH) de var: teknelerin inip kalkmasi, iz, samandiralar ekranda gorunen
/// dalgayla birebir ayni. Sig suda ve liman icinde dalga soner. Kameranin yakininda dalgalar gercekten yukselip
/// alcalir (FlSeaPatch), uzakta yalnizca isikla (normal) gorunur.
/// </summary>
public static class FlSea
{
    public static float Amp { get; private set; } = 0.35f;
    public static float Chop { get; private set; } = 0.25f;

    private static readonly float[] Len = { 41f, 26f, 15f, 9.5f };
    private static readonly float[] Share = { 0.5f, 0.3f, 0.16f, 0.09f };
    private static readonly float[] Turn = { 0f, 0.55f, -0.65f, 1.2f };
    private static readonly Vector2[] Dir = new Vector2[4];
    private static readonly float[] K = new float[4], W = new float[4];
    private static Vector2 _wind = new Vector2(0.8f, 0.6f);

    static FlSea()
    {
        for (int k = 0; k < 4; k++)
        {
            float c = Mathf.Cos(Turn[k]), s = Mathf.Sin(Turn[k]);
            Dir[k] = new Vector2(_wind.x * c - _wind.y * s, _wind.x * s + _wind.y * c);
            K[k] = 6.2831853f / Len[k];
            W[k] = Mathf.Sqrt(9.81f * K[k]);
        }
    }

    /// <summary>Deniz durumu: amp = dalga genligi (m), chop = dalga tepelerinde beyaz kopuk (0..1).</summary>
    public static void Set(float amp, float chop)
    {
        Amp = Mathf.Max(0f, amp);
        Chop = Mathf.Clamp01(chop);
        Push();
    }

    /// <summary>Ruzgarin estigi yon (xz, birim); dalgalar da bu yone ilerler.</summary>
    public static Vector2 Wind => _wind.normalized;

    public static void Push() => Shader.SetGlobalVector("_FlSea", new Vector4(Amp, Chop, _wind.x, _wind.y));

    /// <summary>Her kare: golgelendirici zamani (fizikle ayni saat).</summary>
    public static void Tick() => Shader.SetGlobalFloat("_FlSeaTime", Time.time);

    /// <summary>Sonumsuz dalga yuksekligi (acik deniz).</summary>
    public static float Raw(float x, float z, float t)
    {
        float h = 0f;
        for (int k = 0; k < 4; k++)
        {
            float ph = (Dir[k].x * x + Dir[k].y * z) * K[k] - W[k] * t + k * 1.7f;
            h += Amp * Share[k] * Mathf.Sin(ph);
        }
        return h;
    }

    /// <summary>Su rengi alfasi = derinlik / 12 (liman ici sakin su: kucuk deger). Golgelendirici sonumu buradan okur.</summary>
    public static float WaterAlpha(FlWorld w, float x, float z)
    {
        float depth = w != null ? -w.TerrainHeight(x, z) : 50f;
        float a = Mathf.Clamp01(depth / 12f);
        if (SeHarbor.Near(x, z, 0f)) a = Mathf.Min(a, 0.15f);
        return a;
    }

    public static float Damp(FlWorld w, float x, float z) => Mathf.Clamp01(WaterAlpha(w, x, z) * 12f / 5f);

    /// <summary>Gorunen su yuzeyinin yuksekligi (m).</summary>
    public static float Height(FlWorld w, float x, float z) => Raw(x, z, Time.time) * Damp(w, x, z);
}

/// <summary>
/// Kameranin cevresindeki (640 x 640 m, 4 m aralikli) su yuzeyi: kosede dalga yuksekligi golgelendiricide eklenir,
/// boylece dalgalar gercekten kabarir; kenarlara dogru duzlesir ve uzak (duz) denize dikissiz birlesir. Kamera 64 m
/// ilerledikce yama da kayar. Altindaki duz deniz bu bolgede cizilmez. Kamera yuksekteyken (ucus) kapalidir.
/// </summary>
public sealed class FlSeaPatch : MonoBehaviour
{
    public const float Half = 320f, Step = 4f, Snap = 64f;
    public const int PatchFlag = 256;

    private FlWorld _world;
    private Mesh _mesh;
    private MeshRenderer _r;
    private Vector3[] _local;
    private Color32[] _cols;
    private Vector2 _center = new Vector2(1e9f, 1e9f);

    public static FlSeaPatch Create(Transform parent, FlWorld world)
    {
        GameObject go = new GameObject("SeaPatch");
        go.transform.SetParent(parent, false);
        FlSeaPatch p = go.AddComponent<FlSeaPatch>();
        p._world = world;
        p.Build();
        return p;
    }

    private void Build()
    {
        int n = Mathf.RoundToInt(Half * 2f / Step), row = n + 1;
        _local = new Vector3[row * row];
        Vector3[] nrm = new Vector3[row * row];
        Vector4[] uv = new Vector4[row * row];
        _cols = new Color32[row * row];
        Vector4 mat = new FlMat(new Color32(20, 100, 140, 255), 0.05f, 0f, 0f, FlMat.Water | PatchFlag).Vec;
        for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                int v = j * row + i;
                _local[v] = new Vector3(-Half + i * Step, 0f, -Half + j * Step);
                nrm[v] = Vector3.up;
                uv[v] = mat;
            }
        int[] tri = new int[n * n * 6];
        int t = 0;
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int a = j * row + i;
                tri[t++] = a; tri[t++] = a + row; tri[t++] = a + row + 1;
                tri[t++] = a; tri[t++] = a + row + 1; tri[t++] = a + 1;
            }
        _mesh = new Mesh { name = "SeaPatch" };
        if (_local.Length > 65000) _mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        _mesh.vertices = _local;
        _mesh.normals = nrm;
        _mesh.SetUVs(0, uv);
        _mesh.colors32 = _cols;
        _mesh.triangles = tri;
        _mesh.bounds = new Bounds(Vector3.zero, new Vector3(Half * 2f, 12f, Half * 2f));
        _mesh.MarkDynamic();
        _r = FlEnv.Spawn("SeaPatchMesh", transform, _mesh, FlEnv.Water, 0, false);
        _r.enabled = false;
    }

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
        Shader.SetGlobalVector("_FlSeaPatch", Vector4.zero);
    }

    /// <summary>Kameranin altina kaydirir (yalnizca deniz seviyesine yakinken).</summary>
    public void Follow(Camera cam)
    {
        if (cam == null || _r == null) return;
        Vector3 c = cam.transform.position;
        bool on = c.y < 220f;
        _r.enabled = on;
        if (!on)
        {
            Shader.SetGlobalVector("_FlSeaPatch", Vector4.zero);
            return;
        }
        Vector2 want = new Vector2(Mathf.Round(c.x / Snap) * Snap, Mathf.Round(c.z / Snap) * Snap);
        if (want != _center)
        {
            _center = want;
            transform.position = new Vector3(want.x, 0f, want.y);
            Recolor();
        }
        Shader.SetGlobalVector("_FlSeaPatch", new Vector4(_center.x, _center.y, Half, 1f));
    }

    private void Recolor()
    {
        for (int v = 0; v < _local.Length; v++)
            _cols[v] = _world != null ? _world.WaterColor(_center.x + _local[v].x, _center.y + _local[v].z) : new Color32(12, 58, 116, 255);
        _mesh.colors32 = _cols;
    }
}
