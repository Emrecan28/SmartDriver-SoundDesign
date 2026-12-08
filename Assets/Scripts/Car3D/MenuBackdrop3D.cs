using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// ANA MENU 3D ARKA PLANI. Boyali menu resminin yerine canli bir 3D sahne: secili dunyaya gore
///  ARABA: altin saatte sehir meydani, garajda secilen araba onde (farlar yanik), yaninda park etmis arabalar;
///  UCAK: apronda secilen ucak, arkada terminal ve kule, uzaktaki pistten arada bir ucak kalkar;
///  GEMI: gun batiminda marina, secilen tekne dalgada sallanir, fener ve diger tekneler.
/// Kamera yavasca suzulur. Goruntu bir RenderTexture'a cizilir; menu arayuzu ustte kalir.
/// Garaj acikken durur (garaj kendi showroom'unu cizer), kapaninca isiklari geri yukler.
/// </summary>
public sealed class MenuBackdrop3D : MonoBehaviour
{
    private static readonly Vector3 Origin = new Vector3(0f, -6000f, 0f);

    private Camera _cam;
    private RenderTexture _rt;
    private RawImage _img;
    private Transform _scene, _hero, _flyer;
    private Light _sun;
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private readonly List<Material> _mats = new List<Material>();
    private readonly List<Transform> _bob = new List<Transform>();
    private GameWorld _world;
    private int _w, _h;
    private float _t, _fade, _flyT = -1f, _nextFly = 4f;
    private bool _paused;
    private string _heroId;
    private Vector3 _sunDir;
    private Color _sunCol, _sky, _hor, _gnd;
    private Vector4 _exp;
    private Vector3 _camBase, _lookAt;
    private float _orbitR, _orbitH, _orbitA0;

    public static MenuBackdrop3D Create(Image background)
    {
        if (background == null || !Car3DSettings.Enabled || !Car3DSettings.Available) return null;
        GameObject go = new GameObject("MenuBackdrop3D");
        MenuBackdrop3D m = go.AddComponent<MenuBackdrop3D>();
        try
        {
            if (m.Setup(background)) return m;
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Menu3D] arka plan kurulamadi, boyali resim kullaniliyor: " + e);
        }
        Destroy(go);
        return null;
    }

    private bool Setup(Image background)
    {
        GameObject cg = new GameObject("MenuCam");
        cg.transform.SetParent(transform, false);
        _cam = cg.AddComponent<Camera>();
        _cam.fieldOfView = 38f;
        _cam.nearClipPlane = 0.3f;
        _cam.farClipPlane = 1500f;   // gokyuzu kubbesi 1200 m
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _cam.cullingMask = 1 << Car3DSettings.Layer;
        _cam.depth = -60f;
        FlRender.SetupCamera(_cam);
        if (!FlRender.HighQuality) return false;
        UniversalAdditionalCameraData d = _cam.GetUniversalAdditionalCameraData();
        if (d != null) { d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; d.volumeLayerMask = 1 << Car3DSettings.Layer; }

        // ekran: boyali arka planin hemen ustu, ayni dikdortgen
        GameObject ig = new GameObject("Backdrop3D", typeof(RectTransform));
        RectTransform r = (RectTransform)ig.transform;
        r.SetParent(background.transform.parent, false);
        r.SetSiblingIndex(background.transform.GetSiblingIndex() + 1);
        RectTransform br = background.rectTransform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        if (br.parent == r.parent) { r.anchorMin = br.anchorMin; r.anchorMax = br.anchorMax; r.pivot = br.pivot; r.anchoredPosition = br.anchoredPosition; r.sizeDelta = br.sizeDelta; }
        _img = ig.AddComponent<RawImage>();
        _img.raycastTarget = false;
        _img.color = new Color(1f, 1f, 1f, 0f);
        EnsureRT();

        FlRender.SetupScene(transform, FlEnv.TimeOfDay.Day);
        _sun = RenderSettings.sun;
        Car3DSettings.SetLayer(transform);
        return true;
    }

    private void OnDestroy()
    {
        if (_rt != null) { if (_cam != null) _cam.targetTexture = null; _rt.Release(); Destroy(_rt); }
        if (_img != null) Destroy(_img.gameObject);
        ClearScene();
        FlRender.Release();
    }

    private void EnsureRT()
    {
        int w = Mathf.Max(64, Screen.width), h = Mathf.Max(64, Screen.height);
        float cap = 1500f / Mathf.Max(w, h);
        if (cap < 1f) { w = Mathf.RoundToInt(w * cap); h = Mathf.RoundToInt(h * cap); }
        if (_rt != null && _w == w && _h == h) return;
        if (_rt != null) { _cam.targetTexture = null; _rt.Release(); Destroy(_rt); }
        _w = w; _h = h;
        _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "MenuRT", antiAliasing = 2 };
        _rt.Create();
        _cam.targetTexture = _rt;
        _cam.aspect = w / (float)h;
        _img.texture = _rt;
    }

    // ------------------------------------------------------------------ dunya degisimi
    public void SetWorld(GameWorld w)
    {
        _world = w;
        ClearScene();
        GameObject sg = new GameObject("Scene");
        sg.transform.SetParent(transform, false);
        sg.transform.position = Origin;
        _scene = sg.transform;
        if (w == GameWorld.Plane) Airport();
        else if (w == GameWorld.Ship) Marina();
        else City();
        // gokyuzu kubbesi (kamerayi izler)
        FlMeshBuilder sky = new FlMeshBuilder();
        sky.Sphere(Vector3.zero, Vector3.one * 1200f, 24, 12, new FlMat(255, 255, 255, 1f));
        MeshRenderer sr = Spawn("Sky", sky, FlEnv.Sky, false);
        sr.gameObject.AddComponent<SkyFollow>().Cam = () => _cam;
        _heroId = HeroId(w);
        Car3DSettings.SetLayer(transform);
        ApplyLighting();
        _fade = 0f;
        _t = 0f;
    }

    /// <summary>Garajda secim degisince one cikan araci yeniler.</summary>
    public void RefreshHero()
    {
        if (_scene != null) SetWorld(_world);
    }

    private void ClearScene()
    {
        if (_scene != null) Destroy(_scene.gameObject);
        _scene = null; _hero = null; _flyer = null;
        _bob.Clear();
        for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
        _meshes.Clear();
        for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
        _mats.Clear();
    }

    private void SetLight(Vector3 dir, Color sun, Color sky, Color hor, Color gnd, float exposure, float lamps)
    {
        _sunDir = dir.normalized; _sunCol = sun; _sky = sky; _hor = hor; _gnd = gnd;
        _exp = new Vector4(exposure, 0f, lamps, 0f);
    }

    private void ApplyLighting()
    {
        FlTextures.Bind();
        Shader.SetGlobalVector("_FlSunDir", _sunDir);
        Shader.SetGlobalVector("_FlSunCol", _sunCol);
        Shader.SetGlobalVector("_FlSkyCol", _sky);
        Shader.SetGlobalVector("_FlHorizonCol", _hor);
        Shader.SetGlobalVector("_FlGroundCol", _gnd);
        Shader.SetGlobalVector("_FlFogCol", _hor);
        Shader.SetGlobalVector("_FlFogParams", new Vector4(0.0016f, 0.004f, 80f, 0.9f));
        Shader.SetGlobalVector("_FlExposure", _exp);
        if (_sun != null)
        {
            _sun.enabled = true;
            _sun.transform.rotation = Quaternion.LookRotation(-_sunDir);
            _sun.shadowStrength = 0.8f;
            _sun.shadowBias = 0.08f;
            _sun.shadowNormalBias = 0.35f;
            RenderSettings.sun = _sun;
        }
        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null) { urp.shadowDistance = _world == GameWorld.Plane ? 260f : 120f; urp.shadowCascadeCount = 2; urp.cascade2Split = 0.3f; }
        _cam.backgroundColor = _hor;
    }

    private MeshRenderer Spawn(string name, FlMeshBuilder b, Material m, bool cast, Transform parent = null)
    {
        if (b.Count == 0) return null;
        Mesh mesh = b.ToMesh(name);
        _meshes.Add(mesh);
        MeshRenderer r = FlEnv.Spawn(name, parent != null ? parent : _scene, mesh, m, 0, cast);
        return r;
    }

    private Transform Model(string path, Vector3 pos, float yaw, float length, bool decals = false, string gearPath = null)
    {
        FlModel m = FlModel.Load(path, decals);
        if (m == null) return null;
        GameObject go = new GameObject("Model");
        go.transform.SetParent(_scene, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Bounds b = m.Mesh.bounds;
        FlModel g = gearPath != null ? FlModel.Load(gearPath, false) : null;
        if (g != null) b.Encapsulate(g.Mesh.bounds);
        float s = length / Mathf.Max(0.1f, b.size.z);
        Material mat = FlEnv.LitTwoSided;
        if (decals) { mat = FlEnv.NewModelMaterial(m); _mats.Add(mat); }
        MeshRenderer r = FlEnv.Spawn("Body", go.transform, m.Mesh, mat, 0, true);
        r.transform.localScale = Vector3.one * s;
        r.transform.localPosition = new Vector3(-b.center.x * s, -b.min.y * s, -b.center.z * s);
        if (g != null)
        {
            MeshRenderer gr = FlEnv.Spawn("Gear", go.transform, g.Mesh, FlEnv.LitTwoSided, 0, true);
            gr.transform.localScale = Vector3.one * s;
            gr.transform.localPosition = r.transform.localPosition;
        }
        return go.transform;
    }

    private static string HeroId(GameWorld w)
    {
        CarDef d = Garage.SelectedFor(w);
        return d != null ? d.Id : CarCatalog.DefaultFor(w);
    }

    // ------------------------------------------------------------------ ARABA: sehir meydani (altin saat)
    private void City()
    {
        SetLight(new Vector3(-0.55f, 0.36f, 0.6f), new Color(2.5f, 1.75f, 1.1f), new Color(0.18f, 0.32f, 0.6f), new Color(0.98f, 0.72f, 0.5f), new Color(0.24f, 0.2f, 0.16f), 0.95f, 1.1f);
        FlMeshBuilder g = new FlMeshBuilder(), road = new FlMeshBuilder(), marks = new FlMeshBuilder(), props = new FlMeshBuilder(), plants = new FlMeshBuilder(), glow = new FlMeshBuilder();
        FlMat pave = new FlMat(164, 158, 148, 0.85f, 0f, 0f, FlMat.Ground);
        g.Quad(new Vector3(-300f, -0.05f, -300f), new Vector3(-300f, -0.05f, 300f), new Vector3(300f, -0.05f, 300f), new Vector3(300f, -0.05f, -300f), pave);
        FlMat asphalt = new FlMat(60, 62, 66, 0.8f, 0f, 0f, FlMat.Ground);
        road.Quad(new Vector3(-300f, 0f, 4f), new Vector3(-300f, 0f, 18f), new Vector3(300f, 0f, 18f), new Vector3(300f, 0f, 4f), asphalt);
        road.Quad(new Vector3(-7f, 0f, 18f), new Vector3(-7f, 0f, 300f), new Vector3(7f, 0f, 300f), new Vector3(7f, 0f, 18f), asphalt);
        FlMat white = new FlMat(236, 236, 230, 0.6f), yellow = new FlMat(250, 200, 50, 0.6f);
        for (float x = -120f; x < 120f; x += 6f) marks.Flat(new Vector3(x, 0.01f, 11f), 3f, 0.18f, 0f, white);
        for (float z = 22f; z < 200f; z += 6f) marks.Flat(new Vector3(0f, 0.01f, z), 0.18f, 3f, 0f, yellow);
        for (float x = -6f; x <= 6f; x += 1.2f) marks.Flat(new Vector3(x, 0.01f, 20.5f), 0.6f, 2.6f, 0f, white);   // yaya gecidi
        // park yerleri (onde)
        for (int i = -3; i <= 3; i++) marks.Flat(new Vector3(i * 3f + 1.5f, 0.01f, -1.5f), 0.12f, 5f, 0f, white);
        // binalar (arka plan)
        Color32[] cols = { new Color32(214, 200, 176, 255), new Color32(190, 120, 90, 255), new Color32(170, 180, 190, 255), new Color32(226, 220, 210, 255), new Color32(200, 170, 120, 255) };
        System.Random rng = new System.Random(3);
        foreach (int side in new[] { -1, 1 })
            for (float z = 24f; z < 260f; z += 26f)
            {
                float w = 20f + (float)rng.NextDouble() * 10f, hgt = 18f + (float)rng.NextDouble() * 50f;
                Color32 c = cols[rng.Next(cols.Length)];
                props.Box(new Vector3(side * (10f + w * 0.5f), 0f, z + 11f), new Vector3(w, hgt, 22f), new FlMat(new Color32(c.r, c.g, c.b, (byte)(5 * 32 + rng.Next(2, 12))), 0.7f, 0f, 0.1f, 128),
                    0f, new FlMat(FlMat.Mix(c, new Color32(60, 60, 64, 255), 0.5f), 0.85f, 0f, 0f, FlMat.Ground));
            }
        // sokak lambalari + agaclar
        FlMat pole = new FlMat(54, 58, 64, 0.45f, 0.6f), lamp = new FlMat(255, 220, 160, 0.3f, 0f, 0f, FlMat.Emissive);
        for (float x = -40f; x <= 40f; x += 16f)
        {
            props.Cylinder(new Vector3(x, 0f, 2.5f), new Vector3(x, 6f, 2.5f), 0.1f, 0.08f, 7, pole);
            glow.Sphere(new Vector3(x, 6.2f, 2.5f), Vector3.one * 0.32f, 8, 5, lamp);
            Vector3 tp = new Vector3(x + 8f, 0f, -6f);
            props.Cylinder(tp, tp + Vector3.up * 2.6f, 0.22f, 0.16f, 7, new FlMat(96, 70, 48, 0.9f));
            plants.Sphere(tp + Vector3.up * 4f, new Vector3(2.2f, 1.9f, 2.2f), 9, 6, new FlMat(76, 128, 48, 0.8f, 0f, 0f, FlMat.Plant), 0.6f);
        }
        Spawn("Ground", g, FlEnv.Lit, false);
        Spawn("Road", road, FlEnv.Pavement, false);
        Spawn("Marks", marks, FlEnv.Overlay, false);
        Spawn("Props", props, FlEnv.Lit, true);
        Spawn("Plants", plants, FlEnv.LitTwoSided, true);
        Spawn("Lamps", glow, FlEnv.Lit, false);

        _hero = Model("Car3D/Models/c_" + HeroId(GameWorld.Car) + "_hi", new Vector3(0f, 0f, -1.5f), 205f, 4.6f);
        Model("Car3D/Models/t_sedan_blue", new Vector3(-6f, 0f, -1.2f), 182f, 4.4f);
        Model("Car3D/Models/t_taxi", new Vector3(6.2f, 0f, -1.4f), 176f, 4.4f);
        Model("Car3D/Models/t_hatch_red", new Vector3(-3f, 0f, 14f), 90f, 4.2f);
        Model("Car3D/Models/t_van", new Vector3(3.5f, 0f, 60f), 180f, 5f);
        Orbit(new Vector3(0f, 0.9f, -1f), 13f, 3.2f, 200f);
    }

    // ------------------------------------------------------------------ UCAK: apron + pist
    private void Airport()
    {
        SetLight(new Vector3(0.45f, 0.62f, -0.5f), new Color(2.3f, 2.16f, 1.95f), new Color(0.07f, 0.24f, 0.66f), new Color(0.56f, 0.72f, 0.92f), new Color(0.18f, 0.21f, 0.16f), 0.95f, 0.35f);
        FlMeshBuilder g = new FlMeshBuilder(), pave = new FlMeshBuilder(), marks = new FlMeshBuilder(), props = new FlMeshBuilder(), glow = new FlMeshBuilder();
        g.Quad(new Vector3(-900f, -0.05f, -900f), new Vector3(-900f, -0.05f, 900f), new Vector3(900f, -0.05f, 900f), new Vector3(900f, -0.05f, -900f), new FlMat(92, 142, 66, 0.9f, 0f, 0f, FlMat.Ground));
        pave.Quad(new Vector3(-120f, 0f, -60f), new Vector3(-120f, 0f, 70f), new Vector3(120f, 0f, 70f), new Vector3(120f, 0f, -60f), new FlMat(178, 176, 170, 0.85f, 0f, 0f, FlMat.Ground));
        FlMat asphalt = new FlMat(70, 72, 76, 0.85f, 0f, 0f, FlMat.Ground);
        pave.Quad(new Vector3(-900f, 0f, 180f), new Vector3(-900f, 0f, 225f), new Vector3(900f, 0f, 225f), new Vector3(900f, 0f, 180f), asphalt);
        pave.Quad(new Vector3(-12f, 0f, 70f), new Vector3(-12f, 0f, 180f), new Vector3(12f, 0f, 180f), new Vector3(12f, 0f, 70f), asphalt);
        FlMat white = new FlMat(238, 238, 232, 0.6f), yellow = new FlMat(250, 200, 40, 0.6f);
        for (float x = -880f; x < 880f; x += 50f) marks.Flat(new Vector3(x, 0.01f, 202.5f), 30f, 1f, 0f, white);
        for (float z = -40f; z < 180f; z += 4f) marks.Flat(new Vector3(0f, 0.01f, z), 0.4f, 2.2f, 0f, yellow);
        for (float x = -110f; x <= 110f; x += 5f) marks.Flat(new Vector3(x, 0.01f, -30f), 0.15f, 0.15f, 0f, yellow);
        // terminal (arkada sol) + kule + hangar
        FlMat facade = new FlMat(new Color32(210, 222, 232, (byte)(5 * 32 + 3)), 0.4f, 0.1f, 0.5f, 128);
        props.Box(new Vector3(-70f, 0f, 40f), new Vector3(80f, 16f, 30f), facade, 0f, new FlMat(180, 186, 192, 0.6f, 0.4f));
        props.Box(new Vector3(-35f, 6f, 30f), new Vector3(20f, 3.2f, 3.2f), new FlMat(196, 200, 206, 0.5f, 0.3f));
        FlMat conc = new FlMat(214, 212, 206, 0.7f);
        props.Cylinder(new Vector3(70f, 0f, 120f), new Vector3(70f, 46f, 120f), 3.2f, 2.6f, 14, conc);
        props.Cylinder(new Vector3(70f, 46f, 120f), new Vector3(70f, 52f, 120f), 6.6f, 7.4f, 14, new FlMat(40, 70, 90, 0.05f, 0f, 1f, FlMat.Glass));
        props.Cylinder(new Vector3(70f, 52f, 120f), new Vector3(70f, 53.5f, 120f), 8f, 6.8f, 14, conc);
        props.Box(new Vector3(95f, 0f, 30f), new Vector3(50f, 22f, 40f), new FlMat(196, 200, 204, 0.6f, 0.3f));
        for (float x = -880f; x < 880f; x += 30f)
            foreach (float z in new[] { 179f, 226f })
                glow.Cylinder(new Vector3(x, 0f, z), new Vector3(x, 0.5f, z), 0.25f, 0.25f, 6, new FlMat(255, 246, 220, 0.3f, 0f, 0f, FlMat.Emissive));
        Spawn("Ground", g, FlEnv.Lit, false);
        Spawn("Pave", pave, FlEnv.Pavement, false);
        Spawn("Marks", marks, FlEnv.Overlay, false);
        Spawn("Buildings", props, FlEnv.Lit, true);
        Spawn("Lights", glow, FlEnv.Lit, false);

        string hid = HeroId(GameWorld.Plane);
        _hero = Model("Flight/Models/" + hid + "_body", new Vector3(0f, 0f, -6f), 200f, 38f, true, "Flight/Models/" + hid + "_gear");
        Model("Flight/Models/p_royal_body", new Vector3(-48f, 0f, 2f), 165f, 40f, true, "Flight/Models/p_royal_gear");
        _flyer = Model("Flight/Models/p_sunset_body", new Vector3(-700f, 0f, 202f), 90f, 36f, true, "Flight/Models/p_sunset_gear");
        Orbit(new Vector3(0f, 6f, -4f), 70f, 16f, 205f);
    }

    // ------------------------------------------------------------------ GEMI: marina (gun batimi)
    private void Marina()
    {
        SetLight(new Vector3(-0.6f, 0.28f, 0.6f), new Color(2.6f, 1.7f, 1.0f), new Color(0.16f, 0.3f, 0.6f), new Color(0.98f, 0.66f, 0.46f), new Color(0.28f, 0.22f, 0.18f), 0.95f, 1.2f);
        FlMeshBuilder water = new FlMeshBuilder(), land = new FlMeshBuilder(), props = new FlMeshBuilder(), plants = new FlMeshBuilder(), glow = new FlMeshBuilder();
        water.Quad(new Vector3(-900f, 0f, -900f), new Vector3(-900f, 0f, 900f), new Vector3(900f, 0f, 900f), new Vector3(900f, 0f, -900f), new FlMat(new Color32(26, 104, 128, 220), 0.05f, 0f, 0f, FlMat.Water));
        // sagda rihtim
        FlMat top = new FlMat(176, 172, 162, 0.85f, 0f, 0f, FlMat.Ground), wall = new FlMat(132, 128, 120, 0.9f, 0f, 0f, FlMat.Ground);
        land.Box(new Vector3(40f, -3f, 40f), new Vector3(50f, 4.4f, 220f), wall, 0f, top);
        FlMat dark = new FlMat(40, 42, 46, 0.5f, 0.4f);
        for (float z = -60f; z < 140f; z += 8f) props.Cylinder(new Vector3(15.6f, 1.4f, z), new Vector3(15.6f, 2.1f, z), 0.3f, 0.36f, 8, dark);
        // iskele (tahta)
        FlMat deck = new FlMat(new Color32(156, 124, 92, (byte)(3 * 32 + 16)), 0.75f, 0f, 0f, 128);
        land.Box(new Vector3(-5f, 0.1f, 6f), new Vector3(40f, 0.5f, 3f), new FlMat(70, 72, 76, 0.8f), 0f, deck);
        // depolar + palmiyeler
        Color32[] cols = { new Color32(214, 120, 70, 255), new Color32(200, 196, 186, 255), new Color32(90, 140, 190, 255) };
        for (int i = 0; i < 5; i++)
        {
            Color32 c = cols[i % cols.Length];
            props.Box(new Vector3(40f, 1.4f, 10f + i * 26f), new Vector3(20f, 9f + i * 2f, 22f), new FlMat(new Color32(c.r, c.g, c.b, (byte)(5 * 32 + 6)), 0.7f, 0f, 0.1f, 128));
        }
        FlMat frond = new FlMat(70, 132, 52, 0.75f, 0f, 0f, FlMat.Plant), bark = new FlMat(140, 112, 80, 0.9f);
        for (float z = -10f; z < 120f; z += 14f)
        {
            Vector3 p = new Vector3(22f, 1.4f, z);
            props.Cylinder(p, p + Vector3.up * 7f, 0.25f, 0.18f, 6, bark);
            for (int k = 0; k < 7; k++)
            {
                float a = k * Mathf.PI * 2f / 7f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 t = p + Vector3.up * 7f, side = Vector3.Cross(Vector3.up, d) * 0.5f;
                plants.Quad(t - side * 0.2f, t + d * 2.8f - side + Vector3.down * 0.6f, t + d * 2.8f + side + Vector3.down * 0.6f, t + side * 0.2f, frond);
            }
        }
        // fener (uzakta, solda)
        Vector3 lh = new Vector3(-60f, 0f, 160f);
        land.Sphere(lh, new Vector3(14f, 4f, 10f), 10, 6, new FlMat(110, 106, 100, 0.95f, 0f, 0f, FlMat.Ground), 0.4f);
        for (int i = 0; i < 5; i++)
            props.Cylinder(lh + Vector3.up * (2f + i * 3f), lh + Vector3.up * (5f + i * 3f), 2f - i * 0.2f, 1.8f - i * 0.2f, 12, (i & 1) == 0 ? new FlMat(220, 40, 34, 0.5f) : new FlMat(240, 240, 236, 0.5f));
        glow.Cylinder(lh + Vector3.up * 17f, lh + Vector3.up * 19f, 1.1f, 1.1f, 10, new FlMat(255, 230, 160, 0.2f, 0f, 0f, FlMat.Emissive));
        Spawn("Water", water, FlEnv.Water, false);
        Spawn("Land", land, FlEnv.Lit, true);
        Spawn("Props", props, FlEnv.Lit, true);
        Spawn("Plants", plants, FlEnv.LitTwoSided, true);
        Spawn("Lights", glow, FlEnv.Lit, false);

        _hero = Model("Sea/Models/" + HeroId(GameWorld.Ship), new Vector3(0f, -0.3f, -2f), 215f, 10f);
        if (_hero != null) _bob.Add(_hero);
        Transform boat1 = Model("Sea/Models/n_sailyacht", new Vector3(-14f, -0.5f, 18f), 180f, 14f);
        Transform boat2 = Model("Sea/Models/n_rib", new Vector3(9f, -0.2f, 16f), 160f, 6f);
        Transform boat3 = Model("Sea/Models/n_superyacht", new Vector3(-40f, -1.2f, 70f), 95f, 45f);
        foreach (Transform bt in new[] { boat1, boat2, boat3 }) if (bt != null) _bob.Add(bt);
        Orbit(new Vector3(0f, 1.2f, -1f), 22f, 5.5f, 205f);
    }

    private void Orbit(Vector3 lookAt, float radius, float height, float angle0)
    {
        _lookAt = lookAt; _orbitR = radius; _orbitH = height; _orbitA0 = angle0;
    }

    // ------------------------------------------------------------------ her kare
    private void LateUpdate()
    {
        if (_cam == null || _scene == null) return;
        // garaj acikken dur (kendi showroom'u var); kapaninca isiklari geri yukle
        bool garage = GarageScreen.IsOpen;
        if (garage != _paused)
        {
            _paused = garage;
            _cam.enabled = !garage;
            if (_sun != null) _sun.enabled = !garage;
            if (!garage)
            {
                FlRender.SetupCamera(_cam);
                UniversalAdditionalCameraData d = _cam.GetUniversalAdditionalCameraData();
                if (d != null) d.volumeLayerMask = 1 << Car3DSettings.Layer;
                if (HeroId(_world) != _heroId) SetWorld(_world);     // garajda yeni arac secildi
                else ApplyLighting();
            }
        }
        if (_paused) return;
        EnsureRT();
        float dt = Time.unscaledDeltaTime;
        _t += dt;
        _fade = Mathf.MoveTowards(_fade, 1f, dt * 2.5f);
        if (_img != null) _img.color = new Color(1f, 1f, 1f, _fade);

        // kamera yavasca suzulur (sag-sol 14 derece)
        float a = (_orbitA0 + Mathf.Sin(_t * 0.12f) * 14f) * Mathf.Deg2Rad;
        Vector3 look = Origin + _lookAt;
        Vector3 eye = look + new Vector3(Mathf.Sin(a) * _orbitR, _orbitH + Mathf.Sin(_t * 0.2f) * 0.4f, Mathf.Cos(a) * _orbitR);
        _cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
        // menu arayuzu: logo ustte, butonlar altta -> sahne ortanin biraz ustunde
        Matrix4x4 p = Matrix4x4.Perspective(_cam.fieldOfView, _cam.aspect, _cam.nearClipPlane, _cam.farClipPlane);
        p.m12 = 0.12f;
        _cam.projectionMatrix = p;

        // tekneler dalgada
        for (int i = 0; i < _bob.Count; i++)
        {
            Transform b = _bob[i];
            if (b == null) continue;
            Vector3 e = b.localEulerAngles;
            b.localRotation = Quaternion.Euler(Mathf.Sin(_t * 0.9f + i) * 1.6f, e.y, Mathf.Cos(_t * 0.7f + i * 1.3f) * 2.6f);
        }

        // uzaktaki pistten kalkis
        if (_flyer != null)
        {
            if (_flyT < 0f) { _nextFly -= dt; if (_nextFly <= 0f) _flyT = 0f; }
            else
            {
                _flyT += dt;
                float x = -700f + _flyT * _flyT * 9f;
                float alt = Mathf.Max(0f, x + 120f) * 0.12f;
                _flyer.localPosition = new Vector3(x, alt, 202f);
                _flyer.localRotation = Quaternion.Euler(-Mathf.Clamp(alt * 0.4f, 0f, 9f), 90f, 0f);
                if (x > 900f) { _flyT = -1f; _nextFly = 7f; _flyer.localPosition = new Vector3(-700f, 0f, 202f); }
            }
        }
    }
}
