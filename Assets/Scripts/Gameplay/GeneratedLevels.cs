using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Bilgisayarla uretilip cozucuyle dogrulanan bolumler (51 ve sonrasi).
/// Her bolum mevcut haritalardan birinin sahnesini kullanir: sahne acilinca oradaki arabalar gizlenir,
/// Resources/Puzzle/levels.txt dosyasindaki dizilim ayni arabalardan kopyalanarak kurulur.
/// Satir bicimi:  harita;hamleSiniri;cozum;x,y,yon ...;engeller;ortam;yol   (yon: 0 yukari, 1 sag, 2 asagi, 3 sol)
/// Yol verilmisse haritanin yol kenarlari bolume ozel sekille degistirilir (ApplyRoad); 3D dunya da ona gore kurulur.
/// </summary>
public static class GeneratedLevels
{
    public const int FirstLevel = 51;
    private const string GenPrefix = "car_gen_";

    private struct Lvl
    {
        public int Map, Limit, Moves;
        public Vector3[] Cars; // x, y, yon
        public List<PuzzleObstacle.Spec> Obstacles;
        public string Look;       // ortam: park, city, ... [golden]
        public RoadShape Road;    // bolume ozel yol; yoksa haritanin kendi yolu
    }

    private static List<Lvl> _levels;

    private static List<Lvl> Levels
    {
        get
        {
            if (_levels == null) Load();
            return _levels;
        }
    }

    public static int Count => Levels.Count;

    public static bool IsGenerated(int level) => level >= FirstLevel && level < FirstLevel + Count;

    public static int MapOf(int level) => IsGenerated(level) ? Levels[level - FirstLevel].Map : level;

    public static int MoveLimit(int level) => IsGenerated(level) ? Levels[level - FirstLevel].Limit : int.MaxValue;

    /// <summary>Cozucunun buldugu en kisa cozum (sadece araba hamleleri).</summary>
    public static int ShortestMoves(int level) => IsGenerated(level) ? Levels[level - FirstLevel].Moves : 0;

    public static string SceneFor(int level, string baseName)
    {
        int map = MapOf(level);
        return map <= 1 ? baseName : baseName + "_Level" + map;
    }

    private static void Load()
    {
        _levels = new List<Lvl>();
        TextAsset t = Resources.Load<TextAsset>("Puzzle/levels");
        if (t == null) return;
        CultureInfo ci = CultureInfo.InvariantCulture;
        string[] lines = t.text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            string[] p = line.Split(';');
            if (p.Length < 4) continue;
            string[] cs = p[3].Split(' ');
            List<Vector3> cars = new List<Vector3>(cs.Length);
            for (int k = 0; k < cs.Length; k++)
            {
                string[] v = cs[k].Split(',');
                if (v.Length < 3) continue;
                cars.Add(new Vector3(float.Parse(v[0], ci), float.Parse(v[1], ci), int.Parse(v[2], ci)));
            }
            List<PuzzleObstacle.Spec> obs = null;
            if (p.Length >= 5 && p[4].Length > 0)
            {
                // engeller: TUR,x0,y0,x1,y1[,hamle]
                obs = new List<PuzzleObstacle.Spec>();
                string[] os = p[4].Split(' ');
                for (int k = 0; k < os.Length; k++)
                {
                    string[] v = os[k].Split(',');
                    if (v.Length < 5 || v[0].Length == 0) continue;
                    float x0 = float.Parse(v[1], ci), y0 = float.Parse(v[2], ci), x1 = float.Parse(v[3], ci), y1 = float.Parse(v[4], ci);
                    obs.Add(new PuzzleObstacle.Spec
                    {
                        Kind = v[0][0],
                        Area = Rect.MinMaxRect(x0, y0, x1, y1),
                        Moves = v.Length > 5 ? int.Parse(v[5], ci) : 0
                    });
                }
            }
            _levels.Add(new Lvl
            {
                Map = int.Parse(p[0], ci),
                Limit = int.Parse(p[1], ci),
                Moves = int.Parse(p[2], ci),
                Cars = cars.ToArray(),
                Obstacles = obs,
                Look = p.Length >= 6 ? p[5].Trim() : null,
                Road = p.Length >= 7 && p[6].Length > 0 ? ParseRoad(p[6]) : null
            });
        }
    }

    /// <summary>
    /// Gameplay sahnesi yuklendiginde (3D gorunum kurulmadan once) cagrilir. Uretilen bir bolumdeyse
    /// sahnedeki trafik arabalarini kaldirir ve bolumun arabalarini dizer.
    /// </summary>
    public static void ApplyToScene()
    {
        int level = LevelProgression.GetCurrentLevel();
        if (!IsGenerated(level)) return;
        Lvl lv = Levels[level - FirstLevel];

        PuzzleCarController[] scene = Object.FindObjectsByType<PuzzleCarController>(FindObjectsSortMode.InstanceID);
        if (scene.Length == 0) return;

        if (lv.Road != null) ApplyRoad(lv.Road);

        // kalip: normal boy arabalar (buyuk kamyonlar dizilimde kullanilmiyor)
        List<PuzzleCarController> tpl = new List<PuzzleCarController>();
        for (int i = 0; i < scene.Length; i++)
        {
            Collider2D col = scene[i].GetComponent<Collider2D>();
            if (col == null) continue;
            Vector3 s = col.bounds.size;
            if (Mathf.Min(s.x, s.y) < 0.6f) tpl.Add(scene[i]);
        }
        if (tpl.Count == 0) tpl.AddRange(scene);

        // kaliplari gorunuse (sprite) gore grupla; her bolumde gruplar karisik sirayla dagitilir ki arabalar farkli olsun
        List<List<PuzzleCarController>> groups = new List<List<PuzzleCarController>>();
        Dictionary<string, int> groupOf = new Dictionary<string, int>();
        for (int i = 0; i < tpl.Count; i++)
        {
            SpriteRenderer sr = tpl[i].GetComponent<SpriteRenderer>();
            string key = sr != null && sr.sprite != null ? sr.sprite.name : tpl[i].name;
            if (!groupOf.TryGetValue(key, out int g))
            {
                g = groups.Count;
                groupOf[key] = g;
                groups.Add(new List<PuzzleCarController>());
            }
            groups[g].Add(tpl[i]);
        }
        int[] order = Shuffled(groups.Count, level * 7919 + 17);

        Transform parent = scene[0].transform.parent;
        for (int i = 0; i < lv.Cars.Length; i++)
        {
            List<PuzzleCarController> grp = groups[order[i % groups.Count]];
            PuzzleCarController src = grp[(i / groups.Count) % grp.Count];
            GameObject go = Object.Instantiate(src.gameObject, parent);
            go.name = GenPrefix + i;
            Vector3 c = lv.Cars[i];
            int face = Mathf.RoundToInt(c.z);
            go.transform.rotation = Quaternion.Euler(0f, 0f, FaceAngle(face));
            // veri, carpisma kutusunun merkezini verir; kutu ofsetini (kalibe gore degisir) duzelt
            Vector3 off = Vector3.zero;
            BoxCollider2D box = go.GetComponent<BoxCollider2D>();
            if (box != null) off = go.transform.TransformVector(box.offset);
            go.transform.position = new Vector3(c.x - off.x, c.y - off.y, src.transform.position.z);
            PuzzleCarController pc = go.GetComponent<PuzzleCarController>();
            if (pc != null) pc.SetFacing(face);
        }

        for (int i = 0; i < scene.Length; i++)
        {
            scene[i].gameObject.SetActive(false);
            Object.Destroy(scene[i].gameObject);
        }

        // yeni engeller (koni, bariyer, bariyer kolu, yaya gecidi): duvarlarla ayni katmanda
        if (lv.Obstacles != null && lv.Obstacles.Count > 0)
        {
            int wallLayer = 3;
            EdgeCollider2D[] edges = Object.FindObjectsByType<EdgeCollider2D>(FindObjectsSortMode.None);
            if (edges.Length > 0) wallLayer = edges[0].gameObject.layer;
            PuzzleObstacle.BuildAll(lv.Obstacles, wallLayer);
        }
        Physics2D.SyncTransforms();
    }

    // ------------------------------------------------------------------ bolume ozel yol ve gorunum
    /// <summary>Yolun iki kenari (asagidan yukari) ve ortadaki adaciklar, dunya birimi.</summary>
    public sealed class RoadShape
    {
        public Vector2[] Left, Right;
        public List<Rect> Islands = new List<Rect>();
    }

    /// <summary>Adacik carpisicilarinin adi (3D dunya yol maskesinden bunlari cikarir).</summary>
    public const string IslandName = "RoadIsland";

    /// <summary>Bicim: sol kenar|sag kenar|adaciklar   (kenar: "x,y x,y ...", adacik: "x0,y0,x1,y1 ...")</summary>
    public static RoadShape ParseRoad(string s)
    {
        string[] p = s.Split('|');
        if (p.Length < 2) return null;
        RoadShape r = new RoadShape { Left = ParsePoints(p[0]), Right = ParsePoints(p[1]) };
        if (p.Length > 2 && p[2].Length > 0)
            foreach (string o in p[2].Split(' '))
            {
                string[] v = o.Split(',');
                if (v.Length < 4) continue;
                CultureInfo ci = CultureInfo.InvariantCulture;
                r.Islands.Add(Rect.MinMaxRect(float.Parse(v[0], ci), float.Parse(v[1], ci), float.Parse(v[2], ci), float.Parse(v[3], ci)));
            }
        return r.Left.Length > 1 && r.Right.Length > 1 ? r : null;
    }

    private static Vector2[] ParsePoints(string s)
    {
        string[] t = s.Split(' ');
        Vector2[] pts = new Vector2[t.Length];
        for (int i = 0; i < t.Length; i++)
        {
            string[] v = t[i].Split(',');
            pts[i] = new Vector2(float.Parse(v[0], CultureInfo.InvariantCulture), float.Parse(v[1], CultureInfo.InvariantCulture));
        }
        return pts;
    }

    /// <summary>Uretilen bolumun ortami (harita sahnesinden bagimsiz). Yoksa false.</summary>
    public static bool TryLook(int level, out string theme, out bool golden)
    {
        theme = null;
        golden = false;
        if (!IsGenerated(level) || string.IsNullOrEmpty(Levels[level - FirstLevel].Look)) return false;
        string[] t = Levels[level - FirstLevel].Look.Split(' ');
        theme = t[0];
        golden = System.Array.IndexOf(t, "golden") > 0;
        return true;
    }

    /// <summary>Robotik platform bolumu mu: oyun sirasinda platform 180 derece doner (BoardSpin).</summary>
    public static bool Spins(int level) =>
        IsGenerated(level) && Levels[level - FirstLevel].Look is string s && System.Array.IndexOf(s.Split(' '), "spin") > 0;

    /// <summary>Buz pisti bolumu mu: oyuncunun arabasi engele kadar kayar.</summary>
    public static bool IsIce(int level) => TryLook(level, out string look, out _) && look == "ice";

    /// <summary>Volkan bolumu mu: her hamle lavi yukseltir, hamle bitince lav yola tasar.</summary>
    public static bool IsVolcano(int level) => TryLook(level, out string look, out _) && look == "volcano";

    /// <summary>Sahnedeki iki yol kenarini bolumun kendi yoluyla degistirir, adaciklari ekler.</summary>
    private static void ApplyRoad(RoadShape road)
    {
        List<EdgeCollider2D> edges = new List<EdgeCollider2D>();
        foreach (EdgeCollider2D e in Object.FindObjectsByType<EdgeCollider2D>(FindObjectsSortMode.InstanceID))
            if (e.enabled && !e.isTrigger) edges.Add(e);
        if (edges.Count < 2) { Debug.LogError("[GeneratedLevels] sahnede yol kenari yok"); return; }
        SetEdge(edges[0], road.Left);
        SetEdge(edges[1], road.Right);
        for (int i = 2; i < edges.Count; i++) edges[i].enabled = false;
        foreach (Rect r in road.Islands)
        {
            GameObject go = new GameObject(IslandName);
            go.layer = edges[0].gameObject.layer;
            go.transform.position = new Vector3(r.center.x, r.center.y, 0f);
            Vector2 h = r.size * 0.5f;
            go.AddComponent<EdgeCollider2D>().points = new[]
            {
                new Vector2(-h.x, -h.y), new Vector2(h.x, -h.y), new Vector2(h.x, h.y), new Vector2(-h.x, h.y), new Vector2(-h.x, -h.y)
            };
        }
    }

    private static void SetEdge(EdgeCollider2D e, Vector2[] world)
    {
        Vector2[] local = new Vector2[world.Length];
        for (int i = 0; i < world.Length; i++) local[i] = (Vector2)e.transform.InverseTransformPoint(world[i]) - e.offset;
        e.points = local;
    }

    /// <summary>
    /// 3D gorunum kullanilamiyorsa (2D yedek): haritanin boyali resmi bu bolumun yoluna uymaz, yerine sade bir yol cizilir.
    /// </summary>
    public static void PaintFallbackMap()
    {
        int level = LevelProgression.GetCurrentLevel();
        if (!IsGenerated(level)) return;
        RoadShape road = Levels[level - FirstLevel].Road;
        if (road == null) return;
        SpriteRenderer map = null;
        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            if (sr.sprite != null && sr.bounds.size.x > 6f && (map == null || sr.bounds.size.x > map.bounds.size.x)) map = sr;
        if (map == null) return;

        TryLook(level, out string theme, out _);
        Color32 ground = theme == "snow" || theme == "ice" ? new Color32(232, 238, 246, 255) : theme == "desert" || theme == "beach" ? new Color32(222, 192, 140, 255)
            : theme == "park" ? new Color32(96, 150, 74, 255) : theme == "autumn" ? new Color32(150, 132, 66, 255) : theme == "robot" || theme == "space" ? new Color32(94, 100, 111, 255) : theme == "volcano" ? new Color32(120, 44, 24, 255) : new Color32(140, 142, 146, 255);
        Color32 asphalt = new Color32(70, 72, 78, 255), curb = new Color32(232, 230, 222, 255);
        Bounds b = map.bounds;
        const float cell = 0.05f;
        int w = Mathf.CeilToInt(b.size.x / cell), h = Mathf.CeilToInt(b.size.y / cell);
        bool[] on = new bool[w * h];
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++) on[j * w + i] = OnRoad(road, b.min.x + (i + 0.5f) * cell, b.min.y + (j + 0.5f) * cell);
        Color32[] px = new Color32[w * h];
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                int k = j * w + i;
                bool edge = !on[k] && ((i > 0 && on[k - 1]) || (i < w - 1 && on[k + 1]) || (j > 0 && on[k - w]) || (j < h - 1 && on[k + w]));
                px[k] = on[k] ? asphalt : edge ? curb : ground;
                // bitis cizgisi (damali)
                float wy = b.min.y + (j + 0.5f) * cell;
                if (on[k] && wy > 4.6f && wy < 4.9f) px[k] = (i / 3 + j / 3) % 2 == 0 ? new Color32(245, 245, 245, 255) : new Color32(20, 20, 22, 255);
            }
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        float scale = Mathf.Max(0.0001f, Mathf.Abs(map.transform.lossyScale.x));
        Vector2 pivot = new Vector2((map.transform.position.x - b.min.x) / b.size.x, (map.transform.position.y - b.min.y) / b.size.y);
        map.sprite = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, scale / cell);
    }

    private static bool OnRoad(RoadShape r, float x, float y)
    {
        for (int i = 0; i < r.Islands.Count; i++) if (r.Islands[i].Contains(new Vector2(x, y))) return false;
        float top = r.Left[r.Left.Length - 1].y;
        if (y >= top) y = top - 0.01f;      // yol yukarida devam eder
        return y > r.Left[0].y && x > EdgeX(r.Left, y) && x < EdgeX(r.Right, y);
    }

    private static float EdgeX(Vector2[] e, float y)
    {
        for (int i = 0; i + 1 < e.Length; i++) if (Mathf.Abs(e[i].x - e[i + 1].x) < 0.001f && y >= e[i].y && y < e[i + 1].y) return e[i].x;
        return e[e.Length - 1].x;
    }

    /// <summary>
    /// Uretilen bolumdeki bir arabanin 3D modeli (CarView3D cagirir). Uretilen araba degilse null.
    /// Her bolumde karisik bir torbadan dagitilir: renk / model cesitli olur, ayni bolum hep ayni gorunur.
    /// </summary>
    public static string TrafficModelFor(string carName)
    {
        if (string.IsNullOrEmpty(carName) || !carName.StartsWith(GenPrefix, System.StringComparison.Ordinal)) return null;
        if (!int.TryParse(carName.Substring(GenPrefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) || i < 0) return null;
        int level = LevelProgression.GetCurrentLevel();
        if (_bag == null || _bagLevel != level)
        {
            int[] o = Shuffled(TrafficBag.Length, level * 104729 + 3);
            _bag = new string[o.Length];
            for (int k = 0; k < o.Length; k++) _bag[k] = TrafficBag[o[k]];
            _bagLevel = level;
        }
        return _bag[i % _bag.Length];
    }

    private static readonly string[] TrafficBag =
    {
        "t_hatch_red", "t_sedan_blue", "t_taxi", "t_hatch_green", "t_sedan_grey", "t_sport_black",
        "t_hatch_red", "t_sedan_blue", "t_taxi", "t_hatch_green", "t_sedan_grey", "t_police"
    };

    private static string[] _bag;
    private static int _bagLevel = -1;

    /// <summary>Uretilen bolumun suresi (sn): zor bolumlerde daha uzun (en az 300, en fazla 600).</summary>
    public static int TimeLimit(int level)
    {
        if (!IsGenerated(level)) return 0;
        int m = Levels[level - FirstLevel].Moves;
        float sec = 300f + Mathf.Max(0, m - 17) * 12f;
        return Mathf.Clamp(Mathf.RoundToInt(sec / 10f) * 10, 300, 600);
    }

    private static int[] Shuffled(int n, int seed)
    {
        int[] a = new int[Mathf.Max(0, n)];
        for (int i = 0; i < a.Length; i++) a[i] = i;
        System.Random r = new System.Random(seed);
        for (int i = a.Length - 1; i > 0; i--)
        {
            int j = r.Next(i + 1);
            int t = a[i]; a[i] = a[j]; a[j] = t;
        }
        return a;
    }

    private static float FaceAngle(int face)
    {
        switch (face)
        {
            case 1: return -90f;
            case 2: return 180f;
            case 3: return 90f;
            default: return 0f;
        }
    }
}
