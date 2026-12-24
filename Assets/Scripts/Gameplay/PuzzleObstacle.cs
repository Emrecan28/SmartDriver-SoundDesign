using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 61+ bolumlerin yeni engelleri (Resources/Puzzle/levels.txt 5. alan):
///  C koni grubu, B beton bariyer, W yol calismasi  -> sabit engel (duvar gibi)
///  G bariyer kolu: belli sayida hamleden sonra kalkar (uzerindeki sayi kalan hamleyi gosterir)
///  P yaya gecidi: yayalar kaldirimda kendi yerlerinde bekler, sabit araliklarla ve yalniz zebranin ustunden gecer;
///    gecise az kala sari sayac, gecerken kirmizi sayac gorunur, araclar o seride giremez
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
    private sealed class Walker
    {
        public HumanFigure H;
        public float Row;        // zebranin icindeki kendi sirasi (0-1)
        public float Side;       // -1 sol kaldirimda, +1 sag kaldirimda
        public float Delay;
    }

    private readonly List<Walker> _walkers = new List<Walker>();
    private float _walkT = -1f, _wait = FirstWalk;
    private MeshRenderer _lampRed, _lampGreen;
    private RectTransform _sign;
    private TMP_Text _signText;
    private Image _signBg;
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
        UpdateSign(Blocking ? left : -1, SignRed);
    }

    private static readonly Color SignRed = new Color(0.86f, 0.16f, 0.16f, 0.95f), SignAmber = new Color(0.95f, 0.6f, 0.08f, 0.95f);

    /// <summary>Engelin ustundeki yuvarlak sayac; left eksi ise gizli.</summary>
    private void UpdateSign(int left, Color color)
    {
        if (_sign == null)
        {
            if (left < 0) return;
            GameObject cg = new GameObject("GateSign");
            cg.transform.SetParent(transform, false);
            UIKit.CreateCanvas(cg, 45);
            cg.GetComponent<GraphicRaycaster>().enabled = false;
            _signBg = UIKit.NewImage("Bg", cg.transform, WatchArt.Disc(), color);
            _sign = _signBg.rectTransform;
            _sign.anchorMin = _sign.anchorMax = Vector2.zero;
            _sign.sizeDelta = new Vector2(26f, 26f);
            Image rim = UIKit.NewImage("Rim", _sign, Guide.RingSprite(), Color.white);
            UIKit.Stretch(rim.rectTransform);
            _signText = UIKit.NewText("N", _sign, "", 13f, Color.white, TextAlignmentOptions.Center, true);
            UIKit.Stretch(_signText.rectTransform);
        }
        if (_sign.gameObject.activeSelf != left >= 0) _sign.gameObject.SetActive(left >= 0);
        if (left < 0) return;
        _signBg.color = color;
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
    // Her yayanin sabit bir yeri var: zebranin iki basinda, kaldirimda bekler. Dongu hep ayni: WalkEvery saniyede bir
    // gecis, son WarnFrom saniyede sari geri sayim. Sure dolunca serit doluysa araba cekilene kadar kaldirimda beklerler;
    // hicbir zaman zebranin disina cikmaz, arabanin ustune yurumezler.
    private const float FirstWalk = 9f, WalkEvery = 15f, WarnFrom = 3f, WalkSpeed = 1.75f;   // sn, sn, sn, m/sn
    private const float Curb = 0.24f;   // seridin disinda (kaldirimda) bekleme payi

    /// <summary>Son yayanin karsi kaldirima varmasina kadar gecen sure.</summary>
    private float WalkTime
    {
        get
        {
            float last = 0f;
            for (int i = 0; i < _walkers.Count; i++) last = Mathf.Max(last, _walkers[i].Delay);
            return last + (Area.width + Curb * 2f) * CarView3D.K / WalkSpeed;
        }
    }

    private void UpdateWalk()
    {
        if (_walkT < 0f)
        {
            if (!GameplayStartSfx.Playing && !BoardSpin.Locked) _wait = Mathf.Max(0f, _wait - Time.deltaTime);
            if (_wait <= 0f && Time.timeScale > 0f && !BoardSpin.Locked && LaneClear())
            {
                _walkT = 0f;
                SetBlocking(true);
            }
        }
        else
        {
            _walkT += Time.deltaTime;
            if (_walkT >= WalkTime)
            {
                for (int i = 0; i < _walkers.Count; i++) _walkers[i].Side = -_walkers[i].Side;   // artik karsi kaldirimda bekler
                _walkT = -1f;
                _wait = WalkEvery;
                SetBlocking(false);
            }
        }
        bool walking = _walkT >= 0f;
        if (_lampRed != null) { _lampRed.enabled = !walking; _lampGreen.enabled = walking; }
        if (walking) UpdateSign(Mathf.CeilToInt(WalkTime - _walkT), SignRed);
        else UpdateSign(_wait > 0f && _wait <= WarnFrom ? Mathf.CeilToInt(_wait) : -1, SignAmber);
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
        float len = Area.width + Curb * 2f, k = CarView3D.K;
        for (int i = 0; i < _walkers.Count; i++)
        {
            Walker w = _walkers[i];
            float dist = _walkT < 0f ? 0f : Mathf.Clamp((_walkT - w.Delay) * WalkSpeed / k, 0f, len);
            float x = w.Side < 0f ? Area.xMin - Curb + dist : Area.xMax + Curb - dist;
            float y = Area.yMin + Area.height * w.Row;
            bool moving = dist > 0f && dist < len, arrived = dist >= len;
            bool onCurb = x < Area.xMin || x > Area.xMax;
            w.H.Root.position = new Vector3(x * k, onCurb ? 0.15f : 0.01f, y * k);
            // karsiya varinca geri doner: hep yola bakarak bekler
            w.H.Root.rotation = Quaternion.Euler(0f, (w.Side < 0f) != arrived ? 90f : -90f, 0f);
            if (moving) w.H.Walk(dist * k); else w.H.Stand(Time.time);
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
                int seed = Mathf.RoundToInt(Area.center.x * 31f + Area.center.y * 97f) & 1023;
                for (int i = 0; i < 3; i++)
                    _walkers.Add(new Walker
                    {
                        H = HumanFigure.Create(board.transform, (HumanFigure.Look)((seed + i) % HumanFigure.LookCount), seed + i * 5, 1.12f),
                        Row = i == 0 ? 0.3f : i == 1 ? 0.72f : 0.86f, Side = i == 1 ? 1f : -1f, Delay = i * 0.55f
                    });
                BuildSignal(w, d);
                break;
            }
        }
        if (b.Count > 0)
        {
            MeshRenderer r = FlEnv.Spawn("Mesh", _visual, Keep(b.ToMesh("obstacle_" + Kind)), FlEnv.LitTwoSided, 0, Kind != 'P');
            r.transform.localPosition = Vector3.zero;
        }
        Car3DSettings.SetLayer(_visual);
        for (int i = 0; i < _walkers.Count; i++) Car3DSettings.SetLayer(_walkers[i].H.Root);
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

    /// <summary>Zebranin basindaki yaya isigi: kirmizi beklerken, yesil gecerken yanar.</summary>
    private void BuildSignal(float w, float d)
    {
        Vector3 p = new Vector3(w * 0.5f + 0.5f, 0.12f, d * 0.5f + 0.45f);
        FlMeshBuilder b = new FlMeshBuilder(), r = new FlMeshBuilder(), g = new FlMeshBuilder();
        FlMat pole = new FlMat(92, 96, 104, 0.45f, 0.4f), box = new FlMat(30, 32, 38, 0.6f);
        b.Cylinder(p, p + Vector3.up * 1.5f, 0.07f, 0.06f, 10, pole);
        b.Box(p + new Vector3(0f, 1.45f, 0f), new Vector3(0.36f, 0.78f, 0.28f), box);
        r.Sphere(p + new Vector3(0f, 2.05f, 0f), new Vector3(0.14f, 0.14f, 0.19f), 12, 7, new FlMat(255, 52, 40, 0.3f, 0f, 0f, FlMat.Emissive));
        g.Sphere(p + new Vector3(0f, 1.68f, 0f), new Vector3(0.14f, 0.14f, 0.19f), 12, 7, new FlMat(60, 235, 110, 0.3f, 0f, 0f, FlMat.Emissive));
        FlEnv.Spawn("Signal", _visual, Keep(b.ToMesh("walk_signal")), FlEnv.Lit, 0, true).transform.localPosition = Vector3.zero;
        _lampRed = FlEnv.Spawn("Red", _visual, Keep(r.ToMesh("walk_red")), FlEnv.Lit, 0, false);
        _lampGreen = FlEnv.Spawn("Green", _visual, Keep(g.ToMesh("walk_green")), FlEnv.Lit, 0, false);
        _lampRed.transform.localPosition = _lampGreen.transform.localPosition = Vector3.zero;
        _lampGreen.enabled = false;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _walkers.Count; i++) if (_walkers[i].H.Root != null) Destroy(_walkers[i].H.Root.gameObject);
        if (_visual != null) Destroy(_visual.gameObject);
        for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
    }
}
