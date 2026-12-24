using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// =====================================================================================================
//  SKY CAREER 3D - temel parcalar: malzeme bilgisi, prosedurel mesh kurucu, model yukleyici, ortam isigi.
//  Tum 3D ucus modu "SmartDriver/FlightLit" golgelendiricisini kullanir (kose rengi + UV0 malzeme bilgisi).
// =====================================================================================================

/// <summary>Kose basina malzeme: renk (sRGB) + puruzluluk / metal / vernik / bayraklar.</summary>
public struct FlMat
{
    public const int Glass = 1, Emissive = 2, Decal = 4, Water = 8, Ground = 16, Cloud = 32, Plant = 64;

    public Color32 Col;
    public float Rough, Metal, Coat;
    public int Flags;

    public FlMat(Color32 col, float rough = 0.6f, float metal = 0f, float coat = 0f, int flags = 0)
    {
        Col = col; Rough = rough; Metal = metal; Coat = coat; Flags = flags;
    }

    public FlMat(int r, int g, int b, float rough = 0.6f, float metal = 0f, float coat = 0f, int flags = 0)
        : this(new Color32((byte)r, (byte)g, (byte)b, 255), rough, metal, coat, flags) { }

    public Vector4 Vec => new Vector4(Rough, Metal, Coat, Flags);

    public FlMat WithCol(Color32 c) { FlMat m = this; m.Col = c; return m; }

    public static Color32 Mix(Color32 a, Color32 b, float t) => Color32.Lerp(a, b, Mathf.Clamp01(t));
}

/// <summary>Prosedurel mesh kurucu (pist, binalar, agaclar, bulutlar...). Unity yonu: x sag, y yukari, z ileri.</summary>
public sealed class FlMeshBuilder
{
    public readonly List<Vector3> V = new List<Vector3>(4096);
    public readonly List<Vector3> N = new List<Vector3>(4096);
    public readonly List<Color32> C = new List<Color32>(4096);
    public readonly List<Vector4> U = new List<Vector4>(4096);
    public readonly List<int> T = new List<int>(8192);

    public int Count => V.Count;

    public int Vert(Vector3 p, Vector3 n, FlMat m)
    {
        V.Add(p); N.Add(n); C.Add(m.Col); U.Add(m.Vec);
        return V.Count - 1;
    }

    public void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }

    /// <summary>Duz dortgen (a,b,c,d saat yonunde, normal disari bakarken).</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, FlMat m)
    {
        Vector3 n = Vector3.Cross(b - a, c - a).normalized;
        int i = Vert(a, n, m); Vert(b, n, m); Vert(c, n, m); Vert(d, n, m);
        Tri(i, i + 1, i + 2); Tri(i, i + 2, i + 3);
    }

    /// <summary>Dortgeni verilen dis yone bakacak sekilde ekler (sarim otomatik).</summary>
    public void QuadFacing(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, FlMat m)
    {
        Vector3 n = Vector3.Cross(b - a, c - a);
        if (Vector3.Dot(n, outward) >= 0f) Quad(a, b, c, d, m); else Quad(a, d, c, b, m);
    }

    /// <summary>Yere yatik dikdortgen (y sabit, yukari bakar). Merkez, boyut ve yon (ileri ekseni) ile.</summary>
    public void Flat(Vector3 center, float width, float length, float yawDeg, FlMat m)
    {
        Quaternion q = Quaternion.Euler(0f, yawDeg, 0f);
        Vector3 r = q * Vector3.right * (width * 0.5f), f = q * Vector3.forward * (length * 0.5f);
        Quad(center - r - f, center - r + f, center + r + f, center + r - f, m);
    }

    /// <summary>Eksene hizali kutu (taban merkezi + boyut), yaw ile dondurulebilir.</summary>
    public void Box(Vector3 baseCenter, Vector3 size, FlMat m, float yawDeg = 0f, FlMat? top = null)
    {
        Quaternion q = Quaternion.Euler(0f, yawDeg, 0f);
        Vector3 hx = q * new Vector3(size.x * 0.5f, 0f, 0f), hz = q * new Vector3(0f, 0f, size.z * 0.5f), hy = new Vector3(0f, size.y, 0f);
        Vector3 b0 = baseCenter - hx - hz, b1 = baseCenter - hx + hz, b2 = baseCenter + hx + hz, b3 = baseCenter + hx - hz;
        Vector3 t0 = b0 + hy, t1 = b1 + hy, t2 = b2 + hy, t3 = b3 + hy;
        FlMat tm = top ?? m;
        Quad(t0, t1, t2, t3, tm);          // ust
        Quad(b0, t0, t3, b3, m);           // on (-z)
        Quad(b2, t2, t1, b1, m);           // arka (+z)
        Quad(b1, t1, t0, b0, m);           // sol (-x)
        Quad(b3, t3, t2, b2, m);           // sag (+x)
    }

    /// <summary>Silindir / koni (yan yuzey + istege bagli kapak).</summary>
    public void Cylinder(Vector3 p0, Vector3 p1, float r0, float r1, int seg, FlMat m, bool capTop = true, bool capBottom = false)
    {
        Vector3 axis = p1 - p0;
        Vector3 ax = axis.normalized;
        Vector3 u = Vector3.Cross(ax, Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 w = Vector3.Cross(u, ax);
        float slope = (r0 - r1) / Mathf.Max(axis.magnitude, 1e-4f);
        int start = V.Count;
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            Vector3 dir = u * Mathf.Cos(a) + w * Mathf.Sin(a);
            Vector3 n = (dir + ax * slope).normalized;
            Vert(p0 + dir * r0, n, m);
            Vert(p1 + dir * r1, n, m);
        }
        for (int i = 0; i < seg; i++)
        {
            int a = start + i * 2;
            FrontTri(a, a + 1, a + 3, N[a] + N[a + 2]);
            FrontTri(a, a + 3, a + 2, N[a] + N[a + 2]);
        }
        if (capTop && r1 > 0.001f) Disc(p1, ax, r1, seg, m);
        if (capBottom && r0 > 0.001f) Disc(p0, -ax, r0, seg, m);
    }

    public void Disc(Vector3 c, Vector3 normal, float r, int seg, FlMat m)
    {
        Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 w = Vector3.Cross(u, normal);
        int ci = Vert(c, normal, m);
        int first = V.Count;
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            Vert(c + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * r, normal, m);
        }
        for (int i = 0; i < seg; i++) FrontTri(ci, first + i, first + i + 1, normal);
    }

    /// <summary>Ucgeni verilen normale gore dogru sarimla ekler.</summary>
    public void FrontTri(int a, int b, int c, Vector3 normal)
    {
        Vector3 n = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
        if (Vector3.Dot(n, normal) >= 0f) Tri(a, b, c); else Tri(a, c, b);
    }

    /// <summary>Alcak poligonlu kure (enlem/boylam), olcekli.</summary>
    public void Sphere(Vector3 c, Vector3 radii, int seg, int rings, FlMat m, float squashBottom = 1f)
    {
        int start = V.Count;
        for (int j = 0; j <= rings; j++)
        {
            float v = j / (float)rings;
            float phi = v * Mathf.PI;
            float y = Mathf.Cos(phi);
            float rr = Mathf.Sin(phi);
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr);
                Vector3 p = new Vector3(d.x * radii.x, d.y * radii.y * (d.y < 0f ? squashBottom : 1f), d.z * radii.z);
                Vector3 n = new Vector3(d.x / radii.x, d.y / radii.y, d.z / radii.z).normalized;
                Vert(c + p, n, m);
            }
        }
        int row = seg + 1;
        for (int j = 0; j < rings; j++)
            for (int i = 0; i < seg; i++)
            {
                int a = start + j * row + i, b = a + row;
                Vector3 mid = (V[a] + V[b + 1]) * 0.5f - c;
                FrontTri(a, b, b + 1, mid);
                FrontTri(a, b + 1, a + 1, mid);
            }
    }

    /// <summary>Halka (torus) - kapi / hedef halkalari icin.</summary>
    public void Torus(Vector3 c, Quaternion rot, float R, float r, int seg, int tube, FlMat m)
    {
        int start = V.Count;
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            for (int j = 0; j <= tube; j++)
            {
                float b = j / (float)tube * Mathf.PI * 2f;
                Vector3 n = dir * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                Vert(c + rot * (dir * R + n * r), rot * n, m);
            }
        }
        int row = tube + 1;
        for (int i = 0; i < seg; i++)
            for (int j = 0; j < tube; j++)
            {
                int a = start + i * row + j, b = a + row;
                Vector3 nn = N[a];
                FrontTri(a, b, b + 1, nn);
                FrontTri(a, b + 1, a + 1, nn);
            }
    }

    public void Append(FlMeshBuilder o, Vector3 offset, Quaternion rot, float scale = 1f)
    {
        int baseIdx = V.Count;
        for (int i = 0; i < o.V.Count; i++)
        {
            V.Add(offset + rot * (o.V[i] * scale));
            N.Add(rot * o.N[i]);
            C.Add(o.C[i]);
            U.Add(o.U[i]);
        }
        for (int i = 0; i < o.T.Count; i++) T.Add(o.T[i] + baseIdx);
    }

    public Mesh ToMesh(string name)
    {
        Mesh mesh = new Mesh { name = name };
        if (V.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(V);
        mesh.SetNormals(N);
        mesh.SetColors(C);
        mesh.SetUVs(0, U);
        mesh.SetTriangles(T, 0, true);
        return mesh;
    }

    public void Clear() { V.Clear(); N.Clear(); C.Clear(); U.Clear(); T.Clear(); }
}

/// <summary>Garaj ucaklarinin disa aktarilmis 3D modeli (gzip'li "SDM2" bicimi).</summary>
public sealed class FlModel
{
    /// <summary>Tek parca model (yeni bicimde ilk istendiginde kurulur).</summary>
    public Mesh Mesh { get { if (_mesh == null && _raw != null) _mesh = FlSdm3.Merged(_raw, _path); return _mesh; } }
    public Vector4 TopRect, SideRect;
    public Texture2D TopDecal, SideDecal;
    /// <summary>Ucak olculeri (yalniz yeni bicimli ucaklarda).</summary>
    public FlPlaneSpec Spec;
    private Mesh _mesh;
    private byte[] _raw;
    private string _path;

    /// <summary>Hareketli parcalarina ayrilmis yeni kopya (cagiran yok eder: FlPlaneRig.Dispose).</summary>
    public List<FlPart> Parts() => FlSdm3.Parts(_raw, _path);

    /// <summary>Bellekten at (hangarda gezerken onceki ucak).</summary>
    public static void Evict(string resPath)
    {
        if (!Cache.TryGetValue(resPath, out FlModel m)) return;
        Cache.Remove(resPath);
        if (m._mesh != null) Object.Destroy(m._mesh);
        if (m._raw == null) return;
        if (m.TopDecal != null) Object.Destroy(m.TopDecal);
        if (m.SideDecal != null) Object.Destroy(m.SideDecal);
    }

    private static readonly Dictionary<string, FlModel> Cache = new Dictionary<string, FlModel>();

    public static FlModel Load(string resPath, bool withDecals)
    {
        if (Cache.TryGetValue(resPath, out FlModel cached) && (cached._raw != null || cached._mesh != null)) return cached;
        TextAsset ta = Resources.Load<TextAsset>(resPath);
        if (ta == null) { Debug.LogWarning("[Flight3D] Model bulunamadi: " + resPath); return null; }
        FlModel model = new FlModel();
        try
        {
            byte[] raw;
            using (MemoryStream src = new MemoryStream(ta.bytes))
            using (GZipStream gz = new GZipStream(src, CompressionMode.Decompress))
            using (MemoryStream dst = new MemoryStream())
            {
                gz.CopyTo(dst);
                raw = dst.ToArray();
            }
            model._path = resPath;
            if (FlSdm3.Is(raw)) { model._raw = raw; FlSdm3.Info(raw, model); withDecals = false; }
            else model._mesh = Decode(raw, resPath, out model.TopRect, out model.SideRect);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Flight3D] Model okunamadi " + resPath + ": " + e.Message);
            return null;
        }
        Resources.UnloadAsset(ta);
        if (withDecals)
        {
            model.TopDecal = Resources.Load<Texture2D>(resPath.Replace("_body", "_top"));
            model.SideDecal = Resources.Load<Texture2D>(resPath.Replace("_body", "_side"));
            if (model.TopDecal != null) model.TopDecal.wrapMode = TextureWrapMode.Clamp;
            if (model.SideDecal != null) model.SideDecal.wrapMode = TextureWrapMode.Clamp;
        }
        Cache[resPath] = model;
        return model;
    }

    private static Mesh Decode(byte[] raw, string name, out Vector4 topRect, out Vector4 sideRect)
    {
        using (BinaryReader br = new BinaryReader(new MemoryStream(raw)))
        {
            byte[] magic = br.ReadBytes(4);
            bool packed = magic.Length == 4 && magic[3] == '5';          // SDM5: ayni model, farklari yazilmis (Tools/Pack/repack.pl)
            if (magic.Length != 4 || magic[0] != 'S' || magic[1] != 'D' || magic[2] != 'M' || (magic[3] != '2' && !packed))
                throw new IOException("bad magic");
            int nm = br.ReadInt32();
            Color32[] mcol = new Color32[nm];
            Vector4[] mvec = new Vector4[nm];
            for (int i = 0; i < nm; i++)
            {
                byte r = br.ReadByte(), g = br.ReadByte(), b = br.ReadByte(), a = br.ReadByte();
                byte rough = br.ReadByte(), metal = br.ReadByte(), coat = br.ReadByte(), flags = br.ReadByte();
                mcol[i] = new Color32(r, g, b, a);
                mvec[i] = new Vector4(rough / 255f, metal / 255f, coat / 255f, flags);
            }
            Vector3 bmin = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            Vector3 bmax = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            topRect = new Vector4(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            sideRect = new Vector4(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            int nv = br.ReadInt32();
            int ni = br.ReadInt32();
            Vector3 ext = bmax - bmin;
            Vector3[] pos = new Vector3[nv];
            Vector3[] nrm = new Vector3[nv];
            Color32[] col = new Color32[nv];
            Vector4[] uv = new Vector4[nv];
            const float inv = 1f / 65535f;
            int at = (int)br.BaseStream.Position, qx = 0, qy = 0, qz = 0;
            sbyte qa = 0, qb = 0, qc = 0;
            int Delta(int plane, int i) { int d = raw[at + plane * nv + i] | raw[at + (plane + 1) * nv + i] << 8; return (d & 1) == 0 ? d >> 1 : -(d >> 1) - 1; }
            for (int i = 0; i < nv; i++)
            {
                int x, y, z;
                sbyte nx, ny, nz;
                byte m;
                if (packed)
                {
                    qx += Delta(0, i); qy += Delta(2, i); qz += Delta(4, i);
                    x = qx << 2; y = qy << 2; z = qz << 2;
                    unchecked
                    {
                        qa += (sbyte)raw[at + 6 * nv + i]; qb += (sbyte)raw[at + 7 * nv + i]; qc += (sbyte)raw[at + 8 * nv + i];
                    }
                    nx = qa; ny = qb; nz = qc;
                    m = raw[at + 9 * nv + i];
                }
                else
                {
                    x = br.ReadUInt16(); y = br.ReadUInt16(); z = br.ReadUInt16();
                    nx = br.ReadSByte(); ny = br.ReadSByte(); nz = br.ReadSByte();
                    m = br.ReadByte();
                }
                pos[i] = new Vector3(bmin.x + x * inv * ext.x, bmin.y + y * inv * ext.y, bmin.z + z * inv * ext.z);
                nrm[i] = new Vector3(nx, ny, nz).normalized;
                if (m >= nm) m = 0;
                col[i] = mcol[m];
                uv[i] = mvec[m];
            }
            int[] tri = new int[ni];
            if (packed)
            {
                int o = at + 10 * nv, seen = 0;
                for (int i = 0; i < ni; i++)
                {
                    int d = raw[o + i] | raw[o + ni + i] << 8;
                    tri[i] = d == 0 ? seen++ : seen - d;
                }
            }
            else if (nv <= 65535) { for (int i = 0; i < ni; i++) tri[i] = br.ReadUInt16(); }
            else { for (int i = 0; i < ni; i++) tri[i] = (int)br.ReadUInt32(); }

            Mesh mesh = new Mesh { name = name };
            if (nv > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = pos;
            mesh.normals = nrm;
            mesh.colors32 = col;
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0, true);
            return mesh;
        }
    }
}

/// <summary>Gunes, gokyuzu, sis ve ortak malzemeler. Saat dilimi (gunduz / altin saat / aksam) buradan secilir.</summary>
public static class FlEnv
{
    public enum TimeOfDay { Day, Golden, Dusk }

    public static Vector3 SunDir { get; private set; } = new Vector3(0.4f, 0.7f, 0.3f).normalized;
    public static Color SkyHorizon { get; private set; }
    public static Color Fog { get; private set; }

    private static Material _lit, _litBack, _overlay, _sky, _water;

    private static readonly int SunDirId = Shader.PropertyToID("_FlSunDir");
    private static readonly int SunColId = Shader.PropertyToID("_FlSunCol");
    private static readonly int SkyColId = Shader.PropertyToID("_FlSkyCol");
    private static readonly int HorColId = Shader.PropertyToID("_FlHorizonCol");
    private static readonly int GroundColId = Shader.PropertyToID("_FlGroundCol");
    private static readonly int FogColId = Shader.PropertyToID("_FlFogCol");
    private static readonly int FogParId = Shader.PropertyToID("_FlFogParams");
    private static readonly int ExpId = Shader.PropertyToID("_FlExposure");

    public static Shader LitShader => Load("Flight/FlightLit", "SmartDriver/FlightLit");

    private static Shader Load(string res, string name)
    {
        Shader s = Resources.Load<Shader>(res);
        if (s == null) s = Shader.Find(name);
        if (s == null)
        {
            Debug.LogError("[Flight3D] Golgelendirici yok: " + name);
            s = Shader.Find("Universal Render Pipeline/Unlit");
        }
        return s;
    }

    public static readonly int StudioId = Shader.PropertyToID("_FlStudio");

    public static void Apply(TimeOfDay tod)
    {
        Color sun, zen, hor, gnd, fog;
        float exposure = 1.0f, density = 0.000055f;
        switch (tod)
        {
            case TimeOfDay.Golden:
                SunDir = new Vector3(-0.62f, 0.26f, 0.42f).normalized;
                sun = new Color(2.6f, 1.75f, 1.05f);
                zen = new Color(0.16f, 0.32f, 0.62f);
                hor = new Color(0.98f, 0.70f, 0.48f);
                gnd = new Color(0.30f, 0.24f, 0.18f);
                fog = new Color(0.86f, 0.66f, 0.52f);
                density = 0.00007f;
                break;
            case TimeOfDay.Dusk:
                SunDir = new Vector3(-0.8f, 0.07f, 0.2f).normalized;
                sun = new Color(1.6f, 0.7f, 0.42f);
                zen = new Color(0.06f, 0.10f, 0.26f);
                hor = new Color(0.78f, 0.42f, 0.36f);
                gnd = new Color(0.10f, 0.09f, 0.12f);
                fog = new Color(0.42f, 0.30f, 0.34f);
                exposure = 1.25f;
                density = 0.00008f;
                break;
            default:
                SunDir = new Vector3(0.45f, 0.72f, 0.36f).normalized;
                sun = new Color(2.3f, 2.16f, 1.95f);
                zen = new Color(0.07f, 0.24f, 0.66f);
                hor = new Color(0.52f, 0.70f, 0.92f);
                gnd = new Color(0.18f, 0.21f, 0.16f);
                fog = new Color(0.56f, 0.70f, 0.88f);
                break;
        }
        SkyHorizon = hor;
        Fog = fog;
        Shader.SetGlobalVector(StudioId, Vector4.zero);            // parlak boya yansimasi: araba sahneleri kendisi acar
        Shader.SetGlobalVector(SunDirId, SunDir);
        Shader.SetGlobalVector(SunColId, sun);
        Shader.SetGlobalVector(SkyColId, zen);
        Shader.SetGlobalVector(HorColId, hor);
        Shader.SetGlobalVector(GroundColId, gnd);
        Shader.SetGlobalVector(FogColId, fog);
        Shader.SetGlobalVector(FogParId, new Vector4(density, 0.00035f, 400f, 0.97f));
        float lamps = tod == TimeOfDay.Day ? 0.35f : (tod == TimeOfDay.Golden ? 0.9f : 2.2f);
        if (!FlRender.HighQuality) lamps = Mathf.Max(lamps, 0.8f);
        Shader.SetGlobalVector(ExpId, new Vector4(exposure * (FlRender.HighQuality ? 0.95f : 1f), FlRender.HighQuality ? 0f : 1f, lamps, 0f));
        SunColor = sun;
        FlTextures.Bind();
    }

    public static Color SunColor { get; private set; } = Color.white;

    /// <summary>Tek yuzlu (arka yuz kirpilan) genel malzeme: arazi, binalar.</summary>
    public static Material Lit
    {
        get
        {
            if (_lit == null) { _lit = new Material(LitShader) { name = "FlLit" }; _lit.SetFloat("_Cull", (float)CullMode.Back); }
            return _lit;
        }
    }

    /// <summary>Cift yuzlu malzeme: ucak modelleri, agac yapraklari.</summary>
    public static Material LitTwoSided
    {
        get
        {
            if (_litBack == null) { _litBack = new Material(LitShader) { name = "FlLit2" }; _litBack.SetFloat("_Cull", (float)CullMode.Off); }
            return _litBack;
        }
    }

    private static Material _pave;

    /// <summary>Pist / apron kaplamasi: araziyle derinlik cakismasi olmasin diye hafif one cekilir.</summary>
    public static Material Pavement
    {
        get
        {
            if (_pave == null)
            {
                _pave = new Material(LitShader) { name = "FlPave" };
                _pave.SetFloat("_Cull", (float)CullMode.Back);
                _pave.SetFloat("_OffFactor", -1f);
                _pave.SetFloat("_OffUnits", -2f);
            }
            return _pave;
        }
    }

    /// <summary>Pist cizgileri gibi yuzeye yapisik katman (derinlik kaydirmali).</summary>
    public static Material Overlay
    {
        get
        {
            if (_overlay == null)
            {
                _overlay = new Material(LitShader) { name = "FlOverlay" };
                _overlay.SetFloat("_Cull", (float)CullMode.Back);
                _overlay.SetFloat("_OffFactor", -2f);
                _overlay.SetFloat("_OffUnits", -6f);
            }
            return _overlay;
        }
    }

    public static Material Water
    {
        get
        {
            if (_water == null) { _water = new Material(LitShader) { name = "FlWater" }; _water.SetFloat("_Cull", (float)CullMode.Back); }
            return _water;
        }
    }

    public static Material Sky
    {
        get
        {
            if (_sky == null) _sky = new Material(Load("Flight/FlightSky", "SmartDriver/FlightSky")) { name = "FlSky" };
            return _sky;
        }
    }

    private static Material _cloud, _foam;

    public static Material Foam
    {
        get
        {
            if (_foam == null) _foam = new Material(Load("Flight/FlightFoam", "SmartDriver/FlightFoam")) { name = "FlFoam" };
            return _foam;
        }
    }

    public static Material Cloud
    {
        get
        {
            if (_cloud == null)
            {
                _cloud = new Material(Load("Flight/FlightCloud", "SmartDriver/FlightCloud")) { name = "FlCloud" };
                _cloud.SetTexture("_PuffTex", FlTextures.Puff);
            }
            return _cloud;
        }
    }

    public static Material NewShadow() => new Material(Load("Flight/FlightShadow", "SmartDriver/FlightShadow")) { name = "FlShadow" };

    /// <summary>Parcacik malzemesi (FlParticles): saydam duman / buhar ya da toplamali alev / parlama. Cagiran yok eder.</summary>
    public static Material NewParticle(bool additive)
    {
        Material m = new Material(Load("Flight/FlightParticle", "SmartDriver/FlightParticle")) { name = additive ? "FlFire" : "FlSmoke" };
        m.SetTexture("_PuffTex", FlTextures.Puff);
        m.SetFloat("_Src", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_Dst", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_Additive", additive ? 1f : 0f);
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + (additive ? 20 : 10);
        return m;
    }

    public static Material NewModelMaterial(FlModel model)
    {
        Material m = new Material(LitShader) { name = "FlModel" };
        m.SetFloat("_Cull", (float)CullMode.Off);
        if (model != null)
        {
            if (model.TopDecal != null) m.SetTexture("_DecalTop", model.TopDecal);
            if (model.SideDecal != null) m.SetTexture("_DecalSide", model.SideDecal);
            m.SetVector("_TopRect", model.TopRect);
            m.SetVector("_SideRect", model.SideRect);
        }
        return m;
    }

    /// <summary>Mesh + malzeme ile yeni nesne.</summary>
    public static MeshRenderer Spawn(string name, Transform parent, Mesh mesh, Material mat, int sortingOrder = 0, bool castShadows = true)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = castShadows && FlRender.HighQuality ? ShadowCastingMode.On : ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.sortingOrder = sortingOrder;
        return r;
    }

    public static void ReleaseMaterials()
    {
        if (FlRender.InUse) return;      // yeni acilan 3D sahne ayni malzemeleri kullaniyor (eski sahne sonradan kapanir)
        if (_lit != null) Object.Destroy(_lit);
        if (_litBack != null) Object.Destroy(_litBack);
        if (_overlay != null) Object.Destroy(_overlay);
        if (_water != null) Object.Destroy(_water);
        if (_sky != null) Object.Destroy(_sky);
        if (_pave != null) Object.Destroy(_pave);
        if (_cloud != null) Object.Destroy(_cloud);
        if (_foam != null) Object.Destroy(_foam);
        _lit = _litBack = _overlay = _water = _sky = _pave = _cloud = _foam = null;
    }
}

/// <summary>
/// Gercek 3D goruntu kurulumu: URP Universal Renderer (editor scripti FlightRendererSetup hazirlar), gunes isigi +
/// yumusak golgeler, son isleme (ACES ton esleme, parlama, renk ayari, vinyet), MSAA + SMAA kenar yumusatma.
/// Renderer yoksa (eski proje ayari) 2D renderer ile calisir, golgeler yerine duzlem golge kullanilir.
/// </summary>
public static class FlRender
{
    public static bool HighQuality { get; private set; }
    private static int _index = -2;

    public static int RendererIndex
    {
        get
        {
            if (_index != -2) return _index;
            _index = -1;
            TextAsset t = Resources.Load<TextAsset>("Flight/FlightRendererIndex");
            if (t != null && int.TryParse(t.text.Trim(), out int v) && v > 0) _index = v;
            return _index;
        }
    }

    /// <summary>Tum oyun icin doku kalitesi: tam cozunurluk + anizotropik filtre (dusuk kalite seviyesinde dokular yarim boyuta iniyordu).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void BootQuality()
    {
        QualitySettings.globalTextureMipmapLimit = 0;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
    }

    /// <summary>Ucus kamerasini ayarlar; kamera olusturulduktan hemen sonra, dunya kurulmadan once cagrilir.</summary>
    public static void SetupCamera(Camera cam)
    {
        _users++;            // her kamera bir kullanici; Release ile duser (eski sahne yenisinden sonra kapanabilir)
        HighQuality = false;
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        int idx = RendererIndex;
        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (data != null && idx > 0 && urp != null)
        {
            data.SetRenderer(idx);
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.renderShadows = true;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            // netlik: kenar yumusatma 4x ve tam cozunurluk (dusuk ayarda ucak ve cevresi piksel piksel gorunuyordu)
            if (urp.msaaSampleCount < 4) urp.msaaSampleCount = 4;
            if (urp.renderScale < 1f) urp.renderScale = 1f;
            // golgeler: daha kisa mesafe + yakina sikisik kademeler = ucak, araclar ve insanlarda keskin, titremeyen golge;
            // guclu cihazlarda 4096 golge haritasi. Sapma (bias) dusuk: golge nesneden kopmaz.
            urp.shadowDistance = 1500f;
            urp.shadowCascadeCount = 4;
            urp.cascade4Split = new Vector3(0.03f, 0.1f, 0.32f);
            bool strong = SystemInfo.systemMemorySize >= 5500 || Application.isEditor;
            TrySet(urp, "mainLightShadowmapResolution", strong ? 4096 : 2048);
            TrySet(urp, "shadowDepthBias", 0.55f);
            TrySet(urp, "shadowNormalBias", 0.45f);
            TrySet(urp, "supportsSoftShadows", true);
            TrySet(urp, "softShadowQuality", strong ? 3 : 2);
            HighQuality = true;
        }
        else
        {
            cam.allowHDR = false;
            Debug.Log("[Flight3D] 3D renderer bulunamadi (Smart Driver > Developer > Setup 3D Flight Renderer). dusuk kalitede calisiyor.");
        }
    }

    /// <summary>Gunes isigi (golge kaynagi) ve son isleme hacmi.</summary>
    public static void SetupScene(Transform parent, FlEnv.TimeOfDay tod)
    {
        if (!HighQuality) return;
        GameObject lg = new GameObject("Sun");
        lg.transform.SetParent(parent, false);
        Light l = lg.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = Color.white;
        l.intensity = 1f;
        l.shadows = LightShadows.Soft;
        l.shadowStrength = tod == FlEnv.TimeOfDay.Dusk ? 0.66f : 0.86f;
        l.shadowBias = 0.5f;
        l.shadowNormalBias = 0.45f;
        UniversalAdditionalLightData ld = l.GetUniversalAdditionalLightData();
        if (ld != null) TrySet(ld, "softShadowQuality", 3);
        lg.transform.rotation = Quaternion.LookRotation(-FlEnv.SunDir);
        RenderSettings.sun = l;
        RenderSettings.fog = false;

        GameObject vg = new GameObject("PostFX");
        vg.transform.SetParent(parent, false);
        Volume v = vg.AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = 10f;
        VolumeProfile prof = ScriptableObject.CreateInstance<VolumeProfile>();
        Tonemapping tm = prof.Add<Tonemapping>(true);
        tm.mode.Override(TonemappingMode.ACES);
        Bloom bloom = prof.Add<Bloom>(true);
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(tod == FlEnv.TimeOfDay.Day ? 0.55f : 0.9f);
        bloom.scatter.Override(0.68f);
        bloom.highQualityFiltering.Override(false);
        ColorAdjustments ca = prof.Add<ColorAdjustments>(true);
        ca.postExposure.Override(tod == FlEnv.TimeOfDay.Dusk ? 0.35f : 0.15f);
        ca.contrast.Override(14f);
        ca.saturation.Override(tod == FlEnv.TimeOfDay.Day ? 12f : 6f);
        Vignette vig = prof.Add<Vignette>(true);
        vig.intensity.Override(0.2f);
        vig.smoothness.Override(0.45f);
        WhiteBalance wb = prof.Add<WhiteBalance>(true);
        wb.temperature.Override(tod == FlEnv.TimeOfDay.Day ? 4f : 12f);
        v.sharedProfile = prof;
        vg.AddComponent<FlProfileOwner>().Profile = prof;
    }

    /// <summary>
    /// URP surumune gore setter'i olmayabilen ayarlar icin guvenli atama (ozellik ya da m_ alani, enum donusumu ile).
    /// Bulamazsa sessizce gecer: derleme hicbir URP surumunde bozulmaz.
    /// </summary>
    private static void TrySet(object target, string name, object value)
    {
        if (target == null) return;
        try
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            System.Type t = target.GetType();
            System.Reflection.PropertyInfo p = t.GetProperty(name, F);
            if (p != null && p.CanWrite && p.GetSetMethod(true) != null)
            {
                p.SetValue(target, Convert(value, p.PropertyType));
                return;
            }
            string field = "m_" + char.ToUpperInvariant(name[0]) + name.Substring(1);
            System.Reflection.FieldInfo f = t.GetField(field, F);
            if (f != null) f.SetValue(target, Convert(value, f.FieldType));
        }
        catch (System.Exception) { }
    }

    private static object Convert(object v, System.Type to)
    {
        if (to.IsEnum) return System.Enum.ToObject(to, System.Convert.ToInt32(v));
        if (to == typeof(float)) return System.Convert.ToSingle(v);
        if (to == typeof(int)) return System.Convert.ToInt32(v);
        if (to == typeof(bool)) return System.Convert.ToBoolean(v);
        return v;
    }

    /// <summary>Her SetupScene icin bir kez cagrilir. Tekrar oynada yeni oyun eskisi silinmeden kurulur; eskisinin
    /// kapanisi yenisinin goruntu efektlerini silmesin diye sayilir, profil kendi sahne nesnesiyle birlikte silinir.</summary>
    public static void Release()
    {
        if (_users > 0) _users--;
        if (_users == 0) HighQuality = false;
    }

    private static int _users;
    public static bool InUse => _users > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetUsers() => _users = 0;
}

/// <summary>Kodla uretilen efekt profilini kendi sahne nesnesiyle birlikte siler.</summary>
public sealed class FlProfileOwner : MonoBehaviour
{
    public VolumeProfile Profile;
    private void OnDestroy() { if (Profile != null) Destroy(Profile); }
}

/// <summary>Kodla uretilen, tekrarlanabilir (seamless) ve mipmapli dokular: zemin detayi, su dalgasi, bulut pufu.</summary>
public static class FlTextures
{
    private static Texture2D _detail, _water, _puff;

    public static Texture2D Detail { get { if (_detail == null) _detail = MakeDetail(512); return _detail; } }
    public static Texture2D Water { get { if (_water == null) _water = MakeWater(256); return _water; } }
    public static Texture2D Puff { get { if (_puff == null) _puff = MakePuff(256); return _puff; } }

    public static void Bind()
    {
        Shader.SetGlobalTexture("_FlDetail", Detail);
        Shader.SetGlobalTexture("_FlWaterN", Water);
    }

    private static uint Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }

    private static float Rand(int x, int y, int seed) => (Hash(x, y, seed) & 0xFFFFFF) / 16777215f;

    /// <summary>Periyodik deger gurultusu (period hucre sayisi).</summary>
    private static float PNoise(float x, float y, int period, int seed)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi;
        float u = fx * fx * (3f - 2f * fx), v = fy * fy * (3f - 2f * fy);
        int x0 = ((xi % period) + period) % period, y0 = ((yi % period) + period) % period;
        int x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
        float a = Rand(x0, y0, seed), b = Rand(x1, y0, seed), c = Rand(x0, y1, seed), d = Rand(x1, y1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
    }

    private static float Fbm(float x, float y, int basePeriod, int octaves, int seed, float gain = 0.5f)
    {
        float s = 0f, amp = 1f, norm = 0f;
        int per = basePeriod;
        float f = 1f;
        for (int o = 0; o < octaves; o++)
        {
            s += PNoise(x * f, y * f, per, seed + o * 17) * amp;
            norm += amp;
            amp *= gain; f *= 2f; per *= 2;
        }
        return s / norm;
    }

    private static Texture2D NewTex(int n, string name)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = name };
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Trilinear;
        t.anisoLevel = 8;
        return t;
    }

    private static Texture2D MakeDetail(int n)
    {
        float[] hf = new float[n * n];
        float[] hm = new float[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)n, v = y / (float)n;
                hf[y * n + x] = Fbm(u * 32f, v * 32f, 32, 4, 11, 0.55f);
                hm[y * n + x] = Fbm(u * 6f, v * 6f, 6, 5, 23, 0.5f);
            }
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int xl = (x + n - 1) % n, xr = (x + 1) % n, yd = (y + n - 1) % n, yu = (y + 1) % n;
                float h(int xx, int yy) => hf[yy * n + xx] * 0.7f + hm[yy * n + xx] * 0.3f;
                float dx = (h(xr, y) - h(xl, y)) * 6f;
                float dy = (h(x, yu) - h(x, yd)) * 6f;
                float r = hf[y * n + x], g = hm[y * n + x];
                px[y * n + x] = new Color32(
                    (byte)Mathf.Clamp(r * 255f, 0f, 255f),
                    (byte)Mathf.Clamp(g * 255f, 0f, 255f),
                    (byte)Mathf.Clamp((0.5f - dx) * 255f, 0f, 255f),
                    (byte)Mathf.Clamp((0.5f - dy) * 255f, 0f, 255f));
            }
        Texture2D t = NewTex(n, "FlDetail");
        t.SetPixels32(px);
        t.Apply(true, true);
        return t;
    }

    private static Texture2D MakeWater(int n)
    {
        // periyodik fBm yukseklik alani + iki egik dalga: duzenli kafes deseni olusmaz
        float[] hgt = new float[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)n, v = y / (float)n;
                float f = Fbm(u * 4f, v * 4f, 4, 5, 51, 0.52f);
                float w = Mathf.Sin((u * 3f + v * 1f) * Mathf.PI * 2f + f * 3f) * 0.18f + Mathf.Sin((u * -1f + v * 4f) * Mathf.PI * 2f + f * 2.4f) * 0.12f;
                hgt[y * n + x] = f + w;
            }
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int xl = (x + n - 1) % n, xr = (x + 1) % n, yd = (y + n - 1) % n, yu = (y + 1) % n;
                float dx = (hgt[y * n + xr] - hgt[y * n + xl]) * n * 0.045f;
                float dy = (hgt[yu * n + x] - hgt[yd * n + x]) * n * 0.045f;
                float crest = Mathf.Clamp01((hgt[y * n + x] - 0.62f) * 4f);
                px[y * n + x] = new Color32(
                    (byte)Mathf.Clamp(128f - dx * 127f, 0f, 255f),
                    (byte)Mathf.Clamp(128f - dy * 127f, 0f, 255f),
                    (byte)(crest * 255f),
                    255);
            }
        Texture2D t = NewTex(n, "FlWaterN");
        t.SetPixels32(px);
        t.Apply(true, true);
        return t;
    }

    /// <summary>2x2 atlas: dort farkli kabarik bulut pufu (beyaz, yumusak kenar).</summary>
    private static Texture2D MakePuff(int n)
    {
        int h = n / 2;
        Color32[] px = new Color32[n * n];
        for (int cell = 0; cell < 4; cell++)
        {
            int ox = (cell % 2) * h, oy = (cell / 2) * h;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < h; x++)
                {
                    float u = (x + 0.5f) / h * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                    float ang = Mathf.Atan2(v, u);
                    float wob = 0.78f + 0.14f * Mathf.Sin(ang * (3 + cell) + cell) + 0.08f * Mathf.Sin(ang * (7 + cell));
                    float d = Mathf.Sqrt(u * u + v * v) / wob;
                    float nz = Fbm(x / (float)h * 4f + cell * 7f, y / (float)h * 4f, 64, 4, 101 + cell, 0.55f);
                    float a = Mathf.Clamp01((1f - d) * 2.2f + (nz - 0.5f) * 1.4f);
                    a = a * a * (3f - 2f * a);
                    float shade = Mathf.Clamp01(0.75f + 0.5f * (nz - 0.5f) + 0.2f * v);
                    px[(oy + y) * n + ox + x] = new Color32((byte)(shade * 255f), (byte)(shade * 255f), (byte)(shade * 255f), (byte)(a * 255f));
                }
        }
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, true, false) { name = "FlPuff" };
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Trilinear;
        t.SetPixels32(px);
        t.Apply(true, true);
        return t;
    }
}
