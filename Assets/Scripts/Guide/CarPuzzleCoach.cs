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

        // bolum giris yazisi (Fx.LevelIntro) bitsin
        float t = 0f;
        while (t < 1.7f) { t += Time.unscaledDeltaTime; yield return null; }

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
            Hint = () => RequestHint("idle", null),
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
                if (st.Region != null && _playerCol != null) _expectedPlayer = _playerCol.bounds.center;
                return;
            }
        }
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
        Vector2 p = _playerCol.bounds.center;
        for (int i = 0; i < region.Length; i++)
        {
            Rect r = region[i];
            if (p.x >= r.xMin - 0.03f && p.x <= r.xMax + 0.03f && p.y >= r.yMin - 0.03f && p.y <= r.yMax + 0.03f) return true;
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
                if (dc != null && dc.BlockedByPlayer(_detour[0].Sign)) return DriveTo(_expectedPlayer);
            }
            // cozume donus bulunamadiysa: oyuncunun arabasi yolu kapatiyor olabilir, once yerine donsun
            if (_solveFailed && _playerCol != null && ((Vector2)_playerCol.bounds.center - (Vector2)_expectedPlayer).magnitude > 0.5f)
                return DriveTo(_expectedPlayer);
            return ComputeHeuristic();
        }
        if (_k >= _plan.Steps.Length) return FinishHint();

        PuzzleHints.Step st = _plan.Steps[_k];
        PuzzleCarController car = _planCars[st.Car];
        if (st.Region != null && !PlayerIn(st.Region)) return DriveTo(NearestRegionPoint(st.Region));
        if (car == null) return ComputeHeuristic();
        if (!car.CanFullStepAlong(st.Sign))
        {
            if (car.IsMoving || PuzzleCarController.AnyMoving) return new Hint { Kind = HintKind.Car, Car = car, Sign = st.Sign };
            if (car.BlockedByPlayer(st.Sign)) return DriveTo(_expectedPlayer);
            _off = true;            // dizilim cozumden farkli: bir sonraki istekte yeniden hesaplanir
            _detour = null;
            return ComputeHeuristic();
        }
        return new Hint { Kind = HintKind.Car, Car = car, Sign = st.Sign };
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
        }
        return h;
    }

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
                    SwipeDir = dir,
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
                    SwipeDir = h.DriveDir,
                    SwipeLength = 110f,
                    Ring = false,
                    Text = (owner == "tutorial" ? text : null) ?? (h.Kind == HintKind.Drive ? "DRIVE HERE FIRST!" : "NOW DRIVE TO THE FINISH!")
                };
                // gidilecek ara nokta isaretlenir; bitis cizgisinde isaret yok
                Guide.ShowMarker(h.Kind == HintKind.Drive ? (Vector3?)h.Target : null);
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
        _lastProgress = Time.unscaledTime;
        RequestHint("hint", null);
    }

    /// <summary>Ipucu ister: oyuncu cozumden saptiysa once su anki durumdan cozume donus yolu hesaplanir.</summary>
    private void RequestHint(string owner, string text)
    {
        if (_busy || Ended) return;
        StartCoroutine(HintRoutine(owner, text));
    }

    private IEnumerator HintRoutine(string owner, string text)
    {
        _busy = true;
        float w = 0f;
        while ((PuzzleCarController.AnyMoving || _player.IsMoving) && w < 1.5f) { w += Time.unscaledDeltaTime; yield return null; }
        if (_solveFailed && _playerCol != null && (_playerCol.bounds.center - _failPos).magnitude > 0.3f) _solveFailed = false;
        if (_plan != null && _off && (_detour == null || _detour.Count == 0) && !_solveFailed && _playerCol != null)
        {
            PuzzleHintSolver.Result res = null;
            Bounds pb = _player.OccupiedBounds;
            List<Bounds> blockers = new List<Bounds>();
            for (int i = 0; i < PuzzleObstacle.All.Count; i++)
            {
                PuzzleObstacle o = PuzzleObstacle.All[i];
                if (o != null && o.Kind == 'G' && o.Blocking) blockers.Add(o.Bounds);
            }
            yield return StartCoroutine(PuzzleHintSolver.Solve(_planCars, _plan, pb, _removed, blockers, 80000, r => res = r));
            if (res == null) { _solveFailed = true; _failPos = _playerCol.bounds.center; }
            else if (res.Moves.Count == 0) { _off = false; _detour = null; _k = res.PlanIndex; }
            else { _detour = res.Moves; _detourTo = res.PlanIndex; }
        }
        _busy = false;
        if (!Ended) ShowHint(owner, text);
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
            GameObject heart = GameObject.Find("Heart0");
            if (heart != null)
            {
                Guide.Show(new GuideStep
                {
                    Target = GuideTarget.Rect((RectTransform)heart.transform),
                    Gesture = GuideGesture.Point,
                    Text = "CAREFUL! DRIVING INTO\nA CAR COSTS A HEART",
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
                GameHud.SetHintAttention(true);
                RequestHint("stuck", crashed ? "OUCH! TRY MOVING\nTHIS ONE INSTEAD" : "STUCK? TRY THIS ONE!");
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
