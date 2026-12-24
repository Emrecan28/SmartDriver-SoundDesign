using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Araba bulmaca bolumlerinin kilavuzu (her gameplay sahnesinde TutorialHand.TryStart ile kurulur).
/// Ipuclari bilgisayarla bulunup dogrulanmis cozumden gelir (PuzzleHints): her zaman dogru arabayi,
/// dogru yonu ve gerekiyorsa oyuncunun once nereye gitmesi gerektigini gosterir.
///  * Ilk 3 bolum (henuz bitirilmemisse): adim adim anlatim; seviye 1-2'de sure islemez.
///  * Bosta kalinca / takilinca / ampule dokununca: siradaki dogru hamle gosterilir.
///  * Oyuncu cozumden saptiysa: oyunun kendi kuraliyla su anki durumdan cozume donen en kisa yol
///    aranir (PuzzleHintSolver) ve oradan devam edilir. Bolum asla kendiliginden yeniden baslamaz.
/// </summary>
public sealed class CarPuzzleCoach : MonoBehaviour
{
    private int _level;
    private TopDownStepMove2D _player;
    private Collider2D _playerCol;
    private Collider2D _finishCol;

    private float _bestY;
    private float _lastProgress;
    private float _lastStuckHint = -999f;
    private int _lastCrashes;

    // cozum takibi
    private PuzzleHints.Plan _plan;
    private PuzzleCarController[] _planCars;
    private int _k;
    private bool _off;
    private Vector3 _expectedPlayer;
    private List<PuzzleHintSolver.Move> _detour;   // sapmadan sonra cozume donus hamleleri
    private int _detourTo;
    private bool _solveFailed;
    private bool[] _removed;
    private Vector3 _failPos;
    private bool _busy;
    private bool _solving;      // arka planda cozum hesaplaniyor
    private bool _urgent;       // oyuncu ampule basti, ipucunu bekliyor
    private string _reqOwner, _reqText;
    private int _ver;           // her araba hamlesinde artar (eski hesap sonuclari atilir)
    private float _settleAt;

    public static void Begin(int level)
    {
        if (FindFirstObjectByType<CarPuzzleCoach>() != null) return;
        // 51+ bolumler baska bir haritanin sahnesinde oynanir: sahne adi haritayi verir, bolumu degil
        int cur = LevelProgression.GetCurrentLevel();
        if (GeneratedLevels.IsGenerated(cur)) level = cur;
        GameObject go = new GameObject("CarPuzzleCoach");
        go.AddComponent<CarPuzzleCoach>()._level = level;
    }

    private bool Ended => GameplayTimerAndLevelUI.Instance != null && GameplayTimerAndLevelUI.Instance.IsEnded;

    private void OnEnable()
    {
        PuzzleCarController.Stepped += OnStepped;
        PuzzleCarController.Towed += OnTowed;
        GameHud.HintPressed += OnHintPressed;
    }

    private void OnDisable()
    {
        PuzzleCarController.Stepped -= OnStepped;
        PuzzleCarController.Towed -= OnTowed;
        GameHud.HintPressed -= OnHintPressed;
    }

    private IEnumerator Start()
    {
        _player = FindFirstObjectByType<TopDownStepMove2D>();
        if (_player == null) { Destroy(gameObject); yield break; }
        _playerCol = _player.GetComponent<Collider2D>();
        FinishLine fl = FindFirstObjectByType<FinishLine>();
        if (fl != null) _finishCol = fl.GetComponentInChildren<Collider2D>();

        // fizik konumlari otursun, sonra cozumdeki arabalari sahnedekilerle eslestir
        yield return null;
        BindPlan();
        _expectedPlayer = _playerCol != null ? _playerCol.bounds.center : _player.transform.position;

        // bolum giris yazisi (Fx.LevelIntro) ve arabanin girisi bitsin
        float t = 0f;
        while (t < 1.7f || GameplayStartSfx.Playing) { t += Time.unscaledDeltaTime; yield return null; }

        _bestY = _player.transform.position.y;
        _lastProgress = Time.unscaledTime;
        _lastCrashes = GameStats.Crashes;

        if (GuideProgress.Enabled && _level <= 3 && (!LevelProgression.IsCompleted(_level) || GuideProgress.Force))
            yield return Tutorial();

        GuideIdle.Begin(new IdleProfile
        {
            HintAfter = 7f,
            FunAfter = 15f,
            FunRepeat = 12f,
            Active = () => !Ended && Time.timeScale > 0f && !SettingsPanel.IsOpen && !PuzzleBoosters.Picking,
            Hint = () => Nudge("idle", null),
            Fun = Fun
        }, this);

        StartCoroutine(StuckWatch());
    }

    private void OnDestroy()
    {
        GameplayTimerAndLevelUI.Hold = false;
        GameHud.SetHintAttention(false);
    }

    // ------------------------------------------------------------------ cozum takibi
    private void BindPlan()
    {
        _plan = PuzzleHints.For(_level);
        if (_plan == null || _plan.Cars == null) { _plan = null; return; }
        PuzzleCarController[] scene = FindObjectsByType<PuzzleCarController>(FindObjectsSortMode.None);
        _planCars = new PuzzleCarController[_plan.Cars.Length];
        for (int i = 0; i < _plan.Cars.Length; i++)
        {
            float best = 0.2f;
            for (int j = 0; j < scene.Length; j++)
            {
                Collider2D c = scene[j] != null ? scene[j].GetComponent<Collider2D>() : null;
                if (c == null) continue;
                float d = ((Vector2)c.bounds.center - _plan.Cars[i]).magnitude;
                if (d < best) { best = d; _planCars[i] = scene[j]; }
            }
            if (_planCars[i] == null)
            {
                Debug.LogWarning("[Coach] bolum " + _level + ": cozumdeki araba " + i + " sahnede bulunamadi, eski ipucu kullaniliyor.");
                _plan = null;
                return;
            }
        }
    }

    private void OnStepped(PuzzleCarController car, int sign, bool full)
    {
        if (_plan == null) return;
        _solveFailed = false;
        _ver++;
        GameHud.SetHintAttention(false);
        if (_off)
        {
            // cozume donus yolundaysa siradaki hamle mi?
            if (_detour != null && _detour.Count > 0 && car == _planCars[_detour[0].Car] && sign == _detour[0].Sign)
            {
                _detour.RemoveAt(0);
                if (_detour.Count == 0) { _detour = null; _off = false; _k = _detourTo; }
                return;
            }
            _detour = null;
            return;
        }
        if (_k < _plan.Steps.Length)
        {
            PuzzleHints.Step st = _plan.Steps[_k];
            if (full && car == _planCars[st.Car] && sign == st.Sign)
            {
                _k++;
                Praise.Streak(++_good, car.CurrentBounds.center);
                if (st.Region != null && _playerCol != null) _expectedPlayer = _playerCol.bounds.center;
                return;
            }
        }
        _good = 0;
        _off = true;   // cozumden sapti: ipucu istenince su anki durumdan yeniden hesaplanir
        _detour = null;
    }

    /// <summary>
    /// Cekiciyle bir araba kaldirildi: cozumden o arabanin hamleleri cikarilir (araba gitti, yer acildi;
    /// kalan hamleler aynen gecerli). Oyuncunun o ana kadar yaptiklari da ayni sekilde sayilir.
    /// </summary>
    private void OnTowed(PuzzleCarController car)
    {
        if (_plan == null || _planCars == null) return;
        int r = System.Array.IndexOf(_planCars, car);
        if (r < 0) return;
        if (_removed == null) _removed = new bool[_planCars.Length];
        _removed[r] = true;
        _ver++;
        List<PuzzleHints.Step> keep = new List<PuzzleHints.Step>();
        int newK = 0;
        for (int i = 0; i < _plan.Steps.Length; i++)
        {
            if (_plan.Steps[i].Car == r) continue;
            if (i < _k) newK++;
            keep.Add(_plan.Steps[i]);
        }
        _plan = new PuzzleHints.Plan { Cars = _plan.Cars, Steps = keep.ToArray() };
        _k = newK;
        _detour = null;
        _solveFailed = false;
        if (_off) return;
        // cozumdeki konumu degismedi; ama cekilen araba yoldan cekildi, kalan plan gecerli
    }

    private bool PlayerIn(Rect[] region)
    {
        if (_playerCol == null || region == null) return true;
        return PointIn(_playerCol.bounds.center, region);
    }

    /// <summary>pad: pay. Izgara aramasi 0.05 araliklidir; ince bolgeleri kacirmasin diye GridPad kullanir.</summary>
    private static bool PointIn(Vector2 p, Rect[] region, float pad = 0.03f)
    {
        for (int i = 0; i < region.Length; i++)
        {
            Rect r = region[i];
            if (p.x >= r.xMin - pad && p.x <= r.xMax + pad && p.y >= r.yMin - pad && p.y <= r.yMax + pad) return true;
        }
        return false;
    }

    private Vector3 NearestRegionPoint(Rect[] region)
    {
        Vector2 p = _playerCol != null ? (Vector2)_playerCol.bounds.center : (Vector2)_player.transform.position;
        Vector2 best = region[0].center;
        float bd = float.MaxValue;
        for (int i = 0; i < region.Length; i++)
        {
            Rect r = region[i];
            // dikdortgenin icinde, oyuncuya en yakin ama kenara yapismayan nokta
            Vector2 q = new Vector2(Mathf.Clamp(p.x, r.xMin + r.width * 0.25f, r.xMax - r.width * 0.25f),
                                    Mathf.Clamp(p.y, r.yMin + r.height * 0.25f, r.yMax - r.height * 0.25f));
            float d = (q - p).sqrMagnitude;
            if (d < bd) { bd = d; best = q; }
        }
        return best;
    }

    // ------------------------------------------------------------------ ipucu hesaplama
    private enum HintKind { Car, Drive, Finish }

    private struct Hint
    {
        public HintKind Kind;
        public PuzzleCarController Car;   // Kind == Car
        public int Sign;                  // +1 ileri (dokun), -1 geri (kaydir)
        public Vector2 DriveDir;          // oyuncu arabasi icin kaydirma yonu
        public Vector3 Target;            // Drive / Finish: gidilecek yer
        public bool WaitGate;             // bariyer hamleyle acilacak: yon sadece hamle gecirmek icin
    }

    private Hint ComputeHint()
    {
        if (_plan == null) return ComputeHeuristic();
        if (_off)
        {
            if (_detour != null && _detour.Count > 0)
            {
                PuzzleCarController dc = _planCars[_detour[0].Car];
                if (dc != null && dc.CanMoveAlong(_detour[0].Sign)) return new Hint { Kind = HintKind.Car, Car = dc, Sign = _detour[0].Sign };
                if (dc != null && dc.BlockedByPlayer(_detour[0].Sign)) return DriveClear(dc, _detour[0].Sign);
            }
            return ComputeHeuristic();
        }
        if (_k >= _plan.Steps.Length) return PassTime(FinishHint());

        PuzzleHints.Step st = _plan.Steps[_k];
        PuzzleCarController car = _planCars[st.Car];
        if (st.Region != null && !PlayerIn(st.Region))
        {
            Hint go = DriveTo(NearestRegionPoint(st.Region));
            if (Route((a, b) => PointIn(b.center, st.Region), out Vector2 first, out _) || Grid(b => PointIn(b.center, st.Region, GridPad), out first, out _)) go.DriveDir = first;   // arabaya carptirmayan yol
            return PassTime(go);
        }
        if (car == null) return ComputeHeuristic();
        if (!car.CanFullStepAlong(st.Sign))
        {
            if (car.IsMoving || PuzzleCarController.AnyMoving) return new Hint { Kind = HintKind.Car, Car = car, Sign = st.Sign };
            if (car.BlockedByPlayer(st.Sign)) return DriveClear(car, st.Sign);
            _off = true;            // dizilim cozumden farkli: bir sonraki istekte yeniden hesaplanir
            _detour = null;
            return ComputeHeuristic();
        }
        return new Hint { Kind = HintKind.Car, Car = car, Sign = st.Sign };
    }

    /// <summary>
    /// Yol, belli sayida hamleden sonra kalkan bariyer yuzunden kapaliysa oraya kaydirmak hamle bile saymaz ve oyuncu
    /// takilir: bunun yerine arabanin gidebildigi baska bir yone hamle yaptirilir, bariyer kalkinca yola devam edilir.
    /// </summary>
    private Hint PassTime(Hint h)
    {
        if (_player == null || _playerCol == null) return h;
        bool gate = false;
        for (int i = 0; i < PuzzleObstacle.All.Count; i++)
        {
            PuzzleObstacle o = PuzzleObstacle.All[i];
            gate |= o != null && o.Kind == 'G' && o.Blocking;
        }
        Vector2 at = _playerCol.bounds.center;
        if (!gate || Moves(at, h.DriveDir)) return h;
        Vector2 side = new Vector2(h.DriveDir.y, h.DriveDir.x);
        foreach (Vector2 d in new[] { side, -side, -h.DriveDir })
        {
            if (!Moves(at, d)) continue;
            h.DriveDir = d;
            h.WaitGate = true;
            break;
        }
        return h;
    }

    private Hint DriveTo(Vector3 target)
    {
        Vector2 p = _playerCol != null ? (Vector2)_playerCol.bounds.center : (Vector2)_player.transform.position;
        Vector2 d = (Vector2)target - p;
        Vector2 dir = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? new Vector2(Mathf.Sign(d.x), 0f) : new Vector2(0f, Mathf.Sign(d.y));
        return new Hint { Kind = HintKind.Drive, DriveDir = dir, Target = target };
    }

    private Hint FinishHint()
    {
        Hint h = new Hint { Kind = HintKind.Finish, DriveDir = Vector2.up };
        if (_finishCol != null && _playerCol != null)
        {
            Bounds pb = _playerCol.bounds;
            float fx = _finishCol.bounds.center.x;
            if (fx < pb.min.x - 0.1f) h.DriveDir = Vector2.left;
            else if (fx > pb.max.x + 0.1f) h.DriveDir = Vector2.right;
            h.Target = _finishCol.bounds.center;
            Bounds fb = _finishCol.bounds;
            if (Route((a, b) => { a.Encapsulate(b); return Overlap2D(a, fb); }, out Vector2 first, out _) || Grid(b => Overlap2D(b, fb), out first, out _)) h.DriveDir = first;
        }
        return h;
    }

    /// <summary>
    /// Oyuncu cozumun istedigi yere artik varamiyorsa (or. geri dondu, araba arkasindan yolu kapatti): cozum, oyuncunun
    /// en son belli bir yerde durmasi gereken adima kadar geri sarilir; ipucu once o hamleleri geri aldirir.
    /// </summary>
    private void CheckReach()
    {
        if (_plan == null || _off || _playerCol == null || _rewinds >= 4) return;
        Rect[] region = _k < _plan.Steps.Length ? _plan.Steps[_k].Region : null;
        if (region != null)
        {
            if (PlayerIn(region) || Route((a, b) => PointIn(b.center, region), out _, out _) || Grid(b => PointIn(b.center, region, GridPad), out _, out _, true)) return;
        }
        else
        {
            if (_k < _plan.Steps.Length || _finishCol == null) return;
            Bounds fb = _finishCol.bounds;
            if (Route((a, b) => { a.Encapsulate(b); return Overlap2D(a, fb); }, out _, out _) || Grid(b => Overlap2D(b, fb), out _, out _, true)) return;
        }
        int back = _k - 1;
        while (back > 0 && _plan.Steps[back].Region == null) back--;
        if (back < 0) return;
        List<PuzzleHintSolver.Move> undo = new List<PuzzleHintSolver.Move>();
        for (int i = _k - 1; i >= back; i--) undo.Add(new PuzzleHintSolver.Move { Car = _plan.Steps[i].Car, Sign = -_plan.Steps[i].Sign });
        _rewinds++;
        _detour = undo;
        _detourTo = back;
        _off = true;
    }

    private const float GridPad = 0.036f;
    private int _rewinds;   // sonsuz geri sarma olmasin

    private static readonly Vector2[] Dirs = { Vector2.up, Vector2.left, Vector2.right, Vector2.down };

    /// <summary>
    /// Oyuncunun arabasi icin en az kaydirmali yol: her kaydirma oyundaki gibi araba boyu kadar ya da engele kadar gider.
    /// goal(onceki, sonraki): kaydirma hedefe ulastirdi mi. first: ilk kaydirmanin yonu, end: varilan yer.
    /// </summary>
    private bool Route(System.Func<Bounds, Bounds, bool> goal, out Vector2 first, out Vector2 end)
    {
        first = Vector2.up;
        end = Vector2.zero;
        if (_playerCol == null || _player == null) return false;
        Bounds pb = _playerCol.bounds;
        Queue<KeyValuePair<Vector2, int>> open = new Queue<KeyValuePair<Vector2, int>>();
        HashSet<Vector2Int> seen = new HashSet<Vector2Int> { Cell(pb.center) };
        Dictionary<Vector2Int, Vector2> from = new Dictionary<Vector2Int, Vector2>();
        open.Enqueue(new KeyValuePair<Vector2, int>(pb.center, -1));
        while (open.Count > 0 && seen.Count < 1500)
        {
            KeyValuePair<Vector2, int> at = open.Dequeue();
            for (int d = 0; d < Dirs.Length; d++)
            {
                Vector2 to = _player.SwipeEnd(at.Key, Dirs[d]);
                if ((to - at.Key).sqrMagnitude < 0.0004f) continue;
                int root = at.Value < 0 ? d : at.Value;
                if (goal(new Bounds(at.Key, pb.size), new Bounds(to, pb.size)))
                {
                    first = Dirs[root];
                    end = to;
                    _path.Clear();
                    _path.Add(to);
                    Vector2 back = at.Key;
                    _path.Add(back);
                    while (from.TryGetValue(Cell(back), out back)) _path.Add(back);
                    _path.Reverse();
                    return true;
                }
                if (!seen.Add(Cell(to))) continue;
                from[Cell(to)] = at.Key;
                open.Enqueue(new KeyValuePair<Vector2, int>(to, root));
            }
        }
        return false;
    }

    private readonly List<Vector2> _path = new List<Vector2>();     // son bulunan yol: arabadan hedefe duraklar

    private static Vector2Int Cell(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x * 20f), Mathf.RoundToInt(p.y * 20f));

    /// <summary>Cozum verisi olmayan durumlar icin eski yaklasik ipucu (yedek).</summary>
    private Hint ComputeHeuristic()
    {
        Hint h = FinishHint();
        if (_playerCol == null) return h;
        Bounds pb = _playerCol.bounds;
        PuzzleCarController blocker = null;
        float best = float.MaxValue;
        PuzzleCarController[] cars = FindObjectsByType<PuzzleCarController>(FindObjectsSortMode.None);
        float top = _finishCol != null ? _finishCol.bounds.max.y : float.MaxValue;
        for (int i = 0; i < cars.Length; i++)
        {
            PuzzleCarController c = cars[i];
            if (c == null || !c.isActiveAndEnabled) continue;
            Collider2D col = c.GetComponent<Collider2D>();
            if (col == null) continue;
            Bounds b = col.bounds;
            bool inColumn = b.min.x < pb.max.x - 0.06f && b.max.x > pb.min.x + 0.06f;
            if (!inColumn || b.min.y < pb.center.y || b.min.y > top) continue;
            float d = b.min.y - pb.max.y;
            if (d < best) { best = d; blocker = c; }
        }
        if (blocker == null) return h;
        int s = blocker.CanMoveAlong(1) ? 1 : (blocker.CanMoveAlong(-1) ? -1 : 1);
        return new Hint { Kind = HintKind.Car, Car = blocker, Sign = s };
    }

    // ------------------------------------------------------------------ gosterim
    private void ShowHint(string owner, string text, Hint? given = null)
    {
        if (Ended) return;
        Hint h = given ?? ComputeHint();
        GuideStep step;
        switch (h.Kind)
        {
            case HintKind.Car:
            {
                h.Car.Nudge();
                Vector2 dir = h.Car.FacingAxis * h.Sign;
                step = new GuideStep
                {
                    Target = GuideTarget.World(h.Car.transform),
                    Gesture = h.Sign > 0 ? GuideGesture.Tap : GuideGesture.Swipe,
                    SwipeDir = BoardSpin.Map(dir),
                    SwipeLength = 80f,
                    Ring = false,
                    Text = text ?? (h.Sign > 0 ? "TAP THIS CAR!" : "SWIPE THIS CAR BACK!")
                };
                Guide.ShowMarker(null);
                break;
            }
            default:
            {
                step = new GuideStep
                {
                    Target = GuideTarget.World(_player.transform),
                    Gesture = GuideGesture.Swipe,
                    SwipeDir = BoardSpin.Map(h.DriveDir),
                    SwipeLength = 110f,
                    Ring = false,
                    Text = (owner == "tutorial" ? text : null) ?? (h.WaitGate ? "KEEP MOVING -\nTHE BARRIER WILL LIFT!" : h.Kind == HintKind.Drive ? "DRIVE HERE FIRST!" : "NOW DRIVE TO THE FINISH!")
                };
                // gidilecek ara nokta isaretlenir; bitis cizgisinde isaret yok
                Guide.ShowMarker(h.Kind == HintKind.Drive && !h.WaitGate ? (Vector3?)h.Target : null);
                break;
            }
        }
        if (owner != "tutorial")
        {
            step.DismissOn = GuideDismiss.AnyPress;
            step.AutoHideAfter = owner == "stuck" ? 5f : 6.5f;
            step.OnContinue = () => Guide.ShowMarker(null);
        }
        Guide.Show(step, owner);
    }

    private void OnHintPressed()
    {
        if (Ended || _player == null) return;
        if (PuzzleBoosters.Picking) PuzzleBoosters.CancelPick();   // ampul: cekici secimi biter
        // ilk bolumlerde sinirsiz; sonra ayni durum icin bir hak (tekrar basmak yeniden dusmez)
        if (!HintStock.FreeAt(_level) && _paidVer != _ver && HintStock.Left <= 0)
        {
            HintOffer.Show(OnHintPressed);
            return;
        }
        PuzzleRun.Hints++;
        _lastProgress = Time.unscaledTime;
        RequestHint("hint", null);
    }

    private int _paidVer = -1;

    /// <summary>Hak, ipucu gercekten gosterilirken duser.</summary>
    private void PayHint()
    {
        if (HintStock.FreeAt(_level) || _paidVer == _ver) return;
        HintStock.TryUse();
        _paidVer = _ver;
    }

    /// <summary>Oyuncu bekliyor / takildi: ilk bolumlerde hamle gosterilir, sonra yalnizca ampul yanip soner.</summary>
    private void Nudge(string owner, string text)
    {
        GameHud.SetHintAttention(true);
        if (HintStock.FreeAt(_level)) RequestHint(owner, text);
    }

    /// <summary>Ipucu ister: oyuncu cozumden saptiysa once su anki durumdan cozume donus yolu hesaplanir.</summary>
    private void RequestHint(string owner, string text)
    {
        if (Ended) return;
        if (_busy)
        {
            // zaten hazirlaniyor: oyuncu ampule bastiysa o istek one gecer (dokunus bosa gitmez)
            if (owner == "hint") { _reqOwner = owner; _reqText = text; _urgent = true; }
            return;
        }
        _reqOwner = owner;
        _reqText = text;
        _urgent = owner == "hint";
        StartCoroutine(HintRoutine());
    }

    private IEnumerator HintRoutine()
    {
        _busy = true;
        float asked = -1f;
        bool thinking = false;
        for (int tries = 0; ; tries++)
        {
            float w = 0f;
            while (!Ended && (_solving || GameplayStartSfx.Playing || BoardSpin.Locked || ((PuzzleCarController.AnyMoving || _player.IsMoving) && w < 1.5f)))
            {
                w += Time.unscaledDeltaTime;
                if (_urgent && asked < 0f) asked = Time.unscaledTime;
                if (_urgent && !thinking && Time.unscaledTime - asked > 0.12f) { thinking = true; ShowThinking(); }
                yield return null;
            }
            if (_solveFailed && _playerCol != null && (_playerCol.bounds.center - _failPos).magnitude > 0.3f) _solveFailed = false;
            if (!Ended && !NeedSolve) CheckReach();
            if (Ended || !NeedSolve || tries >= 6) break;
            StartCoroutine(SolveNow());   // hesap surerken araba oynatilirsa birakilir, dongu yeniden baslatir
        }
        _busy = false;
        _urgent = false;
        if (!Ended)
        {
            if (_reqOwner == "hint") PayHint();
            ShowHint(_reqOwner, _reqText);
        }
        else if (thinking) Guide.HideIfOwner("hint");
    }

    /// <summary>Hesap hemen bitmiyorsa ampulun dokunusu aldigi gorulsun.</summary>
    private void ShowThinking()
    {
        Guide.ShowMarker(null);
        Guide.Show(new GuideStep
        {
            Target = GuideTarget.World(_player.transform),
            Gesture = GuideGesture.None,
            Ring = false,
            Text = "THINKING...",
            DismissOn = GuideDismiss.None,
            AutoHideAfter = 8f
        }, "hint");
    }

    // ------------------------------------------------------------------ ovgu ve ilerleme
    private int _good;                 // arka arkaya cozume uygun hamle
    private int _clearVer = -1;        // yol acik mi: son bakilan durum
    private bool _clearDone;

    /// <summary>Hamleler durunca bir kez bakilir: oyuncunun arabasi artik bitise gidebiliyor mu?</summary>
    private void WatchRoad()
    {
        if (_clearDone || _clearVer == _ver || _finishCol == null || _playerCol == null) return;
        bool first = _clearVer < 0;
        _clearVer = _ver;
        Bounds fb = _finishCol.bounds;
        if (!Route((a, b) => { a.Encapsulate(b); return Overlap2D(a, fb); }, out _, out _)) return;
        _clearDone = true;
        if (first) return;      // bastan aciksa kutlanacak bir sey yok
        // oklar bitis cizgisinde bitsin
        if (_path.Count > 1 && _path[_path.Count - 1].y > fb.center.y && _path[_path.Count - 2].y < fb.center.y)
            _path[_path.Count - 1] = new Vector2(_path[_path.Count - 1].x, fb.center.y);
        Praise.RoadClear(new List<Vector2>(_path), () => _player == null || _player.IsMoving || Ended);
    }

    /// <summary>Bolumun ne kadari cozuldu (0..1). Bilinmiyorsa -1 (oyuncuya tahmin gosterilmez).</summary>
    public static float Progress
    {
        get
        {
            CarPuzzleCoach c = FindFirstObjectByType<CarPuzzleCoach>();
            if (c == null || c._plan == null || c._plan.Steps.Length == 0) return -1f;
            int total = c._plan.Steps.Length, left = total - c._k;
            if (c._off)
            {
                if (c._detour == null || c._detour.Count == 0) return -1f;
                left = c._detour.Count + total - c._detourTo;
            }
            return Mathf.Clamp01(1f - (float)left / total);
        }
    }

    private bool NeedSolve => _plan != null && _off && (_detour == null || _detour.Count == 0) && !_solveFailed && _playerCol != null;

    /// <summary>
    /// Su anki dizilimden bitise en kisa yolu (cozumun bir adimina baglanarak) hesaplar. Once oyuncunun arabasi
    /// bulundugu yerde engel sayilir; yol yoksa oyuncu kenara cekilebilir kabul edilip yeniden aranir
    /// (araba yolu kapatiyorsa ipucu oyuncuyu en yakin bos yere yollar, basa degil).
    /// </summary>
    private IEnumerator SolveNow()
    {
        _solving = true;
        int v = _ver;
        List<Bounds> blockers = new List<Bounds>();
        for (int i = 0; i < PuzzleObstacle.All.Count; i++)
        {
            PuzzleObstacle o = PuzzleObstacle.All[i];
            if (o != null && o.Kind == 'G' && o.Blocking) blockers.Add(o.Bounds);
        }
        PuzzleHintSolver.Result res = null;
        yield return StartCoroutine(PuzzleHintSolver.Solve(_planCars, _plan, _player.OccupiedBounds, _removed, blockers, 150000, r => res = r, () => _urgent, () => v != _ver));
        if (res == null && v == _ver)
        {
            Bounds away = new Bounds(new Vector3(9999f, 9999f, 0f), Vector3.zero);
            yield return StartCoroutine(PuzzleHintSolver.Solve(_planCars, _plan, away, _removed, blockers, 150000, r => res = r, () => _urgent, () => v != _ver));
        }
        _solving = false;
        if (v != _ver) yield break;   // hesap surerken baska hamle yapildi: sonuc eski
        if (res == null) { _solveFailed = true; _failPos = _playerCol.bounds.center; }
        else if (res.Moves.Count == 0) { _off = false; _detour = null; _k = res.PlanIndex; }
        else { _detour = res.Moves; _detourTo = res.PlanIndex; }
    }

    /// <summary>Ipucu hep hazir dursun: oyuncu cozumden saptiysa hamleler durunca arka planda hesaplanir.</summary>
    private void Update()
    {
        if (_plan == null || _busy || _solving || Ended || _player == null) return;
        if (PuzzleCarController.AnyMoving || _player.IsMoving) { _settleAt = Time.unscaledTime; return; }
        if (Time.unscaledTime - _settleAt < 0.3f) return;
        WatchRoad();
        if (_solveFailed && _playerCol != null && (_playerCol.bounds.center - _failPos).magnitude > 0.3f) _solveFailed = false;
        if (NeedSolve) StartCoroutine(SolveNow());
    }

    // ------------------------------------------------------------------ oyuncu yolu kapatiyorsa: en yakin bos yer
    private static readonly List<Collider2D> _hits = new List<Collider2D>();
    private const int WallLayer = 3;

    /// <summary>
    /// Arabanin bu hamlesini oyuncunun arabasi kapatiyor: oyuncunun gidebilecegi (duvar / araba yok) ve hamleyi
    /// artik kapatmayan EN YAKIN yer bulunur; ipucu oraya surmeyi gosterir.
    /// </summary>
    private Hint DriveClear(PuzzleCarController car, int sign)
    {
        if (_playerCol == null || car == null) return DriveTo(_expectedPlayer);
        Bounds cb = car.CurrentBounds;
        Bounds sweep = cb;
        sweep.Encapsulate(new Bounds(cb.center + (Vector3)(car.FacingAxis * sign * (car.StepDistance + 0.05f)), cb.size));
        sweep.Expand(new Vector3(0.04f, 0.04f, 1f));
        if (Route((a, b) => !Overlap2D(b, sweep), out Vector2 first, out Vector2 end) || Grid(b => !Overlap2D(b, sweep), out first, out end))
            return new Hint { Kind = HintKind.Drive, DriveDir = first, Target = end };
        return DriveTo(_expectedPlayer);
    }

    /// <summary>
    /// Ince izgarada yol: oyuncu goal'e varabilir mi (kac kaydirma gerektigine bakmaz; dar yerler icin).
    /// ignoreTimed: hamleyle kalkan bariyer ve yaya gecidi acikmis gibi bak. dir: yolun ilk yarim araba boyundaki ana yon, target: varilan nokta.
    /// </summary>
    private bool Grid(System.Func<Bounds, bool> goal, out Vector2 dir, out Vector2 target, bool ignoreTimed = false)
    {
        dir = Vector2.up;
        target = Vector2.zero;
        if (_playerCol == null || _player == null) return false;
        Bounds pb = _player.OccupiedBounds;
        Vector2 size = new Vector2(Mathf.Max(0.1f, pb.size.x - 0.04f), Mathf.Max(0.1f, pb.size.y - 0.04f));

        List<Bounds> cars = new List<Bounds>();
        foreach (PuzzleCarController c in FindObjectsByType<PuzzleCarController>(FindObjectsSortMode.None))
            if (c != null && c.isActiveAndEnabled && !c.Removed) cars.Add(c.CurrentBounds);
        for (int i = 0; i < PuzzleObstacle.All.Count; i++)
        {
            PuzzleObstacle o = PuzzleObstacle.All[i];
            if (o != null && o.Blocking && !(ignoreTimed && o.Dynamic)) cars.Add(o.Bounds);
        }

        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(1 << WallLayer);
        filter.useTriggers = false;

        const float G = 0.05f;
        const int R = 200;
        int W = R * 2 + 1;
        Vector2 o0 = pb.center;
        int[] parentIdx = new int[W * W];
        for (int i = 0; i < parentIdx.Length; i++) parentIdx[i] = -2;
        Queue<int> q = new Queue<int>();
        int startIdx = R * W + R;
        parentIdx[startIdx] = -1;
        q.Enqueue(startIdx);
        int found = -1;
        int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
        while (q.Count > 0)
        {
            int cur = q.Dequeue();
            int cx = cur % W - R, cy = cur / W - R;
            Vector2 cp = o0 + new Vector2(cx, cy) * G;
            if (cur != startIdx && goal(new Bounds(cp, size))) { found = cur; break; }
            for (int d = 0; d < 4; d++)
            {
                int nx = cx + dx[d], ny = cy + dy[d];
                if (nx < -R || nx > R || ny < -R || ny > R) continue;
                int ni = (ny + R) * W + (nx + R);
                if (parentIdx[ni] != -2) continue;
                parentIdx[ni] = -3;   // denendi
                Vector2 np = o0 + new Vector2(nx, ny) * G;
                if (!PlayerFits(np, size, cars, filter, ignoreTimed)) continue;
                parentIdx[ni] = cur;
                q.Enqueue(ni);
            }
        }
        if (found < 0) return false;

        // hedef ve ilk gidis yonu (yolun ilk ~yarim araba boyu)
        target = o0 + new Vector2(found % W - R, found / W - R) * G;
        List<int> path = new List<int>();
        for (int at = found; at >= 0; at = parentIdx[at]) path.Add(at);
        path.Reverse();
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 p = o0 + new Vector2(path[i] % W - R, path[i] / W - R) * G;
            Vector2 d = p - o0;
            if (d.magnitude >= 0.45f || i == path.Count - 1)
            {
                dir = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? new Vector2(Mathf.Sign(d.x), 0f) : new Vector2(0f, Mathf.Sign(d.y));
                break;
            }
        }
        // ana yonde hemen bir seye dayaniyorsa: once yolun yana kayan ilk parcasi
        for (int i = 1; i < path.Count && !Moves(o0, dir); i++)
        {
            Vector2 a = new Vector2(path[i - 1] % W, path[i - 1] / W), b = new Vector2(path[i] % W, path[i] / W);
            dir = b - a;
        }
        return true;
    }

    /// <summary>Bu yone kaydirinca araba gercekten ilerler mi?</summary>
    private bool Moves(Vector2 from, Vector2 dir) => (_player.SwipeEnd(from, dir) - from).sqrMagnitude > 0.0004f;

    private static bool Overlap2D(Bounds a, Bounds b)
    {
        return a.min.x < b.max.x && a.max.x > b.min.x && a.min.y < b.max.y && a.max.y > b.min.y;
    }

    private bool PlayerFits(Vector2 c, Vector2 size, List<Bounds> blocks, ContactFilter2D filter, bool ignoreTimed)
    {
        Bounds b = new Bounds(c, size);
        for (int i = 0; i < blocks.Count; i++) if (Overlap2D(blocks[i], b)) return false;
        _hits.Clear();
        Physics2D.OverlapBox(c, size, 0f, filter, _hits);
        for (int i = 0; i < _hits.Count; i++)
        {
            Collider2D h = _hits[i];
            if (h == null || h.isTrigger) continue;
            if (h.GetComponentInParent<TopDownStepMove2D>() != null) continue;
            if (h.GetComponentInParent<PuzzleCarController>() != null) continue;
            if (ignoreTimed && h.TryGetComponent(out PuzzleObstacle o) && o.Dynamic) continue;
            return false;
        }
        return true;
    }

    private static IEnumerator Wait(float sec)
    {
        float end = Time.unscaledTime + sec;
        while (Time.unscaledTime < end) yield return null;
    }

    // ------------------------------------------------------------------ ilk bolumler (ogretici)
    private IEnumerator Tutorial()
    {
        bool holdTime = _level <= 2;
        GameplayTimerAndLevelUI.Hold = holdTime;
        int steps = _level == 3 ? 1 : 8;

        for (int i = 0; i < steps && !Ended; i++)
        {
            Hint h = ComputeHint();
            string text;
            if (h.Kind == HintKind.Car)
                text = h.Sign > 0 ? (i == 0 ? "TAP THIS CAR\nTO MOVE IT FORWARD!" : "TAP IT!")
                                  : (i == 0 ? "SWIPE ALONG THIS CAR\nTO PUSH IT BACK!" : "SWIPE IT BACK!");
            else if (h.Kind == HintKind.Drive)
                text = "DRIVE HERE FIRST!";
            else
                text = i == 0 ? "SWIPE TO DRIVE\nYOUR CAR!" : "THE ROAD IS CLEAR -\nSWIPE TO DRIVE!";
            ShowHint("tutorial", text, h);

            int moves = GameStats.Moves, k0 = _k;
            float waited = 0f;
            while (!Ended && GameStats.Moves == moves && _k == k0 && waited < 25f)
            {
                waited += Time.unscaledDeltaTime;
                if (h.Kind == HintKind.Drive && waited > 0.3f && ComputeHint().Kind != HintKind.Drive) break;
                if (h.Kind == HintKind.Finish && _player.IsMoving) break;
                yield return null;
            }
            Guide.HideIfOwner("tutorial");
            Guide.ShowMarker(null);
            float settle = 0f;
            while ((_player.IsMoving || PuzzleCarController.AnyMoving) && settle < 1f) { settle += Time.unscaledDeltaTime; yield return null; }

            if (h.Kind == HintKind.Finish && _finishCol != null && !Ended)
            {
                Guide.Show(new GuideStep
                {
                    Target = GuideTarget.World(_finishCol.transform),
                    Gesture = GuideGesture.Point,
                    Ring = false,
                    Text = "DRIVE TO THE FINISH LINE!",
                    AutoHideAfter = 2.4f,
                    DismissOn = GuideDismiss.AnyPress
                }, "tutorial");
                float w = 0f;
                while (Guide.Owner == "tutorial" && w < 2.6f) { w += Time.unscaledDeltaTime; yield return null; }
                break;
            }
        }

        if (_level == 3 && !Ended)
        {
            // carpisma haklari
            GameObject heart = GameObject.Find("Shield0");
            if (heart != null)
            {
                Guide.Show(new GuideStep
                {
                    Target = GuideTarget.Rect((RectTransform)heart.transform),
                    Gesture = GuideGesture.Point,
                    Text = "CAREFUL! DRIVING INTO\nA CAR COSTS A SHIELD",
                    AutoHideAfter = 3.2f,
                    DismissOn = GuideDismiss.AnyPress
                }, "tutorial");
            }
        }
        GameplayTimerAndLevelUI.Hold = false;
        _lastProgress = Time.unscaledTime;
    }

    // ------------------------------------------------------------------ takilma yardimi
    private IEnumerator StuckWatch()
    {
        while (!Ended)
        {
            float y = _player.transform.position.y;
            if (y > _bestY + 0.3f) { _bestY = y; _lastProgress = Time.unscaledTime; }

            bool crashed = GameStats.Crashes > _lastCrashes && GameStats.Crashes >= 2;
            _lastCrashes = GameStats.Crashes;
            bool slow = Time.unscaledTime - _lastProgress > 24f;
            if (GuideProgress.Enabled && (crashed || slow) && Time.unscaledTime - _lastStuckHint > 22f && !Guide.IsShowing && Time.timeScale > 0f && !PuzzleBoosters.Picking)
            {
                _lastStuckHint = Time.unscaledTime;
                _lastProgress = Time.unscaledTime;
                Nudge("stuck", crashed ? "OUCH! TRY MOVING\nTHIS ONE INSTEAD" : "STUCK? TRY THIS ONE!");
            }
            yield return new WaitForSecondsRealtime(1f);
        }
        GuideIdle.End();
        Guide.Hide();
        Guide.ShowMarker(null);
        GameHud.SetHintAttention(false);
    }

    // ------------------------------------------------------------------ eglence
    private void Fun()
    {
        int r = Random.Range(0, 3);
        if (r == 0)
        {
            GuideFun.Honk(this);
            Guide.Say(GuideTarget.World(_player.transform), GuideFun.Pick(GuideFun.CarLines));
        }
        else if (r == 1)
        {
            GuideFun.Zzz(this, GuideTarget.World(_player.transform));
            Guide.Say(GuideTarget.World(_player.transform), "Zzz... wake me up\nwhen we move!", 2.4f);
        }
        else
        {
            Hint h = ComputeHint();
            PuzzleCarController c = h.Kind == HintKind.Car ? h.Car : null;
            if (c == null)
            {
                PuzzleCarController[] all = FindObjectsByType<PuzzleCarController>(FindObjectsSortMode.None);
                if (all.Length > 0) c = all[Random.Range(0, all.Length)];
            }
            if (c != null)
            {
                c.Nudge();
                Sfx.CarPop();
                Guide.Say(GuideTarget.World(c.transform), GuideFun.Pick(GuideFun.BlockerLines));
            }
        }
    }
}
