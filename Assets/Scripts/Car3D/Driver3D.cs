using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// DRIVE (sonsuz surus) modunun 3D gorunumu. DriverGame'in surus / trafik / coin / carpisma mantigi aynen calisir
/// (gorunmez); burada 4 seritli gercek bir otoyol (serit cizgileri, bariyerler, isik direkleri, temaya gore cevre)
/// sonsuz parcalar halinde akar, oyuncu ve trafik 3D modellerle izlenir. Kamera arabanin arkasindan takip eder;
/// geri sayimda arabanin onunden arkasina doner, hizlaninca gorus acisi genisler. Dikey ekranda kamera mesafesi
/// ekran oranina gore ayarlanir: arabanin hizasinda yolun ~4 seridi gorunur, araba ekranin alt ucte birinde durur.
/// Cift yonlu modda orta serit cift sari cizgi olur; checkpoint'ler yolun uzerinde yesil bir takla gosterilir.
/// </summary>
[DefaultExecutionOrder(10000)]
public sealed class Driver3D : MonoBehaviour, IBoard3D
{
    private const float K = 3.6f;
    private const float ChunkLen = 60f;
    private const int Chunks = 9;
    private const float RoadHalfM = 6.48f;

    private Camera _cam2D, _cam3D;
    private int _mask2D;
    private string _theme;
    private Transform _player;
    private SpriteRenderer _playerSr;
    private Transform _playerT, _playerModel;
    private readonly List<MeshRenderer> _playerRs = new List<MeshRenderer>();
    private Transform _brakeLights;
    private readonly List<Transform> _chunks = new List<Transform>();
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private System.Random _rng = new System.Random(7);

    private sealed class Car { public SpriteRenderer Src; public Transform T; public MeshRenderer R; public string Model; }
    private readonly List<Car> _cars = new List<Car>();
    private sealed class Coin3 { public Transform Src; public Transform T; }
    private readonly List<Coin3> _coins = new List<Coin3>();
    private Mesh _coinMesh;

    private float _speed01, _brake;
    private bool _running;
    private float _introT, _camX, _fov = 62f;
    private float _shakeT, _shakeDur, _shakeAmp;
    private Vector3 _lastPlayer;
    private float _roll;
    private bool _twoWay;
    private readonly List<GameObject> _centerDash = new List<GameObject>(), _centerYellow = new List<GameObject>();
    private Transform _checkpoint;
    private float _dist = 11f;
    /// <summary>Mod menusu acikken kamera arabanin onunde bekler; kosu baslayinca arkasina doner.</summary>
    public bool HoldIntro;

    private const float ViewHalfWidth = 5.4f;   // arabanin hizasinda gorunen yari genislik (m): ~3,5 serit
    private const float CarScreenY = 0.26f;     // araba ekranin altindan bu oranda durur

    // ------------------------------------------------------------------ kurulum
    public static Driver3D TryCreate(Transform parent, Camera cam2D, string theme, Transform player, SpriteRenderer playerSr, string carId)
    {
        if (!Car3DSettings.Enabled || !Car3DSettings.Available || cam2D == null || player == null) return null;
        GameObject go = new GameObject("Drive3D");
        go.transform.SetParent(parent, false);
        Driver3D d = go.AddComponent<Driver3D>();
        try
        {
            if (d.Setup(cam2D, theme, player, playerSr, carId)) return d;
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Drive3D] kurulum hatasi, 2D gorunume donuluyor: " + e);
        }
        d.Revert();
        return null;
    }

    private bool Setup(Camera cam2D, string theme, Transform player, SpriteRenderer playerSr, string carId)
    {
        _cam2D = cam2D; _mask2D = cam2D.cullingMask;
        _theme = theme; _player = player; _playerSr = playerSr;
        GameObject cg = new GameObject("Cam3D");
        cg.transform.SetParent(transform, false);
        _cam3D = cg.AddComponent<Camera>();
        _cam3D.fieldOfView = _fov;
        _cam3D.nearClipPlane = 0.3f;
        _cam3D.farClipPlane = 700f;
        _cam3D.clearFlags = CameraClearFlags.SolidColor;
        _cam3D.cullingMask = 1 << Car3DSettings.Layer;
        FlRender.SetupCamera(_cam3D);
        if (!FlRender.HighQuality) return false;
        UniversalAdditionalCameraData d3 = _cam3D.GetUniversalAdditionalCameraData();
        UniversalAdditionalCameraData d2 = _cam2D.GetUniversalAdditionalCameraData();
        if (d3 == null || d2 == null) return false;
        d3.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        d3.volumeLayerMask = 1 << Car3DSettings.Layer;
        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null) { urp.shadowDistance = 90f; urp.shadowCascadeCount = 2; urp.cascade2Split = 0.25f; }
        d2.SetRenderer(FlRender.RendererIndex);
        d2.renderType = CameraRenderType.Overlay;
        d2.renderPostProcessing = false;
        d2.renderShadows = false;
        _cam2D.cullingMask = 0;
        d3.cameraStack.Add(_cam2D);

        FlEnv.TimeOfDay tod = theme == "city" ? FlEnv.TimeOfDay.Golden : FlEnv.TimeOfDay.Day;
        FlEnv.Apply(tod);
        FlRender.SetupScene(transform, tod);
        Vector3 sun = tod == FlEnv.TimeOfDay.Golden ? new Vector3(-0.55f, 0.42f, 0.5f).normalized : new Vector3(0.45f, 0.75f, 0.45f).normalized;
        Shader.SetGlobalVector("_FlSunDir", sun);
        Shader.SetGlobalVector("_FlFogParams", new Vector4(0.0035f, 0.002f, 60f, 0.85f));
        if (RenderSettings.sun != null)
        {
            RenderSettings.sun.transform.rotation = Quaternion.LookRotation(-sun);
            RenderSettings.sun.shadowBias = 0.1f;
            RenderSettings.sun.shadowNormalBias = 0.4f;
        }
        _cam3D.backgroundColor = FlEnv.SkyHorizon;
        BuildSky();

        for (int i = 0; i < Chunks; i++)
        {
            Transform c = BuildChunk(i);
            c.position = new Vector3(0f, 0f, (i - 1) * ChunkLen);
            _chunks.Add(c);
        }

        // oyuncu
        GameObject pg = new GameObject("Player3D");
        pg.transform.SetParent(transform, false);
        _playerT = pg.transform;
        GameObject pm = new GameObject("Model");
        pm.transform.SetParent(_playerT, false);
        _playerModel = pm.transform;
        FlModel model = FlModel.Load("Car3D/Models/c_" + carId, false) ?? FlModel.Load("Car3D/Models/c_rookie", false);
        if (model != null)
        {
            MeshRenderer r = FitModel(_playerModel, model.Mesh, 1.25f * K);
            _playerRs.Add(r);
            // fren lambalari (frene basinca parlar): arabanin kendi arka yuzeyine oturur, her arabanin imzasi farkli
            FlMeshBuilder b = new FlMeshBuilder();
            BrakeLamps(b, model.Mesh, 1.25f * K / Mathf.Max(0.1f, model.Mesh.bounds.size.z), carId);
            MeshRenderer br = Spawn("Brake", b, FlEnv.Lit, false, _playerModel);
            if (br != null) _brakeLights = br.transform;
        }

        FlMeshBuilder cb = new FlMeshBuilder();
        FlMat gold = new FlMat(255, 196, 50, 0.22f, 1f, 0.6f);
        cb.Cylinder(new Vector3(-0.07f, 0f, 0f), new Vector3(0.07f, 0f, 0f), 0.62f, 0.62f, 24, gold, true, true);
        cb.Cylinder(new Vector3(-0.08f, 0f, 0f), new Vector3(0.08f, 0f, 0f), 0.42f, 0.42f, 24, new FlMat(255, 220, 90, 0.3f, 1f, 0.8f), true, true);
        _coinMesh = cb.ToMesh("Coin3D");
        _meshes.Add(_coinMesh);

        Car3DSettings.SetLayer(transform);
        Board3D.Current = this;
        _lastPlayer = P(_player.position);
        _camX = _lastPlayer.x;
        _introT = 0f;
        return true;
    }

    private void Revert()
    {
        if (_cam2D != null)
        {
            UniversalAdditionalCameraData d2 = _cam2D.GetUniversalAdditionalCameraData();
            if (d2 != null && d2.renderType == CameraRenderType.Overlay) { d2.renderType = CameraRenderType.Base; d2.SetRenderer(0); }
            _cam2D.cullingMask = _mask2D;
        }
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        Board3D.Clear(this);
        for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
        FlRender.Release();
    }

    private static Vector3 P(Vector3 board, float h = 0f) => new Vector3(board.x * K, h, board.y * K);

    private MeshRenderer Spawn(string name, FlMeshBuilder b, Material m, bool cast, Transform parent)
    {
        if (b.Count == 0) return null;
        Mesh mesh = b.ToMesh(name);
        _meshes.Add(mesh);
        return FlEnv.Spawn(name, parent, mesh, m, 0, cast);
    }

    /// <summary>
    /// Fren lambalari. Konum modelin kosegenlerinden olculur: arka yuzeyin gercek derinligi, stop lambasi yuksekligi
    /// (govde yuksekliginin ~%56'si) ve arka genislik. Bicim arabaya gore: yatay cift cubuk, boydan boya isik seridi,
    /// yuvarlak ciftler, dikey lambalar; hepsinde arka camin ustunde ucuncu fren lambasi.
    /// </summary>
    private static void BrakeLamps(FlMeshBuilder b, Mesh mesh, float s, string carId)
    {
        const int Bars = 1, Strip = 2, Round = 4, Vertical = 8, Center = 16;
        int style;
        switch (carId)
        {
            case "rookie": style = Vertical; break;                 // aile vani: dikey uzun lambalar
            case "frost": style = Round; break;                     // sehir hatchback: yuvarlak
            case "desertfox": style = Bars | Strip; break;          // sportif hatch: cubuklar + ince serit
            case "redhawk": style = Strip; break;                   // elektrikli: boydan boya isik seridi
            case "midnight": style = Bars | Vertical; break;        // premium sedan: L bicimi
            case "apex": style = Vertical | Strip; break;           // luks SUV
            case "stormgt": style = Round; break;                   // performans coupe: yuvarlak ciftler
            case "phantom": style = Strip | Center; break;          // pist arabasi: ince serit + orta yagmur lambasi
            default: style = Bars; break;
        }
        Bounds bb = mesh.bounds;
        Vector3[] vs = mesh.vertices;
        float cx = bb.center.x, H = bb.size.y;
        float lampY = bb.min.y + H * 0.56f, topY = bb.min.y + H * 0.84f;
        float zCut = bb.min.z + bb.size.z * 0.08f;
        float xMax = 0f, zLamp = float.MaxValue, zTop = float.MaxValue;
        for (int i = 0; i < vs.Length; i++)
        {
            Vector3 v = vs[i];
            float ax = Mathf.Abs(v.x - cx);
            if (v.z <= zCut && Mathf.Abs(v.y - lampY) < H * 0.16f && ax > xMax) xMax = ax;
        }
        if (xMax < bb.size.x * 0.25f) xMax = bb.size.x * 0.44f;
        for (int i = 0; i < vs.Length; i++)
        {
            Vector3 v = vs[i];
            float ax = Mathf.Abs(v.x - cx);
            if (Mathf.Abs(v.y - lampY) < H * 0.1f && ax > xMax * 0.45f && v.z < zLamp) zLamp = v.z;
            if (Mathf.Abs(v.y - topY) < H * 0.07f && ax < xMax * 0.35f && v.z < zTop) zTop = v.z;
        }
        if (zLamp == float.MaxValue) zLamp = bb.min.z;
        if (zTop == float.MaxValue) zTop = bb.min.z + bb.size.z * 0.12f;

        // model uzayi -> _playerModel yerel uzayi (FitModel ile ayni donusum)
        float X = xMax * s, W = X * 2f;
        float y = (lampY - bb.min.y) * s, z = (zLamp - bb.center.z) * s - 0.035f;
        FlMat red = new FlMat(255, 26, 18, 0.2f, 0f, 0f, FlMat.Emissive);
        FlMat hot = new FlMat(255, 90, 60, 0.2f, 0f, 0f, FlMat.Emissive);
        const float t = 0.03f;                                    // lamba kalinligi (govdeye gomulu durur)
        if ((style & Bars) != 0)
            for (int sd = -1; sd <= 1; sd += 2)
            {
                b.Box(new Vector3(sd * (X - W * 0.15f), y - W * 0.022f, z), new Vector3(W * 0.25f, W * 0.044f, t), red);
                b.Box(new Vector3(sd * (X - W * 0.07f), y - W * 0.012f, z - 0.004f), new Vector3(W * 0.07f, W * 0.024f, t), hot);
            }
        if ((style & Strip) != 0)
        {
            b.Box(new Vector3(0f, y + W * 0.03f, z), new Vector3(W * 0.94f, W * 0.016f, t), red);
            for (int sd = -1; sd <= 1; sd += 2)
                b.Box(new Vector3(sd * (X - W * 0.06f), y + W * 0.012f, z - 0.004f), new Vector3(W * 0.1f, W * 0.05f, t), hot);
        }
        if ((style & Round) != 0)
            for (int sd = -1; sd <= 1; sd += 2)
                for (int k = 0; k < 2; k++)
                {
                    Vector3 c = new Vector3(sd * (X - W * (0.085f + k * 0.125f)), y, z + t * 0.5f);
                    b.Cylinder(c, c + Vector3.back * t, W * 0.052f, W * 0.052f, 18, k == 0 ? red : hot, true, true);
                }
        if ((style & Vertical) != 0)
            for (int sd = -1; sd <= 1; sd += 2)
                b.Box(new Vector3(sd * (X - W * 0.045f), y - W * 0.07f, z), new Vector3(W * 0.05f, W * 0.2f, t), red);
        if ((style & Center) != 0)
            b.Box(new Vector3(0f, (bb.size.y * 0.2f) * s, z), new Vector3(W * 0.06f, W * 0.07f, t), hot);
        // ucuncu fren lambasi (arka camin ustu)
        b.Box(new Vector3(0f, (topY - bb.min.y) * s, (zTop - bb.center.z) * s - 0.03f), new Vector3(W * 0.24f, W * 0.014f, t), red);
    }

    private static MeshRenderer FitModel(Transform parent, Mesh mesh, float lengthM)
    {
        Bounds b = mesh.bounds;
        float s = lengthM / Mathf.Max(0.1f, b.size.z);
        MeshRenderer r = FlEnv.Spawn("Body", parent, mesh, FlEnv.LitTwoSided, 0, true);
        r.transform.localScale = Vector3.one * s;
        r.transform.localPosition = new Vector3(-b.center.x * s, -b.min.y * s, -b.center.z * s);
        r.gameObject.layer = Car3DSettings.Layer;
        return r;
    }

    private float R01() => (float)_rng.NextDouble();
    private float Rr(float a, float b) => a + (b - a) * R01();

    // ------------------------------------------------------------------ yol parcalari
    private void BuildSky()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        b.Sphere(Vector3.zero, Vector3.one * 600f, 24, 12, new FlMat(255, 255, 255, 1f));
        Mesh m = b.ToMesh("Sky");
        _meshes.Add(m);
        MeshRenderer r = FlEnv.Spawn("Sky", transform, m, FlEnv.Sky, 0, false);
        r.gameObject.AddComponent<SkyFollow>().Cam = () => _cam3D;
    }

    private Transform BuildChunk(int index)
    {
        GameObject go = new GameObject("Chunk" + index);
        go.transform.SetParent(transform, false);
        FlMeshBuilder ground = new FlMeshBuilder(), road = new FlMeshBuilder(), marks = new FlMeshBuilder(), props = new FlMeshBuilder(), plants = new FlMeshBuilder();
        float L = ChunkLen, z0 = 0f, z1 = L;
        Color32 gc = _theme == "city" ? new Color32(150, 148, 140, 255) : _theme == "desert" ? new Color32(214, 180, 126, 255) : _theme == "snow" ? new Color32(236, 240, 246, 255) : new Color32(88, 140, 62, 255);
        FlMat gm = new FlMat(gc, 0.9f, 0f, 0f, FlMat.Ground);
        ground.Quad(new Vector3(-160f, -0.05f, z0), new Vector3(-160f, -0.05f, z1), new Vector3(160f, -0.05f, z1), new Vector3(160f, -0.05f, z0), gm);

        // asfalt + banket
        FlMat asphalt = new FlMat(_theme == "desert" ? new Color32(96, 90, 84, 255) : new Color32(66, 68, 72, 255), 0.85f, 0f, 0f, FlMat.Ground);
        FlMat shoulder = new FlMat(116, 114, 110, 0.9f, 0f, 0f, FlMat.Ground);
        road.Quad(new Vector3(-RoadHalfM - 1.6f, 0f, z0), new Vector3(-RoadHalfM - 1.6f, 0f, z1), new Vector3(RoadHalfM + 1.6f, 0f, z1), new Vector3(RoadHalfM + 1.6f, 0f, z0), shoulder);
        road.Quad(new Vector3(-RoadHalfM, 0.005f, z0), new Vector3(-RoadHalfM, 0.005f, z1), new Vector3(RoadHalfM, 0.005f, z1), new Vector3(RoadHalfM, 0.005f, z0), asphalt);
        FlMat white = new FlMat(236, 236, 230, 0.6f);
        float lane = RoadHalfM / 2f;
        for (int k = -1; k <= 1; k += 2)
            for (float z = z0 + 1f; z < z1; z += 12f)
                Strip(marks, k * lane, z, z + 6f, 0.15f, white);
        // orta cizgi: tek yonde kesikli beyaz, cift yonde cift sari (ikisi de kurulur, SetRoadMode secer)
        FlMeshBuilder dash = new FlMeshBuilder(), yellow = new FlMeshBuilder();
        for (float z = z0 + 1f; z < z1; z += 12f) Strip(dash, 0f, z, z + 6f, 0.15f, white);
        FlMat yel = new FlMat(250, 200, 40, 0.55f);
        Strip(yellow, -0.16f, z0, z1, 0.13f, yel);
        Strip(yellow, 0.16f, z0, z1, 0.13f, yel);
        Strip(marks, -RoadHalfM + 0.25f, z0, z1, 0.2f, white);
        Strip(marks, RoadHalfM - 0.25f, z0, z1, 0.2f, white);

        // bariyerler (celik korkuluk)
        FlMat steel = new FlMat(196, 200, 206, 0.35f, 0.8f);
        foreach (float x in new[] { -RoadHalfM - 1.9f, RoadHalfM + 1.9f })
        {
            props.Box(new Vector3(x, 0.55f, (z0 + z1) * 0.5f), new Vector3(0.08f, 0.32f, L), steel);
            for (float z = z0 + 2f; z < z1; z += 4f) props.Box(new Vector3(x, 0f, z), new Vector3(0.12f, 0.7f, 0.12f), steel);
        }
        // isik direkleri
        FlMat pole = new FlMat(170, 172, 176, 0.4f, 0.6f);
        FlMat lamp = new FlMat(255, 240, 200, 0.3f, 0f, 0f, FlMat.Emissive);
        for (float z = z0 + 10f; z < z1; z += 30f)
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * (RoadHalfM + 2.6f);
                props.Cylinder(new Vector3(x, 0f, z), new Vector3(x, 9f, z), 0.14f, 0.1f, 7, pole);
                props.Cylinder(new Vector3(x, 9f, z), new Vector3(x - s * 2.2f, 9.3f, z), 0.07f, 0.07f, 5, pole);
                props.Box(new Vector3(x - s * 2.4f, 9.05f, z), new Vector3(0.9f, 0.15f, 0.35f), lamp);
            }
        // ust tabela (bazen)
        if (index % 3 == 1 && _theme != "desert")
        {
            float z = z0 + 30f;
            foreach (int s in new[] { -1, 1 }) props.Cylinder(new Vector3(s * (RoadHalfM + 2.2f), 0f, z), new Vector3(s * (RoadHalfM + 2.2f), 7.2f, z), 0.25f, 0.25f, 8, steel);
            props.Box(new Vector3(0f, 6.8f, z), new Vector3(RoadHalfM * 2f + 4.4f, 0.4f, 0.4f), steel);
            props.Box(new Vector3(-lane, 5.6f, z - 0.1f), new Vector3(lane * 1.7f, 2.0f, 0.12f), new FlMat(20, 110, 60, 0.4f));
            props.Box(new Vector3(lane, 5.6f, z - 0.1f), new Vector3(lane * 1.7f, 2.0f, 0.12f), new FlMat(20, 110, 60, 0.4f));
        }

        // cevre
        for (int side = -1; side <= 1; side += 2)
        {
            if (_theme == "city")
            {
                float z = z0;
                while (z < z1 - 4f)
                {
                    float d = Rr(10f, 18f), w = Rr(12f, 20f), hgt = Rr(10f, 38f);
                    float x = side * (RoadHalfM + 9f + w * 0.5f + Rr(0f, 4f));
                    Color32 c = new Color32((byte)_rng.Next(120, 236), (byte)_rng.Next(110, 220), (byte)_rng.Next(100, 210), 255);
                    props.Box(new Vector3(x, 0f, z + d * 0.5f), new Vector3(w, hgt, d), new FlMat(new Color32(c.r, c.g, c.b, (byte)(5 * 32 + _rng.Next(2, 14))), 0.7f, 0f, 0.1f, 128),
                        0f, new FlMat(FlMat.Mix(c, new Color32(60, 60, 64, 255), 0.55f), 0.85f, 0f, 0f, FlMat.Ground));
                    z += d + Rr(2f, 6f);
                }
                // kaldirim
                ground.Quad(new Vector3(side > 0 ? RoadHalfM + 2.2f : -RoadHalfM - 8f, 0.12f, z0), new Vector3(side > 0 ? RoadHalfM + 2.2f : -RoadHalfM - 8f, 0.12f, z1),
                    new Vector3(side > 0 ? RoadHalfM + 8f : -RoadHalfM - 2.2f, 0.12f, z1), new Vector3(side > 0 ? RoadHalfM + 8f : -RoadHalfM - 2.2f, 0.12f, z0), new FlMat(170, 166, 156, 0.85f, 0f, 0f, FlMat.Ground));
            }
            else
            {
                int n = _theme == "desert" ? 6 : 12;
                for (int k = 0; k < n; k++)
                {
                    float x = side * Rr(RoadHalfM + 5f, 70f), z = Rr(z0, z1);
                    Vector3 p = new Vector3(x, 0f, z);
                    float sc = Rr(0.8f, 1.4f);
                    if (_theme == "desert")
                    {
                        if (R01() < 0.5f)
                        {
                            FlMat g = new FlMat(80, 126, 62, 0.75f, 0f, 0f, FlMat.Plant);
                            plants.Cylinder(p, p + Vector3.up * 4f * sc, 0.35f, 0.3f, 8, g);
                            plants.Cylinder(p + new Vector3(0f, 2f * sc, 0f), p + new Vector3(0.9f, 2f * sc, 0f), 0.22f, 0.22f, 6, g);
                            plants.Cylinder(p + new Vector3(0.9f, 2f * sc, 0f), p + new Vector3(0.9f, 3.3f * sc, 0f), 0.22f, 0.2f, 6, g);
                        }
                        else props.Sphere(p, new Vector3(3f, 1.8f, 2.6f) * sc, 8, 5, new FlMat(170, 120, 84, 0.95f, 0f, 0f, FlMat.Ground), 0.3f);
                    }
                    else if (_theme == "snow" || R01() < 0.2f)
                    {
                        FlMat leaf = new FlMat(46, 86, 54, 0.8f, 0f, 0f, FlMat.Plant);
                        props.Cylinder(p, p + Vector3.up * 1.4f * sc, 0.25f * sc, 0.2f * sc, 6, new FlMat(96, 70, 48, 0.9f));
                        for (int t = 0; t < 3; t++)
                        {
                            float y0 = (1.1f + t * 1.6f) * sc, rr = (2.4f - t * 0.55f) * sc;
                            plants.Cylinder(p + Vector3.up * y0, p + Vector3.up * (y0 + 2.3f * sc), rr, 0.05f, 8, leaf, false, true);
                            if (_theme == "snow") plants.Cylinder(p + Vector3.up * (y0 + 1.3f * sc), p + Vector3.up * (y0 + 2.32f * sc), rr * 0.45f, 0.04f, 8, new FlMat(244, 248, 252, 0.7f), false, true);
                        }
                    }
                    else
                    {
                        props.Cylinder(p, p + Vector3.up * 2.6f * sc, 0.3f * sc, 0.2f * sc, 6, new FlMat(96, 70, 48, 0.9f));
                        Color32 lc = R01() < 0.7f ? new Color32(66, 128, 44, 255) : new Color32(98, 150, 52, 255);
                        for (int t = 0; t < 3; t++)
                        {
                            float a = t * 2.1f;
                            plants.Sphere(p + new Vector3(Mathf.Cos(a) * 0.9f, 3.6f + R01(), Mathf.Sin(a) * 0.9f) * sc, Vector3.one * 1.7f * sc, 8, 5, new FlMat(lc, 0.8f, 0f, 0f, FlMat.Plant), 0.6f);
                        }
                    }
                }
            }
        }

        Spawn("Ground", ground, FlEnv.Lit, false, go.transform);
        Spawn("Road", road, FlEnv.Pavement, false, go.transform);
        Spawn("Marks", marks, FlEnv.Overlay, false, go.transform);
        MeshRenderer cd = Spawn("CenterDash", dash, FlEnv.Overlay, false, go.transform);
        MeshRenderer cy = Spawn("CenterYellow", yellow, FlEnv.Overlay, false, go.transform);
        if (cd != null) { _centerDash.Add(cd.gameObject); cd.gameObject.SetActive(!_twoWay); }
        if (cy != null) { _centerYellow.Add(cy.gameObject); cy.gameObject.SetActive(_twoWay); }
        Spawn("Props", props, FlEnv.Lit, true, go.transform);
        Spawn("Plants", plants, FlEnv.LitTwoSided, true, go.transform);
        return go.transform;
    }

    private static void Strip(FlMeshBuilder b, float x, float z0, float z1, float w, FlMat m)
    {
        float y = 0.012f;
        b.Quad(new Vector3(x - w * 0.5f, y, z0), new Vector3(x - w * 0.5f, y, z1), new Vector3(x + w * 0.5f, y, z1), new Vector3(x + w * 0.5f, y, z0), m);
    }

    // ------------------------------------------------------------------ kayitlar (DriverGame havuzlari)
    public void AddTraffic(SpriteRenderer sr)
    {
        GameObject go = new GameObject("Traffic3D");
        go.transform.SetParent(transform, false);
        go.layer = Car3DSettings.Layer;
        _cars.Add(new Car { Src = sr, T = go.transform });
    }

    public void AddCoin(Transform t)
    {
        MeshRenderer r = FlEnv.Spawn("Coin3D", transform, _coinMesh, FlEnv.Lit, 0, true);
        r.gameObject.layer = Car3DSettings.Layer;
        _coins.Add(new Coin3 { Src = t, T = r.transform });
    }

    /// <summary>Cift yonlu yol: orta cizgi cift sari olur.</summary>
    public void SetRoadMode(bool twoWay)
    {
        _twoWay = twoWay;
        for (int i = 0; i < _centerDash.Count; i++) if (_centerDash[i] != null) _centerDash[i].SetActive(!twoWay);
        for (int i = 0; i < _centerYellow.Count; i++) if (_centerYellow[i] != null) _centerYellow[i].SetActive(twoWay);
    }

    /// <summary>Checkpoint takini verilen tahta yuksekligine (DriverGame y) koyar.</summary>
    public void ShowCheckpoint(float yBoard)
    {
        if (_checkpoint == null)
        {
            GameObject go = new GameObject("Checkpoint3D");
            go.transform.SetParent(transform, false);
            _checkpoint = go.transform;
            FlMeshBuilder b = new FlMeshBuilder(), glow = new FlMeshBuilder(), road = new FlMeshBuilder();
            FlMat post = new FlMat(236, 238, 240, 0.4f, 0.5f);
            float x = RoadHalfM + 1.2f;
            foreach (int sd in new[] { -1, 1 }) b.Cylinder(new Vector3(sd * x, 0f, 0f), new Vector3(sd * x, 6.4f, 0f), 0.32f, 0.28f, 10, post);
            b.Box(new Vector3(0f, 6.2f, 0f), new Vector3(x * 2f + 0.6f, 1.1f, 0.35f), new FlMat(30, 170, 80, 0.45f));
            glow.Box(new Vector3(0f, 6.2f, -0.2f), new Vector3(x * 1.4f, 0.5f, 0.06f), new FlMat(160, 255, 170, 0.3f, 0f, 0f, FlMat.Emissive));
            // yerde dama deseni
            FlMat w = new FlMat(240, 240, 240, 0.6f), k = new FlMat(30, 30, 34, 0.6f);
            int n = 12;
            float cw = RoadHalfM * 2f / n;
            for (int r = 0; r < 2; r++)
                for (int i = 0; i < n; i++)
                {
                    float x0 = -RoadHalfM + i * cw, zz = r * cw;
                    road.Quad(new Vector3(x0, 0.014f, zz), new Vector3(x0, 0.014f, zz + cw), new Vector3(x0 + cw, 0.014f, zz + cw), new Vector3(x0 + cw, 0.014f, zz), (i + r) % 2 == 0 ? w : k);
                }
            Spawn("Arch", b, FlEnv.Lit, true, _checkpoint);
            Spawn("Glow", glow, FlEnv.Lit, false, _checkpoint);
            Spawn("Checker", road, FlEnv.Overlay, false, _checkpoint);
            Car3DSettings.SetLayer(_checkpoint);
        }
        _checkpoint.position = new Vector3(0f, 0f, yBoard * K);
        _checkpoint.gameObject.SetActive(true);
    }

    /// <summary>DriverGame her kare: hiz (0..1), fren isigi (0..1), oyun suruyor mu.</summary>
    public void SetDrive(float speed01, float brake, bool running)
    {
        _speed01 = speed01; _brake = brake; _running = running;
    }

    // ------------------------------------------------------------------ her kare
    private void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (_player == null) return;

        // oyuncu
        Vector3 pp = P(_player.position);
        Vector3 vel = dt > 1e-5f ? (pp - _lastPlayer) / dt : Vector3.zero;
        _lastPlayer = pp;
        float yaw = -_player.eulerAngles.z;
        _roll = Mathf.Lerp(_roll, Mathf.Clamp(-vel.x * 0.6f, -4f, 4f), 1f - Mathf.Exp(-dt * 8f));
        _playerT.SetPositionAndRotation(pp, Quaternion.Euler(0f, yaw, 0f));
        _playerModel.localRotation = Quaternion.Euler(-_brake * 1.6f, 0f, _roll);
        bool visible = _playerSr == null || _playerSr.color.a > 0.6f;
        for (int i = 0; i < _playerRs.Count; i++) if (_playerRs[i] != null) _playerRs[i].enabled = visible;
        if (_brakeLights != null) _brakeLights.gameObject.SetActive(_brake > 0.2f && visible);

        // trafik
        for (int i = 0; i < _cars.Count; i++)
        {
            Car c = _cars[i];
            bool on = c.Src != null && c.Src.gameObject.activeSelf;
            if (c.T.gameObject.activeSelf != on) c.T.gameObject.SetActive(on);
            if (!on) continue;
            string name = c.Src.sprite != null ? c.Src.sprite.name : "";
            if (c.Model != name)
            {
                c.Model = name;
                if (c.R != null) Destroy(c.R.gameObject);
                string id = CarWorld3D.TrafficModel(name, 1.22f, i * 7 + _rng.Next(0, 100));
                FlModel m = FlModel.Load("Car3D/Models/" + id, false);
                if (m != null) c.R = FitModel(c.T, m.Mesh, 1.22f * K);
            }
            c.T.SetPositionAndRotation(P(c.Src.transform.position), Quaternion.Euler(0f, -c.Src.transform.eulerAngles.z, 0f));
        }

        // coinler
        float t = Time.time;
        for (int i = 0; i < _coins.Count; i++)
        {
            Coin3 c = _coins[i];
            bool on = c.Src != null && c.Src.gameObject.activeSelf;
            if (c.T.gameObject.activeSelf != on) c.T.gameObject.SetActive(on);
            if (!on) continue;
            c.T.SetPositionAndRotation(P(c.Src.position, 1.1f + Mathf.Sin(t * 3f + i) * 0.15f), Quaternion.Euler(0f, t * 220f + i * 40f, 0f));
        }

        // yol parcalarini oyuncunun onune tasi
        for (int i = 0; i < _chunks.Count; i++)
        {
            Transform c = _chunks[i];
            if (c.position.z + ChunkLen < pp.z - 30f)
            {
                float maxZ = float.MinValue;
                for (int j = 0; j < _chunks.Count; j++) maxZ = Mathf.Max(maxZ, _chunks[j].position.z);
                c.position = new Vector3(0f, 0f, maxZ + ChunkLen);
            }
        }

        UpdateCam(dt, pp);
        UpdateFx(Time.unscaledDeltaTime);
        UpdateMarks();
    }

    /// <summary>
    /// Ekran oranina uyan takip kamerasi. Dikeyde yatay gorus dar oldugu icin kamera, arabanin hizasinda
    /// ~ViewHalfWidth kadar yari genislik gorecek uzakliga cekilir (yan seritler ve gelen trafik gorunur);
    /// araba ekranin alt kisminda durur, ust taraf yolun ilerisini gosterir. Hizlaninca FOV hafif acilir.
    /// </summary>
    private void UpdateCam(float dt, Vector3 pp)
    {
        float aspect = Screen.width / Mathf.Max(1f, Screen.height);
        float portrait = Mathf.Clamp01((1f - aspect) / (1f - 0.45f));          // 0 = kare/yatay, 1 = 9:20 telefon
        float baseFov = Mathf.Lerp(58f, 70f, portrait);
        float tanH = Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad) * aspect;
        float wantDist = Mathf.Clamp(ViewHalfWidth / Mathf.Max(0.05f, tanH), 9.5f, 18.5f);
        _dist = Mathf.Lerp(_dist, wantDist, 1f - Mathf.Exp(-dt * 2f));
        float pitch = Mathf.Lerp(17f, 34f, portrait) * Mathf.Deg2Rad;          // kameranin arabaya bakis egimi
        float h = _dist * Mathf.Sin(pitch) + 1.2f, back = _dist * Mathf.Cos(pitch);

        // yana takip: yolun ortasina hafif yaslanir, ani serit degisiminde yumusak
        float follow = Mathf.Lerp(0.6f, 0.72f, portrait);
        _camX = Mathf.Lerp(_camX, pp.x * follow, 1f - Mathf.Exp(-dt * 3.5f));
        Vector3 eye = new Vector3(_camX, h, pp.z - back);
        Vector3 target = pp + new Vector3((_camX - pp.x) * 0.25f, 0.9f, 0f);

        float fovNow = baseFov + 7f * _speed01;
        _fov = Mathf.Lerp(_fov, fovNow, 1f - Mathf.Exp(-dt * 3f));
        // arabayi ekranin altina yakin tutmak icin bakis acisini yukari kaydir
        float lift = Mathf.Atan((1f - 2f * CarScreenY) * Mathf.Tan(_fov * 0.5f * Mathf.Deg2Rad)) * Mathf.Rad2Deg;

        Quaternion rot = Quaternion.LookRotation(target - eye) * Quaternion.Euler(-lift, 0f, 0f);
        if (_introT >= 0f)
        {
            // geri sayim: arabanin onunden donerek arkasina gecer
            if (HoldIntro) _introT = 0f; else _introT += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(_introT / 2.6f), e = u * u * (3f - 2f * u);
            float a = Mathf.Lerp(160f, 0f, e) * Mathf.Deg2Rad;
            float r = Mathf.Lerp(7f, back, e);
            Vector3 orbit = pp + new Vector3(Mathf.Sin(a) * r, Mathf.Lerp(1.8f, h, e), -Mathf.Cos(a) * r);
            eye = Vector3.Lerp(orbit, eye, e * e);
            Quaternion orbitRot = Quaternion.LookRotation(pp + Vector3.up * 0.8f - eye);
            rot = Quaternion.Slerp(orbitRot, rot, e);
            if (u >= 1f || _running) _introT = -1f;
        }
        if (_shakeT > 0f)
        {
            _shakeT -= Time.unscaledDeltaTime;
            float k = _shakeAmp * Mathf.Clamp01(_shakeT / Mathf.Max(0.01f, _shakeDur));
            float tt = Time.unscaledTime * 45f;
            eye += new Vector3(Mathf.PerlinNoise(tt, 0.3f) - 0.5f, Mathf.PerlinNoise(0.8f, tt) - 0.5f, 0f) * k;
        }
        _cam3D.transform.SetPositionAndRotation(eye, rot);
        _cam3D.fieldOfView = _fov;
        _cam3D.aspect = aspect;
    }

    // ------------------------------------------------------------------ IBoard3D
    public bool ScreenToBoard(Vector2 screen, out Vector2 board)
    {
        board = Vector2.zero;
        Ray r = _cam3D.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
        if (Mathf.Abs(r.direction.y) < 1e-4f) return false;
        float t = (0.7f - r.origin.y) / r.direction.y;
        if (t <= 0f) return false;
        Vector3 w = r.origin + r.direction * t;
        board = new Vector2(w.x / K, w.z / K);
        return true;
    }

    public Vector2? BoardToScreen(Vector3 board, float heightM)
    {
        Vector3 sp = _cam3D.WorldToScreenPoint(P(board, heightM));
        if (sp.z <= 0f) return null;
        return new Vector2(sp.x, sp.y);
    }

    public void Shake(float strength, float duration)
    {
        _shakeAmp = strength * K * 0.4f;
        _shakeDur = Mathf.Max(0.05f, duration);
        _shakeT = _shakeDur;
    }

    // ------------------------------------------------------------------ efektler
    private sealed class Fx3 { public Transform T; public MeshRenderer R; public Vector3 Vel; public float Age, Life, Size; public int Kind; }
    private readonly List<Fx3> _fx = new List<Fx3>();
    private Mesh _puff, _spark, _chip, _smoke;

    private Fx3 Take(int kind)
    {
        for (int i = 0; i < _fx.Count; i++) if (_fx[i].Kind == kind && !_fx[i].T.gameObject.activeSelf) return _fx[i];
        if (_fx.Count > 120) return null;
        if (_puff == null)
        {
            FlMeshBuilder a = new FlMeshBuilder(); a.Sphere(Vector3.zero, Vector3.one, 8, 5, new FlMat(220, 218, 214, 0.9f, 0f, 0f, FlMat.Cloud)); _puff = a.ToMesh("Puff");
            FlMeshBuilder b = new FlMeshBuilder(); b.Sphere(Vector3.zero, Vector3.one, 6, 4, new FlMat(255, 220, 120, 0.3f, 0f, 0f, FlMat.Emissive)); _spark = b.ToMesh("Spark");
            FlMeshBuilder c = new FlMeshBuilder(); c.Box(Vector3.zero, Vector3.one, new FlMat(200, 210, 220, 0.2f, 0.4f, 0.8f)); _chip = c.ToMesh("Chip");
            FlMeshBuilder d = new FlMeshBuilder(); d.Sphere(Vector3.zero, Vector3.one, 8, 5, new FlMat(54, 52, 50, 0.95f, 0f, 0f, FlMat.Cloud)); _smoke = d.ToMesh("Smoke");
            _meshes.Add(_puff); _meshes.Add(_spark); _meshes.Add(_chip); _meshes.Add(_smoke);
        }
        MeshRenderer r = FlEnv.Spawn("Fx", transform, kind == 0 ? _puff : kind == 1 ? _spark : kind == 3 ? _smoke : _chip, FlEnv.Lit, 0, false);
        r.gameObject.layer = Car3DSettings.Layer;
        Fx3 f = new Fx3 { T = r.transform, R = r, Kind = kind };
        _fx.Add(f);
        return f;
    }

    private void Emit(int kind, Vector3 pos, Vector3 vel, float size, float life)
    {
        Fx3 f = Take(kind);
        if (f == null) return;
        f.T.position = pos; f.Vel = vel; f.Age = 0f; f.Life = life; f.Size = size;
        f.T.localScale = Vector3.one * 0.02f;
        f.T.rotation = Random.rotation;
        f.T.gameObject.SetActive(true);
    }

    private void UpdateFx(float dt)
    {
        for (int i = 0; i < _fx.Count; i++)
        {
            Fx3 f = _fx[i];
            if (!f.T.gameObject.activeSelf) continue;
            f.Age += dt;
            float u = f.Age / f.Life;
            if (u >= 1f) { f.T.gameObject.SetActive(false); continue; }
            bool cloud = f.Kind == 0 || f.Kind == 3;
            f.Vel *= Mathf.Exp(-dt * (cloud ? 2.5f : 1.2f));
            if (f.Kind == 2) f.Vel += Vector3.down * 9.8f * dt;
            if (f.Kind == 3) f.Vel += Vector3.up * 3.5f * dt;         // koyu duman yukselir
            f.T.position += f.Vel * dt;
            if (f.T.position.y < 0.02f && f.Kind == 2) { Vector3 p = f.T.position; p.y = 0.02f; f.T.position = p; f.Vel *= 0.4f; }
            float s = cloud ? f.Size * Mathf.Lerp(0.4f, 1.4f, u) * (1f - u * 0.6f) : f.Size * (1f - u * 0.7f);
            f.T.localScale = f.Kind == 2 ? new Vector3(s, s * 0.3f, s * 0.7f) : Vector3.one * s;
            if (f.Kind == 2) f.T.Rotate(f.Vel.magnitude * 60f * dt, 0f, 0f, Space.Self);
        }
    }

    /// <summary>Lastik dumani (Fx.Puff): arabanin arkasinda, yerden.</summary>
    public void Puff(Vector3 board, Vector2 moveDir, int count, float size)
    {
        Vector3 p = P(board, 0.35f);
        Vector3 fwd = new Vector3(0f, 0f, 1f);
        for (int i = 0; i < count; i++)
            Emit(0, p, fwd * Random.Range(4f, 9f) * _speed01 + new Vector3(Random.Range(-1f, 1f), Random.Range(0.4f, 1.2f), Random.Range(-1f, 1f)), size * K * 0.7f, 0.7f);
    }

    /// <summary>Coin / carpma kivilcimlari.</summary>
    public void Sparkle(Vector3 board, Color col, int count)
    {
        Vector3 p = P(board, 1.0f);
        for (int i = 0; i < count; i++)
            Emit(1, p, Random.onUnitSphere * Random.Range(2f, 5f) + Vector3.forward * 8f * _speed01, Random.Range(0.12f, 0.22f), 0.45f);
    }

    /// <summary>Carpismada sacilan cam / kaporta parcalari.</summary>
    public void Debris(Vector3 board)
    {
        Vector3 p = P(board, 0.8f);
        // carpma ani: kisa parlama, cam + kaporta parcalari, kivilcim yagmuru, toz ve yukselen koyu duman
        Emit(1, p, Vector3.zero, 2.6f, 0.14f);
        for (int i = 0; i < 26; i++)
            Emit(2, p, new Vector3(Random.Range(-8f, 8f), Random.Range(2f, 8f), Random.Range(-4f, 10f)), Random.Range(0.12f, 0.4f), Random.Range(1.2f, 1.9f));
        for (int i = 0; i < 16; i++)
            Emit(1, p, new Vector3(Random.Range(-10f, 10f), Random.Range(1f, 7f), Random.Range(-6f, 12f)), Random.Range(0.08f, 0.18f), Random.Range(0.35f, 0.7f));
        for (int i = 0; i < 7; i++)
            Emit(0, p, Random.onUnitSphere * 3.5f + Vector3.up * 2f, Random.Range(1.3f, 2.4f), 1.2f);
        for (int i = 0; i < 6; i++)
            Emit(3, p + Random.insideUnitSphere * 0.6f, new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(1.5f, 3.5f), Random.Range(-1f, 2f)), Random.Range(1.6f, 2.8f), Random.Range(1.8f, 2.6f));
    }

    // --- fren izleri
    private sealed class Mark3 { public Transform T; public float Born; }
    private readonly List<Mark3> _marks = new List<Mark3>();
    private Mesh _markMesh;

    public void SkidMark(Vector3 board, float yaw2D)
    {
        if (_markMesh == null)
        {
            FlMeshBuilder b = new FlMeshBuilder();
            b.Flat(Vector3.zero, 0.28f, 0.8f, 0f, new FlMat(26, 26, 28, 0.9f));
            _markMesh = b.ToMesh("Skid");
            _meshes.Add(_markMesh);
        }
        Mark3 m = null;
        for (int i = 0; i < _marks.Count; i++) if (!_marks[i].T.gameObject.activeSelf) { m = _marks[i]; break; }
        if (m == null)
        {
            if (_marks.Count >= 160) return;
            MeshRenderer r = FlEnv.Spawn("Skid", transform, _markMesh, FlEnv.Overlay, 0, false);
            r.gameObject.layer = Car3DSettings.Layer;
            m = new Mark3 { T = r.transform };
            _marks.Add(m);
        }
        m.Born = Time.time;
        m.T.SetPositionAndRotation(P(board, 0.015f), Quaternion.Euler(0f, -yaw2D, 0f));
        m.T.gameObject.SetActive(true);
    }

    private void UpdateMarks()
    {
        float now = Time.time;
        for (int i = 0; i < _marks.Count; i++)
        {
            Mark3 m = _marks[i];
            if (m.T.gameObject.activeSelf && (now - m.Born > 5f || m.T.position.z < _lastPlayer.z - 30f)) m.T.gameObject.SetActive(false);
        }
    }
}

/// <summary>Gokyuzu kuresi kamerayla birlikte hareket eder (sonsuz uzaklik hissi).</summary>
public sealed class SkyFollow : MonoBehaviour
{
    public System.Func<Camera> Cam;

    private void LateUpdate()
    {
        Camera c = Cam != null ? Cam() : null;
        if (c != null) transform.position = c.transform.position;
    }
}
