using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Uzay, volkan ve buz temalarinin ortak gorsel araclari: yuzey golgelendiricilerinin gurultu dokusu, yola uzaklik
/// haritasi, yumusak isik lekeleri, havada suzulen parcaciklar ve koseli kaya / cam modelleri.
/// </summary>
public sealed partial class CarWorld3D
{
    private static readonly int NoiseId = Shader.PropertyToID("_ThemeNoise"), DistId = Shader.PropertyToID("_ThemeDist"), DistStId = Shader.PropertyToID("_ThemeDistST");
    private static Texture2D _noise;
    private readonly List<Object> _art = new List<Object>();      // bu dunyanin malzeme ve dokulari (yok edilir)
    private float[] _in;                                          // yolun icinde kenara uzaklik (hucre)

    // ------------------------------------------------------------------ dokular
    /// <summary>Dikissiz 512'lik doku: hucre kenari, hucre rastgelesi, iri ve ince gurultu. Bir kez uretilir (sabit sonuc).</summary>
    private static Texture2D Noise()
    {
        if (_noise != null) return _noise;
        const int S = 512, G = 10;
        Color32[] px = new Color32[S * S];
        float H(int x, int y, int k)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + k * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }
        float Value(float u, float v, int n, int k)
        {
            float x = u * n, y = v * n;
            int i = (int)x, j = (int)y;
            float fx = x - i, fy = y - j;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int i1 = (i + 1) % n, j1 = (j + 1) % n;
            i %= n; j %= n;
            return Mathf.Lerp(Mathf.Lerp(H(i, j, k), H(i1, j, k), fx), Mathf.Lerp(H(i, j1, k), H(i1, j1, k), fx), fy);
        }
        Parallel.For(0, S, y =>
        {
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S, v = y / (float)S, gx = u * G, gy = v * G;
                int ci = (int)gx, cj = (int)gy;
                float fx = gx - ci, fy = gy - cj, best = 9f, mx = 0f, my = 0f;
                int bi = 0, bj = 0;
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        int a = (ci + i + G) % G, b = (cj + j + G) % G;
                        float rx = i + 0.12f + 0.76f * H(a, b, 1) - fx, ry = j + 0.12f + 0.76f * H(a, b, 2) - fy, d = rx * rx + ry * ry;
                        if (d < best) { best = d; mx = rx; my = ry; bi = i; bj = j; }
                    }
                float edge = 9f;
                for (int j = -2; j <= 2; j++)
                    for (int i = -2; i <= 2; i++)
                    {
                        if (i == 0 && j == 0) continue;
                        int a = (ci + bi + i + G * 2) % G, b = (cj + bj + j + G * 2) % G;
                        float rx = bi + i + 0.12f + 0.76f * H(a, b, 1) - fx, ry = bj + j + 0.12f + 0.76f * H(a, b, 2) - fy;
                        float dx = rx - mx, dy = ry - my, l = Mathf.Sqrt(dx * dx + dy * dy);
                        if (l > 1e-4f) edge = Mathf.Min(edge, ((mx + rx) * dx + (my + ry) * dy) * 0.5f / l);
                    }
                float big = Value(u, v, 6, 3) * 0.5f + Value(u, v, 13, 4) * 0.27f + Value(u, v, 29, 5) * 0.15f + Value(u, v, 61, 6) * 0.08f;
                float fine = Value(u, v, 23, 7) * 0.45f + Value(u, v, 47, 8) * 0.3f + Value(u, v, 97, 9) * 0.25f;
                px[y * S + x] = new Color32((byte)(Mathf.Clamp01(edge * 2f) * 255f), (byte)(H((ci + bi + G) % G, (cj + bj + G) % G, 10) * 255f), (byte)(big * 255f), (byte)(fine * 255f));
            }
        });
        _noise = new Texture2D(S, S, TextureFormat.RGBA32, true, true) { name = "ThemeNoise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 2, hideFlags = HideFlags.DontSave };
        _noise.SetPixels32(px);
        _noise.Apply(true, true);
        return _noise;
    }

    /// <summary>Hucre merkezinde yola isaretli uzaklik (hucre): disarida arti, yolda eksi.</summary>
    private float Signed(int i, int j)
    {
        int k = Idx(Mathf.Clamp(i, 0, _nx - 1), Mathf.Clamp(j, 0, _ny - 1));
        return _road[k] ? 0.5f - _in[k] : _dist[k] - 0.5f;
    }

    /// <summary>Yuzey golgelendiricilerine gurultu dokusunu ve bu bolumun yol haritasini verir.</summary>
    private void BindSurface()
    {
        _in = new float[_nx * _ny];
        DistanceField(_in, false);
        byte[] px = new byte[_nx * _ny];
        for (int j = 0; j < _ny; j++)
            for (int i = 0; i < _nx; i++)
            {
                float s = Signed(i, j) * 0.4f + (Signed(i - 1, j) + Signed(i + 1, j) + Signed(i, j - 1) + Signed(i, j + 1)) * 0.15f;
                px[Idx(i, j)] = (byte)Mathf.Clamp(Mathf.RoundToInt((0.5f + s / 40f) * 255f), 0, 255);
            }
        Texture2D t = new Texture2D(_nx, _ny, TextureFormat.R8, false, true) { name = "RoadDist", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        t.LoadRawTextureData(px);
        t.Apply(false, true);
        _art.Add(t);
        Shader.SetGlobalTexture(NoiseId, Noise());
        Shader.SetGlobalTexture(DistId, t);
        Shader.SetGlobalVector(DistStId, new Vector4(1f / ((X1 - X0) * K), 1f / ((Y1 - Y0) * K), -X0 / (X1 - X0), -Y0 / (Y1 - Y0)));
    }

    /// <summary>Resources/Car3D altindaki golgelendiriciden malzeme; bulunamazsa null.</summary>
    private Material Art(string shader)
    {
        Shader sh = Resources.Load<Shader>("Car3D/" + shader);
        if (sh == null) return null;
        Material m = new Material(sh) { name = shader };
        _art.Add(m);
        return m;
    }

    private void ArtCleanup()
    {
        for (int i = 0; i < _art.Count; i++) if (_art[i] != null) Destroy(_art[i]);
        _art.Clear();
    }

    // ------------------------------------------------------------------ isik lekesi ve parcacik
    /// <summary>Verilen eksenlerde disa dogru sonen isik lekesi (ThemeGlow).</summary>
    private static void Glow(FlMeshBuilder b, Vector3 c, Vector3 right, Vector3 up, Color32 col, float alpha)
    {
        col.a = (byte)(Mathf.Clamp01(alpha) * 255f);
        int s = b.V.Count;
        for (int k = 0; k < 4; k++)
        {
            float x = k == 0 || k == 1 ? -1f : 1f, y = k == 0 || k == 3 ? -1f : 1f;
            b.V.Add(c + right * x + up * y); b.N.Add(Vector3.up); b.C.Add(col); b.U.Add(new Vector4(x, y, 0f, 0f));
        }
        b.Tri(s, s + 1, s + 2); b.Tri(s, s + 2, s + 3);
    }

    private static void GlowFlat(FlMeshBuilder b, Vector3 c, float r, Color32 col, float alpha) => Glow(b, c, Vector3.right * r, Vector3.forward * r, col, alpha);

    private void SpawnGlow(string name, FlMeshBuilder b, Transform parent = null)
    {
        Material m = b.Count > 0 ? Art("ThemeGlow") : null;
        if (m == null) return;
        MeshRenderer r = Spawn(name, b, m, false);
        if (parent != null) r.transform.SetParent(parent, false);
    }

    /// <summary>Kutunun icinde surekli dolasan parcaciklar. size: boyut, irilesme, goz kirpma, kenar sertligi.</summary>
    private void Drift(string name, int count, Vector3 min, Vector3 box, Vector3 vel, float sway, Vector4 size, Color col, bool additive)
    {
        Material m = Art("ThemeDrift");
        if (m == null) return;
        m.SetColor("_Color", col);
        m.SetVector("_Min", min);
        m.SetVector("_Box", box);
        m.SetVector("_Vel", new Vector4(vel.x, vel.y, vel.z, sway));
        m.SetVector("_Size", size);
        if (additive) m.SetFloat("_Dst", (float)BlendMode.One);
        FlMeshBuilder b = new FlMeshBuilder();
        for (int k = 0; k < count; k++)
        {
            Vector3 p = new Vector3(R01(), R01(), R01());
            float s = Rr(0.6f, 1.4f), ph = R01();
            int v = b.V.Count;
            for (int q = 0; q < 4; q++)
            {
                b.V.Add(p); b.N.Add(Vector3.up); b.C.Add(new Color32(255, 255, 255, 255));
                b.U.Add(new Vector4(q < 2 ? -1f : 1f, q == 0 || q == 3 ? -1f : 1f, s, ph));
            }
            b.Tri(v, v + 1, v + 2); b.Tri(v, v + 2, v + 3);
        }
        MeshRenderer r = Spawn(name, b, m, false);
        r.GetComponent<MeshFilter>().sharedMesh.bounds = new Bounds(min + box * 0.5f, box + Vector3.one * 4f);
    }

    // ------------------------------------------------------------------ koseli modeller
    private static void Facet(FlMeshBuilder b, Vector3 p, Vector3 q, Vector3 r, Vector3 outward, FlMat m)
    {
        Vector3 n = Vector3.Cross(q - p, r - p).normalized;
        if (Vector3.Dot(n, outward) < 0f) { Vector3 t = q; q = r; r = t; n = -n; }
        int i = b.Vert(p, n, m); b.Vert(q, n, m); b.Vert(r, n, m);
        b.Tri(i, i + 1, i + 2);
    }

    /// <summary>
    /// Duz yuzeyli, duzensiz kaya. Ustu 'top', yanlari 'side' rengindedir; ember &gt; 0 ise lav duzeyine yakin
    /// yuzler asagidan kizil isik alir.
    /// </summary>
    private void Rock(FlMeshBuilder b, Vector3 c, Vector3 r, Color32 side, Color32 top, float ember = 0f, int seg = 7, int rings = 4)
    {
        Vector3[,] p = new Vector3[rings + 1, seg + 1];
        float ph = R01() * 6.28f;
        for (int j = 0; j <= rings; j++)
            for (int i = 0; i < seg; i++)
            {
                float phi = Mathf.PI * j / rings, a = ph + (i + (j & 1) * 0.5f) * Mathf.PI * 2f / seg, k = j == 0 || j == rings ? 0.95f : Rr(0.8f, 1.16f);
                p[j, i] = c + Vector3.Scale(new Vector3(Mathf.Cos(a) * Mathf.Sin(phi), Mathf.Cos(phi), Mathf.Sin(a) * Mathf.Sin(phi)) * k, r);
                if (j == 0 || j == rings) p[j, i] = i == 0 ? p[j, i] : p[j, 0];
            }
        for (int j = 0; j <= rings; j++) p[j, seg] = p[j, 0];
        for (int j = 0; j < rings; j++)
            for (int i = 0; i < seg; i++)
            {
                Vector3 a = p[j, i], a1 = p[j, i + 1], d = p[j + 1, i], d1 = p[j + 1, i + 1];
                if ((j & 1) == 0) { Face(a, d, d1); Face(a, d1, a1); } else { Face(a, d, a1); Face(a1, d, d1); }
            }
        void Face(Vector3 u, Vector3 v, Vector3 w)
        {
            Vector3 n = Vector3.Cross(v - u, w - u);
            if (n.sqrMagnitude < 1e-8f) return;
            Vector3 mid = (u + v + w) / 3f, o = mid - c;
            n = Vector3.Dot(n, o) < 0f ? -n.normalized : n.normalized;
            Color32 col = FlMat.Mix(side, top, Mathf.InverseLerp(0.15f, 0.85f, n.y));
            col = FlMat.Mix(col, new Color32(0, 0, 0, 255), Rr(0f, 0.16f));
            if (ember > 0f) col = FlMat.Mix(col, new Color32(206, 66, 20, 255), 0.8f * ember * Mathf.InverseLerp(0f, -2.6f, mid.y) * Mathf.InverseLerp(0.8f, 0f, n.y));
            Facet(b, u, v, w, o, new FlMat(col, 0.9f));
        }
    }

    /// <summary>Kat kat, uclari sivri cam agaci; snow: dallarda kar.</summary>
    private void Fir(FlMeshBuilder props, FlMeshBuilder plants, Vector3 p, float h, Color32 leaf, bool snow)
    {
        float r = h * 0.3f, ph = R01() * 6.28f;
        props.Cylinder(p, p + Vector3.up * h * 0.25f, h * 0.035f, h * 0.03f, 7, new FlMat(92, 66, 48, 0.9f));
        const int tiers = 5;
        for (int k = 0; k < tiers; k++)
        {
            float u = k / (float)tiers, y0 = h * (0.12f + u * 0.68f), y1 = y0 + h * (0.34f - u * 0.1f), rr = r * (1f - u * 0.78f);
            Color32 c = FlMat.Mix(FlMat.Mix(leaf, new Color32(10, 34, 38, 255), 0.35f - u * 0.35f), new Color32(150, 190, 150, 255), u * 0.16f);
            Tier(plants, p, y0, y1, rr, ph + k * 0.7f, new FlMat(c, 0.85f, 0f, 0f, FlMat.Plant));
            if (snow) Tier(plants, p, Mathf.Lerp(y0, y1, 0.3f), y1 + h * 0.015f, rr * 0.77f, ph + k * 0.7f, new FlMat(228, 236, 248, 0.8f, 0f, 0f, FlMat.Plant));
        }
    }

    private static void Tier(FlMeshBuilder b, Vector3 p, float y0, float y1, float r, float ph, FlMat m)
    {
        const int n = 16;
        Vector3 tip = p + Vector3.up * y1;
        Vector3 At(int i)
        {
            float a = ph + i * Mathf.PI * 2f / n;
            bool o = (i & 1) == 0;
            return p + new Vector3(Mathf.Cos(a) * r * (o ? 1f : 0.7f), o ? y0 : Mathf.Lerp(y0, y1, 0.16f), Mathf.Sin(a) * r * (o ? 1f : 0.7f));
        }
        for (int i = 0; i < n; i++)
        {
            Vector3 a = At(i), c = At(i + 1);
            Facet(b, a, tip, c, (a + c) * 0.5f - p + Vector3.up * 0.2f, m);
        }
    }

    private static float Smooth(float a, float b, float x)
    {
        x = Mathf.Clamp01((x - a) / (b - a));
        return x * x * (3f - 2f * x);
    }

    private float Hash2(int i, int j)
    {
        float s = Mathf.Sin(i * 12.9898f + j * 78.233f) * 43758.5453f;
        return s - Mathf.Floor(s);
    }
}
