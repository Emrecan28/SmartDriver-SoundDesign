using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ada havalimani "SKY ISLAND INTL" (pist 36/18, 2500 x 45 m): gercek boyutlu pist isaretleri (esik "piyano
/// tuslari", pist numaralari, hedef noktasi, temas bolgesi, merkez cizgisi), paralel taksi yolu ve baglantilar,
/// apron + terminal + koprü, kule, hangarlar, yakit tanklari, pist / yaklasma isiklari ve PAPI.
/// </summary>
public sealed class FlAirport : MonoBehaviour
{
    public const float Elev = 6f;
    public const float RwyHalfLen = 1250f;
    public const float RwyHalfWidth = 22.5f;
    public const float TaxiX = 180f;
    public const float PapiDist = 400f;            // esikten hedef noktasina (PAPI)
    public const float GlideDeg = 3f;

    private struct Pave { public Rect R; public FlSurface S; }
    private readonly List<Pave> _pave = new List<Pave>();
    private readonly List<Bounds> _solids = new List<Bounds>();
    private readonly List<Vector3> _palms = new List<Vector3>();
    private readonly List<MeshRenderer> _papi = new List<MeshRenderer>();
    private readonly List<float> _papiAngle = new List<float>();
    private readonly List<int> _papiRunway = new List<int>();
    private MaterialPropertyBlock _mpb;
    private Transform _sock;
    private readonly List<Mesh> _meshes = new List<Mesh>();
    public IReadOnlyList<Bounds> Solids => _solids;

    /// <summary>Pist esigi (0 = pist 36 guney ucu, kuzeye bakar; 1 = pist 18 kuzey ucu, guneye bakar).</summary>
    public static Vector3 Threshold(int rwy) => new Vector3(0f, Elev, rwy == 0 ? -RwyHalfLen : RwyHalfLen);
    public static Vector3 RunwayDir(int rwy) => rwy == 0 ? Vector3.forward : Vector3.back;
    public static string RunwayName(int rwy) => rwy == 0 ? "36" : "18";

    /// <summary>Hedef noktasi (suzulus yolunun piste degdigi yer).</summary>
    public static Vector3 AimPoint(int rwy) => Threshold(rwy) + RunwayDir(rwy) * PapiDist;

    public static FlAirport Build(Transform parent, FlWorld world)
    {
        GameObject go = new GameObject("Airport");
        go.transform.SetParent(parent, false);
        FlAirport a = go.AddComponent<FlAirport>();
        a._mpb = new MaterialPropertyBlock();
        a.Create(world);
        return a;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
    }

    private MeshRenderer Spawn(string name, FlMeshBuilder b, Material m, int order = 0, bool cast = true)
    {
        Mesh mesh = b.ToMesh(name);
        _meshes.Add(mesh);
        return FlEnv.Spawn(name, transform, mesh, m, order, cast);
    }

    // ------------------------------------------------------------------ sorgular
    public bool Paved(float x, float z, out FlSurface s)
    {
        for (int i = 0; i < _pave.Count; i++)
            if (_pave[i].R.Contains(new Vector2(x, z))) { s = _pave[i].S; return true; }
        s = FlSurface.Grass;
        return false;
    }

    public bool OnRunway(Vector3 p) => Mathf.Abs(p.x) <= RwyHalfWidth && Mathf.Abs(p.z) <= RwyHalfLen;

    public bool NearInfrastructure(float x, float z, float margin)
    {
        if (x > -RwyHalfWidth - margin - 60f && x < 760f + margin && Mathf.Abs(z) < RwyHalfLen + 1100f + margin) return true;
        return false;
    }

    public IEnumerable<Vector3> PalmSpots() => _palms;

    // ------------------------------------------------------------------ kurulum
    private static readonly FlMat Asphalt = new FlMat(84, 86, 90, 0.88f, 0f, 0f, FlMat.Ground);
    private static readonly FlMat AsphaltTaxi = new FlMat(94, 96, 100, 0.88f, 0f, 0f, FlMat.Ground);
    private static readonly FlMat Shoulder = new FlMat(120, 120, 114, 0.92f, 0f, 0f, FlMat.Ground);
    private static readonly FlMat Concrete = new FlMat(170, 170, 164, 0.85f, 0f, 0f, FlMat.Ground);
    private static readonly FlMat Paint = new FlMat(238, 238, 232, 0.6f);
    private static readonly FlMat Yellow = new FlMat(246, 196, 40, 0.6f);
    private static readonly FlMat Rubber = new FlMat(44, 44, 46, 0.95f);

    private void Create(FlWorld world)
    {
        FlMeshBuilder pave = new FlMeshBuilder();
        FlMeshBuilder mark = new FlMeshBuilder();
        float y = Elev, ym = Elev + 0.02f;

        // --- pist + omuzlar
        AddPave(pave, new Rect(-RwyHalfWidth - 7.5f, -RwyHalfLen - 60f, 7.5f, RwyHalfLen * 2f + 120f), Shoulder, FlSurface.Runway, y - 0.01f);
        AddPave(pave, new Rect(RwyHalfWidth, -RwyHalfLen - 60f, 7.5f, RwyHalfLen * 2f + 120f), Shoulder, FlSurface.Runway, y - 0.01f);
        AddPave(pave, new Rect(-RwyHalfWidth, -RwyHalfLen - 60f, RwyHalfWidth * 2f, RwyHalfLen * 2f + 120f), Asphalt, FlSurface.Runway, y);
        // tekerlek izleri (temas bolgeleri)
        for (int r = 0; r < 2; r++)
        {
            float s = r == 0 ? 1f : -1f;
            for (int k = 0; k < 14; k++)
            {
                float z0 = -s * RwyHalfLen + s * (250f + k * 32f);
                float w = Random.Range(5f, 9f);
                mark.Flat(new Vector3(Random.Range(-4f, 4f), ym - 0.01f, z0), w, Random.Range(16f, 30f), 0f, Rubber);
            }
        }
        // --- pist isaretleri
        RunwayMarkings(mark, 0, ym);
        RunwayMarkings(mark, 1, ym);
        // kenar cizgileri + merkez cizgisi
        mark.Flat(new Vector3(-RwyHalfWidth + 0.6f, ym, 0f), 0.9f, RwyHalfLen * 2f, 0f, Paint);
        mark.Flat(new Vector3(RwyHalfWidth - 0.6f, ym, 0f), 0.9f, RwyHalfLen * 2f, 0f, Paint);
        for (float z = -RwyHalfLen + 110f; z < RwyHalfLen - 110f; z += 50f)
            mark.Flat(new Vector3(0f, ym, z + 15f), 0.9f, 30f, 0f, Paint);

        // --- paralel taksi yolu + baglantilar
        AddPave(pave, new Rect(TaxiX - 11.5f, -RwyHalfLen - 20f, 23f, RwyHalfLen * 2f + 40f), AsphaltTaxi, FlSurface.Taxi, y);
        mark.Flat(new Vector3(TaxiX, ym, 0f), 0.45f, RwyHalfLen * 2f + 20f, 0f, Yellow);
        float[] links = { -RwyHalfLen + 12f, -520f, 520f, RwyHalfLen - 12f };
        foreach (float lz in links)
        {
            AddPave(pave, new Rect(RwyHalfWidth, lz - 11.5f, TaxiX - RwyHalfWidth, 23f), AsphaltTaxi, FlSurface.Taxi, y);
            mark.Flat(new Vector3((RwyHalfWidth + TaxiX) * 0.5f, ym, lz), TaxiX - RwyHalfWidth, 0.45f, 0f, Yellow);
            // bekleme cizgisi (hold short): 2 duz + 2 kesikli
            float hx = RwyHalfWidth + 62f;
            mark.Flat(new Vector3(hx, ym, lz), 0.3f, 22f, 0f, Yellow);
            mark.Flat(new Vector3(hx + 0.9f, ym, lz), 0.3f, 22f, 0f, Yellow);
            for (float dz = -10f; dz < 10f; dz += 2.6f)
            {
                mark.Flat(new Vector3(hx + 2.4f, ym, lz + dz + 0.7f), 0.3f, 1.4f, 0f, Yellow);
                mark.Flat(new Vector3(hx + 3.3f, ym, lz + dz + 0.7f), 0.3f, 1.4f, 0f, Yellow);
            }
            // taksi tabelasi
            TaxiSign(pave, new Vector3(hx - 4f, y, lz + 15f));
        }

        // --- apron + terminal
        AddPave(pave, new Rect(TaxiX + 11.5f, -380f, 300f, 760f), Concrete, FlSurface.Apron, y);
        for (int g = 0; g < 5; g++)
        {
            float gz = -240f + g * 120f;
            mark.Flat(new Vector3(TaxiX + 130f, ym, gz), 240f, 0.45f, 0f, Yellow);
            mark.Flat(new Vector3(TaxiX + 248f, ym, gz), 0.45f, 6f, 0f, Yellow);   // durma cizgisi
        }
        Terminal(pave, new Vector3(TaxiX + 330f, y, 0f));
        Tower(pave, new Vector3(TaxiX + 120f, y, -560f));
        Hangar(pave, new Vector3(TaxiX + 120f, y, 640f), 0f);
        Hangar(pave, new Vector3(TaxiX + 120f, y, 790f), 0f);
        AddPave(pave, new Rect(TaxiX + 11.5f, 560f, 70f, 300f), Concrete, FlSurface.Apron, y);
        for (int t = 0; t < 3; t++)
        {
            Vector3 c = new Vector3(TaxiX + 300f + t * 30f, y, 980f);
            if (FlScenery.Place(transform, "fuel_tank", c, t * 40f) == null)
                pave.Cylinder(c, c + Vector3.up * 14f, 11f, 11f, 18, new FlMat(236, 238, 240, 0.4f, 0.3f), true);
            _solids.Add(new Bounds(c + Vector3.up * 7f, new Vector3(24f, 14f, 24f)));
        }
        // cevre yolu (karayolu)
        pave.Flat(new Vector3(TaxiX + 470f, y - 0.05f, 0f), 12f, 3400f, 0f, new FlMat(48, 50, 54, 0.9f, 0f, 0f, FlMat.Ground));
        for (float z = -1600f; z < 1600f; z += 40f)
            mark.Flat(new Vector3(TaxiX + 470f, ym - 0.04f, z), 0.25f, 14f, 0f, Paint);
        for (float z = -1550f; z < 1600f; z += 55f)
        {
            _palms.Add(new Vector3(TaxiX + 458f, y, z));
            _palms.Add(new Vector3(TaxiX + 482f, y, z + 27f));
        }
        for (float z = -300f; z < 320f; z += 40f) _palms.Add(new Vector3(TaxiX + 440f, y, z));

        // --- ruzgar tulumu
        Windsock(pave, new Vector3(-75f, y, -RwyHalfLen + 300f));

        Spawn("Pavement", pave, FlEnv.Pavement);
        Spawn("Markings", mark, FlEnv.Overlay, 1, false);

        Lights(world);
        Papi(0);
        Papi(1);
    }

    private void AddPave(FlMeshBuilder b, Rect r, FlMat m, FlSurface s, float y)
    {
        b.Quad(new Vector3(r.xMin, y, r.yMin), new Vector3(r.xMin, y, r.yMax), new Vector3(r.xMax, y, r.yMax), new Vector3(r.xMax, y, r.yMin), m);
        _pave.Add(new Pave { R = r, S = s });
    }

    // ------------------------------------------------------------------ pist isaretleri
    private void RunwayMarkings(FlMeshBuilder b, int rwy, float y)
    {
        Vector3 th = Threshold(rwy);
        Vector3 dir = RunwayDir(rwy);
        float yaw = rwy == 0 ? 0f : 180f;
        Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        // esik cizgileri (piyano)
        for (int k = 0; k < 6; k++)
        {
            float x = 3.15f + k * 3.5f;
            b.Flat(th + dir * 21f + right * x + Vector3.up * (y - Elev), 1.8f, 30f, yaw, Paint);
            b.Flat(th + dir * 21f - right * x + Vector3.up * (y - Elev), 1.8f, 30f, yaw, Paint);
        }
        b.Flat(th + dir * 1.5f + Vector3.up * (y - Elev), RwyHalfWidth * 2f - 1f, 1.8f, yaw, Paint);
        // pist numarasi
        string num = RunwayName(rwy);
        Vector3 nbase = th + dir * 48f + Vector3.up * (y - Elev);
        for (int d = 0; d < num.Length; d++)
        {
            float off = (d - (num.Length - 1) * 0.5f) * 9.5f;
            Digit(b, num[d] - '0', nbase + right * off, dir, right, 18f, 6.5f, 1.6f);
        }
        // hedef noktasi
        b.Flat(th + dir * PapiDist + right * 12.5f + Vector3.up * (y - Elev), 7f, 50f, yaw, Paint);
        b.Flat(th + dir * PapiDist - right * 12.5f + Vector3.up * (y - Elev), 7f, 50f, yaw, Paint);
        // temas bolgesi cizgileri
        int[] count = { 3, 3, 2, 2, 1, 1 };
        float[] dist = { 150f, 300f, 550f, 700f, 850f, 1000f };
        for (int i = 0; i < count.Length; i++)
            for (int s = 0; s < count[i]; s++)
            {
                float x = 7.5f + s * 3.3f;
                b.Flat(th + dir * dist[i] + right * x + Vector3.up * (y - Elev), 1.8f, 22.5f, yaw, Paint);
                b.Flat(th + dir * dist[i] - right * x + Vector3.up * (y - Elev), 1.8f, 22.5f, yaw, Paint);
            }
    }

    /// <summary>7 bolumlu rakam (pist numarasi), okuma yonu: "dir" boyunca ileri.</summary>
    private static void Digit(FlMeshBuilder b, int n, Vector3 c, Vector3 dir, Vector3 right, float h, float w, float t)
    {
        // bolumler: 0 ust, 1 sag-ust, 2 sag-alt, 3 alt, 4 sol-alt, 5 sol-ust, 6 orta
        int[] masks = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };
        int mask = masks[Mathf.Clamp(n, 0, 9)];
        float yaw = Quaternion.LookRotation(dir).eulerAngles.y;
        float hh = h * 0.5f, hw = w * 0.5f;
        void Seg(Vector3 center, bool vertical, float len)
        {
            if (vertical) b.Flat(center, t, len, yaw, Paint);
            else b.Flat(center, len, t, yaw, Paint);
        }
        if ((mask & 1) != 0) Seg(c + dir * hh, false, w);
        if ((mask & 2) != 0) Seg(c + dir * (hh * 0.5f) + right * hw, true, hh);
        if ((mask & 4) != 0) Seg(c - dir * (hh * 0.5f) + right * hw, true, hh);
        if ((mask & 8) != 0) Seg(c - dir * hh, false, w);
        if ((mask & 16) != 0) Seg(c - dir * (hh * 0.5f) - right * hw, true, hh);
        if ((mask & 32) != 0) Seg(c + dir * (hh * 0.5f) - right * hw, true, hh);
        if ((mask & 64) != 0) Seg(c, false, w);
    }

    // ------------------------------------------------------------------ binalar
    private void Terminal(FlMeshBuilder b, Vector3 c)
    {
        FlMat glass = new FlMat(70, 120, 150, 0.08f, 0.1f, 0.9f, FlMat.Glass);
        FlMat white = new FlMat(240, 242, 244, 0.5f, 0f, 0.2f);
        FlMat roof = new FlMat(210, 214, 218, 0.4f, 0.4f);
        FlMat grey = new FlMat(150, 156, 164, 0.6f);
        float len = 700f, dep = 70f;
        bool model = FlScenery.Place(transform, "terminal", c, 0f) != null;      // ayrintili terminal (cam cephe, dalgali cati)
        if (!model)
        {
        b.Box(c, new Vector3(dep, 18f, len), glass, 0f, roof);
        // beyaz kat bantlari ve kolonlar
        b.Box(c + Vector3.up * 8.5f, new Vector3(dep + 0.6f, 1.4f, len + 0.6f), white, 0f, white);
        for (float z = -len * 0.5f; z <= len * 0.5f + 1f; z += 25f)
            b.Box(c + new Vector3(-dep * 0.5f, 0f, z), new Vector3(1.6f, 18f, 1.6f), white);
        // dalga catisi
        for (int k = 0; k < 7; k++)
        {
            Vector3 p = c + new Vector3(0f, 18f, -len * 0.5f + 50f + k * 100f);
            b.Sphere(p, new Vector3(dep * 0.62f, 7f, 52f), 12, 6, roof, 0.05f);
        }
        }
        _solids.Add(new Bounds(c + Vector3.up * 12f, new Vector3(dep + 4f, 26f, len + 4f)));
        // yolcu kopruleri
        for (int g = 0; g < 5; g++)
        {
            float gz = -240f + g * 120f;
            Vector3 p = c + new Vector3(-dep * 0.5f - 15f, 4.2f, gz + 14f);
            b.Box(p, new Vector3(30f, 3.4f, 3.6f), grey, 0f, white);
            b.Box(c + new Vector3(-dep * 0.5f - 28f, 0f, gz + 14f), new Vector3(1.2f, 4.2f, 1.2f), grey);
        }
        // otopark ve tabela
        b.Box(c + new Vector3(dep * 0.5f + 40f, 0f, 0f), new Vector3(60f, 9f, 220f), new FlMat(196, 196, 190, 0.8f), 0f, new FlMat(120, 124, 128, 0.9f));
        if (!model) b.Box(c + new Vector3(-dep * 0.5f - 1f, 13f, 0f), new Vector3(1f, 3.2f, 90f), new FlMat(20, 90, 200, 0.4f, 0f, 0.5f));
    }

    private void Tower(FlMeshBuilder b, Vector3 c)
    {
        FlMat shaft = new FlMat(236, 238, 240, 0.5f, 0f, 0.2f);
        FlMat glass = new FlMat(40, 80, 110, 0.05f, 0.1f, 1f, FlMat.Glass);
        FlMat dark = new FlMat(60, 66, 74, 0.6f);
        _solids.Add(new Bounds(c + Vector3.up * 30f, new Vector3(22f, 64f, 22f)));
        if (FlScenery.Place(transform, "tower", c, 0f) != null) return;      // ayrintili kule (egik camli kabin, balkon, antenler)
        b.Box(c, new Vector3(30f, 8f, 30f), shaft, 0f, new FlMat(190, 194, 198, 0.6f));
        b.Cylinder(c, c + Vector3.up * 44f, 5.5f, 4.2f, 12, shaft, false);
        b.Cylinder(c + Vector3.up * 44f, c + Vector3.up * 46f, 7f, 9f, 12, dark, false);
        b.Cylinder(c + Vector3.up * 46f, c + Vector3.up * 52f, 9f, 9.6f, 12, glass, false);
        b.Cylinder(c + Vector3.up * 52f, c + Vector3.up * 54f, 10f, 6f, 12, shaft, true);
        b.Cylinder(c + Vector3.up * 54f, c + Vector3.up * 62f, 0.3f, 0.15f, 5, dark, true);
    }

    private void Hangar(FlMeshBuilder b, Vector3 c, float yaw)
    {
        FlMat wall = new FlMat(196, 204, 214, 0.5f, 0.5f);
        FlMat roof = new FlMat(170, 178, 188, 0.4f, 0.6f);
        _solids.Add(new Bounds(c + Vector3.up * 18f, new Vector3(92f, 48f, 72f)));
        if (FlScenery.Place(transform, "hangar", c, yaw) != null) return;      // ayrintili hangar (kemerli cati, surgulu kapilar, ofis eki)
        b.Box(c, new Vector3(90f, 12f, 70f), wall, yaw, roof);
        b.Cylinder(c + new Vector3(-45f, 12f, 0f), c + new Vector3(45f, 12f, 0f), 35f, 35f, 16, roof, true, true);
        b.Box(c + new Vector3(-45.3f, 0f, 0f), new Vector3(0.5f, 16f, 56f), new FlMat(90, 100, 112, 0.5f, 0.6f));
    }

    private static void TaxiSign(FlMeshBuilder b, Vector3 p)
    {
        b.Box(p, new Vector3(0.4f, 1.4f, 4f), new FlMat(20, 20, 22, 0.6f));
        b.Box(p + new Vector3(-0.25f, 0.4f, 0f), new Vector3(0.1f, 0.8f, 3.4f), new FlMat(250, 200, 30, 0.5f, 0f, 0f, FlMat.Emissive));
    }

    private void Windsock(FlMeshBuilder b, Vector3 p)
    {
        b.Cylinder(p, p + Vector3.up * 7f, 0.12f, 0.1f, 6, new FlMat(220, 220, 220, 0.5f), true);
        FlMeshBuilder s = new FlMeshBuilder();
        FlMat o = new FlMat(250, 110, 30, 0.7f), w = new FlMat(245, 245, 245, 0.7f);
        for (int k = 0; k < 5; k++)
            s.Cylinder(new Vector3(0, 0, k * 0.9f), new Vector3(0, 0, (k + 1) * 0.9f), 0.55f - k * 0.07f, 0.48f - k * 0.07f, 8, k % 2 == 0 ? o : w, false);
        MeshRenderer r = Spawn("Windsock", s, FlEnv.LitTwoSided);
        _sock = r.transform;
        _sock.position = p + Vector3.up * 6.6f;
    }

    // ------------------------------------------------------------------ isiklar
    private void Lights(FlWorld world)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat edge = new FlMat(255, 236, 190, 0.3f, 0f, 0f, FlMat.Emissive);
        FlMat green = new FlMat(60, 255, 120, 0.3f, 0f, 0f, FlMat.Emissive);
        FlMat red = new FlMat(255, 50, 40, 0.3f, 0f, 0f, FlMat.Emissive);
        FlMat blue = new FlMat(60, 120, 255, 0.3f, 0f, 0f, FlMat.Emissive);
        FlMat pole = new FlMat(90, 90, 90, 0.6f);
        float y = Elev;
        for (float z = -RwyHalfLen; z <= RwyHalfLen + 0.1f; z += 60f)
        {
            b.Box(new Vector3(-RwyHalfWidth - 1.5f, y, z), new Vector3(0.6f, 0.5f, 0.6f), edge);
            b.Box(new Vector3(RwyHalfWidth + 1.5f, y, z), new Vector3(0.6f, 0.5f, 0.6f), edge);
        }
        for (float x = -RwyHalfWidth; x <= RwyHalfWidth + 0.1f; x += 3f)
        {
            b.Box(new Vector3(x, y, -RwyHalfLen - 1f), new Vector3(0.6f, 0.4f, 0.6f), green);
            b.Box(new Vector3(x, y, RwyHalfLen + 1f), new Vector3(0.6f, 0.4f, 0.6f), green);
            b.Box(new Vector3(x, y, -RwyHalfLen - 60f), new Vector3(0.6f, 0.4f, 0.6f), red);
            b.Box(new Vector3(x, y, RwyHalfLen + 60f), new Vector3(0.6f, 0.4f, 0.6f), red);
        }
        for (float z = -RwyHalfLen; z <= RwyHalfLen + 0.1f; z += 60f)
        {
            b.Box(new Vector3(TaxiX - 13f, y, z), new Vector3(0.4f, 0.4f, 0.4f), blue);
            b.Box(new Vector3(TaxiX + 13f, y, z), new Vector3(0.4f, 0.4f, 0.4f), blue);
        }
        // yaklasma isiklari (her iki pist icin 900 m)
        for (int r = 0; r < 2; r++)
        {
            Vector3 th = Threshold(r), dir = RunwayDir(r);
            for (float d = 60f; d <= 900f; d += 30f)
            {
                Vector3 p = th - dir * d;
                float gy = world != null ? Mathf.Max(0.2f, world.TerrainHeight(p.x, p.z)) : y;
                float ly = Mathf.Max(gy + 0.8f, y);
                b.Cylinder(new Vector3(p.x, gy - 0.5f, p.z), new Vector3(p.x, ly, p.z), 0.15f, 0.15f, 4, pole, false);
                int n = Mathf.Abs(d - 300f) < 1f ? 13 : 5;
                float span = n == 13 ? 30f : 4.8f;
                for (int k = 0; k < n; k++)
                {
                    float x = -span * 0.5f + span * k / (n - 1);
                    b.Box(new Vector3(x, ly, p.z), new Vector3(0.5f, 0.5f, 0.5f), d < 300f && Mathf.Abs(x) > 2f ? red : edge);
                }
                if (n == 13) b.Box(new Vector3(0f, ly - 0.2f, p.z), new Vector3(30f, 0.2f, 0.25f), pole);
            }
        }
        Spawn("RunwayLights", b, FlEnv.Lit, 1, false);
    }

    private void Papi(int rwy)
    {
        Vector3 aim = AimPoint(rwy);
        Vector3 dir = RunwayDir(rwy);
        // PAPI pistin solunda (yaklasan pilota gore)
        Vector3 left = rwy == 0 ? Vector3.left : Vector3.right;
        float[] angles = { 3.5f, 3.17f, 2.83f, 2.5f };            // piste en yakin -> en uzak
        FlMeshBuilder body = new FlMeshBuilder();
        for (int k = 0; k < 4; k++)
        {
            Vector3 p = aim + left * (RwyHalfWidth + 15f + k * 9f);
            body.Box(p, new Vector3(1.6f, 1.1f, 1.2f), new FlMat(40, 40, 44, 0.6f), rwy == 0 ? 0f : 180f);
            FlMeshBuilder lens = new FlMeshBuilder();
            lens.Box(Vector3.zero, new Vector3(1.4f, 0.8f, 0.3f), new FlMat(255, 255, 255, 0.2f, 0f, 0f, FlMat.Emissive));
            MeshRenderer r = Spawn("PAPI" + RunwayName(rwy) + "_" + k, lens, FlEnv.Lit, 1, false);
            r.transform.position = p - dir * 0.7f + Vector3.up * 0.15f;
            r.transform.localScale = Vector3.one * 1.0f;
            _papi.Add(r); _papiAngle.Add(angles[k]); _papiRunway.Add(rwy);
        }
        Spawn("PAPIBody" + RunwayName(rwy), body, FlEnv.Lit);
    }

    /// <summary>Goz konumuna gore PAPI kirmizi/beyaz; ayrica uzaktan gorunsun diye buyutulur.</summary>
    public void UpdateLights(Vector3 eye, Vector3 viewer)
    {
        for (int i = 0; i < _papi.Count; i++)
        {
            MeshRenderer r = _papi[i];
            if (r == null) continue;
            Vector3 p = r.transform.position;
            Vector3 dir = RunwayDir(_papiRunway[i]);
            float along = Vector3.Dot(p - eye, dir);
            float ang = along > 1f ? Mathf.Atan2(eye.y - p.y, along) * Mathf.Rad2Deg : -1f;
            bool white = ang >= _papiAngle[i];
            _mpb.SetColor("_Tint", white ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 0.08f, 0.06f, 1f));
            _mpb.SetFloat("_Emission", 3.2f);
            r.SetPropertyBlock(_mpb);
            float dist = Vector3.Distance(viewer, p);
            r.transform.localScale = Vector3.one * Mathf.Clamp(dist / 450f, 1f, 9f);
        }
    }

    /// <summary>Ruzgar tulumunu ruzgara cevirir (ruzgarin geldigi yonun tersi).</summary>
    public void SetWind(Vector3 wind)
    {
        if (_sock == null) return;
        Vector3 w = new Vector3(wind.x, 0f, wind.z);
        float sp = w.magnitude;
        if (sp < 0.2f) w = Vector3.forward * 0.2f;
        float droop = Mathf.Lerp(55f, 0f, Mathf.Clamp01(sp / 8f));
        _sock.rotation = Quaternion.LookRotation(w.normalized) * Quaternion.Euler(droop, 0f, 0f);
    }
}
