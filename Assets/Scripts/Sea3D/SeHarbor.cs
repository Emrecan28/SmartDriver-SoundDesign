using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "PORT ALDERA" limani (adanin bati kiyisi): mendirekler (tas dalgakiran), deniz fenerleri, beton rihtim,
/// marina iskeleleri + parmak iskeleler (bagli tekneler), konteyner terminali (vinçler, konteyner yiginlari,
/// yanasik konteyner gemisi), feribot rihtimi, liman binalari ve giris kanali samandiralari (IALA-A: girerken
/// kirmizi iskelede). Tekne carpismalari icin 2D engel listesi ve yanasma yerleri (slip) tutar.
/// </summary>
public sealed class SeHarbor : MonoBehaviour
{
    // ------------------------------------------------------------------ yerlesim (dunya metre)
    public const float QuayX = -2950f;               // rihtim yuzu (dogusu kara)
    public const float QuayTop = 2.5f;
    public const float BasinX0 = -3850f;              // bati mendirek
    public const float NorthZ = -150f, SouthZ = -1900f;
    public static readonly Vector3 Entrance = new Vector3(-3850f, 0f, -1300f);
    public static readonly Vector3 ChannelDir = new Vector3(-0.943f, 0f, 0.330f);   // limandan disari
    public static readonly float[] PontoonZ = { -300f, -350f, -400f, -450f, -500f, -550f };   // ~23 m'lik seyir koridorlari
    public const float PontoonLen = 150f, FingerStep = 16f, FingerLen = 9f;

    public struct Obstacle { public Vector2 A, B; public float R; public string Name; }
    public struct Slip { public Vector3 Center; public float Yaw; public float Width, Length; public bool Free; }

    public readonly List<Obstacle> Obstacles = new List<Obstacle>();
    public readonly List<Slip> Slips = new List<Slip>();
    private readonly List<Vector3> _palms = new List<Vector3>();
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private readonly List<Transform> _buoys = new List<Transform>();
    private readonly List<MeshRenderer> _cranes = new List<MeshRenderer>();
    private readonly List<SeBob> _bobs = new List<SeBob>();

    /// <summary>
    /// Marinada hizli giden teknenin dalgasi (wake): yakindaki bagli tekneleri sallar (hiz ve tekne boyuyla artar).
    /// Cok sallanan tekne iskeleye / yanindakine vurur; bu dalgada yeni vuran tekne sayisini dondurur (ceza icin).
    /// </summary>
    public int Wake(Vector3 src, float strength, float dt)
    {
        if (strength <= 0.01f) return 0;
        int hits = 0;
        float reach = 16f + 34f * strength;
        for (int i = 0; i < _bobs.Count; i++)
        {
            SeBob b = _bobs[i];
            if (b == null) continue;
            Vector3 d = b.Base - src;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist > reach) continue;
            float fall = 1f - dist / reach;
            b.Rock = Mathf.Min(1.5f, b.Rock + strength * fall * fall * dt * 1.6f);
            if (b.Rock > 0.9f && !b.Struck && b.Length < 30f) { b.Struck = true; hits++; }
        }
        return hits;
    }

    /// <summary>Yukleme gorevinde: gorev vinci calisirken kameranin onunu kapatan sabit rihtim vinclerini gizler.</summary>
    public void HideCranesNear(float z, float range)
    {
        for (int i = 0; i < _cranes.Count; i++)
            if (_cranes[i] != null) _cranes[i].enabled = Mathf.Abs(_cranes[i].transform.position.z - z) > range;
    }
    private FlWorld _world;

    public IEnumerable<Vector3> PalmSpots() => _palms;

    // ------------------------------------------------------------------ arazi sekli
    private static float BoxDist(float x, float z, float x0, float x1, float z0, float z1)
    {
        float dx = Mathf.Max(0f, Mathf.Max(x0 - x, x - x1));
        float dz = Mathf.Max(0f, Mathf.Max(z0 - z, z - z1));
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>Arazi yuksekligine liman sekli verir (FlWorld.RawHeight cagirir).</summary>
    public static float ShapeTerrain(float x, float z, float h)
    {
        // giris kanali ve acik su
        float dc = BoxDist(x, z, -5600f, BasinX0, -1900f, -500f);
        float kc = 1f - Mathf.SmoothStep(0f, 1f, dc / 260f);
        h = Mathf.Lerp(h, Mathf.Min(h, -13f), kc);
        // liman havuzu: rihtim duvarina kadar derin
        float db = BoxDist(x, z, BasinX0 - 40f, QuayX + 4f, SouthZ - 60f, NorthZ + 40f);
        float kb = 1f - Mathf.SmoothStep(0f, 1f, db / 160f);
        h = Mathf.Lerp(h, -10f, kb);
        // rihtim platformu (kara). Havuz tarafinda dik duvar: egim yalnizca 12 m (eskiden 140 m idi ve rihtim onunde
        // sudan cikan bir kumsal olusuyordu; tekneler de onun ustune cikabiliyordu). Diger yonlerde yumusak gecis.
        float dxw = Mathf.Max(0f, QuayX + 4f - x) * (140f / 12f);
        float dxe = Mathf.Max(0f, x - (QuayX + 700f));
        float dzq = Mathf.Max(0f, Mathf.Max(SouthZ - 80f - z, z - (NorthZ + 60f)));
        float dq = Mathf.Sqrt(dxw * dxw + dxe * dxe + dzq * dzq);
        float kq = 1f - Mathf.SmoothStep(0f, 1f, dq / 140f);
        h = Mathf.Lerp(h, QuayTop - 0.3f, kq);
        return h;
    }

    public static bool Near(float x, float z, float margin)
    {
        return BoxDist(x, z, BasinX0 - 120f, QuayX + 720f, SouthZ - 140f, NorthZ + 120f) < margin;
    }

    // ------------------------------------------------------------------ kurulum
    public static SeHarbor Build(Transform parent, FlWorld world, bool boats)
    {
        GameObject go = new GameObject("Harbor");
        go.transform.SetParent(parent, false);
        SeHarbor h = go.AddComponent<SeHarbor>();
        h._world = world;
        h.Create(boats);
        return h;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
    }

    private MeshRenderer Spawn(string name, FlMeshBuilder b, Material m, bool cast = true)
    {
        Mesh mesh = b.ToMesh(name);
        _meshes.Add(mesh);
        return FlEnv.Spawn(name, transform, mesh, m, 0, cast);
    }

    private void AddObstacle(Vector3 a, Vector3 b, float r, string name)
    {
        Obstacles.Add(new Obstacle { A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z), R = r, Name = name });
    }

    private static readonly FlMat Concrete = new FlMat(176, 174, 166, 0.85f, 0f, 0f, FlMat.Ground);
    private static readonly FlMat Rock = new FlMat(126, 120, 110, 0.95f, 0f, 0f, FlMat.Ground);
    private static readonly FlMat RockDark = new FlMat(90, 86, 80, 0.95f, 0f, 0f, FlMat.Ground);
    private static readonly FlMat Fender = new FlMat(26, 26, 28, 0.85f);
    private static readonly FlMat Yellow = new FlMat(240, 190, 40, 0.6f);

    private static FlMat Planks(int r, int g, int b, int pat, float pp)
    {
        int code = pat * 32 + Mathf.Clamp(Mathf.RoundToInt(pp * 100f), 1, 31);
        return new FlMat(new Color32((byte)r, (byte)g, (byte)b, (byte)code), 0.75f, 0f, 0f, 128);
    }

    private void Create(bool boats)
    {
        FlMeshBuilder land = new FlMeshBuilder();
        FlMeshBuilder rocks = new FlMeshBuilder();
        FlMeshBuilder wood = new FlMeshBuilder();
        FlMeshBuilder marks = new FlMeshBuilder();

        // --- rihtim: beton platform + duvar + babalar + kenar cizgisi
        float zq0 = SouthZ - 60f, zq1 = NorthZ + 40f;
        land.Box(new Vector3(QuayX + 300f, -1f, (zq0 + zq1) * 0.5f), new Vector3(600f, QuayTop + 1f, zq1 - zq0), Concrete);
        // duvar platformun yuzuyle ayni duzlemde olursa iki yuzey birbirine girip titrer (z-fighting): duvar 8 cm onde ve uclarda tasar
        land.Box(new Vector3(QuayX + 0.92f, -10f, (zq0 + zq1) * 0.5f), new Vector3(2f, 10f + QuayTop - 0.05f, zq1 - zq0 + 0.16f), new FlMat(150, 148, 140, 0.9f, 0f, 0f, FlMat.Ground));
        for (float z = zq0 + 10f; z < zq1 - 5f; z += 25f)
        {
            land.Cylinder(new Vector3(QuayX + 2.2f, QuayTop, z), new Vector3(QuayX + 2.2f, QuayTop + 0.7f, z), 0.3f, 0.36f, 8, new FlMat(40, 44, 50, 0.5f, 0.4f), true);
            land.Box(new Vector3(QuayX - 0.4f, -0.8f, z + 12f), new Vector3(0.8f, 2.4f, 2.4f), Fender);
        }
        marks.Flat(new Vector3(QuayX + 4f, QuayTop + 0.02f, (zq0 + zq1) * 0.5f), 0.3f, zq1 - zq0, 0f, Yellow);
        AddObstacle(new Vector3(QuayX - 1f, 0, zq0), new Vector3(QuayX - 1f, 0, zq1), 1.5f, "QUAY");

        // --- mendirekler (tas dalgakiran)
        Mole(rocks, new Vector3(QuayX, 0f, NorthZ), new Vector3(BasinX0, 0f, NorthZ));
        Mole(rocks, new Vector3(BasinX0, 0f, NorthZ), new Vector3(BasinX0, 0f, -1100f));
        Mole(rocks, new Vector3(QuayX, 0f, SouthZ), new Vector3(BasinX0, 0f, SouthZ));
        Mole(rocks, new Vector3(BasinX0, 0f, SouthZ), new Vector3(BasinX0, 0f, -1500f));
        Lighthouse(land, new Vector3(BasinX0, 3f, -1100f), new Color32(220, 40, 30, 255));
        Lighthouse(land, new Vector3(BasinX0, 3f, -1500f), new Color32(30, 170, 70, 255));

        // --- marina: yuzen iskeleler + parmak iskeleler + yanasma yerleri
        FlMat deck = Planks(156, 124, 92, 3, 0.16f);
        FlMat finger = Planks(150, 118, 86, 1, 0.16f);
        foreach (float pz in PontoonZ)
        {
            float x0 = QuayX, x1 = QuayX - PontoonLen;
            wood.Box(new Vector3((x0 + x1) * 0.5f, 0.1f, pz), new Vector3(PontoonLen, 0.5f, 3f), new FlMat(70, 72, 76, 0.8f), 0f, deck);
            AddObstacle(new Vector3(x0, 0, pz), new Vector3(x1, 0, pz), 1.7f, "PONTOON");
            for (int k = 0; k < 9; k++)
            {
                float fx = QuayX - 14f - k * FingerStep;
                for (int s = -1; s <= 1; s += 2)
                {
                    float fz = pz + s * (1.5f + FingerLen * 0.5f);
                    wood.Box(new Vector3(fx, 0.1f, fz), new Vector3(1.2f, 0.45f, FingerLen), new FlMat(70, 72, 76, 0.8f), 0f, finger);
                    wood.Cylinder(new Vector3(fx, -3f, pz + s * (1.5f + FingerLen)), new Vector3(fx, 1.6f, pz + s * (1.5f + FingerLen)), 0.18f, 0.18f, 6, new FlMat(110, 96, 80, 0.8f), true);
                    AddObstacle(new Vector3(fx, 0, pz + s * 1.5f), new Vector3(fx, 0, pz + s * (1.5f + FingerLen)), 0.8f, "FINGER");
                    if (k < 8)
                    {
                        Vector3 c = new Vector3(fx - FingerStep * 0.5f, 0f, pz + s * (1.5f + 6f));
                        Slips.Add(new Slip { Center = c, Yaw = s > 0 ? 180f : 0f, Width = FingerStep - 1.4f, Length = 12f, Free = true });
                    }
                }
            }
            // T-basi ve lambalar
            wood.Box(new Vector3(x1 - 2f, 0.1f, pz), new Vector3(4f, 0.5f, 14f), new FlMat(70, 72, 76, 0.8f), 0f, deck);
            AddObstacle(new Vector3(x1 - 2f, 0, pz - 7f), new Vector3(x1 - 2f, 0, pz + 7f), 2.2f, "PONTOON");
            for (float lx = x0 - 20f; lx > x1; lx -= 32f)
                wood.Cylinder(new Vector3(lx, 0.6f, pz + 1.2f), new Vector3(lx, 1.5f, pz + 1.2f), 0.06f, 0.06f, 5, new FlMat(230, 230, 228, 0.4f), true);
        }

        // --- konteyner terminali
        FlMeshBuilder cont = new FlMeshBuilder();
        Color32[] cols = { new Color32(190, 54, 44, 255), new Color32(40, 96, 170, 255), new Color32(230, 166, 40, 255), new Color32(60, 140, 90, 255), new Color32(226, 226, 222, 255), new Color32(120, 70, 150, 255), new Color32(30, 120, 140, 255), new Color32(170, 90, 40, 255) };
        for (float cz = -1720f; cz < -1080f; cz += 15f)
            for (float cx = QuayX + 60f; cx < QuayX + 250f; cx += 3.2f)
            {
                if (Random.value < 0.18f) continue;
                int stack = Random.Range(1, 5);
                for (int k = 0; k < stack; k++)
                {
                    // oluklu celik konteyner (golgelendirici deseni 0: oluklar, kapak cubuklari, kat raylari, catida pas);
                    // ayni renk bile birebir ayni degil (eski / yeni boya)
                    Color32 cc = cols[Random.Range(0, cols.Length)];
                    float fade = Random.Range(0.8f, 1.04f);
                    Color32 c2 = new Color32((byte)Mathf.Min(255f, cc.r * fade), (byte)Mathf.Min(255f, cc.g * fade), (byte)Mathf.Min(255f, cc.b * fade), 1);
                    FlMat m = new FlMat(c2, 0.55f, 0.15f, 0.08f, 128);
                    FlMat roof = new FlMat(FlMat.Mix(c2, new Color32(120, 96, 80, 1), 0.3f), 0.75f, 0.1f, 0f, 128);
                    roof.Col.a = 1;
                    cont.Box(new Vector3(cx, QuayTop + k * 2.6f, cz), new Vector3(2.45f, 2.55f, 12.1f), m, 0f, roof);
                }
            }
        for (int g = 0; g < 3; g++) Crane(land, new Vector3(QuayX + 18f, QuayTop, -1520f + g * 120f));

        // --- binalar
        // liman binalari: ayrintili modeller (liman idaresi, depolar, rihtim kenari apartman ve evler); yoksa eski kutular
        if (!PlaceModel("port_office", new Vector3(QuayX + 120f, QuayTop - 0.05f, -900f), 90f))
            Building(land, new Vector3(QuayX + 120f, QuayTop, -900f), new Vector3(30f, 12f, 18f), new Color32(236, 236, 230, 255), new Color32(40, 110, 170, 255));
        if (!PlaceModel("apt_0", new Vector3(QuayX + 120f, QuayTop - 0.05f, -1000f), 90f))
            Building(land, new Vector3(QuayX + 120f, QuayTop, -1000f), new Vector3(36f, 8f, 24f), new Color32(220, 210, 190, 255), new Color32(170, 70, 50, 255));
        if (!PlaceModel("warehouse_a", new Vector3(QuayX + 340f, QuayTop - 0.05f, -1400f), 0f))
            Building(land, new Vector3(QuayX + 340f, QuayTop, -1400f), new Vector3(70f, 16f, 40f), new Color32(200, 206, 212, 255), new Color32(120, 130, 140, 255));
        if (!PlaceModel("warehouse_b", new Vector3(QuayX + 340f, QuayTop - 0.05f, -1250f), 0f))
            Building(land, new Vector3(QuayX + 340f, QuayTop, -1250f), new Vector3(70f, 16f, 40f), new Color32(196, 92, 60, 255), new Color32(120, 130, 140, 255));
        if (!PlaceModel("house_3", new Vector3(QuayX + 90f, QuayTop - 0.05f, -560f), 90f))
            Building(land, new Vector3(QuayX + 90f, QuayTop, -560f), new Vector3(26f, 9f, 40f), new Color32(250, 246, 236, 255), new Color32(220, 120, 70, 255));
        else
        {
            PlaceModel("house_1", new Vector3(QuayX + 90f, QuayTop - 0.05f, -590f), 90f);
            PlaceModel("house_4", new Vector3(QuayX + 90f, QuayTop - 0.05f, -530f), 90f);
        }
        if (!PlaceModel("apt_2", new Vector3(QuayX + 140f, QuayTop - 0.05f, -400f), 90f))
            Building(land, new Vector3(QuayX + 140f, QuayTop, -400f), new Vector3(20f, 14f, 20f), new Color32(244, 226, 196, 255), new Color32(196, 92, 60, 255));
        for (float z = -780f; z < -260f; z += 34f) { _palms.Add(new Vector3(QuayX + 30f, QuayTop, z)); _palms.Add(new Vector3(QuayX + 52f, QuayTop, z + 17f)); }
        Promenade(marks, boats);

        // --- giris kanali samandiralari
        FlMeshBuilder buoyRed = BuoyProto(new Color32(210, 40, 34, 255));
        FlMeshBuilder buoyGreen = BuoyProto(new Color32(30, 150, 70, 255));
        Vector3 p = new Vector3(ChannelDir.z, 0f, -ChannelDir.x);      // girerken iskele tarafi (kirmizi)
        for (int k = 0; k < 5; k++)
        {
            Vector3 c = Entrance + ChannelDir * (160f + k * 240f);
            AddBuoy(buoyRed, c + p * 70f);
            AddBuoy(buoyGreen, c - p * 70f);
        }

        Spawn("HarborLand", land, FlEnv.Pavement);
        Spawn("HarborRocks", rocks, FlEnv.Lit);
        Spawn("Marina", wood, FlEnv.Lit);
        Spawn("Containers", cont, FlEnv.Lit);
        MeshRenderer mk = Spawn("HarborMarks", marks, FlEnv.Overlay, false);
        mk.sortingOrder = 1;

        if (boats) MooredBoats();
    }

    private void Mole(FlMeshBuilder b, Vector3 a, Vector3 c)
    {
        Vector3 d = c - a;
        float len = d.magnitude;
        Vector3 dir = d / len;
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        Vector3 mid = (a + c) * 0.5f;
        // kesik piramit govde + ust yol + kenarda iri kaya bloklari
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 r = q * Vector3.right, f = q * Vector3.forward;
        float wb = 26f, wt = 9f, top = 3f, bot = -11f;
        Vector3 hl = f * (len * 0.5f + 8f);
        Vector3 lb = mid - r * wb * 0.5f + Vector3.up * bot, rb = mid + r * wb * 0.5f + Vector3.up * bot;
        Vector3 lt = mid - r * wt * 0.5f + Vector3.up * top, rt = mid + r * wt * 0.5f + Vector3.up * top;
        b.QuadFacing(lb - hl, lt - hl, lt + hl, lb + hl, -r + Vector3.up * 0.5f, Rock);
        b.QuadFacing(rt - hl, rb - hl, rb + hl, rt + hl, r + Vector3.up * 0.5f, Rock);
        b.QuadFacing(lt - hl, rt - hl, rt + hl, lt + hl, Vector3.up, Concrete);
        b.QuadFacing(lb - hl, rb - hl, rt - hl, lt - hl, -f, Rock);
        b.QuadFacing(rb + hl, lb + hl, lt + hl, rt + hl, f, Rock);
        int n = Mathf.RoundToInt(len / 4.5f);
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 pos = a + d * t + r * s * Random.Range(7f, 10.5f) + f * Random.Range(-2f, 2f);
                float sz = Random.Range(2.2f, 3.6f);
                b.Box(pos + Vector3.up * Random.Range(-1.5f, 0.2f), new Vector3(sz, sz * 0.8f, sz * 1.1f), Random.value < 0.5f ? Rock : RockDark, Random.Range(0f, 90f));
            }
        }
        AddObstacle(a, c, 12f, "BREAKWATER");
    }

    private void Lighthouse(FlMeshBuilder b, Vector3 p, Color32 band)
    {
        // ayrintili fener: tas kaide, seritli konik govde, pencereler, balkon korkulugu, isikli fener odasi
        if (FlScenery.Place(transform, band.r > band.g ? "lighthouse_r" : "lighthouse_g", p + Vector3.down * 3f, 0f) != null) return;
        FlMat white = new FlMat(240, 240, 236, 0.5f);
        FlMat bandM = new FlMat(band, 0.5f);
        b.Cylinder(p, p + Vector3.up * 4f, 3.2f, 2.9f, 14, white, false);
        b.Cylinder(p + Vector3.up * 4f, p + Vector3.up * 8f, 2.9f, 2.6f, 14, bandM, false);
        b.Cylinder(p + Vector3.up * 8f, p + Vector3.up * 12f, 2.6f, 2.3f, 14, white, false);
        b.Cylinder(p + Vector3.up * 12f, p + Vector3.up * 16f, 2.3f, 2.0f, 14, bandM, false);
        b.Cylinder(p + Vector3.up * 16f, p + Vector3.up * 17f, 2.8f, 2.8f, 14, new FlMat(60, 64, 70, 0.5f), true);
        b.Cylinder(p + Vector3.up * 17f, p + Vector3.up * 19f, 1.4f, 1.4f, 10, new FlMat(band.r, band.g, band.b, 0.2f, 0f, 0f, FlMat.Emissive), false);
        b.Cylinder(p + Vector3.up * 19f, p + Vector3.up * 20.5f, 1.8f, 0.3f, 10, bandM, true);
    }

    private void Crane(FlMeshBuilder b, Vector3 baseP)
    {
        // ayrintili rihtim vinci: portal bacaklar, kafes bom, A-kule ve gergiler, kabin, spreader
        MeshRenderer cr = FlScenery.Place(transform, "sts_crane", baseP, 0f);
        if (cr != null) { _cranes.Add(cr); return; }
        FlMat steel = new FlMat(70, 120, 180, 0.5f, 0.3f);
        FlMat dark = new FlMat(50, 54, 60, 0.6f, 0.3f);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Box(baseP + new Vector3(-14f, 0f, s * 9f), new Vector3(1.6f, 36f, 1.6f), steel);
            b.Box(baseP + new Vector3(14f, 0f, s * 9f), new Vector3(1.6f, 36f, 1.6f), steel);
            b.Box(baseP + new Vector3(0f, 34f, s * 9f), new Vector3(30f, 2f, 1.6f), steel);
            b.Box(baseP + new Vector3(0f, 12f, s * 9f), new Vector3(30f, 1.2f, 1.2f), steel);
        }
        b.Box(baseP + new Vector3(-12f, 36f, 0f), new Vector3(70f, 2.2f, 4f), steel);       // bom (denize uzanir)
        b.Box(baseP + new Vector3(14f, 36f, 0f), new Vector3(8f, 6f, 10f), dark);
        b.Box(baseP + new Vector3(-30f, 31f, 0f), new Vector3(4f, 3f, 3f), dark);
        b.Box(baseP + new Vector3(-30f, 20f, 0f), new Vector3(2.6f, 2.6f, 12f), new FlMat(230, 166, 40, 0.6f));
    }

    private bool PlaceModel(string name, Vector3 p, float yaw) => FlScenery.Place(transform, name, p, yaw) != null;

    private void Building(FlMeshBuilder b, Vector3 p, Vector3 size, Color32 wall, Color32 roof)
    {
        b.Box(p, size, new FlMat(wall, 0.8f), 0f, new FlMat(roof, 0.7f));
        for (float y = 2.6f; y < size.y - 1.5f; y += 3.4f)
            b.Box(p + Vector3.up * y, new Vector3(size.x + 0.1f, 1.3f, size.z + 0.1f), new FlMat(50, 70, 90, 0.15f, 0.1f, 0.7f), 0f, new FlMat(roof, 0.7f));
    }

    private static FlMeshBuilder BuoyProto(Color32 col)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat m = new FlMat(col, 0.5f);
        b.Cylinder(new Vector3(0, -1.2f, 0), new Vector3(0, 0.4f, 0), 1.3f, 1.3f, 12, m, true);
        b.Cylinder(new Vector3(0, 0.4f, 0), new Vector3(0, 3.2f, 0), 0.9f, 0.55f, 10, m, true);
        b.Cylinder(new Vector3(0, 3.2f, 0), new Vector3(0, 3.6f, 0), 0.6f, 0.6f, 8, new FlMat(40, 40, 44, 0.6f), true);
        b.Sphere(new Vector3(0, 3.9f, 0), new Vector3(0.28f, 0.28f, 0.28f), 6, 4, new FlMat(col.r, col.g, col.b, 0.2f, 0f, 0f, FlMat.Emissive));
        return b;
    }

    private void AddBuoy(FlMeshBuilder proto, Vector3 p)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        b.Append(proto, Vector3.zero, Quaternion.identity);
        MeshRenderer r = Spawn("Buoy", b, FlEnv.Lit);
        r.transform.position = p;
        _buoys.Add(r.transform);
        AddObstacle(p, p, 1.5f, "BUOY");
    }

    // ------------------------------------------------------------------ bagli tekneler
    private static bool ModelSize(string id, out float len, out float beam, out float bow)
    {
        FlModel m = FlModel.Load("Sea/Models/" + id, false);
        len = beam = bow = 0f;
        if (m == null || m.Mesh == null) return false;
        len = m.Mesh.bounds.size.z;
        beam = m.Mesh.bounds.size.x;
        bow = m.Mesh.bounds.max.z;
        return true;
    }

    private void MooredBoats()
    {
        // parmak iskele 9 m: buraya yalnizca ~13 m'ye kadar tekneler; burun iskeleye 0.7 m mesafede durur (tahtaya binmez)
        string[] small = { "n_rib", "n_dory", "s_coral", "s_lemon", "s_rookie", "s_grape" };
        for (int i = 0; i < Slips.Count; i++)
        {
            if (Random.value > 0.7f) continue;
            Slip sl = Slips[i];
            string id = small[Random.Range(0, small.Length)];
            if (!ModelSize(id, out float l0, out float b0, out float bow) || l0 > 13.5f || b0 > sl.Width - 2.4f) continue;
            Vector3 f = Quaternion.Euler(0f, sl.Yaw, 0f) * Vector3.forward;      // burun iskeleye bakar
            // yer merkezi iskele ekseninden 7.5 m; burun ucu iskele kenarindan (1.5) 0.7 m geride durur
            Vector3 pos = sl.Center + f * (7.5f - 2.2f - bow);
            float len = PlaceBoat(id, pos, sl.Yaw + Random.Range(-2f, 2f), out float beam);
            if (len <= 0f) continue;
            sl.Free = false;
            Slips[i] = sl;
            AddObstacle(pos - f * len * 0.4f, pos + f * len * 0.4f, beam * 0.5f, "BOAT");
        }
        // yelkenli yatlar iskelelerin T-basina yan yanasir (parmak iskelelere sigmaz)
        if (ModelSize("n_sailyacht", out float sl0, out float sb0, out float _))
            for (int k = 0; k < PontoonZ.Length; k += 2)
            {
                Vector3 pos = new Vector3(QuayX - PontoonLen - 4f - 0.8f - sb0 * 0.5f, 0f, PontoonZ[k]);
                float len = PlaceBoat("n_sailyacht", pos, Random.value < 0.5f ? 0f : 180f, out float beam);
                if (len > 0f) AddObstacle(pos - Vector3.forward * len * 0.42f, pos + Vector3.forward * len * 0.42f, beam * 0.5f, "BOAT");
            }
        // buyuk gemiler rihtimda
        PlaceShip("n_container", new Vector3(QuayX - 8f, 0f, -1400f), 0f);
        PlaceShip("n_carferry", new Vector3(QuayX - 8.5f, 0f, -985f), 180f);
        PlaceShip("n_tug", new Vector3(QuayX - 25f, 0f, -1475f), 10f);
        PlaceShip("n_superyacht", new Vector3(-3420f, 0f, NorthZ - 22f), 270f);
        PlaceShip("n_trawler", new Vector3(QuayX - 6f, 0f, -880f), 0f);
    }

    private void PlaceShip(string id, Vector3 pos, float yaw)
    {
        float len = PlaceBoat(id, pos, yaw, out float beam);
        if (len <= 0f) return;
        Vector3 f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        AddObstacle(pos - f * len * 0.42f, pos + f * len * 0.42f, beam * 0.5f, "SHIP");
    }

    private float PlaceBoat(string id, Vector3 pos, float yaw, out float beam)
    {
        beam = 0f;
        FlModel m = FlModel.Load("Sea/Models/" + id, false);
        if (m == null) return 0f;
        Bounds bb = m.Mesh.bounds;
        float len = bb.size.z;
        beam = bb.size.x;
        float draft = Mathf.Clamp(len * 0.03f, 0.25f, 1.6f);
        MeshRenderer r = FlEnv.Spawn(id, transform, m.Mesh, FlEnv.LitTwoSided, 0, true);
        r.transform.SetPositionAndRotation(new Vector3(pos.x, -draft, pos.z), Quaternion.Euler(0f, yaw, 0f));
        SeBob bob = r.gameObject.AddComponent<SeBob>();
        bob.Init(len);
        _bobs.Add(bob);
        return len;
    }

    // ------------------------------------------------------------------ sorgular
    /// <summary>2D carpisma: nokta + yaricap engellere degiyorsa itme yonu ve derinligi.</summary>
    public bool Collide(Vector2 p, float radius, out Vector2 normal, out float depth, out string what)
    {
        normal = Vector2.zero; depth = 0f; what = "";
        for (int i = 0; i < Obstacles.Count; i++)
        {
            Obstacle o = Obstacles[i];
            Vector2 ab = o.B - o.A;
            float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector2.Dot(p - o.A, ab) / ab.sqrMagnitude) : 0f;
            Vector2 c = o.A + ab * t;
            Vector2 d = p - c;
            float dist = d.magnitude;
            float pen = o.R + radius - dist;
            if (pen > depth)
            {
                depth = pen;
                normal = dist > 1e-4f ? d / dist : Vector2.right;
                what = o.Name;
            }
        }
        return depth > 0f;
    }

    /// <summary>Liman havuzunun ici (rihtim duvari ve iskeleler engel listesiyle korunur).</summary>
    public bool InBasinOrQuay(Vector3 p) => p.x > BasinX0 - 5f && p.x < QuayX + 5f && p.z > SouthZ - 5f && p.z < NorthZ + 5f;

    /// <summary>Marina (iskeleler arasi): iz birakmama bolgesi.</summary>
    public static bool InMarina(Vector3 p) => p.x > QuayX - PontoonLen - 45f && p.x < QuayX && p.z > PontoonZ[PontoonZ.Length - 1] - 45f && p.z < PontoonZ[0] + 45f;

    /// <summary>Gorev icin limanda bagli bir gemiyi kaldirir (gorsel + carpisma). Bulursa konumunu dondurur.</summary>
    public bool RemoveShip(string id, out Vector3 pos)
    {
        pos = Vector3.zero;
        Transform t = transform.Find(id);
        if (t == null) return false;
        pos = t.position;
        t.gameObject.SetActive(false);
        Vector2 p2 = new Vector2(pos.x, pos.z);
        for (int i = Obstacles.Count - 1; i >= 0; i--)
        {
            Obstacle o = Obstacles[i];
            if (o.Name != "SHIP") continue;
            if (((o.A + o.B) * 0.5f - p2).sqrMagnitude < 25f) Obstacles.RemoveAt(i);
        }
        return true;
    }

    /// <summary>Gorev engeli (iskele, ada rihtimi): A-B arasi kapsul.</summary>
    public void AddBlock(Vector3 a, Vector3 b, float r, string name) => AddObstacle(a, b, r, name);

    public int NearestFreeSlip(Vector3 from)
    {
        int best = -1; float bd = float.MaxValue;
        for (int i = 0; i < Slips.Count; i++)
        {
            if (!Slips[i].Free) continue;
            float d = (Slips[i].Center - from).sqrMagnitude;
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    // ------------------------------------------------------------------ marina sahili (kordon)
    private readonly List<MissionPerson> _walkers = new List<MissionPerson>();
    private readonly List<Vector4> _walk = new List<Vector4>();          // x, z0, z1, hiz (+/-)
    private const float PromZ0 = -800f, PromZ1 = -230f;

    /// <summary>
    /// Marina onundeki kordon (insanlarin yasadigi sahil): deniz kenarinda tas doseli yaya yolu, kirmizi kosu parkuru
    /// (beyaz serit cizgileri), cim serit, denize bakan banklar, fener direkleri, cicek saksilari, cop kutulari;
    /// misirci, simitci ve dondurmaci arabalari (semsiyeli), semsiyeli kafe masalari; kosan, yuruyen ve duran insanlar.
    /// </summary>
    private void Promenade(FlMeshBuilder marks, bool people)
    {
        float y = QuayTop, len = PromZ1 - PromZ0, zc = (PromZ0 + PromZ1) * 0.5f;
        marks.Flat(new Vector3(QuayX + 7.65f, y + 0.025f, zc), 6.7f, len, 0f, new FlMat(206, 196, 178, 0.85f, 0f, 0f, FlMat.Ground));
        marks.Flat(new Vector3(QuayX + 13.5f, y + 0.03f, zc), 4f, len, 0f, new FlMat(170, 72, 58, 0.9f, 0f, 0f, FlMat.Ground));
        FlMat line = new FlMat(240, 240, 236, 0.8f, 0f, 0f, FlMat.Ground);
        foreach (float lx in new[] { 11.6f, 13.5f, 15.4f }) marks.Flat(new Vector3(QuayX + lx, y + 0.06f, zc), 0.08f, len, 0f, line);
        marks.Flat(new Vector3(QuayX + 20.2f, y + 0.025f, zc), 8.4f, len, 0f, new FlMat(88, 146, 66, 0.95f, 0f, 0f, FlMat.Ground));

        FlMeshBuilder b = new FlMeshBuilder();
        FlMat wood = new FlMat(150, 104, 62, 0.7f), iron = new FlMat(38, 46, 44, 0.5f, 0.6f), stone = new FlMat(190, 186, 176, 0.9f);
        FlMat leaf = new FlMat(70, 128, 56, 0.9f), flower = new FlMat(226, 70, 96, 0.8f), bin = new FlMat(40, 86, 60, 0.6f, 0.3f);
        FlMat lampGlass = new FlMat(246, 240, 220, 0.3f);
        int n = 0;
        for (float z = PromZ0 + 8f; z < PromZ1 - 6f; z += 16f, n++)
        {
            if (Mathf.Abs(z + 480f) < 10f || Mathf.Abs(z + 650f) < 10f || Mathf.Abs(z + 330f) < 10f) continue;   // satici arabalari
            if (n % 3 == 2) { Planter(b, new Vector3(QuayX + 9.4f, y, z), stone, leaf, flower); continue; }
            Bench(b, new Vector3(QuayX + 9.4f, y, z), wood, iron);
            if (n % 2 == 0) b.Cylinder(new Vector3(QuayX + 10.2f, y, z + 1.3f), new Vector3(QuayX + 10.2f, y + 0.85f, z + 1.3f), 0.24f, 0.26f, 10, bin, true, false);
        }
        for (float z = PromZ0 + 4f; z < PromZ1; z += 24f) Lamp(b, new Vector3(QuayX + 11.1f, y, z), iron, lampGlass);
        Cart(b, new Vector3(QuayX + 17.8f, y, -480f), new FlMat(204, 40, 36, 0.5f), new FlMat(250, 206, 40, 0.6f), 0);   // misirci
        Cart(b, new Vector3(QuayX + 17.8f, y, -650f), new FlMat(196, 46, 40, 0.5f), new FlMat(170, 112, 56, 0.7f), 1);   // simitci
        Cart(b, new Vector3(QuayX + 17.8f, y, -330f), new FlMat(150, 206, 230, 0.4f), new FlMat(246, 220, 230, 0.5f), 2); // dondurmaci
        for (int k = 0; k < 4; k++) CafeTable(b, new Vector3(QuayX + 22f + (k % 2) * 3.6f, y, -575f + (k / 2) * 4.2f), k);
        Mesh m = b.ToMesh("Promenade");
        _meshes.Add(m);
        MeshRenderer r = FlEnv.Spawn("Promenade", transform, m, FlEnv.LitTwoSided, 0, true);
        r.gameObject.isStatic = true;
        if (!people) return;

        // kosanlar (parkurda iki yonde), yuruyenler (yaya yolunda) ve saticilarin onunde / denize bakan insanlar
        float[] jx = { 12.5f, 14.5f, 12.5f, 14.5f }, jz = { -700f, -560f, -420f, -300f };
        for (int k = 0; k < jx.Length; k++) AddWalker(QuayX + jx[k], jz[k], k % 2 == 0 ? 3.1f : -2.8f, 40 + k);
        float[] wx = { 6.5f, 8f, 5.8f }, wz = { -620f, -380f, -500f };
        for (int k = 0; k < wx.Length; k++) AddWalker(QuayX + wx[k], wz[k], k % 2 == 0 ? -1.3f : 1.2f, 60 + k);
        Vector3[] st = { new Vector3(16.6f, 0f, -479f), new Vector3(16.4f, 0f, -481.2f), new Vector3(16.6f, 0f, -649f), new Vector3(16.5f, 0f, -331f), new Vector3(5.2f, 0f, -455f), new Vector3(5.3f, 0f, -456.2f) };
        float[] sy = { 90f, 80f, 95f, 90f, 270f, 260f };
        for (int k = 0; k < st.Length; k++) MissionKit.Person(transform, new Vector3(QuayX + st[k].x, y, st[k].z), sy[k], 80 + k * 7);
    }

    private void AddWalker(float x, float z, float speed, int seed)
    {
        MeshRenderer pr = MissionKit.Person(transform, new Vector3(x, QuayTop, z), speed > 0f ? 0f : 180f, seed);
        MissionPerson mp = pr.GetComponent<MissionPerson>();
        if (mp == null) return;
        _walkers.Add(mp);
        _walk.Add(new Vector4(x, PromZ0 + 6f, PromZ1 - 6f, speed));
    }

    private void Walk(float dt)
    {
        for (int i = 0; i < _walkers.Count; i++)
        {
            MissionPerson p = _walkers[i];
            if (p == null) continue;
            Vector4 w = _walk[i];
            Vector3 pos = p.transform.position;
            pos.z += w.w * dt;
            if ((w.w > 0f && pos.z > w.z) || (w.w < 0f && pos.z < w.y))
            {
                w.w = -w.w;
                _walk[i] = w;
                p.transform.rotation = Quaternion.Euler(0f, w.w > 0f ? 0f : 180f, 0f);
            }
            p.transform.position = pos;
            float jog = Mathf.Abs(w.w) > 2f ? 1f : 0f;
            p.Pose(Time.time * (jog > 0.5f ? 9.5f : 5.5f), -dt);
        }
    }

    /// <summary>Denize (-x) bakan bank: ahsap oturak ve sirtlik citalari, dokme demir ayaklar.</summary>
    private static void Bench(FlMeshBuilder b, Vector3 p, FlMat wood, FlMat iron)
    {
        for (int k = 0; k < 3; k++) b.Box(p + new Vector3(-0.2f + k * 0.15f, 0.42f, 0f), new Vector3(0.12f, 0.04f, 1.8f), wood);
        b.Box(p + new Vector3(0.22f, 0.56f, 0f), new Vector3(0.04f, 0.1f, 1.8f), wood);
        b.Box(p + new Vector3(0.24f, 0.72f, 0f), new Vector3(0.04f, 0.1f, 1.8f), wood);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Box(p + new Vector3(0f, 0f, s * 0.78f), new Vector3(0.5f, 0.42f, 0.06f), iron);
            b.Box(p + new Vector3(0.22f, 0.42f, s * 0.78f), new Vector3(0.05f, 0.42f, 0.05f), iron);
        }
    }

    private static void Planter(FlMeshBuilder b, Vector3 p, FlMat stone, FlMat leaf, FlMat flower)
    {
        b.Box(p, new Vector3(1.3f, 0.5f, 1.3f), stone);
        b.Sphere(p + Vector3.up * 0.72f, new Vector3(0.62f, 0.4f, 0.62f), 10, 6, leaf);
        for (int k = 0; k < 5; k++)
        {
            float a = k * 1.256f;
            b.Sphere(p + new Vector3(Mathf.Cos(a) * 0.36f, 0.95f, Mathf.Sin(a) * 0.36f), Vector3.one * 0.11f, 6, 4, flower);
        }
    }

    private static void Lamp(FlMeshBuilder b, Vector3 p, FlMat iron, FlMat glass)
    {
        b.Cylinder(p, p + Vector3.up * 0.5f, 0.12f, 0.09f, 8, iron, true, false);
        b.Cylinder(p + Vector3.up * 0.5f, p + Vector3.up * 3.9f, 0.06f, 0.045f, 8, iron, true, false);
        b.Box(p + new Vector3(0f, 3.95f, 0f), new Vector3(0.36f, 0.42f, 0.36f), glass);
        b.Cylinder(p + Vector3.up * 4.37f, p + Vector3.up * 4.6f, 0.26f, 0.04f, 8, iron, true, false);
    }

    /// <summary>Seyyar satici arabasi: govde, iki teker, cam vitrin (ici: misir / simit / dondurma), semsiye.</summary>
    private static void Cart(FlMeshBuilder b, Vector3 p, FlMat body, FlMat goods, int kind)
    {
        FlMat dark = new FlMat(34, 36, 40, 0.6f, 0.3f), steel = new FlMat(196, 198, 202, 0.35f, 0.8f);
        FlMat glass = new FlMat(200, 220, 230, 0.05f, 0f, 1f, FlMat.Glass);
        b.Box(p + new Vector3(0f, 0.32f, 0f), new Vector3(0.9f, 0.62f, 1.7f), body);
        b.Box(p + new Vector3(0f, 0.94f, 0f), new Vector3(0.92f, 0.04f, 1.72f), steel);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 w = p + new Vector3(s * 0.5f, 0.3f, -0.35f);
            b.Cylinder(w - Vector3.right * 0.05f, w + Vector3.right * 0.05f, 0.3f, 0.3f, 12, dark, true, true);
        }
        b.Box(p + new Vector3(0f, 0f, 0.7f), new Vector3(0.08f, 0.32f, 0.08f), dark);
        b.Box(p + new Vector3(0f, 0.98f, -0.2f), new Vector3(0.86f, 0.48f, 1.1f), glass);
        for (int k = 0; k < 6; k++)
        {
            Vector3 g = p + new Vector3(-0.26f + (k % 3) * 0.26f, 1.06f, -0.45f + (k / 3) * 0.42f);
            if (kind == 0) b.Cylinder(g - Vector3.forward * 0.1f, g + Vector3.forward * 0.1f, 0.045f, 0.04f, 6, goods, true, true);
            else if (kind == 1) b.Torus(g, Quaternion.Euler(90f, 0f, 0f), 0.08f, 0.028f, 10, 5, goods);
            else b.Sphere(g + Vector3.up * 0.02f, Vector3.one * 0.07f, 6, 4, goods);
        }
        if (kind == 0) b.Cylinder(p + new Vector3(0f, 0.96f, 0.55f), p + new Vector3(0f, 1.06f, 0.55f), 0.22f, 0.22f, 10, dark, true, false);   // izgara
        // semsiye: direk + iki renkli kubbe
        b.Cylinder(p + new Vector3(0.38f, 0.94f, 0.65f), p + new Vector3(0.38f, 2.3f, 0.65f), 0.025f, 0.025f, 6, steel, true, false);
        FlMat c1 = kind == 2 ? new FlMat(120, 190, 226, 0.7f) : new FlMat(214, 44, 40, 0.7f), c2 = new FlMat(244, 242, 236, 0.7f);
        for (int k = 0; k < 8; k++)
        {
            float a0 = k * 0.7854f, a1 = a0 + 0.7854f;
            Vector3 top = p + new Vector3(0.38f, 2.55f, 0.65f);
            Vector3 e0 = top + new Vector3(Mathf.Cos(a0) * 1.15f, -0.4f, Mathf.Sin(a0) * 1.15f);
            Vector3 e1 = top + new Vector3(Mathf.Cos(a1) * 1.15f, -0.4f, Mathf.Sin(a1) * 1.15f);
            b.Quad(top, e1, e0, top, k % 2 == 0 ? c1 : c2);
        }
    }

    private static void CafeTable(FlMeshBuilder b, Vector3 p, int k)
    {
        FlMat white = new FlMat(240, 238, 232, 0.5f), metal = new FlMat(60, 62, 66, 0.4f, 0.6f);
        FlMat cloth = k % 2 == 0 ? new FlMat(36, 110, 160, 0.7f) : new FlMat(236, 150, 40, 0.7f);
        b.Cylinder(p + Vector3.up * 0.72f, p + Vector3.up * 0.75f, 0.45f, 0.45f, 14, white, true, true);
        b.Cylinder(p, p + Vector3.up * 0.72f, 0.04f, 0.04f, 6, metal, false, false);
        b.Cylinder(p, p + Vector3.up * 0.03f, 0.25f, 0.25f, 10, metal, true, false);
        for (int s = 0; s < 3; s++)
        {
            float a = s * 2.094f + k;
            Vector3 c = p + new Vector3(Mathf.Cos(a) * 0.75f, 0f, Mathf.Sin(a) * 0.75f);
            b.Box(c + Vector3.up * 0.44f, new Vector3(0.42f, 0.04f, 0.42f), white, -a * Mathf.Rad2Deg);
            b.Box(c + new Vector3(Mathf.Cos(a) * 0.2f, 0.48f, Mathf.Sin(a) * 0.2f), new Vector3(0.04f, 0.4f, 0.42f), white, -a * Mathf.Rad2Deg);
            b.Cylinder(c, c + Vector3.up * 0.44f, 0.025f, 0.025f, 6, metal, false, false);
            b.Cylinder(c, c + Vector3.up * 0.02f, 0.17f, 0.17f, 8, metal, true, false);
        }
        b.Cylinder(p + Vector3.up * 0.75f, p + Vector3.up * 2.35f, 0.025f, 0.025f, 6, metal, true, false);
        b.Cylinder(p + Vector3.up * 2.05f, p + Vector3.up * 2.45f, 1.35f, 0.05f, 12, cloth, true, false);
    }

    private void Update()
    {
        float t = Time.time;
        if (_walkers.Count > 0) Walk(Time.deltaTime);
        for (int i = 0; i < _buoys.Count; i++)
        {
            Transform b = _buoys[i];
            if (b == null) continue;
            float ph = i * 1.7f;
            b.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.9f + ph) * 6f, i * 37f, Mathf.Cos(t * 0.7f + ph) * 6f);
            Vector3 bp = b.position;
            bp.y = FlSea.Height(_world, bp.x, bp.z);          // dalgayla birlikte iner kalkar
            b.position = bp;
        }
    }
}

/// <summary>Bagli teknelerin hafif dalga sallantisi.</summary>
public sealed class SeBob : MonoBehaviour
{
    private Vector3 _base;
    private Quaternion _rot;
    private float _amp, _ph, _size;
    /// <summary>Gecen teknenin dalgasiyla sallanti (0 sakin .. 1.5 cok sert); zamanla soner.</summary>
    public float Rock;
    /// <summary>Bu dalgada iskeleye vurdu mu (sallanti dinince sifirlanir).</summary>
    public bool Struck;
    public Vector3 Base => _base;
    public float Length { get; private set; }

    public void Init(float length)
    {
        _base = transform.position;
        _rot = transform.rotation;
        _amp = Mathf.Clamp(3f / Mathf.Max(3f, length), 0.04f, 0.5f);
        _size = Mathf.Clamp(10f / Mathf.Max(3f, length), 0.12f, 1.3f);       // kucuk tekne daha cok sallanir
        _ph = Random.value * 10f;
        Length = length;
    }

    private void Update()
    {
        float t = Time.time + _ph;
        Rock = Mathf.MoveTowards(Rock, 0f, Time.deltaTime * 0.16f);
        if (Rock < 0.25f) Struck = false;
        float w = Rock * _size;
        // sakin liman suyu: cok hafif sallanma; dalga gelince inip kalkar, yana yatar, burun kalkar
        Vector3 up = Vector3.up * (Mathf.Sin(t * 0.8f) * 0.04f * _amp * 3f + Mathf.Sin(t * 2.1f) * 0.22f * w);
        Quaternion q = _rot * Quaternion.Euler(Mathf.Sin(t * 0.63f) * 1.2f * _amp + Mathf.Sin(t * 1.7f) * 3.5f * w, 0f,
            Mathf.Sin(t * 0.81f) * 2f * _amp + Mathf.Sin(t * 2.3f + 0.7f) * 9f * w);
        transform.SetPositionAndRotation(_base + up, q);
    }
}
