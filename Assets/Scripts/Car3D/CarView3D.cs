using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>Araba bulmacasi 3D gorunum ayari (Ayarlar / DEV panelinden degisir; sonraki bolumde gecerli olur).</summary>
public static class Car3DSettings
{
    private const string Key = "car3d_on";
    /// <summary>3D dunyanin cizildigi katman (2D kamera bu katmani gormez).</summary>
    public const int Layer = 29;

    public static bool Enabled
    {
        get => PlayerPrefs.GetInt(Key, 1) == 1;
        set { PlayerPrefs.SetInt(Key, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    /// <summary>3D renderer kurulu mu (Smart Driver > Developer > Setup 3D Flight Renderer) ve cihaz destekliyor mu.</summary>
    public static bool Available => FlRender.RendererIndex > 0 && SystemInfo.graphicsShaderLevel >= 35;

    public static void SetLayer(Transform t)
    {
        t.gameObject.layer = Layer;
        for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i));
    }
}

/// <summary>
/// ARABA BULMACASI 3D. Oyun mantigi (2D carpisma kutulari, izgara hareketi, kurallar) aynen calisir ve gorunmez;
/// bolum acilinca ayni yerlere gercek 3D bir dunya kurulur ve 3D arabalar her karede 2D ikizlerini izler.
/// Kamera: perspektif, 3/4 acidan (oyuncunun arkasindan-yukaridan) tum bolumu ekrana sigdirir; acilista kisa bir
/// sinematik inis yapar. Dokunma / kaydirma 3D kameradan zemine isinla 2D koordinata cevrilir (Board3D),
/// rehber eli ve ipuclari da 3D'deki arabanin ustunu gosterir. 2D kamera hicbir sey cizmez (sadece geriye uyum).
/// </summary>
[DefaultExecutionOrder(10000)]
public sealed class CarView3D : MonoBehaviour, IBoard3D
{
    public const float K = 3.6f;              // 1 oyun birimi = 3.6 m (araba kutusu 0.5 x 1.2 birim = 1.8 x 4.3 m)
    public const float Shear = 0.72f;         // yuksek nesnelerin arkalarini kapatma payi (yerlesim kurali)
    private const float Pitch = 57f;          // kamera egimi (derece, yataydan)
    private const float Fov = 34f;            // dikey gorus acisi
    private const float PickHeight = 0.7f;    // dokunma: araba govdesi yuksekligindeki duzlem (m)

    public static CarView3D Instance { get; private set; }

    private Camera _cam2D, _cam3D;
    private CarWorld3D _world;
    private readonly List<Mirror> _mirrors = new List<Mirror>();
    private readonly List<SpriteRenderer> _hidden = new List<SpriteRenderer>();
    private float _hideT;
    private bool _ok;
    private float _introT = -1f, _shakeT, _shakeDur, _shakeAmp;
    private int _lastW, _lastH;
    private Rect _lastSafe;
    private float _fitDist = 60f, _fitShift;
    private Vector3 _fitCenter;
    private float _fitDistBack, _fitShiftBack;   // tabla ters dururken (180 derece)
    private float _yaw, _zoom = 1f;
    private Vector3 _sunDir;
    private int _mask2D = ~0;

    /// <summary>3D gorunum calisiyor mu (dokunma / rehber donusumleri buna gore yapilir).</summary>
    public bool IsActive => _ok && _cam3D != null;
    public Camera Camera3D => _cam3D;

    private sealed class Mirror
    {
        public Transform Src;
        public BoxCollider2D Box;
        public bool Player;
        public MeshRenderer SirenA, SirenB;
        public Transform T, Model;
        public MeshRenderer R;
        public MaterialPropertyBlock Mpb;
        public float BaseScale, ModelScale, ModelHeight;
        public SpriteRenderer Sprite;
        public Color BaseColor;
        public Vector3 LastPos, Vel;
        public float Yaw, Pitch, Roll;
        public bool Init;
    }

    // ------------------------------------------------------------------ giris
    /// <summary>MobileBootstrap gameplay sahnelerinde cagirir.</summary>
    public static void Ensure()
    {
        if (Instance != null) return;
        if (!Car3DSettings.Enabled || !Car3DSettings.Available) { GeneratedLevels.PaintFallbackMap(); return; }
        if (FindFirstObjectByType<TopDownStepMove2D>() == null) return;
        Camera main = Camera.main;
        if (main == null || !main.orthographic) return;
        GameObject go = new GameObject("CarView3D");
        SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
        go.AddComponent<CarView3D>();
    }

    private void Awake()
    {
        Instance = this;
        _cam2D = Camera.main;
        if (_cam2D != null) _mask2D = _cam2D.cullingMask;
        try
        {
            _ok = Setup();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Car3D] kurulum hatasi, 2D gorunume donuluyor: " + e);
            _ok = false;
        }
        if (!_ok) Revert();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        for (int i = 0; i < _sirenMeshes.Count; i++) if (_sirenMeshes[i] != null) Destroy(_sirenMeshes[i]);
        _sirenMeshes.Clear();
        Board3D.Clear(this);
        if (_puffMesh != null) Destroy(_puffMesh);
        if (_markMesh != null) Destroy(_markMesh);
        if (_markMat != null) Destroy(_markMat);
        FlRender.Release();
    }

    private bool Setup()
    {
        if (_cam2D == null) return false;
        int level = LevelNumber(SceneManager.GetActiveScene().name);
        CarWorld3D.Theme theme = CarWorld3D.ThemeFor(level);
        bool golden = theme == CarWorld3D.Theme.Autumn;
        // 51+: ortam sahneden degil bolumden gelir; cevre de bolume gore dizilir
        int cur = LevelProgression.GetCurrentLevel();
        if (GeneratedLevels.TryLook(cur, out string look, out bool gold) && System.Enum.TryParse(look, true, out CarWorld3D.Theme own))
        {
            theme = own;
            golden = gold || own == CarWorld3D.Theme.Autumn;
            level = cur;
        }

        // --- 3D kamera (perspektif, temel kamera); 2D kamera ustte overlay ama hicbir sey cizmez
        GameObject cg = new GameObject("Cam3D");
        cg.transform.SetParent(transform, false);
        _cam3D = cg.AddComponent<Camera>();
        _cam3D.orthographic = false;
        _cam3D.fieldOfView = Fov;
        _cam3D.clearFlags = CameraClearFlags.SolidColor;
        _cam3D.backgroundColor = new Color(0.2f, 0.25f, 0.2f, 1f);
        _cam3D.cullingMask = 1 << Car3DSettings.Layer;
        _cam3D.nearClipPlane = 0.5f;
        _cam3D.farClipPlane = 600f;
        _cam3D.depth = _cam2D.depth - 1f;
        FlRender.SetupCamera(_cam3D);
        if (!FlRender.HighQuality) { Destroy(cg); return false; }

        UniversalAdditionalCameraData d3 = _cam3D.GetUniversalAdditionalCameraData();
        UniversalAdditionalCameraData d2 = _cam2D.GetUniversalAdditionalCameraData();
        if (d3 == null || d2 == null) { Destroy(cg); return false; }
        d3.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        d3.volumeLayerMask = 1 << Car3DSettings.Layer;
        d3.renderType = CameraRenderType.Base;

        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null)
        {
            urp.shadowDistance = 170f;
            urp.shadowCascadeCount = 2;
            urp.cascade2Split = 0.4f;
        }

        d2.SetRenderer(FlRender.RendererIndex);
        d2.renderType = CameraRenderType.Overlay;
        d2.renderPostProcessing = false;
        d2.renderShadows = false;
        _cam2D.cullingMask = 0;
        d3.cameraStack.Add(_cam2D);

        // --- isik / atmosfer
        FlEnv.TimeOfDay tod = theme == CarWorld3D.Theme.Night ? FlEnv.TimeOfDay.Dusk : golden ? FlEnv.TimeOfDay.Golden : FlEnv.TimeOfDay.Day;
        FlEnv.Apply(tod);
        Shader.SetGlobalVector(FlEnv.StudioId, new Vector4(2f, 1f, 0f, 0f));
        FlRender.SetupScene(transform, tod);
        CarWorld3D.ApplyLighting(theme, golden, level >= GeneratedLevels.FirstLevel);
        _sunDir = Shader.GetGlobalVector("_FlSunDir");

        // --- dunya
        _world = CarWorld3D.Build(transform, theme, level);
        _cam3D.backgroundColor = _world.Background;

        // --- arabalar
        foreach (PuzzleCarController c in FindObjectsByType<PuzzleCarController>(FindObjectsSortMode.None)) AddMirror(c.transform, false);
        TopDownStepMove2D p = FindFirstObjectByType<TopDownStepMove2D>();
        if (p != null) AddMirror(p.transform, true);
        Garage.SelectedChanged += OnCarSelected;

        BuildPuffs();
        Board3D.Current = this;
        Car3DSettings.SetLayer(transform);
        HideSprites();
        _introT = 0f;
        SyncCamera(0f);
        if (_world.Robotic && GeneratedLevels.Spins(cur)) BoardSpin.Attach(this);
        ThemeIntro.Attach(gameObject, cur);
        return true;
    }

    private void Revert()
    {
        GeneratedLevels.PaintFallbackMap();
        if (_cam2D != null)
        {
            UniversalAdditionalCameraData d2 = _cam2D.GetUniversalAdditionalCameraData();
            if (d2 != null && d2.renderType == CameraRenderType.Overlay)
            {
                d2.renderType = CameraRenderType.Base;
                d2.SetRenderer(0);
            }
            _cam2D.cullingMask = _mask2D;
        }
        for (int i = 0; i < _hidden.Count; i++) if (_hidden[i] != null) _hidden[i].forceRenderingOff = false;
        for (int i = 0; i < _sirenMeshes.Count; i++) if (_sirenMeshes[i] != null) Destroy(_sirenMeshes[i]);
        Destroy(gameObject);
    }

    private static int LevelNumber(string scene)
    {
        int i = scene.LastIndexOf("Level", System.StringComparison.OrdinalIgnoreCase);
        if (i >= 0 && int.TryParse(scene.Substring(i + 5), out int n)) return n;
        return 1;
    }

    private void OnDisable() { Garage.SelectedChanged -= OnCarSelected; }

    private void OnCarSelected(string id)
    {
        for (int i = 0; i < _mirrors.Count; i++)
            if (_mirrors[i].Player) SetModel(_mirrors[i], PlayerModelId());
    }

    // ------------------------------------------------------------------ arabalar
    private void AddMirror(Transform src, bool player)
    {
        BoxCollider2D box = src.GetComponent<BoxCollider2D>();
        if (box == null) return;
        Mirror m = new Mirror
        {
            Src = src, Box = box, Player = player,
            Sprite = src.GetComponent<SpriteRenderer>(),
            Mpb = new MaterialPropertyBlock(),
            BaseScale = Mathf.Abs(src.lossyScale.x)
        };
        m.BaseColor = m.Sprite != null ? m.Sprite.color : Color.white;
        GameObject go = new GameObject(player ? "Player3D" : "Car3D");
        go.transform.SetParent(transform, false);
        m.T = go.transform;
        GameObject mo = new GameObject("Model");
        mo.transform.SetParent(m.T, false);
        m.Model = mo.transform;
        string spriteName = m.Sprite != null && m.Sprite.sprite != null ? m.Sprite.sprite.name : "";
        string gen = player ? null : GeneratedLevels.TrafficModelFor(src.name); // 51+ bolumlerde cesitli modeller
        string id = player ? PlayerModelId() : gen ?? CarWorld3D.TrafficModel(spriteName, BoxLength(m), src.GetInstanceID());
        SetModel(m, id);
        if (player) BuildMark(m);
        _mirrors.Add(m);
    }

    /// <summary>Ambulans gorevinde oyuncunun araci ambulans; digerlerinde garajda secilen araba.</summary>
    private static string PlayerModelId() =>
        LevelTier.IsRescue(LevelProgression.GetCurrentLevel()) ? "t_ambulance" : CarWorld3D.PlayerModel();

    private float BoxLength(Mirror m) => m.Box.size.y * Mathf.Abs(m.Src.lossyScale.y);
    private float BoxWidth(Mirror m) => m.Box.size.x * Mathf.Abs(m.Src.lossyScale.x);

    private void SetModel(Mirror m, string id)
    {
        FlModel model = FlModel.Load("Car3D/Models/" + id, false);
        if (model == null) model = FlModel.Load("Car3D/Models/t_sedan_grey", false);
        if (model == null) return;
        if (m.R == null)
        {
            m.R = FlEnv.Spawn("Body", m.Model, model.Mesh, FlEnv.LitTwoSided, 0, true);
            m.R.gameObject.layer = Car3DSettings.Layer;
        }
        else m.R.GetComponent<MeshFilter>().sharedMesh = model.Mesh;
        Bounds b = model.Mesh.bounds;
        // oyuncu kutusu gorselden biraz buyuk: garajdaki gibi govde boyu = kutu boyu
        float len = (m.Player ? m.Box.bounds.size.y : BoxLength(m)) * K;
        float wid = (m.Player ? m.Box.bounds.size.x : BoxWidth(m)) * K;
        float s = Mathf.Min(len * 0.98f / Mathf.Max(0.1f, b.size.z), wid * 1.06f / Mathf.Max(0.1f, b.size.x));
        m.ModelScale = s;
        m.ModelHeight = b.size.y * s;
        m.R.transform.localPosition = new Vector3(-b.center.x * s, -b.min.y * s, -b.center.z * s);
        m.R.transform.localScale = Vector3.one * s;
        if (m.Player) BuildSiren(m, id == "t_ambulance", wid, len);
    }

    /// <summary>Ambulansin tavanina kirmizi / mavi yanip sonen tepe lambasi.</summary>
    private void BuildSiren(Mirror m, bool on, float wid, float len)
    {
        if (m.SirenA != null) { Destroy(m.SirenA.transform.parent.gameObject); m.SirenA = m.SirenB = null; }
        if (!on) return;
        Transform root = new GameObject("Siren").transform;
        root.SetParent(m.Model, false);
        root.localPosition = new Vector3(0f, m.ModelHeight * 0.98f, len * 0.12f);
        float w = wid * 0.2f, d = len * 0.07f, h = wid * 0.09f;
        m.SirenA = SirenLamp(root, new Vector3(-w * 0.55f, 0f, 0f), new Vector3(w, h, d));
        m.SirenB = SirenLamp(root, new Vector3(w * 0.55f, 0f, 0f), new Vector3(w, h, d));
    }

    private MeshRenderer SirenLamp(Transform parent, Vector3 pos, Vector3 size)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        b.Box(Vector3.zero, size, new FlMat(255, 255, 255, 0.3f));
        Mesh mesh = b.ToMesh("siren");
        _sirenMeshes.Add(mesh);
        MeshRenderer r = FlEnv.Spawn("Lamp", parent, mesh, FlEnv.Lit, 0, false);
        r.transform.localPosition = pos;
        r.gameObject.layer = Car3DSettings.Layer;
        return r;
    }

    // ------------------------------------------------------------------ oyuncu isareti
    private const float MarkSpread = 0.95f;      // halenin disa tasmasi (m)
    private Mesh _markMesh;
    private Material _markMat;
    private readonly PlayerGlow _glow = new PlayerGlow();

    /// <summary>Kendi arabamizin altinda soluk, sicak bir isik: benzer renkli arabalarla karismasin.</summary>
    private void BuildMark(Mirror m)
    {
        Shader sh = Resources.Load<Shader>("Car3D/CarMarker");
        if (sh == null) return;
        float hw = m.Box.bounds.size.x * K * 0.5f, hl = m.Box.bounds.size.y * K * 0.5f;
        FlMeshBuilder b = new FlMeshBuilder();
        b.Flat(new Vector3(0f, 0.035f, 0f), (hw + MarkSpread) * 2f, (hl + MarkSpread) * 2f, 0f, new FlMat(255, 255, 255, 1f));
        _markMesh = b.ToMesh("PlayerMark");
        _markMat = new Material(sh) { name = "PlayerMark" };
        _markMat.SetVector("_Half", new Vector4(hw * 0.92f, hl * 0.95f, 0.75f, MarkSpread));
        _markMat.SetFloat("_Alpha", 0f);
        if (_world.Icy) _markMat.SetColor("_Color", new Color(1f, 0.62f, 0.05f, 1.9f));      // acik sari, buzun ustunde kayboluyor
        FlEnv.Spawn("Mark", m.T, _markMesh, _markMat, 0, false).gameObject.layer = Car3DSettings.Layer;
    }

    /// <summary>Bolum basinda ve uzun sure dokunulmayinca yanar (PlayerGlow), hafif nefes alir.</summary>
    private void TickMark(bool playing)
    {
        if (_markMat == null) return;
        _markMat.SetFloat("_Alpha", _glow.Tick(playing) * (0.4f + 0.07f * Mathf.Sin(Time.unscaledTime * 2.4f)));
    }

    private readonly List<Mesh> _sirenMeshes = new List<Mesh>();
    private MaterialPropertyBlock _sirenMpb;

    private void FlashSiren(Mirror m)
    {
        if (m.SirenA == null) return;
        if (_sirenMpb == null) _sirenMpb = new MaterialPropertyBlock();
        bool phase = (int)(Time.unscaledTime * 5f) % 2 == 0;
        _sirenMpb.SetColor("_Tint", phase ? new Color(1f, 0.12f, 0.1f, 1f) : new Color(0.35f, 0.08f, 0.08f, 1f));
        _sirenMpb.SetFloat("_Emission", phase ? 2.2f : 0.2f);
        m.SirenA.SetPropertyBlock(_sirenMpb);
        _sirenMpb.SetColor("_Tint", !phase ? new Color(0.15f, 0.35f, 1f, 1f) : new Color(0.08f, 0.1f, 0.35f, 1f));
        _sirenMpb.SetFloat("_Emission", !phase ? 2.2f : 0.2f);
        m.SirenB.SetPropertyBlock(_sirenMpb);
    }

    private void UpdateMirror(Mirror m, float dt)
    {
        if (m.Src == null) { if (m.T != null) m.T.gameObject.SetActive(false); return; }
        bool active = m.Src.gameObject.activeInHierarchy;
        if (m.T.gameObject.activeSelf != active) m.T.gameObject.SetActive(active);
        if (!active) return;

        // bitis cikisinda fizik kapalidir: kutu yerinde kalir, arabanin kendi konumu izlenir
        bool physics = m.Player && m.Box.attachedRigidbody != null && m.Box.attachedRigidbody.simulated;
        Vector3 c2 = physics ? m.Box.bounds.center : m.Src.TransformPoint(m.Box.offset);
        if (m.Player) c2.y += GameplayStartSfx.OffsetY;   // bolum acilisi: araba asagidan gelir
        Vector3 pos = new Vector3(c2.x * K, 0f, c2.y * K);
        if (!m.Init) { m.LastPos = pos; m.Init = true; }
        Vector3 v = dt > 1e-5f ? (pos - m.LastPos) / dt : Vector3.zero;
        Vector3 acc = dt > 1e-5f ? (v - m.Vel) / dt : Vector3.zero;
        m.Vel = Vector3.Lerp(m.Vel, v, 1f - Mathf.Exp(-dt * 25f));
        m.LastPos = pos;

        float yaw;
        if (m.Player)
        {
            // oyuncu hep yukari bakar (2D'deki gibi); yana kayarken direksiyon kirar gibi hafif doner
            float side = Mathf.Clamp(m.Vel.x / 9f, -1f, 1f);
            float fwd = m.Vel.z;
            float want = side * (fwd < -0.5f ? -14f : 16f);
            m.Yaw = Mathf.Lerp(m.Yaw, want, 1f - Mathf.Exp(-dt * 12f));
            yaw = m.Yaw;
        }
        else yaw = -m.Src.eulerAngles.z;

        // suspansiyon: hizlanma / frende govde one-arkaya, donuste yana yatar
        Vector3 f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 r = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        float along = Vector3.Dot(acc, f), lat = Vector3.Dot(acc, r);
        m.Pitch = Mathf.Lerp(m.Pitch, Mathf.Clamp(along * 0.012f, -2.5f, 2.5f), 1f - Mathf.Exp(-dt * 10f));
        m.Roll = Mathf.Lerp(m.Roll, Mathf.Clamp(-lat * 0.01f, -2f, 2f), 1f - Mathf.Exp(-dt * 10f));

        float k = m.BaseScale > 1e-5f ? Mathf.Abs(m.Src.lossyScale.x) / m.BaseScale : 1f;
        m.T.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        if (m.Player) { FlashSiren(m); TickMark(physics); }
        m.Model.localRotation = Quaternion.Euler(-m.Pitch, 0f, m.Roll);
        m.T.localScale = Vector3.one * k;

        // 2D efekt renkleri (carpma kirmizisi, ipucu altini) 3D govdeye parlama olarak gecer
        SpriteRenderer sr = m.Sprite;
        if (m.Player)
        {
            SpriteRenderer skin = FindSkin(m);
            if (skin != null) sr = skin;
        }
        if (sr != null && m.R != null)
        {
            Color c = sr.color;
            Color bc = m.Player ? Color.white : m.BaseColor;
            float diff = Mathf.Abs(c.r - bc.r) + Mathf.Abs(c.g - bc.g) + Mathf.Abs(c.b - bc.b);
            float amt = Mathf.Clamp01(diff * 0.9f);
            m.Mpb.SetColor("_Flash", new Color(c.r, c.g * 0.85f, c.b * 0.7f, amt * 0.55f));
            m.R.SetPropertyBlock(m.Mpb);
        }
    }

    private static SpriteRenderer FindSkin(Mirror m)
    {
        for (int i = 0; i < m.Src.childCount; i++)
        {
            Transform t = m.Src.GetChild(i);
            if (t.name == "Skin") return t.GetComponent<SpriteRenderer>();
        }
        return null;
    }

    // ------------------------------------------------------------------ 2D gizleme
    private void HideSprites()
    {
        for (int i = 0; i < _mirrors.Count; i++)
        {
            if (_mirrors[i].Src == null) continue;
            foreach (SpriteRenderer sr in _mirrors[i].Src.GetComponentsInChildren<SpriteRenderer>(true)) Hide(sr);
        }
        // harita resmi ve bitis cizgisi (3D'de yeniden kuruldu)
        Scene sc = gameObject.scene;
        foreach (GameObject root in sc.GetRootGameObjects())
        {
            foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr == null) continue;
                bool map = sr.sprite != null && (sr.sprite.bounds.size.x * Mathf.Abs(sr.transform.lossyScale.x) > 6f || sr.name.StartsWith("Map"));
                bool finish = sr.GetComponentInParent<FinishLine>() != null;
                if (map || finish) Hide(sr);
            }
        }
    }

    private void Hide(SpriteRenderer sr)
    {
        if (sr == null || sr.forceRenderingOff) return;
        sr.forceRenderingOff = true;
        _hidden.Add(sr);
    }

    // ------------------------------------------------------------------ kamera
    /// <summary>Tum bolumu (oyuncu baslangici .. bitis, yol genisligi) ust bar ve guvenli alan disinda kalan
    /// bolgeye sigdiran kamera uzakligi ve dikey kaydirma (izdusum merkez kaydirmasi).</summary>
    private void Fit()
    {
        _lastW = Screen.width; _lastH = Screen.height; _lastSafe = Screen.safeArea;
        float W = Mathf.Max(1, Screen.width), H = Mathf.Max(1, Screen.height);
        float aspect = W / H;
        float ui = MobileBootstrap.UiScale(W, H); // telefonda = W / 360
        float topPx = Mathf.Max(0f, H - _lastSafe.yMax) + 62f * ui;
        float botPx = Mathf.Max(0f, _lastSafe.yMin) + 6f * ui;
        float yTop = 1f - 2f * topPx / H, yBot = -1f + 2f * botPx / H;

        float x0 = _world.RoadMinX - 0.3f, x1 = _world.RoadMaxX + 0.3f;
        float y0 = _world.StartY - 0.4f, y1 = _world.FinishY + 0.75f;
        Vector3[] pts =
        {
            P(x0, y0, 0f), P(x1, y0, 0f), P(x0, y1, 0f), P(x1, y1, 0f),
            P(x0, y0, 1.6f), P(x1, y0, 1.6f), P(x0, y1, 2.4f), P(x1, y1, 2.4f)
        };
        _fitCenter = P((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 0f);
        _cam3D.aspect = aspect;
        if (_world.Robotic) _fitCenter = P(_world.Pivot.x, _world.Pivot.y, 0f);   // tabla kendi merkezinde doner
        FitFor(0f, pts, aspect, yTop, yBot, out _fitDist, out _fitShift);
        if (_world.Robotic) FitFor(180f, pts, aspect, yTop, yBot, out _fitDistBack, out _fitShiftBack);
    }

    private void FitFor(float yaw, Vector3[] pts, float aspect, float yTop, float yBot, out float dist, out float shift)
    {
        Quaternion rot = Quaternion.Euler(Pitch, yaw, 0f);
        float tanY = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad), tanX = tanY * aspect;
        float lo = 4f, hi = 600f;
        float yMin = 0f, yMax = 0f;
        for (int it = 0; it < 32; it++)
        {
            float d = (lo + hi) * 0.5f;
            Vector3 cam = _fitCenter - rot * Vector3.forward * d;
            float xm = 0f, a = 9f, b = -9f;
            bool behind = false;
            foreach (Vector3 q in pts)
            {
                Vector3 l = Quaternion.Inverse(rot) * (q - cam);
                if (l.z < 0.5f) { behind = true; break; }
                xm = Mathf.Max(xm, Mathf.Abs(l.x / (l.z * tanX)));
                float y = l.y / (l.z * tanY);
                a = Mathf.Min(a, y); b = Mathf.Max(b, y);
            }
            bool fits = !behind && xm <= 0.95f && (b - a) <= (yTop - yBot) * 0.98f;
            if (fits) { hi = d; yMin = a; yMax = b; } else lo = d;
        }
        dist = hi;
        shift = (yTop + yBot) * 0.5f - (yMin + yMax) * 0.5f;
    }

    private static Vector3 P(float x, float y, float h) => new Vector3(x * K, h, y * K);

    private void SyncCamera(float dt)
    {
        if (_cam3D == null || _world == null) return;
        if (Screen.width != _lastW || Screen.height != _lastH || Screen.safeArea != _lastSafe) Fit();

        // acilis: oyuncunun arkasindan alcak acidan baslayip tum bolumu goren aciya suzulur
        float pitch = Pitch, dist = _fitDist;
        Vector3 center = _fitCenter;
        float shift = _fitShift;
        if (_introT >= 0f)
        {
            if (!GameplayStartSfx.Playing || GameplayStartSfx.Rolling) _introT += dt;   // arabayla birlikte baslar
            float u = Mathf.Clamp01(_introT / 1.6f);
            float e = u * u * (3f - 2f * u);
            Vector3 player = _fitCenter;
            for (int i = 0; i < _mirrors.Count; i++) if (_mirrors[i].Player && _mirrors[i].T != null) player = _mirrors[i].T.position - Vector3.forward * (GameplayStartSfx.OffsetY * K);
            pitch = Mathf.Lerp(24f, Pitch, e);
            dist = Mathf.Lerp(_fitDist * 0.32f, _fitDist, e);
            center = Vector3.Lerp(player + Vector3.up * 1.2f + Vector3.forward * 6f, _fitCenter, e);
            shift = Mathf.Lerp(0f, _fitShift, e);
            if (u >= 1f) _introT = -1f;
        }
        if (_yaw != 0f)
        {
            float back = 0.5f - 0.5f * Mathf.Cos(_yaw * Mathf.Deg2Rad);
            dist = Mathf.Lerp(dist, _fitDistBack, back);
            shift = Mathf.Lerp(shift, _fitShiftBack, back);
        }
        dist *= _zoom;
        Quaternion rot = Quaternion.Euler(pitch, _yaw, 0f);
        Vector3 eye = center - rot * Vector3.forward * dist;

        // sarsinti (Fx.Shake)
        if (_shakeT > 0f)
        {
            _shakeT -= Time.unscaledDeltaTime;
            float k = _shakeAmp * Mathf.Clamp01(_shakeT / Mathf.Max(0.01f, _shakeDur));
            float t = Time.unscaledTime * 40f;
            eye += new Vector3(Mathf.PerlinNoise(t, 0.1f) - 0.5f, 0f, Mathf.PerlinNoise(0.7f, t) - 0.5f) * k * 2f;
        }
        _cam3D.transform.SetPositionAndRotation(eye, rot);
        Matrix4x4 proj = Matrix4x4.Perspective(Fov, _cam3D.aspect, _cam3D.nearClipPlane, _cam3D.farClipPlane);
        proj.m12 = -shift;
        _cam3D.projectionMatrix = proj;
    }

    /// <summary>Robotik platform bolumu mu (doner tabla).</summary>
    public bool CanSpin => _ok && _world != null && _world.Robotic;

    /// <summary>
    /// Tablayi dondurur: kamera, gunes ve arka plan merkezin cevresinde birlikte doner. Oyun koordinatlari degismez;
    /// dokunma ve ipucu kameradan hesaplandigi icin kendiliginden uyar. zoom: donerken biraz uzaklasmak icin.
    /// </summary>
    public void SetSpin(float yaw, float zoom)
    {
        if (!CanSpin) return;
        _yaw = yaw;
        _zoom = zoom;
        _world.SetSpin(yaw);
        Vector3 sun = Quaternion.Euler(0f, yaw, 0f) * _sunDir;
        Shader.SetGlobalVector("_FlSunDir", sun);
        if (RenderSettings.sun != null) RenderSettings.sun.transform.rotation = Quaternion.LookRotation(-sun);
    }

    public void SetAlarm(float level) { if (CanSpin) _world.Alarm(level); }

    /// <summary>Fx.Shake: 2D birimde guc -> metre.</summary>
    public void Shake(float strength, float duration)
    {
        _shakeAmp = Mathf.Max(_shakeAmp * Mathf.Clamp01(_shakeT / Mathf.Max(0.01f, _shakeDur)), strength * K * 0.5f);
        _shakeDur = Mathf.Max(0.05f, duration);
        _shakeT = _shakeDur;
    }

    // ------------------------------------------------------------------ 2D <-> ekran donusumleri
    /// <summary>Ekran pikselinden 2D oyun koordinatina (araba govdesi yuksekligindeki duzleme isin).</summary>
    public bool ScreenToBoard(Vector2 screen, out Vector2 board)
    {
        board = Vector2.zero;
        if (_cam3D == null) return false;
        Ray r = _cam3D.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
        if (Mathf.Abs(r.direction.y) < 1e-4f) return false;
        float t = (PickHeight - r.origin.y) / r.direction.y;
        if (t <= 0f) return false;
        Vector3 w = r.origin + r.direction * t;
        board = new Vector2(w.x / K, w.z / K);
        return true;
    }

    /// <summary>2D oyun koordinatindaki noktanin ekran pikseli (verilen yukseklikte, metre).</summary>
    public Vector2? BoardToScreen(Vector3 board, float heightM)
    {
        if (_cam3D == null) return null;
        Vector3 sp = _cam3D.WorldToScreenPoint(new Vector3(board.x * K, heightM, board.y * K));
        if (sp.z <= 0f) return null;
        return new Vector2(sp.x, sp.y);
    }

    // ------------------------------------------------------------------ toz bulutlari (Fx.Puff)
    private sealed class Puff3 { public Transform T; public Vector3 Vel; public float Age, Life, Size; }
    private readonly List<Puff3> _puffs = new List<Puff3>();
    private Mesh _puffMesh;

    private void BuildPuffs()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        b.Sphere(Vector3.zero, Vector3.one, 8, 5, new FlMat(236, 232, 224, 0.9f, 0f, 0f, FlMat.Cloud));
        _puffMesh = b.ToMesh("Puff");
        GameObject root = new GameObject("Puffs");
        root.transform.SetParent(transform, false);
        for (int i = 0; i < 28; i++)
        {
            MeshRenderer r = FlEnv.Spawn("Puff", root.transform, _puffMesh, FlEnv.Lit, 0, false);
            r.gameObject.SetActive(false);
            _puffs.Add(new Puff3 { T = r.transform });
        }
    }

    /// <summary>2D konumdaki toz (Fx.Puff yonlendirir): yonun tersine dagilan kucuk 3D bulutlar.</summary>
    public void Puff(Vector3 board, Vector2 moveDir, int count, float size)
    {
        Vector3 back = new Vector3(-moveDir.x, 0f, -moveDir.y).normalized;
        Vector3 side = new Vector3(-back.z, 0f, back.x);
        for (int n = 0; n < count; n++)
        {
            Puff3 p = null;
            for (int i = 0; i < _puffs.Count; i++) if (!_puffs[i].T.gameObject.activeSelf) { p = _puffs[i]; break; }
            if (p == null) return;
            p.T.position = new Vector3(board.x * K, 0.25f, board.y * K) + side * Random.Range(-0.4f, 0.4f);
            p.Vel = (back * Random.Range(1.4f, 3.2f) + side * Random.Range(-1.6f, 1.6f)) + Vector3.up * Random.Range(0.4f, 1.0f);
            p.Age = 0f;
            p.Life = Random.Range(0.45f, 0.7f);
            p.Size = size * K * 0.55f * Random.Range(0.8f, 1.25f);
            p.T.localScale = Vector3.one * 0.05f;
            p.T.gameObject.SetActive(true);
        }
    }

    private void UpdatePuffs(float dt)
    {
        for (int i = 0; i < _puffs.Count; i++)
        {
            Puff3 p = _puffs[i];
            if (!p.T.gameObject.activeSelf) continue;
            p.Age += dt;
            float u = p.Age / p.Life;
            if (u >= 1f) { p.T.gameObject.SetActive(false); continue; }
            p.Vel *= Mathf.Exp(-dt * 3f);
            p.T.position += p.Vel * dt;
            float s = p.Size * (u < 0.2f ? Mathf.Lerp(0.3f, 1f, u / 0.2f) : Mathf.Lerp(1f, 0.05f, (u - 0.2f) / 0.8f) * (1f + u * 0.6f));
            p.T.localScale = new Vector3(s, s * 0.75f, s);
        }
    }

    private void LateUpdate()
    {
        if (!_ok) return;
        float dt = Time.unscaledDeltaTime;
        if (Time.timeScale > 0f) dt = Mathf.Min(Time.deltaTime, 0.05f);
        for (int i = 0; i < _mirrors.Count; i++) UpdateMirror(_mirrors[i], dt);
        UpdatePuffs(Time.unscaledDeltaTime);
        SyncCamera(Time.unscaledDeltaTime);
        _hideT -= Time.unscaledDeltaTime;
        if (_hideT <= 0f) { _hideT = 0.5f; HideSprites(); }
        if (_world != null) _world.Tick(Time.unscaledTime);
    }
}

/// <summary>3D bulmaca gorunumu (araba, havalimani, liman): ekran <-> 2D oyun koordinati ve efekt yonlendirmesi.</summary>
public interface IBoard3D
{
    bool ScreenToBoard(Vector2 screen, out Vector2 board);
    Vector2? BoardToScreen(Vector3 board, float heightM);
    void Puff(Vector3 board, Vector2 moveDir, int count, float size);
    void Shake(float strength, float duration);
}

/// <summary>
/// Oyun kodunun ekran <-> 2D oyun koordinati donusumleri. Bir 3D bulmaca gorunumu aciksa onun kamerasi, degilse
/// ana (2D) kamera. TouchControls, Guide ve Fx bunu kullanir; 2D yedek modda davranis eskisiyle aynidir.
/// </summary>
public static class Board3D
{
    private static IBoard3D _current;

    public static IBoard3D Current
    {
        get
        {
            // yok edilmis Unity nesnesi kalmasin
            if (_current is Object o && o == null) _current = null;
            return _current;
        }
        set => _current = value;
    }

    public static bool Active => Current != null;

    public static void Clear(IBoard3D who)
    {
        if (ReferenceEquals(_current, who)) _current = null;
    }

    public static bool ScreenToBoard(Vector2 screen, out Vector2 board)
    {
        IBoard3D c = Current;
        if (c != null) return c.ScreenToBoard(screen, out board);
        board = Vector2.zero;
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector3 w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
        board = new Vector2(w.x, w.y);
        return true;
    }

    /// <summary>2D oyun noktasinin ekran pikseli; 3D'de nesnenin ustunu gostermek icin yukseklik (m) verilebilir.</summary>
    public static Vector2? BoardToScreen(Vector3 board, float heightM = 1.2f)
    {
        IBoard3D c = Current;
        if (c != null) return c.BoardToScreen(board, heightM);
        Camera cam = Camera.main;
        if (cam == null) return null;
        return (Vector2)cam.WorldToScreenPoint(board);
    }
}
