using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Bolum dogrulayici (1-150). hints.txt'teki kayitli cozumu, oyun kodundan ayri yazilmis bir hareket modeliyle
/// bastan sona oynatir: her araba hamlesi gercekten tam yapilabiliyor mu, oyuncu arada gereken yerlere surebiliyor mu,
/// sonunda bitise ulasiyor mu ve toplam hamle (surusler dahil) sinirin altinda mi.
///
/// "OK" oynanabilir bir cozumun var oldugunu gosterir. "PLAN FAILS" bolumun cozulemez oldugunu DEGIL, kayitli
/// cozumun bu modelde yurumedigini soyler (elle bakilmali).
///
/// Model:
///  * Araba hamlesi: ekseni boyunca bir yuva. Duvar / araba / oyuncu / kapali bariyer kolu engeldir. 1 hamle.
///  * Oyuncu surusu: engele kadar en fazla stepsPerInput adim; kismi adim; duvar kosesinde yana kayma. 1 hamle.
///  * Bariyer kolu (G) hamle sayisi esige ulasinca acilir; yaya gecidi (P) engel sayilmaz (oyuncu bekleyebilir).
/// "Kati" calisma yana kaymayi kapatir: oyunun yardimlari olmadan da yuruyor mu diye bakar.
///
/// Calistirma: Tools > Smart Driver > Level Cozulebilirlik Testi, ya da komut satirindan
///   Unity.exe -batchmode -nographics -projectPath . -executeMethod LevelSolvabilityCheck.RunBatch -solveOut rapor.tsv
/// Sahne degisiklikleri asla kaydedilmez; PlayerPrefs'e dokunulmaz.
/// </summary>
public static class LevelSolvabilityCheck
{
    private const int MaxLevel = 150;


    // oyun sabitleri (PuzzleCarController / TopDownStepMove2D)
    private const float CarLatTol = 0.03f, CarFrontTol = 0.02f, CarMinPartial = 0.1f, Grid = 0.05f;
    private const float PSkin = 0.012f, PMinPartial = 0.03f, CornerSlide = 0.5f, FinishSlide = 1.3f, FinishRange = 1.2f;

    [MenuItem("Tools/Smart Driver/Level Cozulebilirlik Testi")]
    public static void RunFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string back = EditorSceneManager.GetActiveScene().path;
        string outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/level_solvability.tsv"));
        bool ok = RunAll(1, MaxLevel, outPath, true);
        if (!string.IsNullOrEmpty(back)) EditorSceneManager.OpenScene(back);
        EditorUtility.DisplayDialog("Level testi", (ok ? "Tum bolumler cozulebilir ve hamle siniri yetiyor." : "SORUNLU BOLUM VAR.") +
                                    "\n\nRapor: " + outPath, "Tamam");
    }

    public static void RunBatch()
    {
        string outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/level_solvability.tsv"));
        int from = 1, to = MaxLevel;
        string[] a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++)
        {
            if (a[i] == "-solveOut") outPath = a[i + 1];
            if (a[i] == "-solveLevels")
            {
                string[] r = a[i + 1].Split('-');
                from = int.Parse(r[0]);
                to = r.Length > 1 ? int.Parse(r[1]) : from;
            }
        }
        bool ok = false;
        try { ok = RunAll(from, to, outPath, false); }
        catch (System.Exception e) { Debug.LogError("[LevelCheck] " + e); }
        EditorApplication.Exit(ok ? 0 : 1);
    }

    // ------------------------------------------------------------------ calistirma
    private static bool RunAll(int from, int to, string outPath, bool progress)
    {
        int count = to - from + 1;
        Board[] boards = new Board[count];
        string[] lines = new string[count];
        bool[] oks = new bool[count];

        // sahneler ana is parcaciginda, her harita bir kez acilarak okunur
        List<int> order = new List<int>();
        for (int l = from; l <= to; l++) order.Add(l);
        order.Sort((p, q) => { int c = MapOf(p).CompareTo(MapOf(q)); return c != 0 ? c : p.CompareTo(q); });
        for (int k = 0; k < order.Count; k++)
        {
            int level = order[k];
            if (progress && EditorUtility.DisplayCancelableProgressBar("Level testi", "Bolum " + level, k / (float)order.Count))
            {
                EditorUtility.ClearProgressBar();
                return false;
            }
            try { boards[level - from] = LoadBoard(level); }
            catch (System.Exception e) { lines[level - from] = level + "\tERROR " + e.Message.Replace('\t', ' ').Replace('\n', ' '); }
        }
        if (progress) EditorUtility.ClearProgressBar();

        // hesap saf matematik: paralel
        ParallelOptions po = new ParallelOptions { MaxDegreeOfParallelism = Mathf.Max(1, System.Environment.ProcessorCount / 2) };
        Parallel.For(0, count, po, i =>
        {
            if (boards[i] == null) return;
            try { lines[i] = CheckLevel(from + i, boards[i], out oks[i]); }
            catch (System.Exception e) { lines[i] = (from + i) + "\tERROR " + e.Message.Replace('\t', ' ').Replace('\n', ' '); }
        });

        int bad = 0;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("level\tmap\tcars\tmoves\tmoves_strict\tcar_moves\tlimit\tlimit_after_max_cut\twithout_last_step\tresult");
        for (int i = 0; i < count; i++) { if (!oks[i]) bad++; sb.AppendLine(lines[i]); }
        sb.AppendLine("# sorunlu bolum: " + bad);
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        File.WriteAllText(outPath, sb.ToString());
        Debug.Log("[LevelCheck] rapor: " + outPath + "  sorunlu: " + bad);
        return bad == 0;
    }

    private static int MapOf(int level)
    {
        GenLevel g = GenLevelData(level);
        return g != null ? g.Map : level;
    }

    private static readonly float[] Merges = { 0.15f, 0.06f, 0.03f };
    private static int Better(int a, int b) => a < 0 ? b : b < 0 ? a : Mathf.Min(a, b);

    private static string CheckLevel(int level, Board b, out bool ok)
    {
        CultureInfo ci = CultureInfo.InvariantCulture;
        int limit = b.Limit;
        int cut = limit == int.MaxValue ? limit : Mathf.Max(5, Mathf.CeilToInt(limit * 0.92f / 5f - 0.01f) * 5);
        // once kaba izgara; cozum cikmazsa inceltilir. Sure siniri bolum basina.
        System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
        int loose = -1, strict = -1;
        string why = "", whyStrict = "";
        foreach (float m in Merges) if (loose < 0 || loose > cut) loose = Better(loose, Replay(b, false, m, sw, 20000, out why));
        foreach (float m in Merges) if (strict < 0 || strict > cut) strict = Better(strict, Replay(b, true, m, sw, 30000, out whyStrict));
        // kayitli cozum yurumuyorsa: sonuna tek bir araba hamlesi eklemek yetiyor mu
        int extraMoves = -1;
        string extra = "";
        for (int c = 0; c < b.Cars.Count && loose < 0 && strict < 0; c++)
            for (int sg = -1; sg <= 1; sg += 2)
            {
                b.Steps.Add(new Vector2Int(c, sg));
                int v = Replay(b, false, Merges[1], sw, sw.ElapsedMilliseconds + 8000, out _);
                b.Steps.RemoveAt(b.Steps.Count - 1);
                if (v >= 0) { extra += " car" + c + (sg > 0 ? "+" : "-"); extraMoves = Better(extraMoves, v); }
            }
        int best = loose < 0 ? strict : strict < 0 ? loose : Mathf.Min(loose, strict);
        // kontrol: son araba hamlesi olmadan yurumemeli (arac her seye OK demiyor mu)
        string control = "-";
        if (b.Steps.Count > 0)
        {
            Vector2Int last = b.Steps[b.Steps.Count - 1];
            b.Steps.RemoveAt(b.Steps.Count - 1);
            control = Replay(b, false, Merges[1], sw, sw.ElapsedMilliseconds + 8000, out _) < 0 ? "fails" : "still ok";
            b.Steps.Add(last);
        }

        string res;
        ok = false;
        if (best < 0 && extraMoves >= 0 && extraMoves <= cut)
            res = "SOLVABLE in " + extraMoves + ", but the stored hint needs one more car move:" + extra;
        else if (best < 0) res = "PLAN FAILS: " + why;
        else if (best > limit) res = "OVER LIMIT";
        else if (best > cut) res = "OVER LIMIT AFTER ADAPTIVE CUT";
        else { ok = true; res = strict < 0 ? "OK (needs game assists: " + whyStrict + ")" : "OK"; }

        string L(int v) => v == int.MaxValue ? "none" : v.ToString(ci);
        return string.Join("\t", new[]
        {
            level.ToString(ci), b.Map.ToString(ci), b.Cars.Count.ToString(ci), loose.ToString(ci), strict.ToString(ci),
            b.Steps.Count.ToString(ci), L(limit), L(cut), control, res
        });
    }

    // ------------------------------------------------------------------ bolumu sahneden okuma
    private sealed class Car
    {
        public Vector2 Center0, Size, Axis;
        public int StepU;
    }

    private sealed class Gate
    {
        public Bounds Box;
        public int OpenAfter;
    }

    private sealed class Board
    {
        public int Map, Limit;
        public List<Vector2Int> Steps = new List<Vector2Int>();   // x: araba, y: isaret
        public List<Car> Cars = new List<Car>();
        public List<Vector4> CarWalls = new List<Vector4>();
        public List<Vector4> PlayerWalls = new List<Vector4>();
        public List<Gate> Gates = new List<Gate>();
        public Vector2 PlayerCenter, PlayerSize;
        public float PStep;
        public int PStepsPerInput;
        public Bounds Finish;
    }

    private static Board LoadBoard(int level)
    {
        Board b = new Board();
        GenLevel gen = GenLevelData(level);
        b.Map = gen != null ? gen.Map : level;
        b.Limit = LevelMoveLimits.ForLevel(level);
        string path = "Assets/Scenes/" + (b.Map <= 1 ? "Gameplayscene" : "Gameplayscene_Level" + b.Map) + ".unity";
        if (EditorSceneManager.GetActiveScene().path != path) EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

        TopDownStepMove2D player = Object.FindFirstObjectByType<TopDownStepMove2D>();
        if (player == null) throw new System.Exception("oyuncu yok: " + path);
        SerializedObject ps = new SerializedObject(player);
        b.PStep = ps.FindProperty("stepDistance").floatValue;
        // buz pistinde araba engele kadar kayar; -solveIce ile butun bolumler buz gibi denenir (yeni buz bolumu secmek icin)
        bool ice = GeneratedLevels.IsIce(level) || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-solveIce") >= 0;
        b.PStepsPerInput = ice ? 0 : ps.FindProperty("stepsPerInput").intValue;
        int playerMask = ps.FindProperty("obstacleMask").intValue;
        Bounds pb = Aabb(player.GetComponent<Collider2D>());
        b.PlayerCenter = pb.center;
        b.PlayerSize = pb.size;

        FinishLine fin = Object.FindFirstObjectByType<FinishLine>();
        if (fin == null) throw new System.Exception("bitis yok: " + path);
        b.Finish = Aabb(fin.GetComponentInChildren<Collider2D>());

        PuzzleCarController[] scene = Object.FindObjectsByType<PuzzleCarController>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);
        int carMask = scene.Length > 0 ? new SerializedObject(scene[0]).FindProperty("obstacleMask").intValue : playerMask;

        if (gen == null)
        {
            foreach (PuzzleCarController c in scene)
            {
                Bounds cb = Aabb(c.GetComponent<Collider2D>());
                b.Cars.Add(new Car
                {
                    Center0 = cb.center, Size = cb.size, Axis = c.FacingAxis,
                    StepU = Mathf.Max(1, Mathf.RoundToInt(c.StepDistance / Grid))
                });
            }
        }
        else BuildGenerated(b, gen, level, scene);

        ReadPlan(b, level);

        // duvarlar: tetikleyici olmayan, araba / oyuncu olmayan tum carpisicilar
        foreach (Collider2D c in Object.FindObjectsByType<Collider2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!c.enabled || c.isTrigger || c is CompositeCollider2D) continue;
            if (c.GetComponentInParent<PuzzleCarController>() != null || c.GetComponentInParent<TopDownStepMove2D>() != null) continue;
            if (gen != null && gen.Road != null && c is EdgeCollider2D) continue;   // bolumun kendi yolu gelecek
            List<Vector4> segs = Segments(c);
            if ((carMask & (1 << c.gameObject.layer)) != 0) b.CarWalls.AddRange(segs);
            if ((playerMask & (1 << c.gameObject.layer)) != 0) b.PlayerWalls.AddRange(segs);
        }

        if (gen != null && gen.Road != null)
        {
            List<Vector4> rs = new List<Vector4>();
            foreach (Vector2[] e in new[] { gen.Road.Left, gen.Road.Right })
                for (int i = 0; i + 1 < e.Length; i++) rs.Add(Seg(e[i], e[i + 1]));
            foreach (Rect r in gen.Road.Islands) rs.AddRange(BoxSegs(new Bounds(r.center, r.size)));
            b.CarWalls.AddRange(rs);
            b.PlayerWalls.AddRange(rs);
        }

        // uretilen bolumlerin engelleri
        if (gen != null)
        {
            foreach (GenObstacle o in gen.Obstacles)
            {
                Bounds ob = new Bounds(o.Area.center, new Vector3(o.Area.width, o.Area.height, 1f));
                if (o.Kind == 'G') b.Gates.Add(new Gate { Box = ob, OpenAfter = o.Moves });
                else if (o.Kind == 'P') continue;
                else { List<Vector4> s = BoxSegs(ob); b.CarWalls.AddRange(s); b.PlayerWalls.AddRange(s); }
            }
        }
        return b;
    }

    /// <summary>Kayitli cozum adimlari; cozumdeki araba sirasi, merkezi en yakin arabaya eslenir.</summary>
    private static void ReadPlan(Board b, int level)
    {
        PuzzleHints.Plan plan = PuzzleHints.For(level);
        if (plan == null) throw new System.Exception("hints.txt'te cozum yok");
        if (plan.Cars.Length != b.Cars.Count) throw new System.Exception("cozumde " + plan.Cars.Length + ", bolumde " + b.Cars.Count + " araba var");
        int[] map = new int[plan.Cars.Length];
        HashSet<int> used = new HashSet<int>();
        for (int i = 0; i < map.Length; i++)
        {
            int near = 0;
            for (int j = 1; j < b.Cars.Count; j++)
                if ((b.Cars[j].Center0 - plan.Cars[i]).sqrMagnitude < (b.Cars[near].Center0 - plan.Cars[i]).sqrMagnitude) near = j;
            float d = (b.Cars[near].Center0 - plan.Cars[i]).magnitude;
            if (d > 0.15f || !used.Add(near)) throw new System.Exception("cozumdeki araba " + i + " bolumdekiyle eslesmiyor (" + d + ")");
            map[i] = near;
        }
        foreach (PuzzleHints.Step s in plan.Steps) b.Steps.Add(new Vector2Int(map[s.Car], s.Sign));
    }

    /// <summary>Oyunun GeneratedLevels.ApplyToScene ile ayni kalip secimi: boyutlar ayni olsun.</summary>
    private static void BuildGenerated(Board b, GenLevel gen, int level, PuzzleCarController[] scene)
    {
        List<PuzzleCarController> tpl = new List<PuzzleCarController>();
        foreach (PuzzleCarController c in scene)
        {
            Collider2D col = c.GetComponent<Collider2D>();
            if (col == null) continue;
            Vector3 s = Aabb(col).size;
            if (Mathf.Min(s.x, s.y) < 0.6f) tpl.Add(c);
        }
        if (tpl.Count == 0) tpl.AddRange(scene);
        List<List<PuzzleCarController>> groups = new List<List<PuzzleCarController>>();
        Dictionary<string, int> groupOf = new Dictionary<string, int>();
        foreach (PuzzleCarController c in tpl)
        {
            SpriteRenderer sr = c.GetComponent<SpriteRenderer>();
            string key = sr != null && sr.sprite != null ? sr.sprite.name : c.name;
            if (!groupOf.TryGetValue(key, out int g)) { g = groups.Count; groupOf[key] = g; groups.Add(new List<PuzzleCarController>()); }
            groups[g].Add(c);
        }
        int[] order = Shuffled(groups.Count, level * 7919 + 17);
        for (int i = 0; i < gen.Cars.Count; i++)
        {
            List<PuzzleCarController> grp = groups[order[i % groups.Count]];
            PuzzleCarController src = grp[(i / groups.Count) % grp.Count];
            Vector3 d = gen.Cars[i];
            int face = Mathf.RoundToInt(d.z);
            // kalibin kendi (dondurulmemis) kutusu, yeni yone gore
            Vector2 local = LocalBoxSize(src);
            bool sideways = face == 1 || face == 3;
            Vector2 size = sideways ? new Vector2(local.y, local.x) : local;
            Vector2 axis = face == 1 ? Vector2.right : face == 2 ? Vector2.down : face == 3 ? Vector2.left : Vector2.up;
            b.Cars.Add(new Car
            {
                Center0 = new Vector2(d.x, d.y), Size = size, Axis = axis,
                StepU = Mathf.Max(1, Mathf.RoundToInt(src.StepDistance / Grid))
            });
        }
    }

    private static Vector2 LocalBoxSize(PuzzleCarController c)
    {
        Collider2D col = c.GetComponent<Collider2D>();
        Vector3 ls = c.transform.lossyScale;
        if (col is BoxCollider2D bx) return new Vector2(Mathf.Abs(bx.size.x * ls.x), Mathf.Abs(bx.size.y * ls.y));
        // kutu degilse: olculen kutu, kalibin su anki donusune gore geri cevrilir
        Bounds a = Aabb(col);
        float z = Mathf.Repeat(c.transform.eulerAngles.z, 180f);
        bool sideways = z > 45f && z < 135f;
        return sideways ? new Vector2(a.size.y, a.size.x) : new Vector2(a.size.x, a.size.y);
    }

    private static int[] Shuffled(int n, int seed)
    {
        int[] a = new int[Mathf.Max(0, n)];
        for (int i = 0; i < a.Length; i++) a[i] = i;
        System.Random r = new System.Random(seed);
        for (int i = a.Length - 1; i > 0; i--) { int j = r.Next(i + 1); int t = a[i]; a[i] = a[j]; a[j] = t; }
        return a;
    }

    // ------------------------------------------------------------------ levels.txt
    private sealed class GenObstacle { public char Kind; public Rect Area; public int Moves; }
    private sealed class GenLevel
    {
        public int Map, Moves;
        public List<Vector3> Cars = new List<Vector3>();
        public List<GenObstacle> Obstacles = new List<GenObstacle>();
        public GeneratedLevels.RoadShape Road;
    }

    private static List<GenLevel> _gen;

    private static GenLevel GenLevelData(int level)
    {
        if (_gen == null)
        {
            _gen = new List<GenLevel>();
            CultureInfo ci = CultureInfo.InvariantCulture;
            string text = File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Puzzle/levels.txt"));
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] p = line.Split(';');
                GenLevel g = new GenLevel { Map = int.Parse(p[0], ci), Moves = int.Parse(p[2], ci) };
                foreach (string c in p[3].Split(' '))
                {
                    string[] v = c.Split(',');
                    if (v.Length < 3) continue;
                    g.Cars.Add(new Vector3(float.Parse(v[0], ci), float.Parse(v[1], ci), int.Parse(v[2], ci)));
                }
                if (p.Length >= 5)
                    foreach (string o in p[4].Split(' '))
                    {
                        string[] v = o.Split(',');
                        if (v.Length < 5 || v[0].Length == 0) continue;
                        g.Obstacles.Add(new GenObstacle
                        {
                            Kind = v[0][0],
                            Area = Rect.MinMaxRect(float.Parse(v[1], ci), float.Parse(v[2], ci), float.Parse(v[3], ci), float.Parse(v[4], ci)),
                            Moves = v.Length > 5 ? int.Parse(v[5], ci) : 0
                        });
                    }
                if (p.Length >= 7 && p[6].Length > 0) g.Road = GeneratedLevels.ParseRoad(p[6]);
                _gen.Add(g);
            }
        }
        int i = level - 51;
        return i >= 0 && i < _gen.Count ? _gen[i] : null;
    }

    // ------------------------------------------------------------------ geometri (fizik motoru kullanilmaz)
    private static Bounds Aabb(Collider2D c)
    {
        List<Vector2> pts = new List<Vector2>();
        Transform t = c.transform;
        if (c is BoxCollider2D bx)
        {
            Vector2 h = bx.size * 0.5f + Vector2.one * bx.edgeRadius, o = bx.offset;
            pts.Add(t.TransformPoint(o + new Vector2(-h.x, -h.y))); pts.Add(t.TransformPoint(o + new Vector2(h.x, -h.y)));
            pts.Add(t.TransformPoint(o + new Vector2(h.x, h.y))); pts.Add(t.TransformPoint(o + new Vector2(-h.x, h.y)));
        }
        else if (c is PolygonCollider2D pc)
        {
            for (int k = 0; k < pc.pathCount; k++) foreach (Vector2 p in pc.GetPath(k)) pts.Add(t.TransformPoint(p + pc.offset));
        }
        else if (c is EdgeCollider2D e)
        {
            foreach (Vector2 p in e.points) pts.Add(t.TransformPoint(p + e.offset));
        }
        else if (c is CircleCollider2D cc)
        {
            Vector2 ctr = t.TransformPoint(cc.offset);
            float r = cc.radius * Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.y));
            pts.Add(ctr - Vector2.one * r); pts.Add(ctr + Vector2.one * r);
        }
        else if (c is CapsuleCollider2D cap)
        {
            Vector2 h = cap.size * 0.5f, o = cap.offset;
            pts.Add(t.TransformPoint(o - h)); pts.Add(t.TransformPoint(o + h));
            pts.Add(t.TransformPoint(o + new Vector2(h.x, -h.y))); pts.Add(t.TransformPoint(o + new Vector2(-h.x, h.y)));
        }
        else throw new System.Exception("desteklenmeyen carpisici: " + c.GetType().Name + " " + c.name);
        Bounds b = new Bounds(pts[0], Vector3.zero);
        foreach (Vector2 p in pts) b.Encapsulate(p);
        b.size = new Vector3(b.size.x, b.size.y, 1f);
        return b;
    }

    private static List<Vector4> Segments(Collider2D c)
    {
        List<Vector4> s = new List<Vector4>();
        Transform t = c.transform;
        if (c is EdgeCollider2D e)
        {
            Vector2[] p = e.points;
            for (int i = 0; i + 1 < p.Length; i++) s.Add(Seg(t.TransformPoint(p[i] + e.offset), t.TransformPoint(p[i + 1] + e.offset)));
        }
        else if (c is PolygonCollider2D pc)
        {
            for (int k = 0; k < pc.pathCount; k++)
            {
                Vector2[] p = pc.GetPath(k);
                for (int i = 0; i < p.Length; i++) s.Add(Seg(t.TransformPoint(p[i] + pc.offset), t.TransformPoint(p[(i + 1) % p.Length] + pc.offset)));
            }
        }
        else if (c is BoxCollider2D bx)
        {
            Vector2 h = bx.size * 0.5f, o = bx.offset;
            Vector2 a = t.TransformPoint(o + new Vector2(-h.x, -h.y)), b = t.TransformPoint(o + new Vector2(h.x, -h.y));
            Vector2 cc = t.TransformPoint(o + new Vector2(h.x, h.y)), d = t.TransformPoint(o + new Vector2(-h.x, h.y));
            s.Add(Seg(a, b)); s.Add(Seg(b, cc)); s.Add(Seg(cc, d)); s.Add(Seg(d, a));
        }
        else s.AddRange(BoxSegs(Aabb(c)));
        return s;
    }

    private static Vector4 Seg(Vector2 a, Vector2 b) => new Vector4(a.x, a.y, b.x, b.y);

    private static List<Vector4> BoxSegs(Bounds bb)
    {
        Vector2 a = bb.min, c = bb.max, b = new Vector2(c.x, a.y), d = new Vector2(a.x, c.y);
        return new List<Vector4> { Seg(a, b), Seg(b, c), Seg(c, d), Seg(d, a) };
    }

    /// <summary>Kutunun dir eksenindeki arka/on ve yanal araligi.</summary>
    private static void Span(Vector2 ctr, Vector2 size, Vector2 dir, Vector2 perp, out float a0, out float a1, out float l0, out float l1)
    {
        Vector2 mn = ctr - size * 0.5f, mx = ctr + size * 0.5f;
        float pa = Vector2.Dot(mn, dir), qa = Vector2.Dot(mx, dir), pl = Vector2.Dot(mn, perp), ql = Vector2.Dot(mx, perp);
        a0 = Mathf.Min(pa, qa); a1 = Mathf.Max(pa, qa); l0 = Mathf.Min(pl, ql); l1 = Mathf.Max(pl, ql);
    }

    /// <summary>
    /// Kutu dir yonunde giderken o kutusuna kadar bosluk. latTol: yanal ic ice gecme bu kadarsa engel degil.
    /// insideBlocks: zaten ic ice ise 0 (fizik "cast" gibi); false ise yok sayilir (arabalarin kurali gibi, frontTol ile).
    /// </summary>
    private static float BoxGap(Vector2 ctr, Vector2 size, Vector2 dir, Vector2 oc, Vector2 os, float latTol, float frontTol, bool insideBlocks)
    {
        Vector2 perp = new Vector2(-dir.y, dir.x);
        Span(ctr, size, dir, perp, out float aB, out float aF, out float l0, out float l1);
        Span(oc, os, dir, perp, out float oa0, out float oa1, out float ol0, out float ol1);
        if (Mathf.Min(l1, ol1) - Mathf.Max(l0, ol0) <= latTol) return float.MaxValue;
        if (oa1 <= aB + 0.0005f && insideBlocks) return float.MaxValue;   // tamamen arkada
        if (oa0 >= aF - frontTol) return Mathf.Max(0f, oa0 - aF);
        return insideBlocks && oa1 > aB + 0.0005f ? 0f : float.MaxValue;
    }

    private static float SegGap(Vector4 s, Vector2 ctr, Vector2 size, Vector2 dir, float latTol, float frontTol, bool insideBlocks)
    {
        Vector2 perp = new Vector2(-dir.y, dir.x);
        Span(ctr, size, dir, perp, out float aB, out float aF, out float l0, out float l1);
        Vector2 p = new Vector2(s.x, s.y), q = new Vector2(s.z, s.w);
        float pa = Vector2.Dot(p, dir), qa = Vector2.Dot(q, dir), pl = Vector2.Dot(p, perp), ql = Vector2.Dot(q, perp);
        float t0 = 0f, t1 = 1f;
        if (!Clip(pl - (l0 + latTol), ql - pl, ref t0, ref t1)) return float.MaxValue;
        if (!Clip((l1 - latTol) - pl, pl - ql, ref t0, ref t1)) return float.MaxValue;
        float u0 = t0, u1 = t1;
        if (insideBlocks)
        {
            // yanal bant icindeki parca kutunun icinden geciyorsa (arka ile on arasinda) temas: 0
            float lo = t0, hi = t1;
            if (Clip(pa - (aB + 0.0005f), qa - pa, ref lo, ref hi) && Clip((aF - 0.0005f) - pa, pa - qa, ref lo, ref hi)) return 0f;
        }
        if (!Clip(pa - (aF - frontTol), qa - pa, ref u0, ref u1)) return float.MaxValue;
        float a = Mathf.Min(pa + (qa - pa) * u0, pa + (qa - pa) * u1);
        return Mathf.Max(0f, a - aF);
    }

    private static bool Clip(float c0, float c1, ref float t0, ref float t1)
    {
        if (Mathf.Abs(c1) < 1e-7f) return c0 >= 0f;
        float tc = -c0 / c1;
        if (c1 > 0f) t0 = Mathf.Max(t0, tc); else t1 = Mathf.Min(t1, tc);
        return t0 <= t1;
    }

    // ------------------------------------------------------------------ duvar izgarasi (yalniz yakin parcalara bakmak icin)
    private sealed class WallGrid
    {
        private const float Cell = 0.5f;
        private readonly Dictionary<long, List<Vector4>> _cells = new Dictionary<long, List<Vector4>>();
        private static long Key(int cx, int cy) => ((long)cx << 32) ^ (uint)cy;

        public WallGrid(List<Vector4> segs)
        {
            foreach (Vector4 s in segs)
                for (int cx = Mathf.FloorToInt(Mathf.Min(s.x, s.z) / Cell); cx <= Mathf.FloorToInt(Mathf.Max(s.x, s.z) / Cell); cx++)
                    for (int cy = Mathf.FloorToInt(Mathf.Min(s.y, s.w) / Cell); cy <= Mathf.FloorToInt(Mathf.Max(s.y, s.w) / Cell); cy++)
                    {
                        if (!_cells.TryGetValue(Key(cx, cy), out List<Vector4> l)) _cells[Key(cx, cy)] = l = new List<Vector4>();
                        l.Add(s);
                    }
        }

        /// <summary>Kutunun dir yonunde dist kadar suprulen alanina (paylı) degen parcalar; tekrar edebilir.</summary>
        public void Query(Vector2 ctr, Vector2 size, Vector2 dir, float dist, List<Vector4> into)
        {
            into.Clear();
            Vector2 h = size * 0.5f + Vector2.one * 0.08f, e = ctr + dir * dist;
            Vector2 mn = Vector2.Min(ctr, e) - h, mx = Vector2.Max(ctr, e) + h;
            for (int cx = Mathf.FloorToInt(mn.x / Cell); cx <= Mathf.FloorToInt(mx.x / Cell); cx++)
                for (int cy = Mathf.FloorToInt(mn.y / Cell); cy <= Mathf.FloorToInt(mx.y / Cell); cy++)
                    if (_cells.TryGetValue(Key(cx, cy), out List<Vector4> l)) into.AddRange(l);
        }
    }

    // ------------------------------------------------------------------ cozumu oynatma
    // Kayitli cozumde her araba hamlesi tam yuva oldugu icin arabalarin yeri her adimda bellidir; tek bilinmeyen
    // oyuncunun yeridir. Her adimda oyuncunun surerek ulasabildigi tum konumlar en az hamleyle bulunur; araba
    // hamlesini engellemeyen her konum sonraki adimin baslangici olur. Yakin konumlar (Merges) birlestirilir ama
    // saklanan konum hep gercekten ulasilmis olandir: bulunan yol oynanabilirdir.
    private struct Node { public Vector2 P; public int Cost; }

    private sealed class Ctx
    {
        public Board B;
        public bool Strict, TimedOut;
        public float Merge;
        public System.Diagnostics.Stopwatch Sw;
        public long BudgetMs;
        public Dictionary<long, float> CarWallCache = new Dictionary<long, float>();
        public Vector2[] CarC;
        public bool[] GateOpen;
        public WallGrid CarGrid, PlayerGrid;
        public List<Vector4> Buf = new List<Vector4>();
    }

    private static readonly Vector2[] Dirs = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };

    /// <summary>Kayitli cozumle bitise en az toplam hamle; yurumezse -1.</summary>
    private static int Replay(Board b, bool strict, float merge, System.Diagnostics.Stopwatch sw, long budgetMs, out string why)
    {
        int n = b.Cars.Count;
        Ctx x = new Ctx
        {
            B = b, Strict = strict, Merge = merge, Sw = sw, BudgetMs = budgetMs, CarC = new Vector2[n], GateOpen = new bool[b.Gates.Count],
            CarGrid = new WallGrid(b.CarWalls), PlayerGrid = new WallGrid(b.PlayerWalls)
        };
        int[] off = new int[n];
        List<Node> src = new List<Node> { new Node { P = b.PlayerCenter, Cost = 0 } };
        int best = int.MaxValue;
        why = "";
        for (int k = 0; ; k++)
        {
            for (int i = 0; i < n; i++) x.CarC[i] = b.Cars[i].Center0 + b.Cars[i].Axis * (off[i] * Grid);
            List<Node> all = Reach(x, src, ref best);
            if (x.TimedOut) { why = "time limit at step " + k; break; }
            if (k == b.Steps.Count) break;
            int car = b.Steps[k].x, sg = b.Steps[k].y;
            src = new List<Node>();
            foreach (Node nd in all)
            {
                SetGates(x, nd.Cost);
                if (CarUnits(x, car, off[car], sg, nd.P) == b.Cars[car].StepU) src.Add(new Node { P = nd.P, Cost = nd.Cost + 1 });
            }
            if (src.Count == 0) { why = "step " + (k + 1) + "/" + b.Steps.Count + " car " + car + " cannot move"; break; }
            off[car] += sg * b.Cars[car].StepU;
        }
        if (best != int.MaxValue) return best;
        if (why.Length == 0) why = "finish not reachable after last step";
        return -1;
    }

    private static void SetGates(Ctx x, int cost)
    {
        for (int g = 0; g < x.GateOpen.Length; g++) x.GateOpen[g] = cost >= x.B.Gates[g].OpenAfter;
    }

    /// <summary>Arabalar dururken oyuncunun ulasabildigi konumlar, hamle sirasiyla. Bitise varis best'e yazilir.</summary>
    private static List<Node> Reach(Ctx x, List<Node> src, ref int best)
    {
        List<Node> res = new List<Node>();
        HashSet<(int, int, int)> seen = new HashSet<(int, int, int)>();
        List<List<Vector2>> buckets = new List<List<Vector2>>();
        void Push(Vector2 p, int cost)
        {
            while (buckets.Count <= cost) buckets.Add(null);
            (buckets[cost] ?? (buckets[cost] = new List<Vector2>())).Add(p);
        }
        foreach (Node s in src) Push(s.P, s.Cost);
        for (int cost = 0; cost < buckets.Count && cost < best; cost++)
        {
            List<Vector2> l = buckets[cost];
            if (l == null) continue;
            SetGates(x, cost);
            int mask = 0, nextGate = int.MaxValue;
            for (int g = 0; g < x.GateOpen.Length; g++)
            {
                if (x.GateOpen[g]) mask |= 1 << g;
                else nextGate = Mathf.Min(nextGate, x.B.Gates[g].OpenAfter);
            }
            foreach (Vector2 p in l)
            {
                if (x.Sw.ElapsedMilliseconds > x.BudgetMs) { x.TimedOut = true; return res; }
                if (!seen.Add((Mathf.RoundToInt(p.x / x.Merge), Mathf.RoundToInt(p.y / x.Merge), mask))) continue;
                res.Add(new Node { P = p, Cost = cost });
                bool canDrive = false;
                foreach (Vector2 d in Dirs)
                {
                    if (!Drive(x, p, d, x.B.PStepsPerInput, out Vector2 np, out bool won)) continue;
                    canDrive = true;
                    if (won) best = Mathf.Min(best, cost + 1);
                    else Push(np, cost + 1);
                }
                // kapali bariyer: ileri geri surerek hamle doldurulur (yaklasik ayni yere donulur)
                if (canDrive && nextGate != int.MaxValue) Push(p, Mathf.Max(nextGate + 1, cost + 2));
            }
            buckets[cost] = null;
        }
        return res;
    }

    /// <summary>Oyunun araba kurali: siradaki yuvaya kadar, yer yoksa engele kadar (0.05 izgara, en az 0.1).</summary>
    private static int CarUnits(Ctx x, int i, int off, int sg, Vector2 playerC)
    {
        Board b = x.B;
        Car car = b.Cars[i];
        Vector2 dir = car.Axis * sg;
        Vector2 ctr = x.CarC[i];
        float max = car.StepU * Grid + 0.1f;

        long ck = ((long)i << 20) | ((long)(sg > 0 ? 1 : 0) << 19) | (long)(off + 1000);
        if (!x.CarWallCache.TryGetValue(ck, out float free))
        {
            free = max;
            x.CarGrid.Query(ctr, car.Size, dir, max, x.Buf);
            foreach (Vector4 w in x.Buf) free = Mathf.Min(free, SegGap(w, ctr, car.Size, dir, CarLatTol, CarFrontTol, false));
            x.CarWallCache[ck] = free;
        }
        if (free < CarMinPartial - 0.001f) return 0;
        for (int j = 0; j < b.Cars.Count; j++)
        {
            if (j == i) continue;
            free = Mathf.Min(free, BoxGap(ctr, car.Size, dir, x.CarC[j], b.Cars[j].Size, CarLatTol, CarFrontTol, false));
        }
        for (int g = 0; g < b.Gates.Count; g++)
            if (!x.GateOpen[g]) free = Mathf.Min(free, BoxGap(ctr, car.Size, dir, b.Gates[g].Box.center, b.Gates[g].Box.size, CarLatTol, CarFrontTol, false));
        free = Mathf.Min(free, BoxGap(ctr, car.Size, dir, playerC, b.PlayerSize, CarLatTol, CarFrontTol, false));

        int along = off * sg;
        int mod = ((along % car.StepU) + car.StepU) % car.StepU;
        int next = mod == 0 ? car.StepU : car.StepU - mod;
        if (free >= next * Grid - 0.012f) return next;
        int part = Mathf.FloorToInt((free + 0.002f) / Grid);
        return part * Grid >= CarMinPartial - 0.001f ? part : 0;
    }

    /// <summary>
    /// Oyuncu kutusunun dir yonunde gidebilecegi mesafe (en fazla maxDist) ve en yakin engelin araba olup olmadigi.
    /// Fizik "cast"ina yakin: kati modda yandan degen ya da ic ice olan sey 0 mesafede engeldir.
    /// </summary>
    private static float PlayerFree(Ctx x, Vector2 ctr, Vector2 size, Vector2 dir, float maxDist, out bool nearestIsCar)
    {
        Board b = x.B;
        float lat = x.Strict ? -0.005f : 0.001f;
        float nearest = float.MaxValue;
        nearestIsCar = false;
        x.PlayerGrid.Query(ctr, size, dir, maxDist + PSkin, x.Buf);
        foreach (Vector4 w in x.Buf)
        {
            float g = SegGap(w, ctr, size, dir, lat, 0f, x.Strict);
            if (g < nearest) { nearest = g; nearestIsCar = false; }
        }
        for (int g = 0; g < b.Gates.Count; g++)
        {
            if (x.GateOpen[g]) continue;
            float d = BoxGap(ctr, size, dir, b.Gates[g].Box.center, b.Gates[g].Box.size, lat, 0f, x.Strict);
            if (d < nearest) { nearest = d; nearestIsCar = false; }
        }
        for (int j = 0; j < b.Cars.Count; j++)
        {
            float d = BoxGap(ctr, size, dir, x.CarC[j], b.Cars[j].Size, lat, 0f, x.Strict);
            if (d < nearest) { nearest = d; nearestIsCar = true; }
        }
        if (nearest > maxDist + PSkin) { nearestIsCar = false; return maxDist; }
        return Mathf.Clamp(nearest - PSkin, 0f, maxDist);
    }

    /// <summary>Fizik BoxCast benzeri: kutu baslangicta bir seye degiyorsa 0.</summary>
    private static float CastFree(Ctx x, Vector2 ctr, Vector2 size, Vector2 dir, float dist)
    {
        Board b = x.B;
        float best = dist;
        x.PlayerGrid.Query(ctr, size, dir, dist, x.Buf);
        foreach (Vector4 w in x.Buf) best = Mathf.Min(best, SegGap(w, ctr, size, dir, 0f, 0f, true));
        for (int g = 0; g < b.Gates.Count; g++)
            if (!x.GateOpen[g]) best = Mathf.Min(best, BoxGap(ctr, size, dir, b.Gates[g].Box.center, b.Gates[g].Box.size, 0f, 0f, true));
        for (int j = 0; j < b.Cars.Count; j++) best = Mathf.Min(best, BoxGap(ctr, size, dir, x.CarC[j], b.Cars[j].Size, 0f, 0f, true));
        return best;
    }

    private static bool AtFinish(Ctx x, Vector2 pc)
    {
        Bounds f = x.B.Finish;
        Vector2 h = x.B.PlayerSize * 0.5f;
        return pc.x - h.x < f.max.x && pc.x + h.x > f.min.x && pc.y - h.y < f.max.y && pc.y + h.y > f.min.y;
    }

    /// <summary>TopDownStepMove2D.RunUntilBlocked ile ayni akis. Hareket ettiyse true.</summary>
    private static bool Drive(Ctx x, Vector2 start, Vector2 dir, int maxSteps, out Vector2 pos, out bool won)
    {
        Board b = x.B;
        pos = start;
        won = false;
        bool moved = false, slid = false;
        int steps = 0;
        for (int guard = 0; guard < 200; guard++)
        {
            if (maxSteps > 0 && steps >= maxSteps) break;
            float free = PlayerFree(x, pos, b.PlayerSize, dir, b.PStep, out bool isCar);
            if (free >= b.PStep - 0.001f)
            {
                pos += dir * b.PStep; moved = true; steps++;
                if (AtFinish(x, pos)) { won = true; return true; }
                continue;
            }
            if (!x.Strict && !isCar && !slid && TrySlide(x, pos, dir, out Vector2 slide))
            {
                slid = true; pos += slide; moved = true;
                if (AtFinish(x, pos)) { won = true; return true; }
                continue;
            }
            if (free > PMinPartial)
            {
                pos += dir * free; moved = true;
                if (AtFinish(x, pos)) { won = true; return true; }
            }
            break;
        }
        return moved;
    }

    private static bool TrySlide(Ctx x, Vector2 ctr, Vector2 dir, out Vector2 slide)
    {
        Board b = x.B;
        slide = Vector2.zero;
        bool finish = dir.y >= 0.5f && ctr.y + b.PlayerSize.y * 0.5f >= b.Finish.min.y - FinishRange;
        float maxSlide = finish ? FinishSlide : CornerSlide;
        Vector2 size = b.PlayerSize + new Vector2(0.02f, 0.02f);
        Vector2 perp = new Vector2(-dir.y, dir.x);
        float pref = 1f;
        if (finish) pref = Vector2.Dot((Vector2)b.Finish.center - ctr, perp) >= 0f ? 1f : -1f;
        float needF = Mathf.Min(b.PStep * 0.5f, 0.2f);
        for (float off = 0.04f; off <= maxSlide + 0.001f; off += 0.04f)
        {
            for (int k = 0; k < 2; k++)
            {
                Vector2 side = perp * (k == 0 ? pref : -pref);
                if (CastFree(x, ctr, size, side, off) < off - 0.0001f) continue;
                Vector2 shifted = ctr + side * off;
                if (CastFree(x, shifted, size, dir, needF + PSkin) < needF) continue;
                slide = side * off;
                return true;
            }
        }
        return false;
    }
}
