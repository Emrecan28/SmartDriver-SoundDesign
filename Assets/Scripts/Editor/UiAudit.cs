using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// ARAYUZ DENETIMI (yalnizca editor araci; oyuna eklenmez).
/// Oyunu calistirir, ekranlari sirayla acar ve her ekranda sunlari olcer:
///  - ust uste binen ya da baska bir butonun altinda kalan butonlar,
///  - ekrandan tasan ya da parmak icin kucuk kalan butonlar,
///  - ekranda kendi cozunurlugunden buyuk cizilen (bulanik gorunen) gorseller ve iceri aktarma ayarlari.
/// Sonuc: proje klasorunde UiAudit/report.txt + her ekranin goruntusu.
/// Calistirma: Tools > Smart Driver > UI Audit  (ya da proje kokune bos bir "UiAudit.run" dosyasi birakmak).
/// </summary>
[InitializeOnLoad]
public static class UiAudit
{
    private const string ActiveKey = "UiAudit.active";
    private const string WorldKey = "UiAudit.world";
    private const string OutDir = "UiAudit";
    private const float TargetWidth = 1080f;        // olcum bu genislikteki bir telefona gore yapilir

    private sealed class Step
    {
        public string Label;
        public System.Action Act;
        public float Wait;
    }

    private sealed class SpriteUse
    {
        public Sprite Sprite;
        public float Ratio;
        public string Screen;
        public string Path;
    }

    private static List<Step> _steps;
    private static int _index = -1;
    private static int _phase;                      // 0: eylem, 1: bekle, 2: goruntu yazilsin
    private static double _until;
    private static StringBuilder _sb;
    private static readonly Dictionary<string, SpriteUse> Sprites = new Dictionary<string, SpriteUse>();
    private static readonly HashSet<string> Seen = new HashSet<string>();
    private static int _findings;

    static UiAudit()
    {
        if (SessionState.GetBool(ActiveKey, false)) EditorApplication.update += Tick;
        else EditorApplication.delayCall += CheckTrigger;
    }

    private static string Root => Path.GetDirectoryName(Application.dataPath);

    private static void CheckTrigger()
    {
        string trigger = Path.Combine(Root, "UiAudit.run");
        if (!File.Exists(trigger) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        try { File.Delete(trigger); } catch (System.Exception) { return; }
        Run();
    }

    [MenuItem("Tools/Smart Driver/UI Audit")]
    private static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        SessionState.SetBool(ActiveKey, true);
        SessionState.SetInt(WorldKey, (int)WorldState.Current);
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    // ------------------------------------------------------------------ tur
    private static void BuildSteps()
    {
        _steps = new List<Step>();
        Add("menu_first", () => { }, 3.5f);
        Add("menu_car", ClosePanels, 1.0f);
        Add("settings", () => SettingsPanel.Show(false), 1.3f);
        Add("garage_car", () => { SettingsPanel.Hide(); GarageScreen.Show(); }, 2.2f);
        Add("map_car", () => { GarageScreen.Hide(); Load("LevelScenes"); }, 2.6f);
        Add("puzzle_car", () => Load("Gameplayscene"), 3.2f);
        Add("pause_car", () => SettingsPanel.Show(true), 1.3f);
        Add("drive", () => { SettingsPanel.Hide(); Time.timeScale = 1f; DriverGame.Launch(); }, 3.2f);

        AddWorld(GameWorld.Plane, "plane");
        AddWorld(GameWorld.Ship, "ship");
    }

    private static void AddWorld(GameWorld w, string tag)
    {
        Add("menu_" + tag, () => { Time.timeScale = 1f; WorldState.Current = w; Load("Menuscenes"); }, 3.2f);
        Add("garage_" + tag, () => { ClosePanels(); GarageScreen.Show(); }, 2.2f);
        Add("map_" + tag, () => { GarageScreen.Hide(); if (w == GameWorld.Plane) FlightGame3D.ShowBoard(); else SeGame.ShowBoard(); }, 2.2f);
        Add("run_" + tag, () => { Time.timeScale = 1f; WorldRunGame.Launch(w); }, 4.2f);
        Add("career_" + tag, () => { Time.timeScale = 1f; if (w == GameWorld.Plane) FlightGame3D.Launch(1); else SeGame.Launch(3); }, 4.2f);
    }

    private static void Add(string label, System.Action act, float wait)
    {
        _steps.Add(new Step { Label = label, Act = act, Wait = wait });
    }

    private static void Load(string scene)
    {
        SceneManager.LoadScene(scene);
    }

    /// <summary>Acilista cikan pencereleri (gunluk odul vb.) kapatir.</summary>
    private static void ClosePanels()
    {
        KitPanel[] panels = Object.FindObjectsByType<KitPanel>(FindObjectsSortMode.None);
        for (int i = 0; i < panels.Length; i++)
            if (panels[i] != null) Object.Destroy(panels[i].gameObject);
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying)
        {
            // oyun durduysa (elle ya da hata ile) denetimi birak
            if (!EditorApplication.isPlayingOrWillChangePlaymode && _steps != null) Finish(false);
            return;
        }

        double now = EditorApplication.timeSinceStartup;
        if (_steps == null)
        {
            BuildSteps();
            _sb = new StringBuilder(8192);
            Sprites.Clear();
            Seen.Clear();
            _findings = 0;
            try
            {
                string dir = Path.Combine(Root, OutDir);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
            }
            catch (System.Exception) { }
            Vector2 gv = Handles.GetMainGameViewSize();
            _sb.AppendLine("UI AUDIT  " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "   game view " + gv.x + "x" + gv.y +
                           "   (sharpness measured for a " + TargetWidth + " px wide phone)");
            _index = 0;
            _phase = 0;
        }
        if (_index >= _steps.Count) { Finish(true); return; }

        Step s = _steps[_index];
        if (_phase == 0)
        {
            try { s.Act(); }
            catch (System.Exception e) { _sb.AppendLine("== " + s.Label + "  ACTION FAILED: " + e.Message); }
            _until = now + s.Wait;
            _phase = 1;
        }
        else if (_phase == 1 && now >= _until)
        {
            try { Analyze(s.Label); }
            catch (System.Exception e) { _sb.AppendLine("   ANALYZE FAILED: " + e.Message); }
            try
            {
                float gw = Handles.GetMainGameViewSize().x;
                int super = gw < 500f ? 3 : gw < 900f ? 2 : 1;
                ScreenCapture.CaptureScreenshot(Path.Combine(Root, OutDir, _index.ToString("00") + "_" + s.Label + ".png"), super);
            }
            catch (System.Exception) { }
            _until = now + 0.5f;
            _phase = 2;
        }
        else if (_phase == 2 && now >= _until)
        {
            _index++;
            _phase = 0;
        }
    }

    private static void Finish(bool complete)
    {
        EditorApplication.update -= Tick;
        SessionState.SetBool(ActiveKey, false);
        try
        {
            Time.timeScale = 1f;
            WorldState.Current = (GameWorld)SessionState.GetInt(WorldKey, 0);
        }
        catch (System.Exception) { }

        if (_sb != null)
        {
            if (!complete) _sb.AppendLine("!! stopped before the tour finished (step " + _index + ")");
            WriteSprites();
            _sb.AppendLine();
            _sb.AppendLine("TOTAL button findings: " + _findings);
            try { File.WriteAllText(Path.Combine(Root, OutDir, "report.txt"), _sb.ToString()); }
            catch (System.Exception e) { Debug.LogWarning("[UiAudit] " + e.Message); }
            Debug.Log("[UiAudit] finished: " + _findings + " button finding(s). See UiAudit/report.txt");
        }
        _steps = null;
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
    }

    // ------------------------------------------------------------------ olcum
    private struct Item
    {
        public Selectable S;
        public Rect R;
        public string Path;
    }

    private static void Analyze(string label)
    {
        _sb.AppendLine();
        _sb.AppendLine("== " + label + "   scene " + SceneManager.GetActiveScene().name);
        Vector2 view = Handles.GetMainGameViewSize();      // (editor dongusunde Screen.* oyun penceresini vermez)
        Rect screen = new Rect(0f, 0f, view.x, view.y);
        EventSystem es = EventSystem.current;
        PointerEventData ped = es != null ? new PointerEventData(es) : null;
        List<RaycastResult> hits = new List<RaycastResult>();
        List<Item> items = new List<Item>();
        int local = 0;

        Selectable[] all = Selectable.allSelectablesArray;
        for (int i = 0; i < all.Length; i++)
        {
            Selectable s = all[i];
            if (s == null || !s.isActiveAndEnabled || !s.IsInteractable()) continue;
            RectTransform rt = s.transform as RectTransform;
            Canvas cv = s.GetComponentInParent<Canvas>();
            if (rt == null || cv == null) continue;
            Rect r = ScreenRect(rt, cv);
            if (r.width < 1f || r.height < 1f || !r.Overlaps(screen)) continue;
            string path = PathOf(s.transform);

            // erisilebilir mi? (ortasina dokununca bu buton mu yakaliyor)
            if (ped != null)
            {
                ped.position = r.center;
                hits.Clear();
                es.RaycastAll(ped, hits);
                if (hits.Count == 0) continue;
                Transform top = hits[0].gameObject.transform;
                if (top != s.transform && !top.IsChildOf(s.transform))
                {
                    Selectable other = top.GetComponentInParent<Selectable>();
                    // ayni katmanda (ayni canvas) baska bir butonun altinda kalmak hatadir; ustteki pencere (ayri canvas) normaldir
                    if (other != null && other != s && !s.transform.IsChildOf(other.transform) && other.IsInteractable() &&
                        other.GetComponentInParent<Canvas>().rootCanvas == cv.rootCanvas && s.name != "Dim" && other.name != "Dim")
                        local += Finding(label, "COVERED   " + path + "   is under   " + PathOf(other.transform));
                    continue;       // bir panelin altinda: su an tiklanamaz, sorun degil
                }
            }

            float scale = Mathf.Max(0.0001f, cv.rootCanvas.scaleFactor);
            float minSide = Mathf.Min(r.width, r.height) / scale;
            if (minSide < 34f) local += Finding(label, "SMALL     " + path + "   " + minSide.ToString("0") + " units (min 34)");
            float inside = Area(Intersect(r, screen)) / Mathf.Max(1f, Area(r));
            if (inside < 0.88f && s.GetComponentInParent<ScrollRect>() == null) local += Finding(label, "OFFSCREEN " + path + "   " + ((1f - inside) * 100f).ToString("0") + "% outside the screen");
            items.Add(new Item { S = s, R = r, Path = path });
        }

        for (int a = 0; a < items.Count; a++)
            for (int b = a + 1; b < items.Count; b++)
            {
                Transform ta = items[a].S.transform, tb = items[b].S.transform;
                if (ta.IsChildOf(tb) || tb.IsChildOf(ta)) continue;
                float inter = Area(Intersect(items[a].R, items[b].R));
                if (inter <= 0f) continue;
                float frac = inter / Mathf.Max(1f, Mathf.Min(Area(items[a].R), Area(items[b].R)));
                if (frac >= 0.08f) local += Finding(label, "OVERLAP   " + items[a].Path + "   x   " + items[b].Path + "   " + (frac * 100f).ToString("0") + "%");
            }
        _sb.AppendLine("   buttons checked: " + items.Count + (local == 0 ? "   OK" : "   findings: " + local));

        // gorsel netligi
        float k = TargetWidth / Mathf.Max(1f, view.x);
        Image[] images = Object.FindObjectsByType<Image>(FindObjectsSortMode.None);
        for (int i = 0; i < images.Length; i++)
        {
            Image im = images[i];
            if (im == null || !im.isActiveAndEnabled || im.sprite == null || im.color.a < 0.05f) continue;
            if (im.type == Image.Type.Sliced || im.type == Image.Type.Tiled || im.canvas == null) continue;
            Rect r = ScreenRect(im.rectTransform, im.canvas);
            if (r.width < 2f || r.height < 2f || !r.Overlaps(screen)) continue;
            Sprite sp = im.sprite;
            float rw = r.width * k / Mathf.Max(1f, sp.rect.width), rh = r.height * k / Mathf.Max(1f, sp.rect.height);
            float ratio = im.preserveAspect ? Mathf.Min(rw, rh) : Mathf.Max(rw, rh);
            SpriteUse u;
            if (!Sprites.TryGetValue(sp.name, out u))
            {
                u = new SpriteUse { Sprite = sp };
                Sprites[sp.name] = u;
            }
            if (ratio > u.Ratio)
            {
                u.Ratio = ratio;
                u.Screen = label;
                u.Path = PathOf(im.transform);
            }
        }
    }

    private static int Finding(string label, string text)
    {
        if (!Seen.Add(label + "|" + text)) return 0;
        _sb.AppendLine("   " + text);
        _findings++;
        return 1;
    }

    private static void WriteSprites()
    {
        List<SpriteUse> list = new List<SpriteUse>(Sprites.Values);
        list.Sort((a, b) => b.Ratio.CompareTo(a.Ratio));
        _sb.AppendLine();
        _sb.AppendLine("SPRITES (drawn size / own pixels on a " + TargetWidth + " px phone; above 1.25 looks soft)");
        _sb.AppendLine("ratio | sprite | pixels | texture | format | mip | importer(max, source, compression) | where");
        for (int i = 0; i < list.Count; i++)
        {
            SpriteUse u = list[i];
            Sprite sp = u.Sprite;
            if (sp == null) continue;
            Texture2D tex = sp.texture;
            string imp = "-";
            string path = tex != null ? AssetDatabase.GetAssetPath(tex) : null;
            if (!string.IsNullOrEmpty(path))
            {
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti != null)
                {
                    int sw, sh;
                    ti.GetSourceTextureWidthAndHeight(out sw, out sh);
                    imp = "max " + ti.maxTextureSize + ", source " + sw + "x" + sh + ", " + ti.textureCompression + (ti.crunchedCompression ? " crunch" : "");
                    imp += "  " + path;
                }
            }
            _sb.AppendLine(u.Ratio.ToString("0.00") + " | " + sp.name + " | " + sp.rect.width.ToString("0") + "x" + sp.rect.height.ToString("0") + " | " +
                           (tex != null ? tex.width + "x" + tex.height + " | " + tex.format + " | " + (tex.mipmapCount > 1 ? "MIP" : "-") : "? | ? | ?") +
                           " | " + imp + " | " + u.Screen + ": " + u.Path);
        }
    }

    // ------------------------------------------------------------------ yardimcilar
    private static readonly Vector3[] Corners = new Vector3[4];

    private static Rect ScreenRect(RectTransform rt, Canvas cv)
    {
        Canvas root = cv.rootCanvas;
        Camera cam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        rt.GetWorldCorners(Corners);
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, Corners[i]);
            x0 = Mathf.Min(x0, p.x);
            y0 = Mathf.Min(y0, p.y);
            x1 = Mathf.Max(x1, p.x);
            y1 = Mathf.Max(y1, p.y);
        }
        return Rect.MinMaxRect(x0, y0, x1, y1);
    }

    private static Rect Intersect(Rect a, Rect b)
    {
        float x0 = Mathf.Max(a.xMin, b.xMin), y0 = Mathf.Max(a.yMin, b.yMin);
        float x1 = Mathf.Min(a.xMax, b.xMax), y1 = Mathf.Min(a.yMax, b.yMax);
        return x1 > x0 && y1 > y0 ? Rect.MinMaxRect(x0, y0, x1, y1) : new Rect(0f, 0f, 0f, 0f);
    }

    private static float Area(Rect r) => Mathf.Max(0f, r.width) * Mathf.Max(0f, r.height);

    private static string PathOf(Transform t)
    {
        string s = t.name;
        int depth = 0;
        for (Transform p = t.parent; p != null && depth < 3; p = p.parent, depth++) s = p.name + "/" + s;
        return s;
    }
}
