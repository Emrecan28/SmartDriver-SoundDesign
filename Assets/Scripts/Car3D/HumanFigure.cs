using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kodla kurulan 3D insan (yaya, taksi yolcusu). Yuvarlak hatli govde, dizden ve dirsekten bukulen uzuvlar, yuz, sac
/// ve aksesuar. Birim metre; ayak tabani yerel y = 0, yuzu +z. Mesh'ler gorunuse gore paylasilir (bir kez cizilir).
/// </summary>
public sealed class HumanFigure
{
    public enum Look { Man, Woman, Child, Elder, Business, Tourist }
    public const int LookCount = 6;

    public readonly Transform Root;
    /// <summary>Bir tam adimda (tek ayak) alinan yol, metre.</summary>
    public readonly float Stride;
    public readonly float Height;

    private readonly Transform _body, _head;
    private readonly Transform[] _hip = new Transform[2], _knee = new Transform[2], _shoulder = new Transform[2], _elbow = new Transform[2];
    private readonly float _hipY, _seed;
    private readonly Look _look;

    private const float HipY = 0.86f, Thigh = 0.42f, ShoulderY = 1.37f, UpperArm = 0.27f;

    private static readonly Color32[] Tops =
    {
        new Color32(52, 120, 214, 255), new Color32(226, 78, 88, 255), new Color32(66, 168, 110, 255), new Color32(246, 178, 52, 255),
        new Color32(238, 238, 232, 255), new Color32(136, 92, 190, 255), new Color32(240, 128, 58, 255), new Color32(60, 172, 184, 255)
    };
    private static readonly Color32[] Bottoms = { new Color32(46, 58, 92, 255), new Color32(74, 74, 82, 255), new Color32(120, 100, 76, 255), new Color32(38, 40, 48, 255) };
    private static readonly Color32[] Skins = { new Color32(244, 204, 170, 255), new Color32(220, 172, 132, 255), new Color32(166, 116, 80, 255), new Color32(112, 78, 54, 255) };
    private static readonly Color32[] Hairs = { new Color32(52, 34, 24, 255), new Color32(24, 20, 18, 255), new Color32(146, 92, 46, 255), new Color32(214, 170, 92, 255) };

    // paylasilan parcalar: anahtar = gorunus + renkler
    private static readonly Dictionary<string, Mesh> Parts = new Dictionary<string, Mesh>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Parts.Clear();

    /// <summary>variant: renkleri ve sac / ten secimini belirler (ayni sayi hep ayni kisi).</summary>
    public static HumanFigure Create(Transform parent, Look look, int variant, float scale = 1f) => new HumanFigure(parent, look, variant, scale);

    private HumanFigure(Transform parent, Look look, int variant, float scale)
    {
        _look = look;
        _seed = variant * 1.7f;
        float k = scale * (look == Look.Child ? 0.72f : look == Look.Elder ? 0.95f : 1f);
        Height = 1.78f * k;
        Stride = 0.72f * k * (look == Look.Elder ? 0.72f : 1f);
        _hipY = HipY;
        int v = Mathf.Abs(variant);
        FlMat top = new FlMat(look == Look.Business ? new Color32(44, 50, 66, 255) : Tops[v % Tops.Length], 0.75f);
        FlMat bottom = new FlMat(look == Look.Business ? new Color32(36, 42, 56, 255) : Bottoms[(v / 3) % Bottoms.Length], 0.8f);
        FlMat skin = new FlMat(Skins[(v / 2) % Skins.Length], 0.65f);
        FlMat hair = new FlMat(look == Look.Elder ? new Color32(214, 214, 218, 255) : Hairs[(v / 2 + v) % Hairs.Length], 0.85f);
        FlMat shoe = new FlMat(look == Look.Child || look == Look.Tourist ? new Color32(240, 240, 240, 255) : new Color32(36, 32, 32, 255), 0.6f);
        FlMat accent = new FlMat(Tops[(v + 3) % Tops.Length], 0.7f);
        string key = (int)look + "_" + v % 24 + "_";

        Root = new GameObject("Human").transform;
        Root.SetParent(parent, false);
        Root.localScale = Vector3.one * k;
        _body = Joint(Root, "Body", new Vector3(0f, _hipY, 0f));
        Part(_body, key + "torso", b => Torso(b, look, top, bottom, skin, accent));
        _head = Joint(_body, "Head", new Vector3(0f, 1.52f - HipY, 0.005f));
        Part(_head, key + "head", b => HeadMesh(b, look, skin, hair, accent));

        bool skirt = look == Look.Woman, shorts = look == Look.Child || look == Look.Tourist, sleeve = look == Look.Business || look == Look.Elder;
        for (int s = 0; s < 2; s++)
        {
            float x = s == 0 ? -1f : 1f;
            _hip[s] = Joint(_body, "Hip", new Vector3(x * 0.088f, 0f, 0f));
            Part(_hip[s], key + "thigh", b => Limb(b, Thigh, 0.088f, 0.062f, skirt ? skin : bottom));
            _knee[s] = Joint(_hip[s], "Knee", new Vector3(0f, -Thigh, 0f));
            Part(_knee[s], key + "shin", b => Shin(b, skirt || shorts ? skin : bottom, shoe));
            _shoulder[s] = Joint(_body, "Shoulder", new Vector3(x * 0.2f, ShoulderY - HipY, 0f));
            Part(_shoulder[s], key + "arm", b => Limb(b, UpperArm, 0.058f, 0.046f, top));
            _elbow[s] = Joint(_shoulder[s], "Elbow", new Vector3(0f, -UpperArm, 0f));
            bool bag = s == 1 && (look == Look.Business || look == Look.Woman);
            Part(_elbow[s], key + "fore" + (bag ? "b" : ""), b => Forearm(b, sleeve ? top : skin, skin, bag ? (look == Look.Business ? new FlMat(92, 58, 34, 0.5f) : accent) : (FlMat?)null));
        }
        Stand(0f);
    }

    // ------------------------------------------------------------------ hareket
    /// <summary>Yurur: dist baslangictan beri alinan yol (m); ayaklar yerde kaymaz.</summary>
    public void Walk(float dist, float sway = 1f)
    {
        float ph = dist / Stride * Mathf.PI;
        float amp = 27f;
        for (int s = 0; s < 2; s++)
        {
            float p = ph + s * Mathf.PI, sw = Mathf.Sin(p);
            _hip[s].localRotation = Quaternion.Euler(amp * sw - 3f, 0f, 0f);
            _knee[s].localRotation = Quaternion.Euler(6f + 46f * Mathf.Max(0f, -Mathf.Cos(p)), 0f, 0f);
            _shoulder[s].localRotation = Quaternion.Euler(-amp * 0.85f * sw * sway, 0f, s == 0 ? -7f : 7f);
            _elbow[s].localRotation = Quaternion.Euler(-18f - 14f * Mathf.Max(0f, sw), 0f, 0f);
        }
        _body.localPosition = new Vector3(0f, _hipY - 0.035f * Mathf.Abs(Mathf.Sin(ph)), 0f);
        _body.localRotation = Quaternion.Euler(_look == Look.Elder ? 9f : 3f, 5f * Mathf.Sin(ph), 1.6f * Mathf.Sin(ph));
        _head.localRotation = Quaternion.Euler(_look == Look.Elder ? -6f : -2f, -5f * Mathf.Sin(ph), 0f);
    }

    /// <summary>Bekler: nefes alir, agirligini degistirir, arada etrafina bakar.</summary>
    public void Stand(float t)
    {
        t += _seed;
        float br = Mathf.Sin(t * 1.9f), lean = Mathf.Sin(t * 0.55f);
        for (int s = 0; s < 2; s++)
        {
            float side = s == 0 ? -1f : 1f, bend = Mathf.Max(0f, lean * side);
            _hip[s].localRotation = Quaternion.Euler(-7f * bend, 0f, side * 2.5f);
            _knee[s].localRotation = Quaternion.Euler(13f * bend, 0f, 0f);
            _shoulder[s].localRotation = Quaternion.Euler(2f * br, 0f, side * (8f + br));
            _elbow[s].localRotation = Quaternion.Euler(-14f, 0f, 0f);
        }
        _body.localPosition = new Vector3(0.018f * lean, _hipY + 0.004f * br, 0f);
        _body.localRotation = Quaternion.Euler(_look == Look.Elder ? 8f : 0f, 4f * lean, -1.2f * lean);
        _head.localRotation = Quaternion.Euler(2f * br, 26f * Mathf.Sin(t * 0.42f) * Mathf.Abs(Mathf.Sin(t * 0.23f)), 0f);
    }

    /// <summary>Taksi cevirir: bir kolu yukarida sallar.</summary>
    public void Hail(float t)
    {
        Stand(t);
        float w = Mathf.Sin((t + _seed) * 7f);
        _shoulder[0].localRotation = Quaternion.Euler(-168f, 0f, -14f - 12f * w);
        _elbow[0].localRotation = Quaternion.Euler(-12f, 0f, -20f * w);
        _head.localRotation = Quaternion.identity;
    }

    // ------------------------------------------------------------------ govde parcalari
    private static Transform Joint(Transform parent, string name, Vector3 pos)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        return t;
    }

    private static void Part(Transform joint, string key, System.Action<FlMeshBuilder> make)
    {
        if (!Parts.TryGetValue(key, out Mesh m) || m == null)
        {
            FlMeshBuilder b = new FlMeshBuilder();
            make(b);
            m = b.ToMesh("human_" + key);
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Parts[key] = m;
        }
        FlEnv.Spawn("M", joint, m, FlEnv.LitTwoSided, 0, true).transform.localPosition = Vector3.zero;
    }

    /// <summary>Elips kesitlerden yumusak govde: her satir (y, rx, rz, z kaymasi), asagidan yukari.</summary>
    private static void Loft(FlMeshBuilder b, FlMat m, params Vector4[] r)
    {
        const int seg = 14;
        int start = b.Count;
        for (int j = 0; j < r.Length; j++)
        {
            Vector4 lo = r[Mathf.Max(0, j - 1)], hi = r[Mathf.Min(r.Length - 1, j + 1)];
            float dy = Mathf.Max(0.001f, hi.x - lo.x), slope = ((lo.y - hi.y) + (lo.z - hi.z)) * 0.5f / dy;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f, c = Mathf.Cos(a), s = Mathf.Sin(a);
                Vector3 n = new Vector3(c / Mathf.Max(0.01f, r[j].y), 0f, s / Mathf.Max(0.01f, r[j].z)).normalized;
                n.y = slope;
                b.Vert(new Vector3(c * r[j].y, r[j].x, s * r[j].z + r[j].w), n.normalized, m);
            }
        }
        for (int j = 0; j + 1 < r.Length; j++)
            for (int i = 0; i < seg; i++)
            {
                int a = start + j * (seg + 1) + i, c = a + seg + 1;
                Vector3 n = b.N[a] + b.N[a + 1];
                b.FrontTri(a, c, c + 1, n);
                b.FrontTri(a, c + 1, a + 1, n);
            }
        Vector4 t = r[r.Length - 1];
        if (t.y > 0.02f) b.Sphere(new Vector3(0f, t.x, t.w), new Vector3(t.y, Mathf.Min(t.y, t.z) * 0.35f, t.z), seg, 4, m);
    }

    private static Vector4 R(float y, float rx, float rz, float z = 0f) => new Vector4(y - HipY, rx, rz, z);

    private static void Torso(FlMeshBuilder b, Look look, FlMat top, FlMat bottom, FlMat skin, FlMat accent)
    {
        bool w = look == Look.Woman, child = look == Look.Child;
        if (w)
        {
            // etek + bel + ince omuz
            Loft(b, bottom, R(0.56f, 0.235f, 0.2f), R(0.7f, 0.205f, 0.165f), R(0.84f, 0.168f, 0.13f), R(0.97f, 0.128f, 0.1f));
            Loft(b, top, R(0.93f, 0.134f, 0.104f), R(1.03f, 0.132f, 0.102f), R(1.18f, 0.158f, 0.128f, 0.012f), R(1.3f, 0.172f, 0.118f), R(1.39f, 0.158f, 0.094f), R(1.44f, 0.09f, 0.072f));
        }
        else
        {
            float belly = look == Look.Elder ? 0.03f : child ? 0.015f : 0f;
            Loft(b, bottom, R(0.76f, 0.135f, 0.105f), R(0.84f, 0.166f, 0.12f), R(0.96f, 0.16f, 0.114f + belly));
            Loft(b, top, R(0.9f, 0.172f, 0.126f + belly), R(1.02f, 0.166f, 0.12f + belly, belly * 0.6f), R(1.16f, 0.182f, 0.126f), R(1.3f, 0.2f, 0.124f), R(1.39f, 0.184f, 0.1f), R(1.45f, 0.1f, 0.076f));
        }
        b.Cylinder(new Vector3(0f, 1.42f - HipY, 0f), new Vector3(0f, 1.56f - HipY, 0.005f), 0.055f, 0.052f, 10, skin);
        switch (look)
        {
            case Look.Business:
                // gomlek yakasi + kravat
                b.Sphere(new Vector3(0f, 1.33f - HipY, 0.094f), new Vector3(0.052f, 0.1f, 0.03f), 8, 5, new FlMat(244, 244, 246, 0.7f));
                b.Box(new Vector3(0f, 1.12f - HipY, 0.125f), new Vector3(0.036f, 0.25f, 0.012f), new FlMat(196, 44, 52, 0.6f));
                break;
            case Look.Tourist:
            case Look.Child:
                // sirt cantasi
                b.Sphere(new Vector3(0f, 1.18f - HipY, -0.17f), new Vector3(0.13f, 0.175f, 0.085f), 12, 8, accent);
                b.Sphere(new Vector3(0f, 1.1f - HipY, -0.235f), new Vector3(0.085f, 0.075f, 0.04f), 10, 6, new FlMat(FlMat.Mix(accent.Col, new Color32(20, 20, 24, 255), 0.35f), 0.7f));
                foreach (float x in new[] { -0.105f, 0.105f })
                    b.Box(new Vector3(x, 1.12f - HipY, 0.112f), new Vector3(0.03f, 0.27f, 0.016f), accent);
                break;
        }
    }

    private static void HeadMesh(FlMeshBuilder b, Look look, FlMat skin, FlMat hair, FlMat accent)
    {
        // yerel 0 = boyun ustu; bas biraz iri (ustten bakista okunsun)
        Vector3 c = new Vector3(0f, 0.15f, 0.012f);
        b.Sphere(c, new Vector3(0.118f, 0.145f, 0.128f), 16, 12, skin);
        b.Sphere(c + new Vector3(0f, -0.025f, 0.127f), new Vector3(0.017f, 0.022f, 0.022f), 6, 5, skin);
        FlMat eye = new FlMat(28, 24, 26, 0.2f);
        foreach (float x in new[] { -1f, 1f })
        {
            b.Sphere(c + new Vector3(x * 0.045f, 0.012f, 0.112f), new Vector3(0.015f, 0.02f, 0.011f), 6, 5, eye);
            b.Sphere(c + new Vector3(x * 0.118f, -0.005f, 0f), new Vector3(0.018f, 0.032f, 0.024f), 6, 5, skin);
        }
        b.Box(c + new Vector3(0f, -0.078f, 0.108f), new Vector3(0.05f, 0.01f, 0.012f), new FlMat(FlMat.Mix(skin.Col, new Color32(150, 40, 40, 255), 0.55f), 0.6f));

        Vector3 h = c + new Vector3(0f, 0.04f, -0.018f);
        if (look == Look.Tourist)
        {
            // hasir sapka
            FlMat straw = new FlMat(232, 206, 146, 0.85f), band = accent;
            b.Cylinder(c + Vector3.up * 0.07f, c + Vector3.up * 0.085f, 0.235f, 0.225f, 20, straw, true, true);
            b.Cylinder(c + Vector3.up * 0.085f, c + Vector3.up * 0.115f, 0.128f, 0.126f, 16, band);
            b.Cylinder(c + Vector3.up * 0.115f, c + Vector3.up * 0.175f, 0.125f, 0.105f, 16, straw);
            b.Sphere(h + new Vector3(0f, -0.03f, -0.012f), new Vector3(0.125f, 0.11f, 0.13f), 14, 8, hair);
            return;
        }
        if (look == Look.Child)
        {
            // kep
            b.Sphere(h + new Vector3(0f, 0.012f, 0.012f), new Vector3(0.129f, 0.125f, 0.138f), 16, 8, accent, 0.2f);
            b.Sphere(c + new Vector3(0f, 0.052f, 0.15f), new Vector3(0.09f, 0.012f, 0.085f), 12, 4, accent);
            b.Sphere(h + new Vector3(0f, -0.045f, -0.018f), new Vector3(0.118f, 0.075f, 0.115f), 12, 6, hair);
            return;
        }
        b.Sphere(h, new Vector3(0.128f, look == Look.Elder ? 0.112f : 0.128f, 0.132f), 16, 10, hair, 0.55f);
        if (look == Look.Woman)
        {
            b.Sphere(h + new Vector3(0f, -0.1f, -0.062f), new Vector3(0.125f, 0.165f, 0.075f), 14, 8, hair);
            b.Sphere(h + new Vector3(0.05f, 0.06f, 0.075f), new Vector3(0.085f, 0.05f, 0.06f), 10, 6, hair);
        }
        else if (look == Look.Elder)
        {
            // gozluk
            FlMat rim = new FlMat(50, 50, 56, 0.4f);
            foreach (float x in new[] { -1f, 1f })
                b.Torus(c + new Vector3(x * 0.047f, 0.01f, 0.13f), Quaternion.identity, 0.03f, 0.005f, 12, 5, rim);
            b.Box(c + new Vector3(0f, 0.008f, 0.132f), new Vector3(0.036f, 0.007f, 0.006f), rim);
        }
        else b.Sphere(h + new Vector3(-0.02f, 0.085f, 0.07f), new Vector3(0.095f, 0.045f, 0.07f), 10, 6, hair);   // kakul
    }

    private static void Limb(FlMeshBuilder b, float len, float r0, float r1, FlMat m)
    {
        b.Sphere(Vector3.zero, Vector3.one * r0, 10, 6, m);
        b.Cylinder(new Vector3(0f, -len, 0f), Vector3.zero, r1, r0, 10, m, false);
    }

    private static void Shin(FlMeshBuilder b, FlMat m, FlMat shoe)
    {
        const float len = 0.36f;
        b.Sphere(Vector3.zero, Vector3.one * 0.062f, 10, 6, m);
        b.Cylinder(new Vector3(0f, -len, 0f), Vector3.zero, 0.042f, 0.062f, 10, m, false);
        b.Sphere(new Vector3(0f, -len - 0.026f, 0.05f), new Vector3(0.054f, 0.044f, 0.115f), 12, 7, shoe, 1f);
        b.Box(new Vector3(0f, -len - 0.08f, 0.05f), new Vector3(0.1f, 0.02f, 0.21f), new FlMat(FlMat.Mix(shoe.Col, new Color32(255, 255, 255, 255), 0.35f), 0.8f));
    }

    private static void Forearm(FlMeshBuilder b, FlMat m, FlMat skin, FlMat? bag)
    {
        const float len = 0.25f;
        b.Sphere(Vector3.zero, Vector3.one * 0.046f, 8, 5, m);
        b.Cylinder(new Vector3(0f, -len, 0f), Vector3.zero, 0.034f, 0.046f, 10, m, false);
        b.Sphere(new Vector3(0f, -len - 0.032f, 0.004f), new Vector3(0.034f, 0.05f, 0.04f), 8, 6, skin);
        if (!bag.HasValue) return;
        b.Box(new Vector3(0f, -len - 0.33f, 0f), new Vector3(0.085f, 0.23f, 0.3f), bag.Value);
        b.Torus(new Vector3(0f, -len - 0.085f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.05f, 0.011f, 12, 5, bag.Value);
    }
}
