using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D))]
public sealed class TopDownStepMove2D : MonoBehaviour
{
    [SerializeField] private float stepDistance = 0.6f;
    [SerializeField] private float stepDurationSeconds = 0.09f;
    [SerializeField] private LayerMask obstacleMask = ~0;
    [SerializeField] private VirtualDpad dpad;
    [SerializeField] private bool runUntilBlockedOnPress = true;
    [SerializeField] private float runStepIntervalSeconds;
    [Tooltip("Izgara hareketi icin Rigidbody2D'yi Kinematic yapar; arabalar fizikle itilip izgaradan kaymaz.")]
    [SerializeField] private bool forceKinematic = true;
    [Tooltip("Her kaydirma / tusa basista en fazla kac kucuk adim gidilir (3 x 0.4 = 1 araba boyu). 0 = engele kadar.")]
    [SerializeField] private int stepsPerInput = 3;
    [Tooltip("Bir kucuk adimin en uzun suresi; sahnedeki deger daha yavas ise bununla sinirlanir.")]
    [SerializeField] private float maxStepDuration = 0.085f;

    private Rigidbody2D _rb;
    private Collider2D _col;
    private Vector2 _moveTarget;
    private bool _moving;
    private Vector2 _prevDpadDir;
    private Coroutine _runCo;
    private Vector2 _runDir;
    private bool _stopAfterStep;
    private float _lastBumpTime = -10f;
    private Vector2 _queuedDir; // hareket surerken gelen bir sonraki komut

    private readonly RaycastHit2D[] _hits = new RaycastHit2D[8];
    private ContactFilter2D _filter;

    /// <summary>Sahnedeki oyuncu arabasi (trafik arabalari icine girmesin diye buna bakar).</summary>
    public static TopDownStepMove2D Instance { get; private set; }

    public bool IsMoving => _moving || _runCo != null;

    /// <summary>Buz pisti: kaydirilan yonde engele kadar kayar (CarWorld3D.Ice ile ayni bolumler).</summary>
    public bool Ice { get; private set; }
    private const float IceStep = 0.055f;    // buzda bir kucuk adimin suresi (daha hizli akar)
    private int StepsPerInput => Ice ? 0 : stepsPerInput;

    /// <summary>Oyuncunun kapladigi alan; hareket ediyorsa gidecegi yer de dahil.</summary>
    public Bounds OccupiedBounds
    {
        get
        {
            Bounds b = _col != null ? _col.bounds : new Bounds(transform.position, Vector3.zero);
            if (_moving)
            {
                Bounds t = b;
                t.center += (Vector3)(_moveTarget - _rb.position);
                b.Encapsulate(t);
            }
            return b;
        }
    }

    private void OnEnable() { Instance = this; }
    private void OnDisable() { if (Instance == this) Instance = null; }

    private void Awake()
    {
        Instance = this;
        _rb = GetComponent<Rigidbody2D>();
        _col = GetComponent<Collider2D>();
        if (maxStepDuration > 0f) stepDurationSeconds = Mathf.Min(stepDurationSeconds, maxStepDuration);
        Ice = GeneratedLevels.IsIce(LevelProgression.GetCurrentLevel());
        if (Ice) stepDurationSeconds = IceStep;
        _rb.gravityScale = 0f;
        _rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        if (forceKinematic)
        {
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.linearVelocity = Vector2.zero;
            _rb.angularVelocity = 0f;
        }

        _filter = new ContactFilter2D
        {
            useLayerMask = true,
            layerMask = obstacleMask,
            useTriggers = false
        };
    }

    private void OnValidate()
    {
        if (stepDistance < 0.01f) stepDistance = 0.01f;
        if (stepDurationSeconds < 0.01f) stepDurationSeconds = 0.01f;
    }

    private void Update()
    {
        Vector2 dir = ReadKeyboardStep();
        if (dir != Vector2.zero)
        {
            HandleInputDir(BoardSpin.Map(dir));
            return;
        }

        Vector2 dpadDir = ReadDpadStep();
        if (dpadDir == Vector2.zero) return;
        HandleInputDir(BoardSpin.Map(dpadDir));
    }

    /// <summary>Dokunmatik kaydirma (TouchControls; oyun yonu verilir): o yone engele kadar sur.</summary>
    public void Drive(Vector2 dir)
    {
        if (!isActiveAndEnabled || dir == Vector2.zero) return;
        HandleInputDir(dir);
    }

    public void StepUp() => TryStep(Vector2.up);
    public void StepDown() => TryStep(Vector2.down);
    public void StepLeft() => TryStep(Vector2.left);
    public void StepRight() => TryStep(Vector2.right);

    /// <summary>
    /// Devam eden tum hareketi aninda durdurur (bitis cizgisi / oyun sonu icin).
    /// Not: Sadece enabled=false yapmak coroutine'leri durdurmaz.
    /// </summary>
    public void StopMovement()
    {
        StopAllCoroutines();
        _runCo = null;
        _moving = false;
        _stopAfterStep = false;
        _queuedDir = Vector2.zero;
        _prevDpadDir = Vector2.zero;
    }

    private static Vector2 ReadKeyboardStep()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return Vector2.zero;

        if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) return Vector2.up;
        if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) return Vector2.down;
        if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) return Vector2.left;
        if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) return Vector2.right;

        return Vector2.zero;
    }

    private Vector2 ReadDpadStep()
    {
        if (dpad == null) return Vector2.zero;

        Vector2 v = dpad.Read();
        Vector2 dir = Quantize(v);

        if (dir == Vector2.zero)
        {
            _prevDpadDir = Vector2.zero;
            return Vector2.zero;
        }

        if (_prevDpadDir == Vector2.zero || dir != _prevDpadDir)
        {
            _prevDpadDir = dir;
            return dir;
        }

        return Vector2.zero;
    }

    private void HandleInputDir(Vector2 dir)
    {
        if (BoardSpin.Locked) return;           // platform donuyor
        if (GameplayStartSfx.Playing) return;   // araba daha baslangic noktasina geliyor
        // hamle hakki bittiyse yeni surus yok (oyun kaybini GameplayTimerAndLevelUI acar)
        if (GameStats.OutOfMoves) { _queuedDir = Vector2.zero; return; }
        if (GameplayTimerAndLevelUI.Instance != null && GameplayTimerAndLevelUI.Instance.IsEnded) return;

        if (runUntilBlockedOnPress)
        {
            if (_runCo != null)
            {
                // hareket bitince uygulanacak (bir tane saklanir)
                _queuedDir = dir;
                return;
            }

            _runDir = dir;
            _stopAfterStep = false;
            if (_runCo == null) _runCo = StartCoroutine(RunUntilBlocked());
            return;
        }

        TryStep(dir);
    }

    // ---------------------------------------------------------------- hareket
    // Kurallar:
    // - Her kaydirmada en fazla stepsPerInput x stepDistance (1 araba boyu) gidilir.
    // - Tam adim sigmiyorsa araba, engele degene kadar kalan bosluk kadar ilerler (kismi adim).
    // - Bir DUVAR kosesine azicik takiliyorsa (or. bitis agzinin omzu) araba kendiliginden yana kayip
    //   gecer. Bitis agzinin hemen altinda bu yardim daha comerttir: oyuncu ugrastirilmaz.
    // - Hic gidilemiyorsa: arabaya dayanmak = carpisma (hak gider), duvara dayanmak = sadece ses.

    private const float Skin = 0.012f;            // temas payi
    private const float MinPartial = 0.03f;       // bundan kisa kismi adim atilmaz
    private const float CornerSlide = 0.5f;       // duvar kosesinde en fazla bu kadar yana kayar
    private const float FinishAssistSlide = 1.3f; // bitis agzinin altinda en fazla bu kadar yana kayar
    private const float FinishAssistRange = 1.2f; // bitis cizgisinin bu kadar altindan itibaren yardim

    private Collider2D _finishCol;

    private IEnumerator RunUntilBlocked()
    {
        int steps = 0;
        bool movedAny = false;
        bool slid = false;
        while (true)
        {
            while (_moving) yield return null;
            // bir trafik arabasi kayiyorsa yerine oturmasini bekle (yarim konuma gore karar verme)
            float waited = 0f;
            while (PuzzleCarController.AnyMoving && waited < 0.4f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            if (_stopAfterStep) break;
            if (StepsPerInput > 0 && steps >= StepsPerInput) break;

            Vector2 dir = _runDir;
            float free = FreeDistance(dir, stepDistance, out PuzzleCarController blocker, out bool wall, out bool movingCar);

            if (free >= stepDistance - 0.001f)
            {
                // tam adim
                if (!movedAny) StartDrive();
                movedAny = true;
                steps++;
                Fx.Puff((Vector3)(_rb.position - dir * 0.3f), dir, 2, 0.22f);
                yield return MoveBy(dir * stepDistance, 1f);
                continue;
            }

            // Duvar kosesine takildi: yana kayip gecmeyi dene (her kaydirmada bir kez)
            if (wall && !slid && TryFindSlide(_col != null ? (Vector2)_col.bounds.center : _rb.position, dir, out Vector2 slide))
            {
                slid = true;
                if (!movedAny) StartDrive();
                movedAny = true;
                yield return MoveBy(slide, Mathf.Clamp(slide.magnitude / stepDistance, 0.45f, 1.2f));
                continue;
            }

            // Kalan bosluk kadar ilerle (engele kadar)
            if (free > MinPartial)
            {
                if (!movedAny) StartDrive();
                movedAny = true;
                yield return MoveBy(dir * free, Mathf.Clamp(free / stepDistance, 0.35f, 1f));
                break;
            }

            // Hic gidilemiyor
            if (!movedAny && !movingCar)
            {
                if (blocker != null) Crash(blocker);
                else BlockedFeedback();
            }
            break;
        }

        _runCo = null;
        _stopAfterStep = false;

        // hareket sirasinda yeni bir yon girildiyse simdi uygula
        if (_queuedDir != Vector2.zero && isActiveAndEnabled)
        {
            Vector2 q = _queuedDir;
            _queuedDir = Vector2.zero;
            HandleInputDir(q);
        }
    }

    /// <summary>Yeni bir surus: hamle say, "whoosh".</summary>
    private void StartDrive()
    {
        GameStats.AddMove();
        if (Ice) Sfx.IceSlide(); else Sfx.Whoosh();
    }

    private IEnumerator MoveBy(Vector2 delta, float durationScale)
    {
        Vector2 start = _rb.position;
        Vector2 target = start + delta;
        _moveTarget = target;
        _moving = true; // ayni karede bir araba bu yeri ayirmis gorsun
        yield return MoveStep(start, target, stepDurationSeconds * durationScale);
        if (runStepIntervalSeconds > 0f)
        {
            float t = 0f;
            while (t < runStepIntervalSeconds)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }
    }

    private static Vector2 Quantize(Vector2 v)
    {
        if (v.sqrMagnitude < 0.25f) return Vector2.zero;

        if (Mathf.Abs(v.x) >= Mathf.Abs(v.y))
        {
            return v.x >= 0f ? Vector2.right : Vector2.left;
        }

        return v.y >= 0f ? Vector2.up : Vector2.down;
    }

    /// <summary>Eski ok butonlari icin: kaydirma ile ayni kurallarla bir surus.</summary>
    private void TryStep(Vector2 dir)
    {
        if (dir == Vector2.zero) return;
        HandleInputDir(dir);
    }

    /// <summary>Duvara dayandiginda (oyun bitmediyse) duvar sesi, hafif sarsinti ve titresim. Hak gitmez.</summary>
    private void BlockedFeedback()
    {
        if (!isActiveAndEnabled) return;
        if (GameplayTimerAndLevelUI.Instance != null && GameplayTimerAndLevelUI.Instance.IsEnded) return;
        if (Time.unscaledTime - _lastBumpTime <= 0.3f) return;
        _lastBumpTime = Time.unscaledTime;
        Sfx.WallHit(transform.position);
        Fx.Shake(0.03f, 0.1f);
        GameSettings.Vibrate();
    }

    /// <summary>
    /// Onu kapali bir arabaya suruldu: araba kirmizi yanip buyur, "dut", sarsinti; bir carpisma hakki gider.
    /// Haklar bitince level kaybedilir.
    /// </summary>
    private void Crash(PuzzleCarController car)
    {
        if (!isActiveAndEnabled) return;
        GameplayTimerAndLevelUI ui = GameplayTimerAndLevelUI.Instance;
        if (ui != null && ui.IsEnded) return;
        if (Time.unscaledTime - _lastBumpTime <= 0.3f) return;
        _lastBumpTime = Time.unscaledTime;

        car.Bump();
        Fx.Shake(0.07f, 0.18f);
        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayBump(transform.position);
        GameSettings.Vibrate();

        GameStats.AddCrash();
        if (GameStats.Crashes >= GameStats.MaxCrashes && ui != null) ui.TriggerLose(LoseReason.Crashed);
    }

    /// <summary>
    /// dir yonunde engele degmeden gidilebilecek mesafe (en fazla maxDist).
    /// blocker: en yakin engel bir trafik arabasiysa o araba; wall: en yakin engel duvar mi;
    /// movingCar: yol, hareket eden bir arabanin gidecegi yer tarafindan kapali mi.
    /// </summary>
    private float FreeDistance(Vector2 dir, float maxDist, out PuzzleCarController blocker, out bool wall, out bool movingCar)
    {
        blocker = null;
        wall = false;
        _filter.layerMask = obstacleMask;
        int hitCount = _rb.Cast(dir, _filter, _hits, maxDist + Skin);

        // Hareket eden bir arabanin gidecegi yere girme
        Bounds area = _col != null ? _col.bounds : new Bounds(transform.position, Vector3.zero);
        Bounds moved = area;
        moved.center += (Vector3)(dir * maxDist);
        area.Encapsulate(moved);
        movingCar = PuzzleCarController.MovingCarBlocks(area, null);
        if (movingCar) return 0f;

        float nearest = float.MaxValue;
        Collider2D nearestCol = null;
        for (int i = 0; i < hitCount; i++)
        {
            Collider2D c = _hits[i].collider;
            if (c == null) continue;
            // Zaten ic ice girmis bir arabadan (eski hatadan kalma) cikabilsin: derin ortusme engel sayilmaz.
            if (_col != null && _hits[i].distance <= 0.001f && Physics2D.Distance(_col, c).distance < -0.05f)
            {
                Vector2 away = (Vector2)_col.bounds.center - (Vector2)c.bounds.center;
                if (Vector2.Dot(away, dir) > 0f) continue;
            }
            if (_hits[i].distance <= 0.001f && _col != null && Alongside(_col.bounds, c, dir)) continue;
            if (_hits[i].distance < nearest)
            {
                nearest = _hits[i].distance;
                nearestCol = c;
            }
        }
        if (nearestCol == null) return maxDist;

        blocker = nearestCol.GetComponentInParent<PuzzleCarController>();
        wall = blocker == null && nearestCol.GetComponentInParent<TopDownStepMove2D>() == null;
        return Mathf.Clamp(nearest - Skin, 0f, maxDist);
    }

    /// <summary>
    /// Araba yanimiza degiyor ama gidis yonunde degil mi? Trafik arabasi yanimizdan gecerken birkac santim degebilir;
    /// ona dogru gidilmedikce engel (ve carpisma) sayilmaz.
    /// </summary>
    private static bool Alongside(Bounds me, Collider2D c, Vector2 dir)
    {
        if (c.GetComponentInParent<PuzzleCarController>() == null) return false;
        Bounds b = c.bounds;
        float ox = Mathf.Min(me.max.x, b.max.x) - Mathf.Max(me.min.x, b.min.x);
        float oy = Mathf.Min(me.max.y, b.max.y) - Mathf.Max(me.min.y, b.min.y);
        if (Mathf.Min(ox, oy) > 0.05f) return false;   // derin ic ice gecme: eski kural
        float toward = ox < oy ? dir.x * (b.center.x - me.center.x) : dir.y * (b.center.y - me.center.y);
        return toward <= 0.0001f;
    }

    /// <summary>Bitis agzinin hemen altinda, yukari dogru mu suruluyor? (yardim daha comert)</summary>
    private bool NearFinishMouth(Vector2 center, Vector2 dir)
    {
        if (dir.y < 0.5f || _col == null) return false;
        if (_finishCol == null)
        {
            FinishLine fl = FindFirstObjectByType<FinishLine>();
            if (fl != null) _finishCol = fl.GetComponentInChildren<Collider2D>();
            if (_finishCol == null) return false;
        }
        return center.y + _col.bounds.extents.y >= _finishCol.bounds.min.y - FinishAssistRange;
    }

    /// <summary>
    /// Ileri gidis bir duvar kosesine takiliyorsa: once en kisa yana kayma mesafesini bulur
    /// (yan yol bos olmali ve kaydiktan sonra ileri en az ~yarim adim acilmali).
    /// </summary>
    private bool TryFindSlide(Vector2 center, Vector2 dir, out Vector2 slide)
    {
        slide = Vector2.zero;
        if (_col == null) return false;
        bool finish = NearFinishMouth(center, dir);
        float maxSlide = finish ? FinishAssistSlide : CornerSlide;

        Bounds b = new Bounds(center, _col.bounds.size);
        Vector2 size = (Vector2)b.size + new Vector2(0.02f, 0.02f);   // biraz genis kontrol: sonra gercek adim takilmasin
        Vector2 perp = new Vector2(-dir.y, dir.x);

        // tercih edilen taraf: bitis agzina dogru (yoksa iki taraf esit)
        float pref = 1f;
        if (finish && _finishCol != null)
            pref = Vector2.Dot((Vector2)_finishCol.bounds.center - center, perp) >= 0f ? 1f : -1f;

        float needForward = Mathf.Min(stepDistance * 0.5f, 0.2f);
        for (float off = 0.04f; off <= maxSlide + 0.001f; off += 0.04f)
        {
            for (int k = 0; k < 2; k++)
            {
                Vector2 side = perp * (k == 0 ? pref : -pref);
                if (!BoxFree(center, size, side, off)) continue;
                Vector2 shifted = center + side * off;
                if (BoxFreeDistance(shifted, size, dir, needForward + Skin) < needForward) continue;
                Bounds sweep = b;
                sweep.Encapsulate(new Bounds((Vector3)shifted, b.size));
                if (PuzzleCarController.MovingCarBlocks(sweep, null)) continue;
                slide = side * off;
                return true;
            }
        }
        return false;
    }

    private readonly RaycastHit2D[] _boxHits = new RaycastHit2D[8];

    private bool BoxFree(Vector2 center, Vector2 size, Vector2 dir, float dist)
    {
        return BoxFreeDistance(center, size, dir, dist) >= dist - 0.0001f;
    }

    /// <summary>Verilen kutu dir yonunde ne kadar engelsiz gidebilir (en fazla dist).</summary>
    private float BoxFreeDistance(Vector2 center, Vector2 size, Vector2 dir, float dist) => BoxFreeDistance(center, size, dir, dist, out _);

    private float BoxFreeDistance(Vector2 center, Vector2 size, Vector2 dir, float dist, out Collider2D hit)
    {
        hit = null;
        _filter.layerMask = obstacleMask;
        int n = Physics2D.BoxCast(center, size, 0f, dir, _filter, _boxHits, dist);
        float best = dist;
        for (int i = 0; i < n; i++)
        {
            Collider2D c = _boxHits[i].collider;
            if (c == null || c == _col) continue;
            if (c.attachedRigidbody != null && c.attachedRigidbody == _rb) continue;
            if (_boxHits[i].distance >= best) continue;
            if (_boxHits[i].distance <= 0.001f && Alongside(new Bounds(center, size), c, dir)) continue;
            best = _boxHits[i].distance;
            hit = c;
        }
        return best;
    }

    /// <summary>
    /// Araba `center` noktasinda dursa, dir yonunde bir kaydirma onu nereye goturur (ipucu yol ararken kullanir;
    /// RunUntilBlocked ile ayni kurallar, duvar kosesi yardimi dahil). Hic gidemiyorsa ayni nokta.
    /// </summary>
    public Vector2 SwipeEnd(Vector2 center, Vector2 dir)
    {
        if (_col == null) return center;
        Vector2 size = _col.bounds.size;
        bool slid = false;
        for (int steps = 0, guard = 0; guard < 60 && (StepsPerInput <= 0 || steps < StepsPerInput); guard++)
        {
            float free = Mathf.Clamp(BoxFreeDistance(center, size, dir, stepDistance + Skin, out Collider2D hit) - Skin, 0f, stepDistance);
            if (hit == null || free >= stepDistance - 0.001f) { center += dir * stepDistance; steps++; continue; }
            if (!slid && hit.GetComponentInParent<PuzzleCarController>() == null && TryFindSlide(center, dir, out Vector2 slide))
            {
                slid = true;
                center += slide;
                continue;
            }
            if (free > MinPartial) center += dir * free;
            break;
        }
        return center;
    }

    private IEnumerator MoveStep(Vector2 start, Vector2 target, float duration)
    {
        _moving = true;
        if (duration < 0.01f) duration = 0.01f;

        float t = 0f;
        while (t < duration)
        {
            t += Time.fixedDeltaTime;
            float u = Mathf.Clamp01(t / duration);
            _rb.MovePosition(Vector2.LerpUnclamped(start, target, u));
            yield return new WaitForFixedUpdate();
        }

        _rb.MovePosition(target);
        _moving = false;
    }
}

