using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ucus ve deniz kariyer gorevlerinin ortak parcalari: dunyadaki noktalara dokunma butonlari (MissionTaps),
/// halat / kablo (MissionRope), yuruyen yolcular (MissionWalker) ve kucuk prosedurel modeller (insan, konteyner).
/// </summary>
public static class MissionKit
{
    private static Mesh _unitCyl;
    /// <summary>+z yonunde 1 m boyunda, 1 m yaricapli silindir (halat icin olceklenir).</summary>
    public static Mesh UnitCylinder
    {
        get
        {
            if (_unitCyl != null) return _unitCyl;
            FlMeshBuilder b = new FlMeshBuilder();
            b.Cylinder(Vector3.zero, Vector3.forward, 1f, 1f, 8, new FlMat(255, 255, 255, 0.8f), false, false);
            _unitCyl = b.ToMesh("UnitCyl");
            return _unitCyl;
        }
    }

    // ---------------------------------------------------------------- yolcular
    private const int Variants = 12;
    private static readonly Mesh[] _bodies = new Mesh[Variants], _legs = new Mesh[Variants], _arms = new Mesh[Variants], _bags = new Mesh[Variants];
    private static readonly Color32[] Shirts =
    {
        new Color32(196, 52, 46, 255), new Color32(38, 92, 170, 255), new Color32(232, 186, 70, 255), new Color32(58, 128, 84, 255),
        new Color32(236, 236, 232, 255), new Color32(120, 70, 150, 255), new Color32(214, 116, 52, 255), new Color32(36, 44, 62, 255),
        new Color32(140, 150, 160, 255), new Color32(170, 40, 80, 255), new Color32(84, 160, 190, 255), new Color32(104, 84, 62, 255)
    };
    private static readonly Color32[] Pants =
    {
        new Color32(42, 56, 92, 255), new Color32(30, 30, 34, 255), new Color32(150, 132, 100, 255), new Color32(88, 92, 98, 255), new Color32(60, 74, 112, 255)
    };
    private static readonly Color32[] Skins =
    {
        new Color32(236, 196, 164, 255), new Color32(214, 168, 128, 255), new Color32(184, 132, 92, 255), new Color32(140, 96, 64, 255), new Color32(98, 66, 44, 255)
    };
    private static readonly Color32[] Hairs =
    {
        new Color32(40, 30, 24, 255), new Color32(90, 60, 36, 255), new Color32(20, 18, 18, 255), new Color32(170, 130, 70, 255), new Color32(150, 150, 150, 255)
    };
    private static readonly Color32[] Bags =
    {
        new Color32(30, 32, 38, 255), new Color32(160, 30, 40, 255), new Color32(40, 80, 150, 255), new Color32(200, 200, 204, 255), new Color32(60, 110, 70, 255)
    };

    private static int Pick(int k, int salt, int n) => (int)((uint)(k * 2654435761u + (uint)salt * 40503u) >> 7) % n;

    /// <summary>Govde (ayak tabani = 0): pelvis, govde, omuzlar, boyun, bas, burun, sac; tur 2'de sirt cantasi.</summary>
    private static Mesh BodyMesh(int k)
    {
        if (_bodies[k] != null) return _bodies[k];
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat skin = new FlMat(Skins[Pick(k, 1, Skins.Length)], 0.65f);
        FlMat shirt = new FlMat(Shirts[k], 0.8f);
        FlMat pants = new FlMat(Pants[Pick(k, 2, Pants.Length)], 0.85f);
        FlMat hair = new FlMat(Hairs[Pick(k, 3, Hairs.Length)], 0.7f);
        bool longHair = Pick(k, 4, 3) == 0;
        b.Sphere(new Vector3(0f, 0.96f, 0f), new Vector3(0.165f, 0.12f, 0.11f), 10, 6, pants);
        b.Cylinder(new Vector3(0f, 1.0f, 0f), new Vector3(0f, 1.05f, 0f), 0.166f, 0.166f, 12, new FlMat(28, 26, 24, 0.6f), false);
        b.Sphere(new Vector3(0f, 1.2f, 0f), new Vector3(0.185f, 0.27f, 0.118f), 12, 7, shirt, 0.8f);
        b.Cylinder(new Vector3(-0.2f, 1.405f, 0f), new Vector3(0.2f, 1.405f, 0f), 0.062f, 0.062f, 10, shirt, true, true);
        b.Cylinder(new Vector3(0f, 1.44f, 0f), new Vector3(0f, 1.56f, 0f), 0.045f, 0.042f, 8, skin, false);
        b.Sphere(new Vector3(0f, 1.645f, 0.005f), new Vector3(0.094f, 0.114f, 0.104f), 12, 8, skin);
        b.Sphere(new Vector3(0f, 1.636f, 0.1f), new Vector3(0.017f, 0.024f, 0.02f), 6, 4, skin);
        b.Sphere(new Vector3(0f, 1.675f, -0.012f), new Vector3(0.101f, 0.098f, 0.11f), 12, 7, hair, 0.35f);
        if (longHair) b.Sphere(new Vector3(0f, 1.56f, -0.06f), new Vector3(0.095f, 0.15f, 0.06f), 10, 6, hair);
        if (Pick(k, 5, 3) == 2)
        {
            FlMat bag = new FlMat(Bags[Pick(k, 6, Bags.Length)], 0.75f);
            b.Box(new Vector3(0f, 1.02f, -0.17f), new Vector3(0.3f, 0.4f, 0.15f), bag);
            b.Box(new Vector3(0f, 1.3f, -0.13f), new Vector3(0.22f, 0.08f, 0.05f), bag);
        }
        _bodies[k] = b.ToMesh("PersonBody");
        return _bodies[k];
    }

    /// <summary>Bacak (kalca = 0, asagi): uyluk, baldir, ayakkabi.</summary>
    private static Mesh LegMesh(int k)
    {
        if (_legs[k] != null) return _legs[k];
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat pants = new FlMat(Pants[Pick(k, 2, Pants.Length)], 0.85f);
        FlMat shoe = Pick(k, 7, 3) == 0 ? new FlMat(232, 232, 228, 0.6f) : new FlMat(30, 28, 26, 0.5f, 0.1f, 0.3f);
        b.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, -0.45f, 0.01f), 0.082f, 0.062f, 8, pants, false, true);
        b.Cylinder(new Vector3(0f, -0.45f, 0.01f), new Vector3(0f, -0.84f, 0f), 0.06f, 0.047f, 8, pants, true);
        b.Box(new Vector3(0f, -0.9f, 0.04f), new Vector3(0.1f, 0.075f, 0.26f), shoe);
        _legs[k] = b.ToMesh("PersonLeg");
        return _legs[k];
    }

    /// <summary>Kol (omuz = 0, asagi): ust kol (gomlek), on kol (ten ya da uzun kol), el.</summary>
    private static Mesh ArmMesh(int k)
    {
        if (_arms[k] != null) return _arms[k];
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat skin = new FlMat(Skins[Pick(k, 1, Skins.Length)], 0.65f);
        FlMat shirt = new FlMat(Shirts[k], 0.8f);
        bool longSleeve = Pick(k, 8, 2) == 0;
        b.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, -0.3f, 0f), 0.054f, 0.046f, 8, shirt, false, true);
        b.Cylinder(new Vector3(0f, -0.3f, 0f), new Vector3(0f, -0.56f, 0.03f), 0.044f, 0.037f, 8, longSleeve ? shirt : skin, false);
        b.Sphere(new Vector3(0f, -0.615f, 0.03f), new Vector3(0.038f, 0.055f, 0.028f), 6, 4, skin);
        _arms[k] = b.ToMesh("PersonArm");
        return _arms[k];
    }

    /// <summary>Tekerlekli bavul (cekilen): govde, kenar seritleri, kol, tekerlekler. Koken = cekme kolunun ucu.</summary>
    private static Mesh RollerMesh(int k)
    {
        if (_bags[k] != null) return _bags[k];
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat shell = new FlMat(Bags[Pick(k, 6, Bags.Length)], 0.4f, 0.1f, 0.6f);
        FlMat dark = new FlMat(26, 26, 28, 0.7f);
        FlMat metal = new FlMat(190, 194, 200, 0.3f, 0.8f);
        Vector3 c = new Vector3(0f, -0.82f, -0.3f);
        b.Box(c, new Vector3(0.24f, 0.56f, 0.38f), shell);
        b.Box(c + new Vector3(0f, 0.27f, 0f), new Vector3(0.25f, 0.03f, 0.39f), dark);
        for (int s = -1; s <= 1; s += 2)
        {
            b.Cylinder(c + new Vector3(s * 0.06f, 0.56f, 0.17f), new Vector3(s * 0.06f, 0f, 0f), 0.009f, 0.009f, 5, metal, false);
            b.Cylinder(c + new Vector3(s * 0.08f, 0.02f, 0.15f), c + new Vector3(s * 0.08f, 0.02f, 0.11f), 0.035f, 0.035f, 8, dark, true, true);
        }
        b.Cylinder(new Vector3(-0.07f, 0f, 0f), new Vector3(0.07f, 0f, 0f), 0.015f, 0.015f, 6, dark, true, true);
        _bags[k] = b.ToMesh("PersonRoller");
        return _bags[k];
    }

    /// <summary>
    /// Yolcu (1.62 - 1.86 m): ayri sallanan kol ve bacaklar (MissionPerson), 12 cesit kiyafet / ten / sac,
    /// bazilarinda tekerlekli bavul (sag elde cekilir) ya da sirt cantasi. Kok = ayak tabani.
    /// </summary>
    public static MeshRenderer Person(Transform parent, Vector3 pos, float yaw, int seed)
    {
        int k = Mathf.Abs(seed) % Variants;
        MeshRenderer r = FlEnv.Spawn("Person", parent, BodyMesh(k), FlEnv.Lit, 2, true);
        r.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        r.transform.localScale = Vector3.one * (0.93f + 0.13f * (Pick(k, 9, 100) / 99f));
        MissionPerson rig = r.gameObject.AddComponent<MissionPerson>();
        rig.LegL = Limb(r.transform, LegMesh(k), new Vector3(-0.092f, 0.9f, 0f));
        rig.LegR = Limb(r.transform, LegMesh(k), new Vector3(0.092f, 0.9f, 0f));
        rig.ArmL = Limb(r.transform, ArmMesh(k), new Vector3(-0.235f, 1.405f, 0f));
        rig.ArmR = Limb(r.transform, ArmMesh(k), new Vector3(0.235f, 1.405f, 0f));
        if (Pick(k, 5, 3) == 1)
        {
            rig.HoldRight = true;
            Limb(rig.ArmR, RollerMesh(k), new Vector3(0f, -0.6f, 0.03f));
        }
        rig.Phase = Pick(k, 10, 628) / 100f;
        rig.Pose(0f, 0f);
        return r;
    }

    private static Transform Limb(Transform parent, Mesh mesh, Vector3 local)
    {
        MeshRenderer m = FlEnv.Spawn("Limb", parent, mesh, FlEnv.Lit, 2, true);
        m.transform.localPosition = local;
        return m.transform;
    }

    /// <summary>Konteyner (12 x 2.6 x 2.5 m), oluklu duvar seritleri ile.</summary>
    public static void Container(FlMeshBuilder b, Vector3 baseCenter, Color32 col, float yaw = 0f)
    {
        // oluklu celik konteyner: golgelendirici deseni 0 (oluk + kapak cubuklari + kat raylari + catida pas).
        // Kose alfa 26 = taban y=0 icin ray hizasi (2.6 m katlar).
        FlMat m = new FlMat(new Color32(col.r, col.g, col.b, 26), 0.55f, 0.15f, 0.08f, 128);
        FlMat roof = new FlMat(new Color32((byte)(col.r * 0.8f), (byte)(col.g * 0.78f), (byte)(col.b * 0.76f), 26), 0.75f, 0.1f, 0f, 128);
        b.Box(baseCenter, new Vector3(2.44f, 2.55f, 12.2f), m, yaw, roof);
        // kapak tarafi: dikey kilit cubuklari + kose dokum parcalari (az koseli, ayrintili gorunur)
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        FlMat bar = new FlMat(70, 72, 76, 0.5f, 0.6f);
        for (int k = 0; k < 4; k++)
        {
            float x = -0.86f + k * 0.574f;
            b.Box(baseCenter + q * new Vector3(x, 0.12f, -6.12f), new Vector3(0.05f, 2.3f, 0.06f), bar, yaw);
        }
        FlMat corner = new FlMat(46, 46, 50, 0.6f, 0.4f);
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                b.Box(baseCenter + q * new Vector3(sx * 1.14f, -0.02f, sz * 6.04f), new Vector3(0.26f, 0.19f, 0.24f), corner, yaw);
                b.Box(baseCenter + q * new Vector3(sx * 1.14f, 2.42f, sz * 6.04f), new Vector3(0.26f, 0.17f, 0.24f), corner, yaw);
            }
    }

    public static readonly Color32[] BoxColors =
    {
        new Color32(196, 56, 44, 255), new Color32(40, 100, 180, 255), new Color32(236, 170, 40, 255), new Color32(60, 146, 92, 255),
        new Color32(228, 228, 224, 255), new Color32(124, 72, 156, 255), new Color32(30, 124, 146, 255), new Color32(176, 92, 40, 255)
    };
}

/// <summary>Iki nokta arasinda halat / kablo / boru (her kare guncellenir).</summary>
public sealed class MissionRope : MonoBehaviour
{
    private float _r;
    private MeshRenderer _mr;

    public static MissionRope Create(Transform parent, Color col, float radius)
    {
        MeshRenderer r = FlEnv.Spawn("Rope", parent, MissionKit.UnitCylinder, FlEnv.Lit, 2, false);
        MissionRope rope = r.gameObject.AddComponent<MissionRope>();
        rope._r = radius;
        rope._mr = r;
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        mpb.SetColor("_Tint", col);
        r.SetPropertyBlock(mpb);
        return rope;
    }

    public void Set(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.01f) { _mr.enabled = false; return; }
        _mr.enabled = true;
        transform.SetPositionAndRotation(a, Quaternion.LookRotation(d / len, Mathf.Abs(d.y) > len * 0.99f ? Vector3.forward : Vector3.up));
        transform.localScale = new Vector3(_r, _r, len);
    }
}

/// <summary>Bir yolcuyu yol noktalari boyunca yurutur (adim sallantisi ile); sonunda istege bagli kaybolur.</summary>
public sealed class MissionWalker : MonoBehaviour
{
    private readonly List<Vector3> _path = new List<Vector3>();
    private int _i;
    private float _speed = 1.6f, _t, _delay;
    private bool _vanish;
    private Action _done;
    private MissionPerson _rig;
    public bool Finished { get; private set; }

    public static MissionWalker Walk(Transform person, IList<Vector3> path, float speed, float delay, bool vanish, Action done = null)
    {
        MissionWalker w = person.gameObject.GetComponent<MissionWalker>();
        if (w == null) w = person.gameObject.AddComponent<MissionWalker>();
        w._path.Clear();
        w._path.AddRange(path);
        w._i = 0;
        w._speed = speed;
        w._delay = delay;
        w._vanish = vanish;
        w._done = done;
        w._rig = person.GetComponent<MissionPerson>();
        w.Finished = false;
        w.enabled = true;
        return w;
    }

    private void Update()
    {
        if (Finished) return;
        float dt = Time.deltaTime;
        if (_delay > 0f) { _delay -= dt; if (_rig != null) _rig.Pose(_t, dt); return; }
        if (_i >= _path.Count) { End(); return; }
        Vector3 p = transform.position;
        Vector3 target = _path[_i];
        Vector3 d = target - p;
        float step = _speed * dt;
        _t += dt * _speed * 4.4f;
        if (_rig != null) _rig.Pose(_t, -dt);
        if (d.magnitude <= step) { transform.position = target; _i++; if (_i >= _path.Count) End(); return; }
        Vector3 dir = d.normalized;
        transform.position = p + dir * step;
        Vector3 flat = new Vector3(dir.x, 0f, dir.z);
        if (flat.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), dt * 10f);
    }

    private void End()
    {
        Finished = true;
        if (_rig != null) _rig.Pose(_t, 0f);
        _done?.Invoke();
        if (_vanish) gameObject.SetActive(false);
    }
}

/// <summary>
/// Yolcu iskeleti: kol / bacak sallanmasi. Pose(faz, dt): dt &lt; 0 yururken (|dt| ile yumusak gecis), dt &gt;= 0 dururken.
/// Bavul ceken kol (HoldRight) sabit geride durur.
/// </summary>
public sealed class MissionPerson : MonoBehaviour
{
    public Transform LegL, LegR, ArmL, ArmR;
    public bool HoldRight;
    public float Phase;
    private float _amt;

    public void Pose(float t, float dt)
    {
        bool moving = dt < 0f;
        float step = Mathf.Abs(dt) * 5f;
        _amt = dt == 0f ? (moving ? 1f : 0f) : Mathf.MoveTowards(_amt, moving ? 1f : 0f, step);
        float s = Mathf.Sin(t + Phase) * _amt;
        float leg = 27f * s, arm = 21f * s;
        if (LegL != null) LegL.localRotation = Quaternion.Euler(leg, 0f, 0f);
        if (LegR != null) LegR.localRotation = Quaternion.Euler(-leg, 0f, 0f);
        if (ArmL != null) ArmL.localRotation = Quaternion.Euler(-arm, 0f, -5f);
        if (ArmR != null) ArmR.localRotation = HoldRight ? Quaternion.Euler(-14f, 0f, 7f) : Quaternion.Euler(arm, 0f, 5f);
        // yururken hafif yaylanma: govde iner / kalkar gibi bacaklar
        if (LegL != null && LegR != null)
        {
            float bob = Mathf.Abs(Mathf.Cos(t + Phase)) * 0.025f * _amt;
            Vector3 l = LegL.localPosition, r = LegR.localPosition;
            LegL.localPosition = new Vector3(l.x, 0.9f + bob * 0.3f, l.z);
            LegR.localPosition = new Vector3(r.x, 0.9f + bob * 0.3f, r.z);
        }
    }
}

/// <summary>
/// Dunyadaki noktalara bagli dokunma butonlari (or. "BAS HALATI", "USINI AT"). Kamera hareket ettikce ekranda
/// noktayi takip eder; nabiz gibi atar; dokununca geri cagirim calisir ve buton kaybolur.
/// </summary>
public sealed class MissionTaps : MonoBehaviour
{
    private sealed class Item
    {
        public Transform Follow;
        public Vector3 Offset;
        public RectTransform R;
        public Action Click;
        public bool Done;
    }

    private Camera _cam;
    private RectTransform _root;
    private CanvasScaler _scaler;
    private readonly List<Item> _items = new List<Item>();
    private int _lastW, _lastH;

    public int Active
    {
        get { int n = 0; foreach (Item i in _items) if (!i.Done) n++; return n; }
    }

    public static MissionTaps Create(Transform parent, Camera cam)
    {
        GameObject go = new GameObject("MissionTaps");
        go.transform.SetParent(parent, false);
        MissionTaps t = go.AddComponent<MissionTaps>();
        t._cam = cam;
        FlUiKit.MakeCanvas(go, 62);
        t._scaler = go.GetComponent<CanvasScaler>();
        t._root = (RectTransform)go.transform;
        t._lastW = Screen.width; t._lastH = Screen.height;
        return t;
    }

    /// <summary>follow null ise offset dunya konumudur.</summary>
    public void Add(string label, Transform follow, Vector3 offset, Action click, Color? tint = null)
    {
        Color c = tint ?? new Color(1f, 0.72f, 0.12f, 0.95f);
        Image ring = FlUiKit.Box(_root, "Tap", new Color(c.r, c.g, c.b, 0.35f), false, CareerKit.Disc);
        UIKit.Place(ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(58f, 58f), Vector2.zero);
        Image dot = FlUiKit.Box(ring.rectTransform, "Dot", c, true, CareerKit.Disc);
        UIKit.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(34f, 34f), Vector2.zero);
        Image hand = FlUiKit.Box(dot.rectTransform, "In", Color.white, false, CareerKit.Disc);
        UIKit.Place(hand.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(12f, 12f), Vector2.zero);
        Image bg = FlUiKit.Round(ring.rectTransform, "LabelBg", new Color(0f, 0f, 0f, 0.6f));
        UIKit.Place(bg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(120f, 20f), new Vector2(0f, -2f));
        TextMeshProUGUI t = FlUiKit.Text(bg.rectTransform, label, 10f, Color.white);
        UIKit.Stretch(t.rectTransform);
        t.enableAutoSizing = true;
        t.fontSizeMin = 7f;
        t.fontSizeMax = 10f;
        Item it = new Item { Follow = follow, Offset = offset, R = ring.rectTransform, Click = click };
        Button b = dot.gameObject.AddComponent<Button>();
        b.targetGraphic = dot;
        b.onClick.AddListener(() =>
        {
            if (it.Done) return;
            it.Done = true;
            UIKit.PlayClick();
            if (it.R != null) it.R.gameObject.SetActive(false);
            it.Click?.Invoke();
        });
        _items.Add(it);
        Place(it);
    }

    public void Clear()
    {
        foreach (Item i in _items) if (i.R != null) Destroy(i.R.gameObject);
        _items.Clear();
    }

    private void Place(Item it)
    {
        if (it.Done || it.R == null || _cam == null) return;
        Vector3 w = it.Follow != null ? it.Follow.TransformPoint(it.Offset) : it.Offset;
        Vector3 sp = _cam.WorldToScreenPoint(w);
        if (sp.z < 0.5f) { it.R.gameObject.SetActive(false); return; }
        it.R.gameObject.SetActive(true);
        Vector2 size = _root.rect.size;
        Vector2 p = new Vector2(sp.x / Mathf.Max(1, Screen.width) * size.x - size.x * 0.5f, sp.y / Mathf.Max(1, Screen.height) * size.y - size.y * 0.5f);
        p.x = Mathf.Clamp(p.x, -size.x * 0.5f + 40f, size.x * 0.5f - 40f);
        p.y = Mathf.Clamp(p.y, -size.y * 0.5f + 60f, size.y * 0.5f - 90f);
        it.R.anchoredPosition = p;
        it.R.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(Time.unscaledTime * 6f));
    }

    private void LateUpdate()
    {
        if (Screen.width != _lastW || Screen.height != _lastH)
        {
            _lastW = Screen.width; _lastH = Screen.height;
            FlUiKit.FitScaler(_scaler);
        }
        for (int i = 0; i < _items.Count; i++) Place(_items[i]);
    }
}
