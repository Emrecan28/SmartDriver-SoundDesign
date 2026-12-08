using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// GARAJ / HANGAR / MARINA 3D SHOWROOM. Secili arac, isikli bir studyoda donen platformun ustunde gercek 3D
/// modeliyle gosterilir (araba, ucak, tekne). Goruntu bir RenderTexture'a cizilir ve garaj ekraninin arka plani
/// olur; arayuz (ad, ozellikler, butonlar) ustunde kalir. 3D kapaliysa / renderer yoksa eski 2D gorunum kullanilir.
/// </summary>
public sealed class CarShowroom3D : MonoBehaviour
{
    private static readonly Vector3 Origin = new Vector3(0f, -4000f, 0f);
    private const float Fov = 30f;
    /// <summary>Ucak ve teknede daha genis aci + yakin kamera: arac kadraji doldurur, daha heybetli durur.</summary>
    private float FovNow => _world == GameWorld.Car ? Fov : 40f;
    private const float GarageScale = 3.1f;         // garaj olculeri bu yaricapa (m) gore yazildi

    public static bool Available => Car3DSettings.Enabled && Car3DSettings.Available;

    private Camera _cam;
    private RenderTexture _rt;
    private RawImage _img;
    private Transform _pivot, _env;
    private readonly List<MeshRenderer> _bodies = new List<MeshRenderer>();
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private readonly List<Material> _mats = new List<Material>();
    private MaterialPropertyBlock _mpb;
    private GameWorld _world;
    private float _spin, _pop = 1f, _stageFrac = 0.6f, _radius = 3f, _dist = 14f, _lift;
    private int _w, _h;
    private string _shownId;
    private bool _owned = true;

    public static CarShowroom3D Create(Transform uiParent, int siblingIndex, GameWorld world)
    {
        if (!Available) return null;
        GameObject go = new GameObject("Showroom3D");
        CarShowroom3D s = go.AddComponent<CarShowroom3D>();
        s._world = world;
        if (!s.Setup(uiParent, siblingIndex)) { Destroy(go); return null; }
        return s;
    }

    private bool Setup(Transform uiParent, int siblingIndex)
    {
        GameObject cg = new GameObject("ShowroomCam");
        cg.transform.SetParent(transform, false);
        _cam = cg.AddComponent<Camera>();
        _cam.orthographic = false;
        _cam.fieldOfView = Fov;
        _cam.nearClipPlane = 0.3f;
        _cam.farClipPlane = 900f;
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _cam.backgroundColor = _world == GameWorld.Ship ? new Color(0.32f, 0.5f, 0.74f, 1f)
            : _world == GameWorld.Plane ? new Color(0.36f, 0.37f, 0.38f, 1f) : new Color(0.2f, 0.2f, 0.2f, 1f);
        _cam.cullingMask = 1 << Car3DSettings.Layer;
        _cam.depth = -50f;
        FlRender.SetupCamera(_cam);
        if (!FlRender.HighQuality) return false;
        UniversalAdditionalCameraData d = _cam.GetUniversalAdditionalCameraData();
        if (d != null)
        {
            d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            d.volumeLayerMask = 1 << Car3DSettings.Layer;
        }
        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null) { urp.shadowDistance = 120f; urp.shadowCascadeCount = 1; }

        FlEnv.Apply(FlEnv.TimeOfDay.Day);
        FlRender.SetupScene(transform, FlEnv.TimeOfDay.Day);
        Studio(_world);

        _mpb = new MaterialPropertyBlock();
        GameObject pv = new GameObject("Pivot");
        pv.transform.SetParent(transform, false);
        pv.transform.position = Origin;
        _pivot = pv.transform;
        BuildEnvironment();
        Car3DSettings.SetLayer(transform);

        // ekran: garaj arka planinin hemen ustunde tam ekran goruntu
        GameObject ig = new GameObject("Showroom", typeof(RectTransform));
        ig.transform.SetParent(uiParent, false);
        ig.transform.SetSiblingIndex(siblingIndex);
        _img = ig.AddComponent<RawImage>();
        _img.raycastTarget = false;
        RectTransform rt = (RectTransform)ig.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        EnsureRT();
        return true;
    }

    /// <summary>
    /// Isik: on-sag-ustten anahtar isik + notr (mavi / mor tonsuz) ortam isigi; garaj ve hangar sade ic mekan,
    /// marina acik gun isigi.
    /// </summary>
    private static void Studio(GameWorld world)
    {
        Vector3 sun = new Vector3(0.55f, 0.72f, -0.42f).normalized;
        Shader.SetGlobalVector("_FlSunDir", sun);
        Shader.SetGlobalVector("_FlSunCol", new Color(2.3f, 2.26f, 2.18f));
        if (world == GameWorld.Ship)
        {
            Shader.SetGlobalVector("_FlSkyCol", new Color(0.4f, 0.5f, 0.64f));
            Shader.SetGlobalVector("_FlHorizonCol", new Color(0.7f, 0.76f, 0.82f));
            Shader.SetGlobalVector("_FlGroundCol", new Color(0.12f, 0.14f, 0.15f));
        }
        else
        {
            Shader.SetGlobalVector("_FlSkyCol", new Color(0.42f, 0.42f, 0.42f));
            Shader.SetGlobalVector("_FlHorizonCol", new Color(0.64f, 0.64f, 0.62f));
            Shader.SetGlobalVector("_FlGroundCol", new Color(0.12f, 0.12f, 0.12f));
        }
        Shader.SetGlobalVector("_FlFogParams", new Vector4(0f, 0f, 1e6f, 0f));
        Shader.SetGlobalVector("_FlExposure", new Vector4(0.95f, 0f, 1.6f, 0f));
        if (RenderSettings.sun != null)
        {
            RenderSettings.sun.transform.rotation = Quaternion.LookRotation(-sun);
            RenderSettings.sun.shadowStrength = 0.85f;
            RenderSettings.sun.shadowBias = 0.05f;
            RenderSettings.sun.shadowNormalBias = 0.25f;
        }
    }

    private void OnDestroy()
    {
        if (_rt != null) { if (_cam != null) _cam.targetTexture = null; _rt.Release(); Destroy(_rt); }
        if (_img != null) Destroy(_img.gameObject);
        for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
        for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
        FlRender.Release();
    }

    private void EnsureRT()
    {
        int w = Mathf.Max(64, Screen.width), h = Mathf.Max(64, Screen.height);
        float cap = 1600f / Mathf.Max(w, h);
        if (cap < 1f) { w = Mathf.RoundToInt(w * cap); h = Mathf.RoundToInt(h * cap); }
        if (_rt != null && _w == w && _h == h) return;
        if (_rt != null) { _cam.targetTexture = null; _rt.Release(); Destroy(_rt); }
        _w = w; _h = h;
        _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "ShowroomRT", antiAliasing = 4 };
        _rt.Create();
        _cam.targetTexture = _rt;
        _cam.aspect = w / (float)h;
        _img.texture = _rt;
    }

    // ------------------------------------------------------------------ studyo
    private void BuildEnvironment()
    {
        GameObject eg = new GameObject("Environment");
        eg.transform.SetParent(transform, false);
        eg.transform.position = Origin;
        _env = eg.transform;
        FlMeshBuilder floor = new FlMeshBuilder();
        FlMeshBuilder glow = new FlMeshBuilder();
        FlMeshBuilder table = new FlMeshBuilder();

        if (_world == GameWorld.Car) GarageRoom(floor, glow);
        else if (_world == GameWorld.Plane) HangarRoom(floor, glow);
        else MarinaScene(floor, glow);

        // platform: sade (isikli / neon halka yok). Garaj ve hangar: celik doner plaka; marina: platform yok, tekne suda yuzer
        Quaternion flat = Quaternion.Euler(90f, 0f, 0f);       // halkalar yere yatik (Torus varsayilan olarak dik durur)
        if (_world != GameWorld.Ship)
        {
            table.Cylinder(Vector3.zero, Vector3.up * 0.2f, 1f, 1f, 64, new FlMat(66, 68, 72, 0.5f, 0.5f), true, false);
            table.Cylinder(Vector3.up * 0.2f, Vector3.up * 0.205f, 0.96f, 0.96f, 64, new FlMat(104, 106, 110, 0.5f, 0.55f), true, false);
            table.Torus(Vector3.up * 0.2f, flat, 0.975f, 0.012f, 96, 6, new FlMat(150, 152, 156, 0.35f, 0.8f));
        }

        Spawn("Floor", floor, FlEnv.Lit, _env, false);
        Spawn("Glow", glow, FlEnv.Lit, _env, false);
        if (_world == GameWorld.Ship) return;
        MeshRenderer t = Spawn("Table", table, FlEnv.Lit, _env, true);
        t.name = "Turntable";
    }

    /// <summary>
    /// Ucak hangari (olculer platform yaricapi biriminde; ucak ~1.6 birim). Cilali beton zemin + sari taksi cizgisi,
    /// oluklu sac arka duvar, yari acik dev surgulu kapi (disarida gun isigi), ust pencereler, celik kolonlar ve
    /// makas kirisi, sarkan lambalar; cekici, merdiven, variller, yedek motor, takim dolabi, koniler.
    /// </summary>
    private static void HangarRoom(FlMeshBuilder floor, FlMeshBuilder glow)
    {
        const float zw = 2.7f, x0 = -11f, x1 = 8f, wh = 6f;
        const float dx = -1.5f, dw = 3.4f, dh = 1.25f;        // kapi: merkez, genislik, yukseklik
        // sade, gercek bir ucak hangari: acik gri beton zemin, acik gri oluklu sac, boyali celik, beyaz lambalar
        FlMat conc = new FlMat(92, 94, 96, 0.5f, 0f, 0.25f);
        FlMat panelA = new FlMat(150, 153, 156, 0.6f, 0.4f), panelB = new FlMat(138, 141, 144, 0.6f, 0.4f);
        FlMat steel = new FlMat(84, 88, 92, 0.6f, 0.4f);
        FlMat yellow = new FlMat(240, 190, 40, 0.5f), black = new FlMat(16, 17, 20, 0.55f);
        FlMat cool = new FlMat(240, 240, 232, 0.3f, 0f, 0f, FlMat.Emissive);
        FlMat day = new FlMat(206, 216, 226, 0.3f, 0f, 0f, FlMat.Emissive);

        floor.Disc(Vector3.zero, Vector3.up, 60f, 64, conc);
        for (int i = 0; i < 40; i += 2)
        {
            float a = i / 40f * Mathf.PI * 2f;
            floor.Flat(new Vector3(Mathf.Cos(a) * 1.52f, 0.002f, Mathf.Sin(a) * 1.52f), 0.06f, 0.15f, -a * Mathf.Rad2Deg, yellow);
        }
        // sari taksi cizgisi: platformdan kapiya
        floor.QuadFacing(new Vector3(dx - 0.03f, 0.003f, 1.62f), new Vector3(dx - 0.03f, 0.003f, zw), new Vector3(dx + 0.03f, 0.003f, zw), new Vector3(dx + 0.03f, 0.003f, 1.62f), Vector3.up, yellow);

        // oluklu sac duvar (kapinin oldugu yer bos)
        float pw = 0.5f;
        int np = Mathf.RoundToInt((x1 - x0) / pw);
        for (int i = 0; i < np; i++)
        {
            float xa = x0 + i * pw, xb = xa + pw, xm = (xa + xb) * 0.5f;
            float y0 = Mathf.Abs(xm - dx) < dw * 0.5f ? dh : 0f;
            floor.Quad(new Vector3(xa, y0, zw), new Vector3(xa, wh, zw), new Vector3(xb, wh, zw), new Vector3(xb, y0, zw), i % 2 == 0 ? panelA : panelB);
        }
        // kapi boslugu: disarisi (gun isigi + apron) ve yari acik surgulu kanatlar
        float dl = dx - dw * 0.5f, dr = dx + dw * 0.5f;
        glow.Quad(new Vector3(dl, dh * 0.3f, zw + 0.3f), new Vector3(dl, dh, zw + 0.3f), new Vector3(dr, dh, zw + 0.3f), new Vector3(dr, dh * 0.3f, zw + 0.3f), day);
        floor.Quad(new Vector3(dl, 0f, zw + 0.3f), new Vector3(dl, dh * 0.3f, zw + 0.3f), new Vector3(dr, dh * 0.3f, zw + 0.3f), new Vector3(dr, 0f, zw + 0.3f), new FlMat(96, 98, 96, 0.9f));
        for (int k = 0; k < 2; k++)
        {
            float cx = k == 0 ? dl + dw * 0.14f : dr - dw * 0.14f;
            for (int i = 0; i < 4; i++)
                floor.Box(new Vector3(cx - dw * 0.105f + i * dw * 0.07f, 0f, zw - 0.03f), new Vector3(dw * 0.066f, dh, 0.05f), i % 2 == 0 ? new FlMat(84, 92, 108, 0.45f, 0.55f) : new FlMat(72, 80, 96, 0.45f, 0.55f));
        }
        floor.Box(new Vector3(dx, dh, zw - 0.07f), new Vector3(dw + 0.3f, 0.1f, 0.14f), steel);
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 8; i++)
                floor.Box(new Vector3(dx + s * (dw * 0.5f + 0.07f), i * dh / 8f, zw - 0.08f), new Vector3(0.14f, dh / 8f, 0.16f), i % 2 == 0 ? yellow : black);

        // celik kolonlar, makas kirisi, ust pencereler, sarkan lambalar
        for (float x = x0 + 0.5f; x < x1; x += 2f)
        {
            if (Mathf.Abs(x - dx) < dw * 0.5f + 0.2f) continue;
            floor.Box(new Vector3(x, 0f, zw - 0.07f), new Vector3(0.14f, wh, 0.14f), steel);
        }
        floor.Box(new Vector3((x0 + x1) * 0.5f, 1.86f, zw - 0.09f), new Vector3(x1 - x0, 0.09f, 0.16f), steel);
        floor.Box(new Vector3((x0 + x1) * 0.5f, 2.5f, zw - 0.09f), new Vector3(x1 - x0, 0.06f, 0.14f), steel);
        for (float x = x0 + 0.5f; x < x1 - 0.5f; x += 1f)
        {
            floor.Box(new Vector3(x + 0.5f, 1.95f, zw - 0.09f), new Vector3(0.04f, 0.55f, 0.05f), steel, 0f);
            glow.Quad(new Vector3(x + 0.14f, 2.72f, zw - 0.01f), new Vector3(x + 0.14f, 3.1f, zw - 0.01f), new Vector3(x + 0.86f, 3.1f, zw - 0.01f), new Vector3(x + 0.86f, 2.72f, zw - 0.01f), day);
        }
        for (float x = -8.4f; x < 6f; x += 1.7f)
        {
            floor.Box(new Vector3(x, 1.7f, zw - 0.7f), new Vector3(0.012f, 0.16f, 0.012f), steel);
            floor.Box(new Vector3(x, 1.66f, zw - 0.7f), new Vector3(0.5f, 0.04f, 0.14f), steel);
            glow.Box(new Vector3(x, 1.645f, zw - 0.7f), new Vector3(0.44f, 0.015f, 0.1f), cool);
        }
        // duvar dibinde sari-siyah emniyet seridi
        for (int i = 0; i < 38; i++)
        {
            float x = x0 + 0.25f + i * 0.5f;
            if (Mathf.Abs(x - dx) < dw * 0.5f + 0.1f) continue;
            floor.Box(new Vector3(x, 0f, zw - 0.02f), new Vector3(0.5f, 0.1f, 0.03f), i % 2 == 0 ? yellow : black);
        }

        // cekici (sari), merdiven, variller, yedek motor, takim dolabi, koniler
        FlMat tire = new FlMat(20, 21, 24, 0.85f);
        Vector3 tg = new Vector3(-4.1f, 0f, zw - 0.55f);
        floor.Box(tg + Vector3.up * 0.03f, new Vector3(0.34f, 0.08f, 0.2f), yellow);
        floor.Box(tg + new Vector3(-0.07f, 0.11f, 0f), new Vector3(0.14f, 0.07f, 0.17f), new FlMat(40, 60, 80, 0.1f, 0f, 1f, FlMat.Glass));
        for (int i = 0; i < 4; i++)
        {
            Vector3 w = tg + new Vector3((i & 1) == 0 ? -0.11f : 0.11f, 0.035f, (i & 2) == 0 ? -0.105f : 0.095f);
            floor.Cylinder(w, w + Vector3.forward * 0.01f, 0.035f, 0.035f, 12, tire, true, true);
        }
        Vector3 st = new Vector3(1.15f, 0f, zw - 0.5f);
        FlMat alu = new FlMat(170, 176, 188, 0.35f, 0.7f);
        for (int i = 0; i < 6; i++)
            floor.Box(st + new Vector3(i * 0.07f, 0f, 0f), new Vector3(0.07f, 0.05f + i * 0.05f, 0.2f), i % 2 == 0 ? alu : new FlMat(150, 156, 168, 0.35f, 0.7f));
        floor.Box(st + new Vector3(0.5f, 0f, 0f), new Vector3(0.16f, 0.3f, 0.2f), alu);
        floor.Box(st + new Vector3(0.5f, 0.3f, -0.09f), new Vector3(0.16f, 0.1f, 0.012f), yellow);
        FlMat blue = new FlMat(40, 90, 170, 0.45f, 0.3f), red = new FlMat(190, 38, 34, 0.38f, 0.2f, 0.4f);
        for (int i = 0; i < 4; i++)
        {
            Vector3 b = new Vector3(-6.2f + (i % 3) * 0.085f, i == 3 ? 0.1f : 0f, zw - 0.22f - (i == 3 ? 0.0f : (i % 2) * 0.03f));
            if (i == 3) b.x = -6.16f;
            floor.Cylinder(b, b + Vector3.up * 0.1f, 0.036f, 0.036f, 14, i == 1 ? red : blue, true, false);
        }
        Vector3 en = new Vector3(3.2f, 0.17f, zw - 0.5f);
        floor.Cylinder(en + Vector3.left * 0.2f, en + Vector3.right * 0.2f, 0.1f, 0.085f, 20, new FlMat(196, 200, 208, 0.3f, 0.7f), true, true);
        floor.Cylinder(en + Vector3.left * 0.202f, en + Vector3.left * 0.21f, 0.085f, 0.085f, 20, black, true, true);
        floor.Box(new Vector3(3.2f, 0f, zw - 0.5f), new Vector3(0.3f, 0.07f, 0.16f), yellow);
        Vector3 tc = new Vector3(0.35f, 0f, zw - 0.16f);
        floor.Box(tc, new Vector3(0.24f, 0.16f, 0.1f), red, 0f, black);
        for (int i = 1; i < 4; i++)
            floor.Box(tc + new Vector3(0f, i * 0.04f, -0.052f), new Vector3(0.22f, 0.005f, 0.004f), black);
        FlMat cone = new FlMat(250, 110, 20, 0.6f);
        foreach (Vector3 c in new[] { new Vector3(dx - 0.22f, 0f, 1.75f), new Vector3(dx + 0.22f, 0f, 1.75f), new Vector3(dx - 0.22f, 0f, 2.25f), new Vector3(dx + 0.22f, 0f, 2.25f) })
        {
            floor.Box(c, new Vector3(0.05f, 0.006f, 0.05f), black);
            floor.Cylinder(c, c + Vector3.up * 0.07f, 0.02f, 0.005f, 10, cone, false, true);
        }
    }

    /// <summary>
    /// Marina (olculer platform yaricapi biriminde; tekne ~1.6 birim). Koyu parlak su, arkada ahsap iskele ve kaziklar,
    /// babalar, can simitleri, sicak isikli direkler ve aralarinda ampul dizisi, bagli yelkenlilerin direkleri,
    /// uzakta dalgakiran + deniz feneri, gun batimi gokyuzu.
    /// </summary>
    private static void MarinaScene(FlMeshBuilder floor, FlMeshBuilder glow)
    {
        const float zp = 2.0f, x0 = -11f, x1 = 8f;          // iskelenin on kenari
        FlMat water = new FlMat(28, 84, 110, 0.14f, 0f, 0.8f);
        FlMat wood = new FlMat(150, 108, 64, 0.7f), woodD = new FlMat(124, 88, 52, 0.75f), pile = new FlMat(74, 54, 36, 0.85f);
        FlMat white = new FlMat(236, 236, 230, 0.5f), dark = new FlMat(22, 24, 28, 0.6f);
        FlMat orange = new FlMat(240, 96, 30, 0.5f);
        FlMat warm = new FlMat(255, 214, 150, 0.3f, 0f, 0f, FlMat.Emissive);

        floor.Disc(Vector3.zero, Vector3.up, 60f, 64, water);

        // iskele: tahtalar + on kiris + kaziklar
        int n = Mathf.RoundToInt((x1 - x0) / 0.22f);
        for (int i = 0; i < n; i++)
            floor.Box(new Vector3(x0 + (i + 0.5f) * 0.22f, 0.11f, zp + 0.42f), new Vector3(0.205f, 0.045f, 0.84f), i % 2 == 0 ? wood : woodD);
        floor.Box(new Vector3((x0 + x1) * 0.5f, 0.07f, zp + 0.01f), new Vector3(x1 - x0, 0.07f, 0.05f), pile);
        for (float x = x0 + 0.4f; x < x1; x += 1.1f)
        {
            Vector3 b = new Vector3(x, -0.02f, zp - 0.03f);
            floor.Cylinder(b, b + Vector3.up * 0.3f, 0.04f, 0.04f, 12, pile, false, true);
            floor.Cylinder(b + Vector3.up * 0.3f, b + Vector3.up * 0.33f, 0.045f, 0.045f, 12, white, true, true);
        }
        // babalar (halat baglama) ve can simitleri
        for (float x = -7.9f; x < 6f; x += 2.2f)
        {
            Vector3 b = new Vector3(x, 0.155f, zp + 0.12f);
            floor.Cylinder(b, b + Vector3.up * 0.07f, 0.03f, 0.022f, 12, dark, false, true);
            floor.Cylinder(b + Vector3.up * 0.07f, b + Vector3.up * 0.085f, 0.04f, 0.04f, 12, dark, true, true);
        }
        foreach (float x in new[] { -3.0f, 0.9f })
        {
            floor.Box(new Vector3(x, 0.155f, zp + 0.55f), new Vector3(0.03f, 0.42f, 0.03f), white);
            floor.Torus(new Vector3(x, 0.47f, zp + 0.53f), Quaternion.identity, 0.075f, 0.022f, 24, 8, orange);
        }
        // iskele lamba direkleri (gunduz: lambalar sonuk, ampul dizisi yok)
        for (float x = -8.6f; x < 6.5f; x += 2.4f)
        {
            Vector3 b = new Vector3(x, 0.155f, zp + 0.7f);
            floor.Cylinder(b, b + Vector3.up * 1.0f, 0.016f, 0.012f, 8, dark, false, true);
            floor.Sphere(b + Vector3.up * 1.03f, Vector3.one * 0.045f, 10, 6, new FlMat(238, 236, 226, 0.35f));
        }
        // arkada bagli yelkenliler: govde + direk + bumba
        for (int i = 0; i < 7; i++)
        {
            float x = -9.4f + i * 2.45f + (i % 2) * 0.4f, z = zp + 1.5f + (i % 3) * 0.25f, h = 1.5f + (i % 3) * 0.35f;
            floor.Box(new Vector3(x, 0f, z), new Vector3(0.9f, 0.12f, 0.24f), i % 2 == 0 ? white : new FlMat(30, 52, 96, 0.4f, 0f, 0.6f));
            floor.Box(new Vector3(x - 0.05f, 0.12f, z), new Vector3(0.36f, 0.06f, 0.18f), white);
            floor.Cylinder(new Vector3(x + 0.1f, 0.12f, z), new Vector3(x + 0.1f, h, z), 0.012f, 0.008f, 6, white, false, true);
            floor.Cylinder(new Vector3(x + 0.1f, 0.3f, z), new Vector3(x - 0.36f, 0.31f, z), 0.008f, 0.008f, 6, white, true, true);
        }
        // uzakta dalgakiran + deniz feneri
        FlMat rock = new FlMat(60, 62, 66, 0.9f);
        floor.Box(new Vector3(-2f, 0f, 7.5f), new Vector3(26f, 0.22f, 0.7f), rock);
        Vector3 lh = new Vector3(3.9f, 0.22f, 7.5f);
        for (int i = 0; i < 4; i++)
            floor.Cylinder(lh + Vector3.up * (i * 0.42f), lh + Vector3.up * ((i + 1) * 0.42f), 0.2f - i * 0.022f, 0.2f - (i + 1) * 0.022f, 14, i % 2 == 0 ? white : new FlMat(200, 44, 38, 0.5f), false, false);
        glow.Cylinder(lh + Vector3.up * 1.68f, lh + Vector3.up * 1.86f, 0.1f, 0.1f, 12, warm, false, true);
        floor.Cylinder(lh + Vector3.up * 1.86f, lh + Vector3.up * 1.98f, 0.13f, 0.01f, 12, dark, false, true);
        // acik gunduz gokyuzu (uc kusak): ufukta acik, yukari dogru mavi
        const float zs = 16f;
        float[] ys = { 0f, 2.2f, 6f, 20f };
        FlMat[] sky = { new FlMat(176, 198, 214, 1f), new FlMat(126, 166, 204, 1f), new FlMat(80, 128, 190, 1f) };
        for (int i = 0; i < 3; i++)
            floor.Quad(new Vector3(-40f, ys[i], zs), new Vector3(-40f, ys[i + 1], zs), new Vector3(40f, ys[i + 1], zs), new Vector3(40f, ys[i], zs), sky[i]);
    }

    /// <summary>
    /// Araba garaji (olculer platform yaricapi biriminde; platform ~3 m). Kamera sabit bir acidan baktigi icin yalnizca
    /// gorunen kisim kurulur: epoksi zemin + platformun cevresinde sari kesik halka, arka duvar, kepenk kapi,
    /// uyari seritli direkler, isik cubuklari, lastik yigini ve takim dolabi. Duvarin ust kismi (arac adinin arkasi)
    /// bilerek sade birakildi. Hepsi kod ile uretilir (dosya boyutu eklemez).
    /// </summary>
    private static void GarageRoom(FlMeshBuilder floor, FlMeshBuilder glow)
    {
        const float zw = 2.4f;                               // arka duvar
        // sade bir oto garaji / atolye: gri beton zemin, acik boyali duvar, galvaniz kepenk, beyaz lamba (neon serit yok)
        FlMat epoxy = new FlMat(74, 76, 78, 0.5f, 0f, 0.25f);
        FlMat wall = new FlMat(132, 130, 124, 0.85f);
        FlMat trim = new FlMat(66, 68, 72, 0.6f);
        FlMat yellow = new FlMat(240, 190, 40, 0.5f);
        FlMat black = new FlMat(16, 17, 20, 0.55f);
        FlMat cool = new FlMat(238, 238, 230, 0.3f, 0f, 0f, FlMat.Emissive);

        floor.Disc(Vector3.zero, Vector3.up, 60f, 64, epoxy);
        // platformun cevresinde sari kesik guvenlik halkasi
        for (int i = 0; i < 40; i += 2)
        {
            float a = i / 40f * Mathf.PI * 2f;
            floor.Flat(new Vector3(Mathf.Cos(a) * 1.52f, 0.002f, Mathf.Sin(a) * 1.52f), 0.06f, 0.15f, -a * Mathf.Rad2Deg, yellow);
        }

        // arka duvar + supurgelik + ust kusak
        floor.Quad(new Vector3(-9f, 0f, zw), new Vector3(-9f, 2.4f, zw), new Vector3(6f, 2.4f, zw), new Vector3(6f, 0f, zw), wall);
        floor.Box(new Vector3(-1.5f, 0f, zw - 0.03f), new Vector3(15f, 0.07f, 0.06f), trim);
        floor.Box(new Vector3(-1.5f, 1.04f, zw - 0.04f), new Vector3(15f, 0.08f, 0.08f), trim);
        // duvar kolonlari
        const float dx = -1.45f, dw = 1.7f, dh = 0.78f;      // kepenk kapi: merkez, genislik, yukseklik
        for (int i = 0; i < 8; i++)
        {
            float x = -8.6f + i * 1.9f;
            if (Mathf.Abs(x - dx) < dw * 0.5f + 0.3f) continue;     // kapinin oldugu yer
            floor.Box(new Vector3(x, 0f, zw - 0.05f), new Vector3(0.16f, 2.4f, 0.1f), new FlMat(116, 114, 110, 0.8f));
        }

        // kepenk kapi (yatay lamalar) + kasa
        for (int i = 0; i < 12; i++)
        {
            int c = i % 2 == 0 ? 136 : 122;
            floor.Box(new Vector3(dx, i * dh / 12f, zw - 0.025f), new Vector3(dw, dh / 12f * 0.92f, 0.05f), new FlMat(c, c + 2, c + 4, 0.45f, 0.55f));
        }
        floor.Box(new Vector3(dx, dh, zw - 0.06f), new Vector3(dw + 0.24f, 0.09f, 0.12f), trim);
        // kapinin iki yaninda sari-siyah uyari direkleri
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 6; i++)
                floor.Box(new Vector3(dx + s * (dw * 0.5f + 0.06f), i * dh / 6f, zw - 0.07f), new Vector3(0.12f, dh / 6f, 0.14f), i % 2 == 0 ? yellow : black);

        // isik: yalnizca kapinin ustunde sade bir lamba (kasa + beyaz isik)
        floor.Box(new Vector3(dx, dh + 0.1f, zw - 0.06f), new Vector3(0.5f, 0.06f, 0.08f), trim);
        glow.Box(new Vector3(dx, dh + 0.095f, zw - 0.1f), new Vector3(0.44f, 0.02f, 0.01f), cool);

        // lastik yigini (kapinin solunda)
        FlMat tire = new FlMat(20, 21, 24, 0.85f);
        FlMat rim = new FlMat(150, 156, 168, 0.3f, 0.8f);
        for (int k = 0; k < 2; k++)
        {
            int n = k == 0 ? 4 : 3;
            for (int i = 0; i < n; i++)
            {
                Vector3 b = new Vector3(-2.52f - k * 0.25f, i * 0.078f, zw - 0.2f - k * 0.02f);
                floor.Cylinder(b, b + Vector3.up * 0.072f, 0.11f, 0.11f, 20, tire, true, false);
                floor.Disc(b + Vector3.up * 0.0725f, Vector3.up, 0.06f, 14, i == n - 1 ? rim : black);
            }
        }

        // takim dolabi (kapinin saginda): kirmizi govde, siyah ust, cekmece cizgileri; ustunde pano
        FlMat red = new FlMat(190, 38, 34, 0.38f, 0.2f, 0.4f);
        Vector3 tc = new Vector3(-0.12f, 0f, zw - 0.15f);
        floor.Box(tc, new Vector3(0.5f, 0.33f, 0.22f), red, 0f, black);
        for (int i = 1; i < 4; i++)
            floor.Box(tc + new Vector3(0f, i * 0.08f, -0.112f), new Vector3(0.46f, 0.008f, 0.006f), black);
        floor.Box(new Vector3(-0.12f, 0.44f, zw - 0.02f), new Vector3(0.56f, 0.3f, 0.03f), new FlMat(86, 92, 104, 0.8f));
    }

    private MeshRenderer Spawn(string name, FlMeshBuilder b, Material m, Transform parent, bool cast)
    {
        Mesh mesh = b.ToMesh(name);
        _meshes.Add(mesh);
        MeshRenderer r = FlEnv.Spawn(name, parent, mesh, m, 0, cast);
        r.gameObject.layer = Car3DSettings.Layer;
        return r;
    }

    // ------------------------------------------------------------------ arac
    public void Show(CarDef car, bool owned)
    {
        if (car == null) return;
        _owned = owned;
        if (_shownId == car.Id) { ApplyTint(); return; }
        _shownId = car.Id;
        for (int i = 0; i < _bodies.Count; i++) if (_bodies[i] != null) Destroy(_bodies[i].gameObject);
        _bodies.Clear();
        for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
        _mats.Clear();

        Bounds total = new Bounds(Vector3.zero, Vector3.zero);
        bool any = false;
        if (_world == GameWorld.Plane)
        {
            FlModel body = FlModel.Load("Flight/Models/" + car.Id + "_body", true);
            if (body != null)
            {
                Material m = FlEnv.NewModelMaterial(body);
                _mats.Add(m);
                Add(body.Mesh, m, ref total, ref any);
            }
            FlModel gear = FlModel.Load("Flight/Models/" + car.Id + "_gear", false);
            if (gear != null) Add(gear.Mesh, FlEnv.LitTwoSided, ref total, ref any);
        }
        else
        {
            string path = _world == GameWorld.Ship ? "Sea/Models/" + car.Id : "Car3D/Models/c_" + car.Id + "_hi";
            FlModel m = FlModel.Load(path, false);
            if (m == null && _world == GameWorld.Car) m = FlModel.Load("Car3D/Models/c_" + car.Id, false);
            if (m != null) Add(m.Mesh, FlEnv.LitTwoSided, ref total, ref any);
        }
        if (!any) return;

        // modeli platformun ortasina, tabani platform ustune oturt
        float lift = _world == GameWorld.Ship ? -Mathf.Clamp(total.size.z * 0.03f, 0.25f, 1.6f) : 0.205f;   // tekne: su cizgisine kadar batik
        Vector3 off = new Vector3(-total.center.x, -total.min.y + lift, -total.center.z);
        for (int i = 0; i < _bodies.Count; i++) _bodies[i].transform.localPosition = off;
        float L = Mathf.Max(total.size.z, total.size.x);
        _radius = L * 0.62f + 0.3f;
        // garaj (araba) sabit olcekte kalir; studyo (ucak / tekne) aracin boyuna gore buyur
        float es = _world == GameWorld.Car ? GarageScale : Mathf.Max(1f, _radius);
        _env.localScale = Vector3.one * es;
        Transform tt = _env.Find("Turntable");
        if (tt != null) tt.localScale = new Vector3(_radius / es, 1f / es, _radius / es);     // platform hep 20 cm yuksek
        _lift = total.size.y * 0.42f;
        // kadraj: yatay gorus acisina gore uzaklik (dikey ekranda arac ekran genisliginin ~%84'u)
        float hfov = 2f * Mathf.Atan(Mathf.Tan(FovNow * 0.5f * Mathf.Deg2Rad) * _cam.aspect);
        bool big = _world != GameWorld.Car;
        _dist = (L * 0.5f * 1.04f + total.size.x * 0.25f) / Mathf.Tan(hfov * 0.5f) / (big ? 0.98f : 0.84f);
        _dist = Mathf.Max(_dist, total.size.y * (big ? 2f : 3f));
        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null) urp.shadowDistance = _dist * 1.6f + L;
        ApplyTint();
    }

    private void Add(Mesh mesh, Material mat, ref Bounds total, ref bool any)
    {
        MeshRenderer r = FlEnv.Spawn("Body", _pivot, mesh, mat, 0, true);
        r.gameObject.layer = Car3DSettings.Layer;
        _bodies.Add(r);
        if (!any) { total = mesh.bounds; any = true; } else total.Encapsulate(mesh.bounds);
    }

    private void ApplyTint()
    {
        Color tint = _owned ? Color.white : new Color(0.42f, 0.44f, 0.52f, 1f);
        _mpb.SetColor("_Tint", tint);
        for (int i = 0; i < _bodies.Count; i++) if (_bodies[i] != null) _bodies[i].SetPropertyBlock(_mpb);
    }

    /// <summary>Garaj arayuzundeki platform donusu (derece).</summary>
    public void SetSpin(float deg) => _spin = deg;

    /// <summary>Arac degisince / satin alininca kucuk "zipla" animasyonu (0.75 .. 1).</summary>
    public void SetPop(float s) => _pop = s;

    /// <summary>Platform merkezinin ekrandaki yuksekligi (alttan oran, 0..1).</summary>
    public void SetStageScreen(float fracFromBottom) => _stageFrac = Mathf.Clamp(fracFromBottom, 0.2f, 0.8f);

    private void LateUpdate()
    {
        if (_cam == null) return;
        EnsureRT();
        _pivot.rotation = Quaternion.Euler(0f, 150f + _spin, 0f);
        _pivot.localScale = Vector3.one * Mathf.LerpUnclamped(0.92f, 1f, _pop);
        Transform tt = _env.Find("Turntable");
        if (tt != null) tt.localRotation = Quaternion.Euler(0f, 150f + _spin, 0f);

        // kamera: on-sol-ustten 3/4 bakis; platform merkezi arayuzdeki sahne alanina gelir
        Vector3 target = Origin + Vector3.up * _lift;
        Quaternion look = Quaternion.Euler(_world == GameWorld.Car ? 13f : 8f, -28f, 0f);      // ucak / tekne: daha alcaktan bakis
        Vector3 eye = target - look * Vector3.forward * _dist;
        eye.y = Mathf.Max(eye.y, Origin.y + 0.6f);
        _cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
        Matrix4x4 p = Matrix4x4.Perspective(FovNow, _cam.aspect, _cam.nearClipPlane, _cam.farClipPlane);
        p.m12 = 1f - 2f * _stageFrac;
        _cam.projectionMatrix = p;
    }
}
