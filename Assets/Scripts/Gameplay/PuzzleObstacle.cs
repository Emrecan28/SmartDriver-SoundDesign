using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 61+ bolumlerin yeni engelleri (Resources/Puzzle/levels.txt 5. alan):
///  C koni grubu, B beton bariyer, W yol calismasi  -> sabit engel (duvar gibi)
///  G bariyer kolu: belli sayida hamleden sonra kalkar (uzerindeki sayi kalan hamleyi gosterir)
///  P yaya gecidi: arada bir yayalar karsiya gecer; gecerken araclar o seride giremez
/// Engellerin hepsi cozucuyle dogrulanmis yerlere konur (bolum her zaman cozulebilir).
/// </summary>
public sealed class PuzzleObstacle : MonoBehaviour
{
    public static readonly List<PuzzleObstacle> All = new List<PuzzleObstacle>();

    public char Kind;
    public Rect Area;            // dunya birimi (x, y, genislik, yukseklik)
    public int OpenAfterMoves;   // G icin
    public bool Dynamic => Kind == 'G' || Kind == 'P';
    /// <summary>Su an yolu kapatiyor mu (sabitler hep kapatir).</summary>
    public bool Blocking { get; private set; } = true;

    public Bounds Bounds => new Bounds(new Vector3(Area.center.x, Area.center.y, 0f), new Vector3(Area.width, Area.height, 1f));

    private BoxCollider2D _col;
    private Transform _visual, _arm;
    private float _vanish;
    private Vector3 _visualScale = Vector3.one;
    private float _armAngle, _armTarget;
    private readonly List<Transform> _walkers = new List<Transform>();
    private readonly List<float> _walkerSide = new List<float>();
    private float _walkT = -1f, _nextWalk;
    private RectTransform _sign;
    private TMP_Text _signText;
    private bool _built;
    private readonly List<Mesh> _meshes = new List<Mesh>();

    private Mesh Keep(Mesh m) { _meshes.Add(m); return m; }

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    private void OnDisable() { All.Remove(this); }

    /// <summary>Engel listesini sahneye kurar (GeneratedLevels.ApplyToScene cagirir).</summary>
    public static void BuildAll(List<Spec> specs, int wallLayer)
    {
        if (specs == null) return;
        for (int i = 0; i < specs.Count; i++)
        {
            Spec s = specs[i];
            GameObject go = new GameObject("Obstacle_" + s.Kind + i);
            go.layer = wallLayer;
            PuzzleObstacle o = go.AddComponent<PuzzleObstacle>();
            o.Kind = s.Kind;
            o.Area = s.Area;
            o.OpenAfterMoves = s.Moves;
            go.transform.position = new Vector3(s.Area.center.x, s.Area.center.y, 0f);
            o._col = go.AddComponent<BoxCollider2D>();
            o._col.size = s.Area.size;
            if (s.Kind == 'P') o.SetBlocking(false);
            o._nextWalk = Time.time + 3f + i;
        }
        Physics2D.SyncTransforms();
        FxRunner.Get().StartCoroutine(Intro());
    }

    /// <summary>Bir engel turuyle ilk karsilasmada kisa bir aciklama balonu (her tur icin bir kez).</summary>
    private static IEnumerator Intro()
    {
        float t = 0f;
        while (t < 2.4f) { t += Time.unscaledDeltaTime; yield return null; }
        for (int i = 0; i < All.Count; i++)
        {
            PuzzleObstacle o = All[i];
            if (o == null) continue;
            string key = "obst_seen_" + o.Kind;
            if (PlayerPrefs.GetInt(key, 0) == 1) continue;
            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
            Guide.Say(GuideTarget.World(o.transform), IntroText(o.Kind), 3.4f);
            yield break;
        }
    }

    private static string IntroText(char kind)
    {
        switch (kind)
        {
            case 'C': return "WATCH OUT FOR THE CONES!";
            case 'B': return "CONCRETE BARRIERS\nBLOCK THE ROAD!";
            case 'W': return "ROAD WORKS!\nGO AROUND IT.";
            case 'G': return "THE BARRIER LIFTS AFTER\nTHIS MANY MOVES";
            default: return "PEDESTRIANS CROSS HERE -\nWAIT FOR THEM!";
        }
    }

    public struct Spec
    {
        public char Kind;
        public Rect Area;
        public int Moves;
    }

    private void SetBlocking(bool on)
    {
        Blocking = on;
        if (_col != null) _col.enabled = on;
    }

    private void Update()
    {
        if (!_built && Board3D.Active) Build3D();
        if (Kind == 'G') UpdateGate();
        else if (Kind == 'P') UpdateWalk();
    }

    // ------------------------------------------------------------------ bariyer kolu
    private void UpdateGate()
    {
        int left = Mathf.Max(0, OpenAfterMoves - GameStats.Moves);
        if (Blocking && left == 0)
        {
            SetBlocking(false);
            _armTarget = 78f;
            Sfx.Whoosh();
        }
        _armAngle = Mathf.MoveTowards(_armAngle, _armTarget, Time.deltaTime * 160f);
        if (_arm != null)
        {
            bool alongX = Area.width >= Area.height;
            _arm.localRotation = alongX ? Quaternion.Euler(0f, 0f, _armAngle) : Quaternion.Euler(-_armAngle, 0f, 0f);
        }
        // acilinca kol kalkar, sonra bariyer tamamen kaybolur (ustten bakista yolun ortasinda dikili direk kalmasin)
        if (!Blocking && _visual != null && _visual.gameObject.activeSelf && _armAngle >= _armTarget - 0.5f)
        {
            if (_vanish <= 0f) _visualScale = _visual.localScale;
            _vanish += Time.deltaTime;
            float k = Mathf.Clamp01((_vanish - 0.15f) / 0.3f);
            _visual.localScale = _visualScale * (1f - k * k);
            if (k >= 1f) _visual.gameObject.SetActive(false);
        }
        UpdateSign(left);
    }

    private void UpdateSign(int left)
    {
        if (_sign == null)
        {
            if (!Blocking) return;
            GameObject cg = new GameObject("GateSign");
            cg.transform.SetParent(transform, false);
            UIKit.CreateCanvas(cg, 45);
            cg.GetComponent<GraphicRaycaster>().enabled = false;
            Image bg = UIKit.NewImage("Bg", cg.transform, WatchArt.Disc(), new Color(0.86f, 0.16f, 0.16f, 0.95f));
            _sign = bg.rectTransform;
            _sign.anchorMin = _sign.anchorMax = Vector2.zero;
            _sign.sizeDelta = new Vector2(26f, 26f);
            Image rim = UIKit.NewImage("Rim", _sign, Guide.RingSprite(), Color.white);
            UIKit.Stretch(rim.rectTransform);
            _signText = UIKit.NewText("N", _sign, "", 13f, Color.white, TextAlignmentOptions.Center, true);
            UIKit.Stretch(_signText.rectTransform);
        }
        _sign.gameObject.SetActive(Blocking);
        if (!Blocking) return;
        string s = left.ToString();
        if (_signText.text != s) _signText.text = s;
        Vector2? sp = Board3D.BoardToScreen(new Vector3(Area.center.x, Area.center.y, 0f), 2.2f);
        Canvas c = _sign.GetComponentInParent<Canvas>();
        if (sp.HasValue && c != null)
        {
            RectTransform root = (RectTransform)c.transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp.Value, null, out Vector2 lp))
                _sign.anchoredPosition = lp + root.rect.size * 0.5f;
        }
    }

    // ------------------------------------------------------------------ yaya gecidi
    private void UpdateWalk()
    {
        if (_walkT < 0f)
        {
            if (Time.time < _nextWalk || Time.timeScale <= 0f) return;
            if (!LaneClear()) { _nextWalk = Time.time + 0.5f; return; }
            _walkT = 0f;
            SetBlocking(true);
            for (int i = 0; i < _walkerSide.Count; i++) _walkerSide[i] = Random.value < 0.5f ? -1f : 1f;
        }
        else
        {
            _walkT += Time.deltaTime;
            float dur = Area.width / 0.9f + 0.6f;
            if (_walkT >= dur)
            {
                _walkT = -1f;
                SetBlocking(false);
                _nextWalk = Time.time + Random.Range(7f, 12f);
            }
        }
        PlaceWalkers();
    }

    /// <summary>Seritte araba / oyuncu yoksa ve kimse hareket etmiyorsa yayalar yola cikar.</summary>
    private bool LaneClear()
    {
        if (PuzzleCarController.AnyMoving) return false;
        Bounds b = Bounds;
        b.Expand(new Vector3(0.04f, 0.04f, 0f));
        foreach (PuzzleCarController c in FindObjectsByType<PuzzleCarController>(FindObjectsSortMode.None))
            if (!c.Removed && c.CurrentBounds.Intersects(b)) return false;
        TopDownStepMove2D p = TopDownStepMove2D.Instance;
        if (p != null && (p.IsMoving || p.OccupiedBounds.Intersects(b))) return false;
        return true;
    }

    private void PlaceWalkers()
    {
        float dur = Area.width / 0.9f + 0.6f;
        for (int i = 0; i < _walkers.Count; i++)
        {
            Transform w = _walkers[i];
            bool on = _walkT >= 0f;
            if (w.gameObject.activeSelf != on) w.gameObject.SetActive(on);
            if (!on) continue;
            float u = Mathf.Clamp01((_walkT - i * 0.25f) / Mathf.Max(0.5f, dur - 0.6f));
            float side = _walkerSide[i];
            float x = side > 0f ? Mathf.Lerp(Area.xMin, Area.xMax, u) : Mathf.Lerp(Area.xMax, Area.xMin, u);
            float y = Area.yMin + Area.height * (0.3f + 0.4f * (i % 2));
            float bob = Mathf.Abs(Mathf.Sin(_walkT * 9f + i)) * 0.06f;
            w.position = new Vector3(x * CarView3D.K, bob, y * CarView3D.K);
            w.rotation = Quaternion.Euler(0f, side > 0f ? 90f : -90f, 0f);
            float s = u <= 0f || u >= 1f ? 0f : 1f;
            w.localScale = Vector3.one * Mathf.MoveTowards(w.localScale.x, s, Time.deltaTime * 6f);
        }
    }

    // ------------------------------------------------------------------ 3D gorunum
    private void Build3D()
    {
        _built = true;
        MonoBehaviour board = Board3D.Current as MonoBehaviour;
        if (board == null) return;
        float K = CarView3D.K;
        GameObject root = new GameObject("Obstacle3D_" + Kind);
        _visual = root.transform;
        _visual.SetParent(board.transform, true);
        _visual.position = new Vector3(Area.center.x * K, 0f, Area.center.y * K);
        float w = Area.width * K, d = Area.height * K;

        FlMat orange = new FlMat(255, 120, 30, 0.5f), white = new FlMat(245, 245, 245, 0.5f), black = new FlMat(30, 30, 34, 0.8f);
        FlMat red = new FlMat(220, 40, 40, 0.45f), grey = new FlMat(170, 170, 168, 0.85f), yellow = new FlMat(255, 200, 40, 0.5f);
        FlMeshBuilder b = new FlMeshBuilder();
        switch (Kind)
        {
            case 'C':
                Cones(b, w, d, orange, white, black);
                break;
            case 'B':
            {
                // beton bariyer: uzun kenar boyunca kirmizi-beyaz serit
                bool alongX = w >= d;
                float len = Mathf.Max(w, d) - 0.2f, th = Mathf.Min(w, d) * 0.7f;
                int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.9f));
                float seg = len / n;
                for (int i = 0; i < n; i++)
                {
                    float o = -len * 0.5f + seg * (i + 0.5f);
                    Vector3 c = alongX ? new Vector3(o, 0f, 0f) : new Vector3(0f, 0f, o);
                    Vector3 size = alongX ? new Vector3(seg - 0.04f, 0.9f, th) : new Vector3(th, 0.9f, seg - 0.04f);
                    b.Box(c, size, (i & 1) == 0 ? red : white);
                    b.Box(c, alongX ? new Vector3(seg - 0.04f, 0.18f, th + 0.12f) : new Vector3(th + 0.12f, 0.18f, seg - 0.04f), grey);
                }
                break;
            }
            case 'W':
            {
                // yol calismasi: cevre bariyeri, toprak yigini, koniler
                float hw = w * 0.5f - 0.15f, hd = d * 0.5f - 0.15f;
                for (int i = 0; i < 4; i++)
                {
                    bool x = i < 2;
                    float sgn = (i & 1) == 0 ? -1f : 1f;
                    Vector3 c = x ? new Vector3(0f, 0f, sgn * hd) : new Vector3(sgn * hw, 0f, 0f);
                    Vector3 size = x ? new Vector3(hw * 2f, 0.55f, 0.12f) : new Vector3(0.12f, 0.55f, hd * 2f);
                    b.Box(c, size, (i & 1) == 0 ? red : white);
                }
                b.Sphere(new Vector3(0f, 0.05f, 0f), new Vector3(hw * 0.7f, 0.55f, hd * 0.7f), 10, 6, new FlMat(130, 92, 60, 0.95f), 0.2f);
                b.Box(new Vector3(hw * 0.4f, 0f, -hd * 0.3f), new Vector3(0.08f, 1.3f, 0.08f), grey);
                b.Box(new Vector3(hw * 0.4f, 1.2f, -hd * 0.3f), new Vector3(0.7f, 0.5f, 0.06f), yellow);
                break;
            }
            case 'G':
            {
                bool alongX = w >= d;
                float len = Mathf.Max(w, d);
                Vector3 post = alongX ? new Vector3(-w * 0.5f, 0f, 0f) : new Vector3(0f, 0f, -d * 0.5f);
                b.Cylinder(post, post + Vector3.up * 1.1f, 0.18f, 0.15f, 10, grey);
                b.Box(post, new Vector3(0.55f, 0.14f, 0.55f), black);
                GameObject arm = new GameObject("Arm");
                _arm = arm.transform;
                _arm.SetParent(_visual, false);
                _arm.localPosition = post + Vector3.up * 1.0f;
                FlMeshBuilder a = new FlMeshBuilder();
                int n = Mathf.Max(3, Mathf.RoundToInt(len / 0.45f));
                float seg = (len + 0.3f) / n;
                for (int i = 0; i < n; i++)
                {
                    float o = seg * (i + 0.5f);
                    // ustten bakista net gorunsun diye kalin kol
                    Vector3 c = alongX ? new Vector3(o, -0.11f, 0f) : new Vector3(0f, -0.11f, o);
                    Vector3 size = alongX ? new Vector3(seg, 0.22f, 0.32f) : new Vector3(0.32f, 0.22f, seg);
                    a.Box(c, size, (i & 1) == 0 ? red : white);
                }
                MeshRenderer ar = FlEnv.Spawn("ArmMesh", _arm, Keep(a.ToMesh("gate_arm")), FlEnv.Lit, 0, true);
                ar.transform.localPosition = Vector3.zero;
                break;
            }
            case 'P':
            {
                // zebra cizgileri
                int n = Mathf.Max(3, Mathf.RoundToInt(w / 0.7f));
                float seg = w / n;
                for (int i = 0; i < n; i += 1)
                {
                    if ((i & 1) == 1) continue;
                    float x0 = -w * 0.5f + seg * i, x1 = x0 + seg;
                    b.Quad(new Vector3(x0, 0.03f, -d * 0.5f), new Vector3(x0, 0.03f, d * 0.5f), new Vector3(x1, 0.03f, d * 0.5f), new Vector3(x1, 0.03f, -d * 0.5f), white);
                }
                for (int i = 0; i < 3; i++) _walkers.Add(BuildWalker(board.transform, i));
                for (int i = 0; i < _walkers.Count; i++) _walkerSide.Add(1f);
                break;
            }
        }
        if (b.Count > 0)
        {
            MeshRenderer r = FlEnv.Spawn("Mesh", _visual, Keep(b.ToMesh("obstacle_" + Kind)), FlEnv.LitTwoSided, 0, Kind != 'P');
            r.transform.localPosition = Vector3.zero;
        }
        Car3DSettings.SetLayer(_visual);
        for (int i = 0; i < _walkers.Count; i++) Car3DSettings.SetLayer(_walkers[i]);
    }

    private static void Cones(FlMeshBuilder b, float w, float d, FlMat orange, FlMat white, FlMat black)
    {
        // koniler engelin kapladigi alani doldurur (carpisma alaniyla gorunus ayni boyda)
        int nx = Mathf.Max(1, Mathf.RoundToInt(w / 0.75f)), nz = Mathf.Max(1, Mathf.RoundToInt(d / 0.75f));
        float cell = Mathf.Min(w / nx, d / nz);
        float R = cell * 0.47f, top = R * 0.16f, H = cell * 1.55f, baseH = 0.08f;
        float h1 = H * 0.36f, h2 = H * 0.56f;
        float r1 = (R - (R - top) * (h1 - baseH) / (H - baseH)) * 1.07f;
        float r2 = (R - (R - top) * (h2 - baseH) / (H - baseH)) * 1.07f;
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                Vector3 p = new Vector3(-w * 0.5f + w * (i + 0.5f) / nx, 0f, -d * 0.5f + d * (j + 0.5f) / nz);
                b.Box(p, new Vector3(cell * 0.92f, baseH, cell * 0.92f), black);
                b.Cylinder(p + Vector3.up * baseH, p + Vector3.up * H, R, top, 14, orange);
                b.Cylinder(p + Vector3.up * h1, p + Vector3.up * h2, r1, r2, 14, white, false);
            }
    }

    private static readonly Color32[] Shirts =
    {
        new Color32(70, 140, 230, 255), new Color32(240, 90, 110, 255), new Color32(90, 190, 110, 255), new Color32(250, 190, 60, 255)
    };

    private Transform BuildWalker(Transform parent, int i)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat shirt = new FlMat(Shirts[(i + Mathf.Abs(GetInstanceID())) % Shirts.Length], 0.7f);
        FlMat skin = new FlMat(236, 190, 150, 0.7f), pants = new FlMat(50, 55, 80, 0.8f), hair = new FlMat(60, 40, 30, 0.9f);
        b.Box(new Vector3(-0.1f, 0f, 0f), new Vector3(0.13f, 0.75f, 0.16f), pants);
        b.Box(new Vector3(0.1f, 0f, 0f), new Vector3(0.13f, 0.75f, 0.16f), pants);
        b.Cylinder(new Vector3(0f, 0.72f, 0f), new Vector3(0f, 1.3f, 0f), 0.22f, 0.2f, 10, shirt);
        b.Sphere(new Vector3(0f, 1.5f, 0f), new Vector3(0.17f, 0.19f, 0.17f), 10, 7, skin);
        b.Sphere(new Vector3(0f, 1.58f, -0.02f), new Vector3(0.18f, 0.12f, 0.18f), 10, 5, hair);
        GameObject go = new GameObject("Walker" + i);
        go.transform.SetParent(parent, false);
        MeshRenderer r = FlEnv.Spawn("Body", go.transform, Keep(b.ToMesh("walker")), FlEnv.Lit, 0, true);
        r.transform.localPosition = Vector3.zero;
        go.transform.localScale = Vector3.zero;
        go.SetActive(false);
        return go.transform;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _walkers.Count; i++) if (_walkers[i] != null) Destroy(_walkers[i].gameObject);
        if (_visual != null) Destroy(_visual.gameObject);
        for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
    }
}
