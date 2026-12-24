using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>Modelin hareketli parcasi. Kose noktalari govdeyle ayni uzaydadir; donus mentese etrafinda verilir.</summary>
public sealed class FlPart
{
    public const byte Body = 0, Flap = 1, Aileron = 2, Elevator = 3, Rudder = 4, Spoiler = 5, Fan = 6, GearNose = 7, GearMain = 8, Stab = 9, Prop = 10, Elevon = 11;

    public byte Kind;
    /// <summary>Sol taraf (saklanan sag parcanin aynasi).</summary>
    public bool Left;
    public Vector3 Pivot, Axis;
    public float Angle;
    public Mesh Mesh;
    public Transform T;

    public bool Spins => Kind == Fan || Kind == Prop;
    public bool IsGear => Kind == GearNose || Kind == GearMain;

    /// <summary>Menteseden dondur (derece).</summary>
    public void Rotate(float deg)
    {
        Quaternion q = Quaternion.AngleAxis(deg, Axis);
        T.localRotation = q;
        T.localPosition = Pivot - q * Pivot;
    }
}

/// <summary>Ucagin olculeri (model dosyasinin icinden, agirlik merkezine gore metre).</summary>
public sealed class FlPlaneSpec
{
    public float Length, Span;
    public Vector3 Nose, Main, Engine, Tip, Tail, Eye, Belly, Front, Nacelle, Prop;
}

/// <summary>
/// "SDM3" bicimi: yalniz sag yari + tekrar eden parcalar bir kez saklanir, konumlar fark kodludur, boya 256 renkli
/// palettir; hepsi tek gzip dosyasi. Eski bicimin ~5'te 1'i yer tutar, acilista bir kez cozulur.
/// </summary>
public static class FlSdm3
{
    private sealed class Raw
    {
        public byte Kind; public bool Mirror; public Vector3 Pivot, Axis; public float Angle;
        public Vector3[] Inst; public Vector3[] V, N; public Color32[] C; public Vector4[] U; public int[] T;
    }

    private sealed class Batch
    {
        public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
        public readonly List<Color32> C = new List<Color32>();
        public readonly List<Vector4> U = new List<Vector4>();
        public readonly List<int> T = new List<int>();

        public void Add(Raw r, Vector3 off, bool left)
        {
            int b = V.Count;
            float s = left ? -1f : 1f;
            for (int i = 0; i < r.V.Length; i++)
            {
                Vector3 v = r.V[i] + off, n = r.N[i];
                v.x *= s; n.x *= s;
                V.Add(v); N.Add(n);
            }
            C.AddRange(r.C); U.AddRange(r.U);
            for (int i = 0; i < r.T.Length; i += 3)
            {
                T.Add(b + r.T[i]);
                T.Add(b + r.T[left ? i + 2 : i + 1]);
                T.Add(b + r.T[left ? i + 1 : i + 2]);
            }
        }

        public Mesh ToMesh(string name, bool readable = false)
        {
            Mesh m = new Mesh { name = name };
            if (V.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(V); m.SetNormals(N); m.SetColors(C); m.SetUVs(0, U);
            m.SetTriangles(T, 0, true);
            if (!readable) m.UploadMeshData(true);
            return m;
        }
    }

    public static bool Is(byte[] raw) => raw != null && raw.Length > 4 && raw[0] == 'S' && raw[1] == 'D' && raw[2] == 'M' && raw[3] == '3';

    /// <summary>Tek parca (takim acik, yuzeyler notr) model: hangar, golge, dusman ucagi.</summary>
    public static Mesh Merged(byte[] raw, string name)
    {
        Batch b = new Batch();
        foreach (Raw r in Read(raw, null, out _))
            for (int k = 0; k < r.Inst.Length; k++)
            {
                b.Add(r, r.Inst[k], false);
                if (r.Mirror) b.Add(r, r.Inst[k], true);
            }
        return b.ToMesh(name, name != null && !name.StartsWith("Flight"));      // araba / tekne: fren lambasi, su cizgisi kosegenlerden okunur
    }

    /// <summary>Hareketli parcalarina ayrilmis model. Ilk eleman sabit govdedir.</summary>
    public static List<FlPart> Parts(byte[] raw, string name)
    {
        List<FlPart> res = new List<FlPart>();
        List<Batch> bat = new List<Batch>();
        res.Add(new FlPart { Kind = FlPart.Body }); bat.Add(new Batch());
        foreach (Raw r in Read(raw, null, out _))
            for (int k = 0; k < r.Inst.Length; k++)
                for (int s = 0; s < (r.Mirror ? 2 : 1); s++)
                {
                    bool left = s == 1;
                    if (r.Kind == FlPart.Body) { bat[0].Add(r, r.Inst[k], left); continue; }
                    bool spin = r.Kind == FlPart.Fan || r.Kind == FlPart.Prop;
                    Vector3 pv = r.Pivot + (spin ? r.Inst[k] : Vector3.zero);
                    // ayna: donme ekseni (ax,-ay,-az) olunca ayni aci aynadaki hareketi verir
                    Vector3 ax = left ? new Vector3(r.Axis.x, -r.Axis.y, -r.Axis.z) : r.Axis;
                    if (left) pv.x = -pv.x;
                    int f = -1;
                    for (int i = 1; i < res.Count && f < 0; i++)
                        if (res[i].Kind == r.Kind && res[i].Left == left && (res[i].Pivot - pv).sqrMagnitude < 1e-4f && (res[i].Axis - ax).sqrMagnitude < 1e-4f) f = i;
                    if (f < 0)
                    {
                        f = res.Count;
                        res.Add(new FlPart { Kind = r.Kind, Left = left, Pivot = pv, Axis = ax.normalized, Angle = r.Angle });
                        bat.Add(new Batch());
                    }
                    bat[f].Add(r, r.Inst[k], left);
                }
        for (int i = 0; i < res.Count; i++) res[i].Mesh = bat[i].ToMesh(name + "_" + i);
        return res;
    }

    /// <summary>Olculer + boya resimleri.</summary>
    public static void Info(byte[] raw, FlModel m)
    {
        Read(raw, m, out _);
    }

    private static List<Raw> Read(byte[] raw, FlModel info, out Vector3 size)
    {
        List<Raw> list = new List<Raw>();
        using (BinaryReader br = new BinaryReader(new MemoryStream(raw)))
        {
            br.ReadInt32();
            int nm = br.ReadInt32();
            Color32[] mc = new Color32[nm]; Vector4[] mv = new Vector4[nm];
            for (int i = 0; i < nm; i++)
            {
                mc[i] = new Color32(br.ReadByte(), br.ReadByte(), br.ReadByte(), br.ReadByte());
                mv[i] = new Vector4(br.ReadByte() / 255f, br.ReadByte() / 255f, br.ReadByte() / 255f, br.ReadByte());
            }
            Vector3 lo = V3(br), hi = V3(br);
            size = hi - lo;
            Vector4 top = new Vector4(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            Vector4 side = new Vector4(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            int np = br.ReadInt32();
            for (int p = 0; p < np; p++)
            {
                Raw r = new Raw { Kind = br.ReadByte(), Mirror = br.ReadByte() != 0 };
                int ne = br.ReadByte();
                r.Pivot = V3(br); r.Axis = V3(br); r.Angle = br.ReadSingle();
                r.Inst = new Vector3[ne + 1];
                for (int i = 1; i <= ne; i++) r.Inst[i] = V3(br);
                int nv = br.ReadInt32(), ni = br.ReadInt32();
                if (info != null) { br.BaseStream.Seek(nv * 11L + ni * 2L, SeekOrigin.Current); continue; }
                byte[] d = br.ReadBytes(nv * 11 + ni * 2);
                r.V = new Vector3[nv]; r.N = new Vector3[nv]; r.C = new Color32[nv]; r.U = new Vector4[nv]; r.T = new int[ni];
                int o = 0;
                for (int a = 0; a < 3; a++, o += nv * 2)
                {
                    ushort acc = 0;
                    float k = size[a] / 65535f, l = lo[a];
                    for (int i = 0; i < nv; i++) { unchecked { acc += (ushort)(d[o + i] | d[o + nv + i] << 8); } r.V[i][a] = l + acc * k; }
                }
                for (int i = 0; i < nv; i++)
                {
                    r.N[i] = new Vector3((sbyte)d[o + i], (sbyte)d[o + nv + i], (sbyte)d[o + 2 * nv + i]).normalized;
                    int m = d[o + 3 * nv + i]; byte ao = d[o + 4 * nv + i];
                    Color32 c = mc[m];
                    // cikartmali malzemede golge alfada tasinir (golgelendirici carpar), digerlerinde renge islenir
                    if (((int)mv[m].w & 4) != 0) c.a = ao;
                    else { float g = Mathf.Pow(ao / 255f, 1f / 2.2f); c.r = (byte)(c.r * g); c.g = (byte)(c.g * g); c.b = (byte)(c.b * g); }
                    r.C[i] = c; r.U[i] = mv[m];
                }
                o += nv * 5;
                ushort ac = 0;
                for (int i = 0; i < ni; i++) { unchecked { ac += (ushort)(d[o + i] | d[o + ni + i] << 8); } r.T[i] = ac; }
                list.Add(r);
            }
            if (info == null) return list;
            info.TopRect = top; info.SideRect = side;
            if (br.ReadByte() != 0)
            {
                info.Spec = new FlPlaneSpec
                {
                    Length = br.ReadSingle(), Span = br.ReadSingle(), Nose = V3(br), Main = V3(br), Engine = V3(br), Tip = V3(br), Tail = V3(br),
                    Eye = V3(br), Belly = V3(br), Front = V3(br), Nacelle = V3(br), Prop = V3(br)
                };
            }
            if (br.ReadByte() != 0) { info.TopDecal = Decal(br); info.SideDecal = Decal(br); }
        }
        return list;
    }

    private static Vector3 V3(BinaryReader br) => new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());

    /// <summary>256 renkli resim -> sikistirilmis, mipmapli doku. Renk alfa ile carpili tutulur (kenarda koyu sacak olmaz).</summary>
    private static Texture2D Decal(BinaryReader br)
    {
        int w = br.ReadInt32(), h = br.ReadInt32();
        Color32[] pal = new Color32[256];
        for (int i = 0; i < 256; i++)
        {
            byte r = br.ReadByte(), g = br.ReadByte(), b = br.ReadByte(), a = br.ReadByte();
            pal[i] = new Color32((byte)(r * a / 255), (byte)(g * a / 255), (byte)(b * a / 255), a);
        }
        byte[] d = br.ReadBytes(w * h);
        Color32[] px = new Color32[w * h];
        for (int i = 0; i < d.Length; i++)
        {
            if (i >= w) unchecked { d[i] += d[i - w]; }
            px[i] = pal[d[i]];
        }
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "PlaneDecal", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
        t.SetPixels32(px);
        t.Apply(true, false);
        t.Compress(true);
        t.Apply(false, true);
        return t;
    }
}

/// <summary>Ucagin hareketli parcalari: kanatcik, flap, irtifa / istikamet dumeni, fren, fan, pervane ve inis takimi.</summary>
public sealed class FlPlaneRig
{
    public readonly List<FlPart> Parts;
    private float _spin, _ail, _elv, _rud, _spo;

    public FlPlaneRig(Transform root, FlModel model, Material mat, int order)
    {
        Parts = model.Parts();
        foreach (FlPart p in Parts)
        {
            MeshRenderer r = FlEnv.Spawn("P" + p.Kind + (p.Left ? "L" : ""), root, p.Mesh, mat, order);
            p.T = r.transform;
        }
    }

    /// <summary>Her karede: lövye konumlari (-1..1), flap / takim orani, motor devri.</summary>
    public void Update(float dt, float elevator, float aileron, float rudder, float flap, float spoiler, float gear, float n1)
    {
        float k = 1f - Mathf.Exp(-dt * 12f);
        _elv = Mathf.Lerp(_elv, elevator, k); _ail = Mathf.Lerp(_ail, aileron, k); _rud = Mathf.Lerp(_rud, rudder, k);
        _spo = Mathf.MoveTowards(_spo, spoiler, dt * 2.5f);
        _spin = Mathf.Repeat(_spin + dt * Mathf.Lerp(120f, 1500f, Mathf.Clamp01(n1)), 360f);
        float g = Mathf.SmoothStep(0f, 1f, gear);
        for (int i = 1; i < Parts.Count; i++)
        {
            FlPart p = Parts[i];
            float side = p.Left ? -1f : 1f;          // saga yatis: sag kanatcik yukari, sol asagi
            switch (p.Kind)
            {
                case FlPart.Flap: p.Rotate(flap * 36f); break;
                case FlPart.Aileron: p.Rotate(-side * _ail * 20f + flap * 6f); break;
                case FlPart.Elevator: p.Rotate(-_elv * 22f); break;
                case FlPart.Stab: p.Rotate(-_elv * 16f - side * _ail * 7f); break;
                case FlPart.Elevon: p.Rotate(-_elv * 16f - side * _ail * 13f); break;
                case FlPart.Rudder: p.Rotate(side * _rud * 24f); break;
                case FlPart.Spoiler: p.Rotate(-_spo * 45f); break;
                case FlPart.Fan: p.Rotate(side * _spin); break;
                case FlPart.Prop: p.Rotate(_spin); break;
                case FlPart.GearNose:
                case FlPart.GearMain:
                    if (p.Angle == 0f) break;                    // sabit takim
                    p.Rotate(p.Angle * (1f - g));
                    if (p.T.gameObject.activeSelf != gear > 0.02f) p.T.gameObject.SetActive(gear > 0.02f);
                    break;
            }
        }
    }

    public void Dispose()
    {
        foreach (FlPart p in Parts) if (p.Mesh != null) Object.Destroy(p.Mesh);

    }
}
