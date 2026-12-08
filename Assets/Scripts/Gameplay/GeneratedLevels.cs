using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Bilgisayarla uretilip cozucuyle dogrulanan bolumler (51 ve sonrasi).
/// Her bolum mevcut 50 haritadan birinin sahnesini kullanir: sahne acilinca oradaki arabalar gizlenir,
/// Resources/Puzzle/levels.txt dosyasindaki dizilim ayni arabalardan kopyalanarak kurulur.
/// Satir bicimi:  harita;hamleSiniri;enKisaCozum;x,y,yon x,y,yon ...   (yon: 0 yukari, 1 sag, 2 asagi, 3 sol)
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
                Obstacles = obs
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
