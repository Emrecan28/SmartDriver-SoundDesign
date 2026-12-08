using System.Collections.Generic;
using UnityEngine;

/// <summary>Deniz kariyeri prosedurel modelleri: araclar, liman vinci, iskele, can simidi, usturmaca, babalar, semsiye.</summary>
public static class SeMeshes
{
    public static readonly Color32[] CarColors =
    {
        new Color32(200, 30, 36, 255), new Color32(240, 240, 236, 255), new Color32(30, 60, 140, 255), new Color32(30, 30, 34, 255),
        new Color32(250, 190, 30, 255), new Color32(120, 130, 140, 255), new Color32(20, 120, 80, 255), new Color32(230, 110, 30, 255)
    };

    private static void Wheels(FlMeshBuilder b, float halfW, float r, float[] zs)
    {
        FlMat tire = new FlMat(22, 22, 24, 0.9f);
        FlMat rim = new FlMat(190, 192, 196, 0.35f, 0.8f);
        foreach (float z in zs)
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * halfW;
                b.Cylinder(new Vector3(x - 0.13f * s, r, z), new Vector3(x + 0.13f * s, r, z), r, r, 12, tire, true, true);
                b.Disc(new Vector3(x + 0.14f * s, r, z), new Vector3(s, 0f, 0f), r * 0.55f, 10, rim);
            }
    }

    /// <summary>tip: 0 otomobil, 1 kamyonet, 2 kamyon. +z ileri, taban y=0.</summary>
    private static readonly string[] CarModels = { "t_sedan_blue", "t_hatch_red", "t_taxi", "t_sedan_grey", "t_sport_black", "t_hatch_green" };
    private static readonly string[] VanModels = { "t_van", "t_pickup" };
    private static int _pick;

    /// <summary>
    /// Feribot araci: oyunun ayrintili trafik modelleri (sedan, hatchback, taksi, spor, panelvan, kamyonet, kamyon);
    /// boyu VehicleLength'e oturtulur (kendi kopyasi: gorev bitince yok edilebilir). Model yoksa sade kutu cizimi.
    /// </summary>
    public static Mesh Vehicle(int kind, Color32 col)
    {
        string id = kind == 0 ? CarModels[_pick++ % CarModels.Length] : kind == 1 ? VanModels[_pick++ % VanModels.Length] : "t_boxtruck";
        FlModel m = FlModel.Load("Car3D/Models/" + id, false);
        if (m != null && m.Mesh != null && m.Mesh.bounds.size.z > 0.5f)
        {
            Mesh src = m.Mesh;
            Bounds bb = src.bounds;
            float s = (VehicleLength(kind) - 0.1f) / bb.size.z;
            Vector3 o = new Vector3(bb.center.x, bb.min.y, bb.center.z);
            Vector3[] v = src.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = (v[i] - o) * s;
            Mesh copy = Object.Instantiate(src);
            copy.name = id + "_ferry";
            copy.vertices = v;
            copy.RecalculateBounds();
            return copy;
        }
        return BoxVehicle(kind, col);
    }

    private static Mesh BoxVehicle(int kind, Color32 col)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat paint = new FlMat(col, 0.3f, 0.3f, 0.8f);
        FlMat glass = new FlMat(30, 40, 52, 0.05f, 0.1f, 1f, FlMat.Glass);
        FlMat dark = new FlMat(30, 32, 36, 0.7f);
        FlMat lamp = new FlMat(255, 246, 220, 0.3f, 0f, 0f, FlMat.Emissive);
        FlMat red = new FlMat(220, 30, 26, 0.3f, 0f, 0f, FlMat.Emissive);
        if (kind == 0)
        {
            b.Box(new Vector3(0f, 0.32f, 0f), new Vector3(1.8f, 0.68f, 4.3f), paint);
            b.Box(new Vector3(0f, 1.0f, -0.25f), new Vector3(1.56f, 0.5f, 2.2f), glass, 0f, paint);
            b.Box(new Vector3(0f, 0.2f, 0f), new Vector3(1.84f, 0.18f, 4.36f), dark);
            Wheels(b, 0.84f, 0.33f, new[] { 1.35f, -1.35f });
            b.Box(new Vector3(-0.6f, 0.6f, 2.16f), new Vector3(0.36f, 0.14f, 0.04f), lamp);
            b.Box(new Vector3(0.6f, 0.6f, 2.16f), new Vector3(0.36f, 0.14f, 0.04f), lamp);
            b.Box(new Vector3(-0.65f, 0.66f, -2.16f), new Vector3(0.3f, 0.14f, 0.04f), red);
            b.Box(new Vector3(0.65f, 0.66f, -2.16f), new Vector3(0.3f, 0.14f, 0.04f), red);
        }
        else if (kind == 1)
        {
            b.Box(new Vector3(0f, 0.35f, -0.3f), new Vector3(2f, 1.85f, 4.1f), paint);
            b.Box(new Vector3(0f, 0.35f, 1.95f), new Vector3(1.96f, 1.2f, 0.6f), paint);
            b.Box(new Vector3(0f, 1.25f, 1.7f), new Vector3(1.86f, 0.75f, 0.14f), glass);
            b.Box(new Vector3(0f, 0.22f, 0f), new Vector3(2.04f, 0.2f, 5f), dark);
            Wheels(b, 0.94f, 0.36f, new[] { 1.6f, -1.7f });
            b.Box(new Vector3(-0.7f, 0.75f, 2.26f), new Vector3(0.32f, 0.16f, 0.04f), lamp);
            b.Box(new Vector3(0.7f, 0.75f, 2.26f), new Vector3(0.32f, 0.16f, 0.04f), lamp);
        }
        else
        {
            FlMat box = new FlMat(236, 236, 232, 0.6f, 0.1f, 0.2f);
            b.Box(new Vector3(0f, 0.55f, 2.9f), new Vector3(2.4f, 2.3f, 2.1f), paint);
            b.Box(new Vector3(0f, 1.95f, 3.9f), new Vector3(2.2f, 0.8f, 0.12f), glass);
            b.Box(new Vector3(0f, 0.6f, -1.1f), new Vector3(2.5f, 2.9f, 6f), box, 0f, new FlMat(210, 210, 206, 0.6f));
            b.Box(new Vector3(0f, 1.4f, -1.1f), new Vector3(2.54f, 0.5f, 5.6f), paint);
            b.Box(new Vector3(0f, 0.3f, 0f), new Vector3(1.2f, 0.3f, 8f), dark);
            Wheels(b, 1.05f, 0.5f, new[] { 3.1f, -2.4f, -3.4f });
            b.Box(new Vector3(-0.8f, 0.9f, 3.96f), new Vector3(0.36f, 0.18f, 0.04f), lamp);
            b.Box(new Vector3(0.8f, 0.9f, 3.96f), new Vector3(0.36f, 0.18f, 0.04f), lamp);
        }
        return b.ToMesh("Vehicle");
    }

    public static float VehicleLength(int kind) => kind == 0 ? 4.4f : kind == 1 ? 5.1f : 8.1f;

    /// <summary>Rihtim vinci (STS): ayaklar kara tarafinda, bom denize uzanir (-x). Yerel taban y=0.</summary>
    public static Mesh Crane()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat red = new FlMat(200, 46, 36, 0.5f, 0.3f);
        FlMat white = new FlMat(236, 236, 232, 0.5f, 0.3f);
        FlMat dark = new FlMat(40, 42, 46, 0.6f, 0.4f);
        for (int sx = 0; sx < 2; sx++)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                float x = sx == 0 ? 2f : 22f;
                b.Box(new Vector3(x, 0f, sz * 7f), new Vector3(1.4f, 30f, 1.4f), red);
            }
        b.Box(new Vector3(12f, 14f, -7f), new Vector3(21f, 1.2f, 1.2f), red);
        b.Box(new Vector3(12f, 14f, 7f), new Vector3(21f, 1.2f, 1.2f), red);
        b.Box(new Vector3(12f, 0.6f, 0f), new Vector3(1f, 1f, 15f), dark);
        // bom: kara ucundan denize (-x) 40 m
        b.Box(new Vector3(-8f, 30f, -2.2f), new Vector3(62f, 2.2f, 1.2f), white);
        b.Box(new Vector3(-8f, 30f, 2.2f), new Vector3(62f, 2.2f, 1.2f), white);
        b.Box(new Vector3(22f, 32.2f, 0f), new Vector3(8f, 4f, 6f), white, 0f, red);       // makine dairesi
        b.Box(new Vector3(-2f, 26f, 0f), new Vector3(3f, 2.4f, 3f), new FlMat(40, 70, 90, 0.05f, 0.1f, 1f, FlMat.Glass));   // kabin
        for (int k = 0; k < 6; k++)
        {
            float x = -36f + k * 8f;
            b.Cylinder(new Vector3(x, 32.2f, 0f), new Vector3(x + 8f, 32.2f, 0f), 0.15f, 0.15f, 5, dark, false);
        }
        b.Cylinder(new Vector3(20f, 34f, 0f), new Vector3(-38f, 32.4f, 0f), 0.12f, 0.12f, 5, dark, false);
        b.Sphere(new Vector3(-38f, 31.4f, 0f), new Vector3(0.4f, 0.4f, 0.4f), 8, 4, new FlMat(255, 60, 40, 0.3f, 0f, 0f, FlMat.Emissive));
        return b.ToMesh("Crane");
    }

    /// <summary>Tasiyici araba + yayici (spreader).</summary>
    public static Mesh Trolley()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        b.Box(new Vector3(0f, -0.6f, 0f), new Vector3(3.6f, 1.6f, 5f), new FlMat(244, 196, 40, 0.5f, 0.3f));
        return b.ToMesh("Trolley");
    }

    public static Mesh Spreader()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat y = new FlMat(244, 196, 40, 0.5f, 0.3f);
        b.Box(new Vector3(0f, 0f, 0f), new Vector3(2.4f, 0.5f, 12.2f), y);
        b.Box(new Vector3(0f, 0.5f, 0f), new Vector3(1.4f, 0.7f, 3f), y);
        return b.ToMesh("Spreader");
    }

    /// <summary>Iskele (beton tabliye + kazik + baba + usturmaca). Yerel: +z denize dogru, uzunluk len.</summary>
    public static Mesh Pier(float len, float width)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat deck = new FlMat(196, 192, 182, 0.85f, 0f, 0f, FlMat.Ground);
        FlMat pile = new FlMat(120, 116, 108, 0.9f);
        FlMat fender = new FlMat(30, 30, 32, 0.8f);
        FlMat bollard = new FlMat(40, 44, 50, 0.5f, 0.4f);
        FlMat yel = new FlMat(250, 200, 40, 0.6f);
        b.Box(new Vector3(0f, 1.2f, len * 0.5f), new Vector3(width, 1f, len), deck);
        for (float z = 4f; z < len; z += 10f)
            for (int s = -1; s <= 1; s += 2)
                b.Cylinder(new Vector3(s * (width * 0.5f - 0.6f), -8f, z), new Vector3(s * (width * 0.5f - 0.6f), 1.2f, z), 0.45f, 0.45f, 8, pile, false);
        // bas (genis platform)
        b.Box(new Vector3(0f, 1.2f, len + 4f), new Vector3(width + 18f, 1f, 8f), deck);
        for (int k = -2; k <= 2; k++)
        {
            float x = k * (width + 14f) * 0.22f;
            b.Box(new Vector3(x, -0.6f, len + 8.2f), new Vector3(2f, 2.4f, 0.8f), fender);
            b.Cylinder(new Vector3(x, 2.2f, len + 6.6f), new Vector3(x, 2.8f, len + 6.6f), 0.3f, 0.36f, 8, bollard, true);
        }
        b.Flat(new Vector3(0f, 2.22f, len * 0.5f), 0.25f, len, 0f, yel);
        // isik direkleri
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 p = new Vector3(s * (width * 0.5f + 7f), 2.2f, len + 6f);
            b.Cylinder(p, p + Vector3.up * 6f, 0.12f, 0.1f, 6, bollard, true);
            b.Sphere(p + Vector3.up * 6.2f, new Vector3(0.3f, 0.3f, 0.3f), 8, 4, new FlMat(255, 220, 140, 0.3f, 0f, 0f, FlMat.Emissive));
        }
        return b.ToMesh("Pier");
    }

    public static Mesh LifeRing()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        b.Torus(Vector3.zero, Quaternion.Euler(90f, 0f, 0f), 0.45f, 0.13f, 18, 8, new FlMat(255, 90, 30, 0.6f));
        for (int k = 0; k < 4; k++)
        {
            float a = k * Mathf.PI * 0.5f + 0.4f;
            b.Torus(new Vector3(Mathf.Cos(a) * 0.45f, 0f, Mathf.Sin(a) * 0.45f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), 0.14f, 0.025f, 8, 4, new FlMat(245, 245, 240, 0.6f));
        }
        return b.ToMesh("LifeRing");
    }

    public static Mesh Fender()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        b.Cylinder(new Vector3(0f, -0.5f, 0f), new Vector3(0f, 0.5f, 0f), 0.24f, 0.24f, 10, new FlMat(40, 70, 140, 0.5f), true, true);
        b.Cylinder(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 1.6f, 0f), 0.02f, 0.02f, 4, new FlMat(240, 240, 236, 0.8f), false);
        return b.ToMesh("Fender");
    }

    /// <summary>Gunes semsiyesi + sezlong ikilisi.</summary>
    public static Mesh SunDeck()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat cloth = new FlMat(244, 240, 228, 0.8f);
        FlMat pole = new FlMat(200, 170, 120, 0.6f);
        FlMat cush = new FlMat(30, 90, 150, 0.7f);
        for (int k = -1; k <= 1; k += 2)
        {
            Vector3 c = new Vector3(k * 2.2f, 0f, 0f);
            b.Cylinder(c, c + Vector3.up * 2.4f, 0.04f, 0.04f, 6, pole, true);
            b.Cylinder(c + Vector3.up * 2.1f, c + Vector3.up * 2.6f, 1.4f, 0.05f, 12, cloth, true, true);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 l = c + new Vector3(s * 0.75f, 0f, 0.3f);
                b.Box(l, new Vector3(0.6f, 0.3f, 1.8f), cush);
                b.Box(l + new Vector3(0f, 0.3f, -0.75f), new Vector3(0.6f, 0.5f, 0.2f), cush);
            }
        }
        return b.ToMesh("SunDeck");
    }

    /// <summary>Iskele / passerel (uzunluk 1, +z yonunde olceklenir).</summary>
    public static Mesh Gangway()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat teak = new FlMat(170, 130, 86, 0.6f);
        FlMat steel = new FlMat(220, 222, 226, 0.3f, 0.7f);
        b.Box(new Vector3(0f, 0f, 0.5f), new Vector3(1f, 0.08f, 1f), teak);
        for (int s = -1; s <= 1; s += 2)
            b.Box(new Vector3(s * 0.5f, 0.45f, 0.5f), new Vector3(0.04f, 0.04f, 1f), steel);
        return b.ToMesh("Gangway");
    }
}

/// <summary>Bir araci yol noktalari boyunca surer (yumusak donus); sonunda istege bagli bir tasiyiciya baglanir.</summary>
public sealed class SeMover : MonoBehaviour
{
    private readonly List<Vector3> _path = new List<Vector3>();
    private int _i;
    private float _speed, _delay;
    private Transform _attach;
    private bool _vanish;
    private System.Action _done;
    public bool Finished { get; private set; }

    /// <summary>worldParent: yol boyunca baglanacagi sabit ebeveyn (gemiden inerken gemiden ayrilir).</summary>
    public static SeMover Drive(Transform t, IList<Vector3> path, float speed, float delay, Transform worldParent, Transform attachTo, bool vanish, System.Action done)
    {
        SeMover m = t.GetComponent<SeMover>();
        if (m == null) m = t.gameObject.AddComponent<SeMover>();
        t.SetParent(worldParent, true);
        m._path.Clear();
        m._path.AddRange(path);
        m._i = 0;
        m._speed = speed;
        m._delay = delay;
        m._attach = attachTo;
        m._vanish = vanish;
        m._done = done;
        m.Finished = false;
        m.enabled = true;
        return m;
    }

    private void Update()
    {
        if (Finished) return;
        float dt = Time.deltaTime;
        if (_delay > 0f) { _delay -= dt; return; }
        if (_i >= _path.Count) { End(); return; }
        Vector3 p = transform.position;
        Vector3 d = _path[_i] - p;
        float step = _speed * dt;
        if (d.magnitude <= step) { transform.position = _path[_i]; _i++; if (_i >= _path.Count) End(); return; }
        Vector3 dir = d.normalized;
        transform.position = p + dir * step;
        Vector3 flat = new Vector3(dir.x, 0f, dir.z);
        if (flat.sqrMagnitude > 1e-4f)
        {
            Quaternion want = Quaternion.LookRotation(flat) * Quaternion.Euler(-Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg * 0.8f, 0f, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, want, dt * 5f);
        }
    }

    private void End()
    {
        Finished = true;
        if (_attach != null) transform.SetParent(_attach, true);
        _done?.Invoke();
        if (_vanish) gameObject.SetActive(false);
    }
}

/// <summary>
/// Karsi kiyidaki ada iskelesi: limandan adaya dogru ilerleyip ilk sigligi bulur, kiyidan derin suya uzanan
/// iskeleyi kurar (carpisma engeli dahil) ve iskele basinin onunde yanasma kutusunu hesaplar.
/// </summary>
public sealed class SeJetty
{
    public Vector3 Shore, Head, Dir;       // Dir: limandan adaya (iskele basindan kiyiya dogru)
    public MeshRenderer Mark;

    public static readonly Vector3 IsletCenter = new Vector3(-6200f, 0f, -2600f);

    public static SeJetty Build(Transform parent, FlWorld world)
    {
        SeJetty j = new SeJetty();
        Vector3 from = SeHarbor.Entrance + SeHarbor.ChannelDir * 250f;
        Vector3 dir = IsletCenter - from; dir.y = 0f; dir.Normalize();
        Vector3 shore = IsletCenter;
        float total = (IsletCenter - from).magnitude;
        for (float s = 0f; s < total; s += 8f)
        {
            Vector3 p = from + dir * s;
            if (world.TerrainHeight(p.x, p.z) > -1.2f) { shore = p; break; }
        }
        Vector3 head = shore;
        for (float s = 0f; s < 260f; s += 6f)
        {
            Vector3 p = shore - dir * s;
            head = p;
            if (world.TerrainHeight(p.x, p.z) < -9f && s > 40f) break;
        }
        j.Shore = shore + dir * 6f;
        j.Head = head;
        j.Dir = dir;
        float len = (j.Shore - j.Head).magnitude;
        GameObject root = new GameObject("IsletJetty");
        root.transform.SetParent(parent, false);
        // iskele yerel +z: kiyidan denize (=-dir)
        MeshRenderer r = FlEnv.Spawn("Pier", root.transform, SeMeshes.Pier(len, 9f), FlEnv.Lit, 0, true);
        r.transform.SetPositionAndRotation(new Vector3(j.Shore.x, 0f, j.Shore.z), Quaternion.LookRotation(-dir));
        if (world.Harbor != null)
        {
            world.Harbor.AddBlock(j.Shore, j.Head, 5f, "PIER");
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 h = j.Head - dir * 4f;
            world.Harbor.AddBlock(h - side * 13f, h + side * 13f, 4.5f, "PIER");
        }
        return j;
    }

    /// <summary>Iskele basinin onundeki yanasma noktasi (gemi merkezi) - geminin boyuna gore.</summary>
    public Vector3 Berth(float shipLength) => Head - Dir * (8.5f + shipLength * 0.5f + 1.5f);

    public float BerthYaw => Mathf.Atan2(Dir.x, Dir.z) * Mathf.Rad2Deg;

    /// <summary>Su ustunde yanasma cercevesi.</summary>
    public MeshRenderer BuildMark(Transform parent, float shipLength, float beam)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat glow = new FlMat(255, 255, 255, 0.3f, 0f, 0f, FlMat.Emissive);
        float w = beam * 0.5f + 3f, l = shipLength * 0.5f + 4f;
        b.Flat(new Vector3(-w, 0.15f, 0f), 0.5f, l * 2f, 0f, glow);
        b.Flat(new Vector3(w, 0.15f, 0f), 0.5f, l * 2f, 0f, glow);
        b.Flat(new Vector3(0f, 0.15f, -l), w * 2f, 0.5f, 0f, glow);
        b.Flat(new Vector3(0f, 0.15f, l), w * 2f, 0.5f, 0f, glow);
        Mark = FlEnv.Spawn("BerthMark", parent, b.ToMesh("BerthMark"), FlEnv.Lit, 2, false);
        Mark.transform.SetPositionAndRotation(Berth(shipLength), Quaternion.Euler(0f, BerthYaw, 0f));
        return Mark;
    }

    /// <summary>Iskele uzerinde (yaya / arac) yol: bastan kiyiya.</summary>
    public Vector3 DeckPoint(float t, float lateral = 0f)
    {
        Vector3 side = Vector3.Cross(Vector3.up, Dir).normalized;
        Vector3 p = Vector3.Lerp(Head - Dir * 6f, Shore, Mathf.Clamp01(t)) + side * lateral;
        p.y = 2.2f;
        return p;
    }
}

/// <summary>Cekilen tekne: halat boyunda kati bag, yavasca halat yonune doner, hafif dalga sallantisi.</summary>
public sealed class SeTowed : MonoBehaviour
{
    public Transform Tug;              // halat cekme noktasi (romorkor kici)
    public float RopeLen = 28f;
    public float Bow = 6f;             // merkezden bas halkasina
    public bool Attached;
    public Vector3 Vel;
    private float _yaw, _t;

    public void Init(float yaw) { _yaw = yaw; }

    public Vector3 BowPoint => transform.position + Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward * Bow + Vector3.up * 1.4f;

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        _t += dt;
        Vector3 pos = transform.position;
        if (Attached && Tug != null)
        {
            Vector3 bow = pos + Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward * Bow;
            Vector3 d = Tug.position - bow; d.y = 0f;
            float dist = d.magnitude;
            if (dist > RopeLen)
            {
                Vector3 pull = d.normalized * (dist - RopeLen);
                Vel = Vector3.Lerp(Vel, pull / dt, 0.25f);
                pos += pull;
            }
            float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float spd = new Vector2(Vel.x, Vel.z).magnitude;
            _yaw = Mathf.MoveTowardsAngle(_yaw, want, dt * Mathf.Clamp(spd * 4f, 2f, 18f));
        }
        Vel *= Mathf.Exp(-dt * 0.6f);
        pos += Vel * dt * 0.15f;
        pos.y = 0f;
        transform.SetPositionAndRotation(pos, Quaternion.Euler(Mathf.Sin(_t * 0.9f) * 2.5f, _yaw, Mathf.Cos(_t * 0.7f) * 3.5f));
    }
}
