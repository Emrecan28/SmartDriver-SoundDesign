using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D))]
public sealed class PuzzleCarController : MonoBehaviour
{
    [SerializeField] private float stepDistance = 0.6f;
    [SerializeField] private float stepDurationSeconds = 0.12f;
    [SerializeField] private LayerMask obstacleMask = ~0;
    [SerializeField] private bool disableButtonsWhileMoving = true;
    [SerializeField] private bool showControlsOnStart = true;
    [SerializeField] private bool faceDirectionOnly = true;
    [SerializeField] private bool hideUnavailableDirections = true;

    private enum FacingDirection
    {
        Up,
        Right,
        Down,
        Left
    }

    [SerializeField] private FacingDirection facingDirection = FacingDirection.Up;
    [SerializeField] private bool forceWorldSpaceCanvas = true;
    [SerializeField] private Vector3 controlsLocalOffset = new Vector3(0f, 0.8f, 0f);
    [SerializeField] private Vector3 controlsWorldScale = new Vector3(0.01f, 0.01f, 0.01f);
    [SerializeField] private bool lockControlsToWorld = true;
    [SerializeField] private Vector2 arrowSize = new Vector2(80f, 80f);
    [SerializeField] private bool useRotatingSingleArrow = true;
    [SerializeField] private Sprite arrowSprite;
    [SerializeField] private float arrowBaseRotationDeg;
    [SerializeField] private bool autoRefreshAvailability = true;
    [SerializeField] private float availabilityRefreshInterval = 0.12f;
    [Tooltip("Izgara hareketi icin Rigidbody2D'yi Kinematic yapar; oyuncu arabayi fizikle itemez.")]
    [SerializeField] private bool forceKinematic = true;
    [Tooltip("Arabanin ustundeki ok butonlarini gizler; araba dokunarak (TouchControls) hareket ettirilir.")]
    [SerializeField] private bool hideArrowControls = true;

    private Rigidbody2D _rb;
    private Collider2D _col;
    private BoxCollider2D _box;
    private Vector2 _boxSize, _boxOffset;

    /// <summary>
    /// Sadece gorunumu buyutur/kucultur; carpisma kutusu ayni boyda kalir
    /// (yoksa efekt sirasinda araba komsu seridi kapatip hamleleri engelliyordu).
    /// </summary>
    private void SetVisualScale(float k)
    {
        transform.localScale = _origScale * k;
        if (_box != null && k > 0.0001f)
        {
            _box.size = _boxSize / k;
            _box.offset = _boxOffset / k;
        }
    }
    private bool _moving;
    private bool _hasMoved;
    private Vector2 _moveTarget;

    /// <summary>Sahnedeki tum trafik arabalari (hareket cakismalarini onlemek icin).</summary>
    private static readonly List<PuzzleCarController> All = new List<PuzzleCarController>();

    public bool IsMoving => _moving;

    /// <summary>Herhangi bir trafik arabasi su an hareket ediyor mu?</summary>
    public static bool AnyMoving
    {
        get
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i] != null && (All[i]._moving || All[i]._wiggleCo != null)) return true;
            return false;
        }
    }

    /// <summary>Bu arabanin kapladigi alan; hareket ediyorsa gidecegi yer de dahil.</summary>
    public Bounds OccupiedBounds
    {
        get
        {
            Bounds b = BaseBounds();
            if (_moving)
            {
                Bounds t = b;
                t.center += (Vector3)(_moveTarget - _rb.position);
                b.Encapsulate(t);
            }
            return b;
        }
    }

    /// <summary>Verilen alan, hareket eden baska bir arabanin gidecegi yere giriyor mu?</summary>
    public static bool MovingCarBlocks(Bounds area, PuzzleCarController except)
    {
        for (int i = 0; i < All.Count; i++)
        {
            PuzzleCarController c = All[i];
            if (c == null || c == except || !c._moving || !c.isActiveAndEnabled) continue;
            if (Overlaps(area, c.OccupiedBounds)) return true;
        }
        return false;
    }

    /// <summary>Iki alan gercekten ic ice mi (sadece degiyorlarsa hayir).</summary>
    public static bool Overlaps(Bounds a, Bounds b)
    {
        const float m = 0.03f;
        return a.min.x < b.max.x - m && b.min.x < a.max.x - m &&
               a.min.y < b.max.y - m && b.min.y < a.max.y - m;
    }

    /// <summary>Carpisma kutusu (efektlerdeki gecici buyume SetVisualScale ile kutuya yansimaz).</summary>
    private Bounds BaseBounds()
    {
        if (_col == null) return new Bounds(transform.position, Vector3.zero);
        return _col.bounds;
    }

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    private void OnDisable() { All.Remove(this); }

    private readonly RaycastHit2D[] _hits = new RaycastHit2D[8];
    private ContactFilter2D _filter;
    private Button[] _buttons;

    private Canvas _controlsCanvas;
    private Button _up;
    private Button _down;
    private Button _left;
    private Button _right;
    private Button _arrowButton;
    private Vector2 _cachedFacingDir;
    private FacingDirection _lastFacingDirection;
    private bool _lastCanMove;
    private float _nextAvailabilityRefreshTime;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _col = GetComponent<Collider2D>();
        _box = _col as BoxCollider2D;
        if (_box != null) { _boxSize = _box.size; _boxOffset = _box.offset; }
        _origScale = transform.localScale;
        _rb.gravityScale = 0f;
        _rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        if (forceKinematic)
        {
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.linearVelocity = Vector2.zero;
            _rb.angularVelocity = 0f;
        }
        _lastFacingDirection = facingDirection;

        _filter = new ContactFilter2D
        {
            useLayerMask = true,
            layerMask = obstacleMask,
            useTriggers = false
        };

        CacheButtons();
        WireButtons();
    }

    private void Start()
    {
        CaptureOrigin();
        if (_controlsCanvas != null)
        {
            if (forceWorldSpaceCanvas)
            {
                _controlsCanvas.renderMode = RenderMode.WorldSpace;
                _controlsCanvas.worldCamera = Camera.main;
            }

            if (lockControlsToWorld && forceWorldSpaceCanvas)
            {
                _controlsCanvas.transform.position = transform.position + ComputeControlsLocalOffset();
                _controlsCanvas.transform.rotation = Quaternion.identity;
            }
            else
            {
                _controlsCanvas.transform.localPosition = ComputeControlsLocalOffset();
                _controlsCanvas.transform.localRotation = Quaternion.identity;
            }
            _controlsCanvas.transform.localScale = ComputeCanvasLocalScale();

            _controlsCanvas.gameObject.SetActive(showControlsOnStart);
            _controlsCanvas.enabled = true;
        }
        NormalizeArrowUi();
        RefreshButtons();
        _lastFacingDirection = facingDirection;
        _lastCanMove = faceDirectionOnly && _cachedFacingDir != Vector2.zero && CanStep(_cachedFacingDir);

        if (hideArrowControls && _controlsCanvas != null) _controlsCanvas.gameObject.SetActive(false);
    }

    /// <summary>Arabanin ileri yonu (baktigi yon). Geri = bunun tersi.</summary>
    public Vector2 FacingAxis => QuantizeFacingDirection();

    /// <summary>Arabaya dokunuldu: baktigi yone bir adim gider.</summary>
    public bool TapMove() => MoveAlong(1);

    /// <summary>Uretilen bolumler icin: arabanin baktigi yonu ayarlar (0 yukari, 1 sag, 2 asagi, 3 sol).</summary>
    public void SetFacing(int dir)
    {
        facingDirection = (FacingDirection)Mathf.Clamp(dir, 0, 3);
        _lastFacingDirection = facingDirection;
        _cachedFacingDir = QuantizeFacingDirection();
    }

    /// <summary>Kilavuz icin: araba kendi ekseninde bu yone (sign &gt; 0 ileri) bir adim gidebilir mi?</summary>
    public bool CanMoveAlong(int sign)
    {
        if (_moving || sign == 0 || !isActiveAndEnabled) return false;
        return CanStep(QuantizeFacingDirection() * (sign > 0 ? 1f : -1f));
    }

    /// <summary>Kilavuz icin: bu yondeki en yakin engel bir trafik arabasiysa o araba (yoksa null).</summary>
    public PuzzleCarController BlockerAlong(int sign)
    {
        if (sign == 0 || _rb == null) return null;
        Vector2 dir = QuantizeFacingDirection() * (sign > 0 ? 1f : -1f);
        _filter.layerMask = obstacleMask;
        int n = _rb.Cast(dir, _filter, _hits, stepDistance);
        int nearest = -1;
        for (int i = 0; i < n; i++)
        {
            if (_hits[i].collider == null) continue;
            if (nearest < 0 || _hits[i].distance < _hits[nearest].distance) nearest = i;
        }
        if (nearest < 0) return null;
        PuzzleCarController c = _hits[nearest].collider.GetComponentInParent<PuzzleCarController>();
        return c != this ? c : null;
    }

    private Coroutine _nudgeCo;

    /// <summary>Kilavuz: "beni oynat" der gibi sallanir ve altin renkte parlar. Carpisma kutusunu degistirmez.</summary>
    public void Nudge()
    {
        if (!isActiveAndEnabled || _moving) return;
        if (_wiggleCo == null) _wiggleCo = StartCoroutine(Wiggle());
        if (_nudgeCo == null && _bumpCo == null) _nudgeCo = StartCoroutine(NudgeGlow());
    }

    private IEnumerator NudgeGlow()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        Color baseColor = sr != null ? sr.color : Color.white;
        Color gold = new Color(1f, 0.9f, 0.45f, baseColor.a);
        const float dur = 0.9f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            if (_bumpCo != null) break;
            float k = Mathf.Abs(Mathf.Sin(t / dur * Mathf.PI * 2f));
            if (sr != null) sr.color = Color.Lerp(baseColor, gold, k * 0.8f);
            SetVisualScale(1f + 0.06f * k);
            yield return null;
        }
        if (sr != null && _bumpCo == null) sr.color = baseColor;
        if (_bumpCo == null) SetVisualScale(1f);
        _nudgeCo = null;
    }

    /// <summary>
    /// Araba kendi ekseninde bir adim gider: sign &gt; 0 ileri, sign &lt; 0 geri. Yana gidemez.
    /// Gidemiyorsa "hayir" der gibi sallanir.
    /// </summary>
    public bool MoveAlong(int sign)
    {
        if (_moving || !isActiveAndEnabled || sign == 0) return false;
        if (GameplayTimerAndLevelUI.Instance != null && GameplayTimerAndLevelUI.Instance.IsEnded) return false;
        if (GameStats.OutOfMoves)
        {
            Sfx.Blocked(transform.position);
            return false;
        }
        Vector2 dir = QuantizeFacingDirection() * (sign > 0 ? 1f : -1f);
        if (!CanStep(dir))
        {
            if (BlockedByWall(dir)) Sfx.WallHit(transform.position);
            else Sfx.Blocked(transform.position);
            if (_wiggleCo == null) _wiggleCo = StartCoroutine(Wiggle());
            return false;
        }
        TryStep(dir);
        return true;
    }

    private Coroutine _wiggleCo;

    /// <summary>Bu yondeki en yakin engel duvar mi (araba / oyuncu degil)?</summary>
    private bool BlockedByWall(Vector2 dir)
    {
        _filter.layerMask = obstacleMask;
        int n = _rb.Cast(dir, _filter, _hits, stepDistance);
        int nearest = -1;
        for (int i = 0; i < n; i++)
        {
            if (_hits[i].collider == null) continue;
            if (nearest < 0 || _hits[i].distance < _hits[nearest].distance) nearest = i;
        }
        if (nearest < 0) return false;
        Collider2D c = _hits[nearest].collider;
        return c.GetComponentInParent<PuzzleCarController>() == null && c.GetComponentInParent<TopDownStepMove2D>() == null;
    }

    private IEnumerator Wiggle()
    {
        Quaternion baseRot = transform.localRotation;
        const float dur = 0.22f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / dur);
            float a = Mathf.Sin(u * Mathf.PI * 4f) * 5f * (1f - u);
            transform.localRotation = baseRot * Quaternion.Euler(0f, 0f, a);
            yield return null;
        }
        transform.localRotation = baseRot;
        _wiggleCo = null;
    }

    private IEnumerator ArrivePunch()
    {
        if (_bumpCo != null) yield break;
        const float dur = 0.16f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            if (_bumpCo != null) yield break; // carpma efekti devraldi
            float k = Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);
            SetVisualScale(1f + 0.05f * k);
            yield return null;
        }
        SetVisualScale(1f);
    }

    private void Update()
    {
        if (_moving) return;
        if (!faceDirectionOnly) return;

        if (facingDirection != _lastFacingDirection)
        {
            _lastFacingDirection = facingDirection;
            RefreshButtons();
            _lastCanMove = _cachedFacingDir != Vector2.zero && CanStep(_cachedFacingDir);
            _nextAvailabilityRefreshTime = Time.time + availabilityRefreshInterval;
            return;
        }

        if (!autoRefreshAvailability) return;
        if (Time.time < _nextAvailabilityRefreshTime) return;
        _nextAvailabilityRefreshTime = Time.time + availabilityRefreshInterval;

        if (_cachedFacingDir == Vector2.zero) _cachedFacingDir = QuantizeFacingDirection();
        bool canMove = _cachedFacingDir != Vector2.zero && CanStep(_cachedFacingDir);
        if (canMove == _lastCanMove) return;

        _lastCanMove = canMove;
        ApplyFacingArrow(canMove);
    }

    private void LateUpdate()
    {
        if (_controlsCanvas == null) return;
        if (!forceWorldSpaceCanvas) return;
        if (!lockControlsToWorld) return;

        _controlsCanvas.transform.position = transform.position + ComputeControlsLocalOffset();
        _controlsCanvas.transform.rotation = Quaternion.identity;
    }

    private void OnValidate()
    {
        if (stepDistance < 0.01f) stepDistance = 0.01f;
        if (stepDurationSeconds < 0.01f) stepDurationSeconds = 0.01f;
    }

    public void MoveUp() => TryStep(Vector2.up);
    public void MoveDown() => TryStep(Vector2.down);
    public void MoveLeft() => TryStep(Vector2.left);
    public void MoveRight() => TryStep(Vector2.right);
    public bool HasMoved => _hasMoved;

    private Coroutine _bumpCo;
    private Vector3 _origScale = Vector3.one;

    /// <summary>
    /// Oyuncu bu arabaya (oynatildiktan sonra) carpip durdugunda gorsel geri bildirim:
    /// kisa kirmizi yanip sonme ve hafif buyuyup kuculme. Fizigi etkilemez.
    /// </summary>
    public void Bump()
    {
        if (!isActiveAndEnabled) return;
        if (_bumpCo != null) return;
        _bumpCo = StartCoroutine(BumpRoutine());
    }

    private IEnumerator BumpRoutine()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        Color baseColor = sr != null ? sr.color : Color.white;
        Color hit = new Color(1f, 0.45f, 0.45f, baseColor.a);
        const float dur = 0.28f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI); // 0 -> 1 -> 0
            if (sr != null) sr.color = Color.Lerp(baseColor, hit, k);
            SetVisualScale(1f + 0.07f * k);
            yield return null;
        }
        if (sr != null) sr.color = baseColor;
        SetVisualScale(1f);
        _bumpCo = null;
    }

    private void CacheButtons()
    {
        _buttons = GetComponentsInChildren<Button>(true);
        _controlsCanvas = GetComponentInChildren<Canvas>(true);

        for (int i = 0; i < _buttons.Length; i++)
        {
            Button b = _buttons[i];
            if (b == null) continue;

            string n = b.gameObject.name.Trim().ToLowerInvariant();
            if (n == "up" || n == "yukari" || n == "yukarı") _up = b;
            else if (n == "down" || n == "asagi" || n == "aşağı") _down = b;
            else if (n == "left" || n == "sol") _left = b;
            else if (n == "right" || n == "sag" || n == "sağ") _right = b;
        }

        _arrowButton = _up != null ? _up : (_right != null ? _right : (_down != null ? _down : _left));
    }

    private void WireButtons()
    {
        if (faceDirectionOnly)
        {
            if (_up != null) { _up.onClick.RemoveAllListeners(); _up.onClick.AddListener(ArrowClickedUp); }
            if (_down != null) { _down.onClick.RemoveAllListeners(); _down.onClick.AddListener(ArrowClickedDown); }
            if (_left != null) { _left.onClick.RemoveAllListeners(); _left.onClick.AddListener(ArrowClickedLeft); }
            if (_right != null) { _right.onClick.RemoveAllListeners(); _right.onClick.AddListener(ArrowClickedRight); }
            return;
        }

        if (_up != null) { _up.onClick.RemoveAllListeners(); _up.onClick.AddListener(MoveUp); }
        if (_down != null) { _down.onClick.RemoveAllListeners(); _down.onClick.AddListener(MoveDown); }
        if (_left != null) { _left.onClick.RemoveAllListeners(); _left.onClick.AddListener(MoveLeft); }
        if (_right != null) { _right.onClick.RemoveAllListeners(); _right.onClick.AddListener(MoveRight); }
    }

    private void TryStep(Vector2 dir)
    {
        if (_moving) return;
        if (dir == Vector2.zero) return;

        float dist = StepLength(dir);
        if (dist <= 0f) return;

        _hasMoved = true;
        Vector2 start = _rb.position;
        Vector2 target = start + dir * dist;
        _moveTarget = target;
        _moving = true; // ayni karede baska bir hareket bu yeri ayirmis gorsun
        StartCoroutine(MoveStep(start, target, stepDurationSeconds * Mathf.Lerp(0.55f, 1f, dist / Mathf.Max(0.01f, stepDistance))));

        GameStats.AddMove();
        Sfx.CarPop(transform.position);
        Fx.Puff((Vector3)(start - dir * 0.45f), dir, 3, 0.26f);

        int sign = Vector2.Dot(dir, QuantizeFacingDirection()) >= 0f ? 1 : -1;
        Stepped?.Invoke(this, sign, dist >= stepDistance - 0.001f);
    }

    /// <summary>Bir trafik arabasi hamle yapti: (araba, +1 ileri / -1 geri, tam adim mi).</summary>
    public static event System.Action<PuzzleCarController, int, bool> Stepped;

    private IEnumerator MoveStep(Vector2 start, Vector2 target, float duration)
    {
        _moving = true;
        SetButtonsInteractable(false);

        float t = 0f;
        while (t < duration)
        {
            t += Time.fixedDeltaTime;
            float u = Mathf.Clamp01(t / duration);
            float e = 1f - (1f - u) * (1f - u) * (1f - u); // hizli cik, yumusak dur
            _rb.MovePosition(Vector2.LerpUnclamped(start, target, e));
            yield return new WaitForFixedUpdate();
        }

        _rb.MovePosition(target);
        _moving = false;
        SetButtonsInteractable(true);
        RefreshButtons();
        StartCoroutine(ArrivePunch());
    }

    private void SetButtonsInteractable(bool interactable)
    {
        if (!disableButtonsWhileMoving) return;
        if (_buttons == null) return;

        for (int i = 0; i < _buttons.Length; i++)
        {
            if (_buttons[i] != null) _buttons[i].interactable = interactable;
        }
    }

    private void RefreshButtons()
    {
        if (_moving) return;

        if (faceDirectionOnly)
        {
            _cachedFacingDir = QuantizeFacingDirection();
            bool canMove = _cachedFacingDir != Vector2.zero && CanStep(_cachedFacingDir);
            ApplyFacingArrow(canMove);
            return;
        }

        ApplyButtonState(_up, CanStep(Vector2.up));
        ApplyButtonState(_down, CanStep(Vector2.down));
        ApplyButtonState(_left, CanStep(Vector2.left));
        ApplyButtonState(_right, CanStep(Vector2.right));
    }

    private void ArrowClickedUp() => ArrowClicked(Vector2.up);
    private void ArrowClickedDown() => ArrowClicked(Vector2.down);
    private void ArrowClickedLeft() => ArrowClicked(Vector2.left);
    private void ArrowClickedRight() => ArrowClicked(Vector2.right);

    private void ArrowClicked(Vector2 dir)
    {
        if (_moving) return;
        TryStep(dir);
    }

    private Vector2 QuantizeFacingDirection()
    {
        switch (facingDirection)
        {
            case FacingDirection.Right: return Vector2.right;
            case FacingDirection.Down: return Vector2.down;
            case FacingDirection.Left: return Vector2.left;
            default: return Vector2.up;
        }
    }

    private bool CanStep(Vector2 dir) => StepLength(dir) > 0f;

    // ------------------------------------------------------------------ hareket mesafesi (kesin geometri)
    // Fizik "Cast"i yandan degen (paralel duran) araba ya da duvari da engel sayiyor, tam bir adimlik bosluga
    // temas payi yuzunden giremiyordu. Bu yuzden gidilecek mesafe kutu/duvar geometrisinden hesaplanir:
    // yandan degen seyler engel degildir, onundeki bosluk tam adima yetmiyorsa araba bosluk kadar gider.

    private const float LatTol = 0.03f;      // yanal temas payi (bu kadar ic ice gecme engel sayilmaz)
    private const float FrontTol = 0.02f;    // on yuzun gerisindeki seyler (temas payi)
    private const float MinPartial = 0.1f;   // bundan kisa bosluga gidilmez
    private const float PartialGrid = 0.05f; // yarim hamleler bu araliga yuvarlanir

    // Arabalar baslangic konumlarindan adim adim (0.6) dizilmis "yuvalar"a oturur. Onunde tam adim yoksa engele
    // kadar gider (yarim hamle); geri dokununca tam olarak geldigi yuvaya doner. Boylece her hamle geri alinabilir.
    private Vector2 _origin;
    private bool _hasOrigin;

    private void CaptureOrigin()
    {
        if (_hasOrigin || _rb == null) return;
        _origin = _rb.position;
        _hasOrigin = true;
    }

    /// <summary>Bu yonde gidilecek mesafe: siradaki yuvaya kadar, yer yoksa engele kadar, hic yer yoksa 0.</summary>
    private float StepLength(Vector2 dir)
    {
        if (_rb == null || _col == null) return 0f;
        CaptureOrigin();
        Vector2 axis = QuantizeFacingDirection();
        int sign = Vector2.Dot(dir, axis) >= 0f ? 1 : -1;
        int along = Mathf.RoundToInt(Vector2.Dot(_rb.position - _origin, axis) / PartialGrid) * sign;
        float free = FreeDistance(dir, stepDistance + 0.1f);
        return UnitsFor(free, along) * PartialGrid;
    }

    private float FreeDistance(Vector2 dir, float max)
    {
        Vector2 perp = new Vector2(-dir.y, dir.x);
        Bounds b = BaseBounds();
        Span(b, dir, perp, out float aB, out float aF, out float l0, out float l1);
        float free = max;

        // diger arabalar (hareket edenlerin gidecegi yer dahil) ve oyuncu
        for (int i = 0; i < All.Count; i++)
        {
            PuzzleCarController c = All[i];
            if (c == null || c == this || !c.isActiveAndEnabled || c._col == null || c.Removed) continue;
            free = Mathf.Min(free, BoxGap(c.OccupiedBounds, dir, perp, aB, aF, l0, l1));
        }
        // gecici engeller (bariyer kolu, yaya gecidi) kapaliyken
        for (int i = 0; i < PuzzleObstacle.All.Count; i++)
        {
            PuzzleObstacle o = PuzzleObstacle.All[i];
            if (o == null || !o.Dynamic || !o.Blocking) continue;
            free = Mathf.Min(free, BoxGap(o.Bounds, dir, perp, aB, aF, l0, l1));
        }
        TopDownStepMove2D player = TopDownStepMove2D.Instance;
        if (player != null && player.isActiveAndEnabled)
            free = Mathf.Min(free, BoxGap(player.OccupiedBounds, dir, perp, aB, aF, l0, l1));

        // duvarlar (kenar / cokgen / kutu carpisicilari, bir kez toplanir)
        EnsureWalls();
        for (int i = 0; i < _walls.Count; i++)
            free = Mathf.Min(free, SegGap(_walls[i], dir, perp, aF, l0, l1));

        // taninmayan carpisici turleri icin fizik yedegi: sadece tam onden gelen temaslar sayilir
        if (_unhandled.Count > 0)
        {
            _filter.layerMask = obstacleMask;
            int n = _rb.Cast(dir, _filter, _hits, max);
            for (int i = 0; i < n; i++)
            {
                Collider2D hc = _hits[i].collider;
                if (hc == null || !_unhandled.Contains(hc)) continue;
                if (Vector2.Dot(_hits[i].normal, dir) > -0.7f) continue;
                free = Mathf.Min(free, _hits[i].distance + 0.01f);
            }
        }
        return Mathf.Max(0f, free);
    }

    private static void Span(Bounds b, Vector2 dir, Vector2 perp, out float a0, out float a1, out float l0, out float l1)
    {
        Vector2 mn = b.min, mx = b.max;
        float pa = Vector2.Dot(mn, dir), qa = Vector2.Dot(mx, dir);
        float pl = Vector2.Dot(mn, perp), ql = Vector2.Dot(mx, perp);
        a0 = Mathf.Min(pa, qa); a1 = Mathf.Max(pa, qa);
        l0 = Mathf.Min(pl, ql); l1 = Mathf.Max(pl, ql);
    }

    private static float BoxGap(Bounds o, Vector2 dir, Vector2 perp, float aB, float aF, float l0, float l1)
    {
        Span(o, dir, perp, out float oa0, out float oa1, out float ol0, out float ol1);
        if (Mathf.Min(l1, ol1) - Mathf.Max(l0, ol0) <= LatTol) return float.MaxValue;   // yanda: engel degil
        if (oa1 <= aF - FrontTol) return float.MaxValue;                                 // arkada
        if (oa0 < aF - FrontTol) return float.MaxValue;                                  // zaten ic ice (takilmasin)
        return Mathf.Max(0f, oa0 - aF);
    }

    private static float SegGap(Vector4 s, Vector2 dir, Vector2 perp, float aF, float l0, float l1)
    {
        Vector2 p = new Vector2(s.x, s.y), q = new Vector2(s.z, s.w);
        float pa = Vector2.Dot(p, dir), qa = Vector2.Dot(q, dir);
        float pl = Vector2.Dot(p, perp), ql = Vector2.Dot(q, perp);
        float t0 = 0f, t1 = 1f;
        if (!Clip(pl - (l0 + LatTol), ql - pl, ref t0, ref t1)) return float.MaxValue;   // l >= l0 + tol
        if (!Clip((l1 - LatTol) - pl, pl - ql, ref t0, ref t1)) return float.MaxValue;   // l <= l1 - tol
        if (!Clip(pa - (aF - FrontTol), qa - pa, ref t0, ref t1)) return float.MaxValue; // on yuzun onunde
        float a = Mathf.Min(pa + (qa - pa) * t0, pa + (qa - pa) * t1);
        return Mathf.Max(0f, a - aF);
    }

    /// <summary>c0 + t*c1 &gt;= 0 kosuluyla [t0,t1] araligini daraltir; bos kalirsa false.</summary>
    private static bool Clip(float c0, float c1, ref float t0, ref float t1)
    {
        if (Mathf.Abs(c1) < 1e-7f) return c0 >= 0f;
        float tc = -c0 / c1;
        if (c1 > 0f) t0 = Mathf.Max(t0, tc); else t1 = Mathf.Min(t1, tc);
        return t0 <= t1;
    }

    private static readonly List<Vector4> _walls = new List<Vector4>();
    private static readonly HashSet<Collider2D> _unhandled = new HashSet<Collider2D>();
    private static int _wallsScene = -1;
    private static int _wallsFrame = -1;

    private void EnsureWalls()
    {
        int sc = gameObject.scene.handle;
        if (sc == _wallsScene && _wallsFrame >= 0) return;
        _wallsScene = sc;
        _wallsFrame = Time.frameCount;
        _walls.Clear();
        _unhandled.Clear();
        HashSet<CompositeCollider2D> badComposites = new HashSet<CompositeCollider2D>();
        Collider2D[] all = FindObjectsByType<Collider2D>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            Collider2D c = all[i];
            if (c == null || !c.enabled || c.isTrigger) continue;
            if ((obstacleMask.value & (1 << c.gameObject.layer)) == 0) continue;
            if (c.GetComponentInParent<PuzzleCarController>() != null || c.GetComponentInParent<TopDownStepMove2D>() != null) continue;
            if (c is CompositeCollider2D) continue;              // kaynaklari tek tek eklenir
            PuzzleObstacle po = c.GetComponent<PuzzleObstacle>();
            if (po != null && po.Dynamic) continue;              // acilip kapanan engeller ayrica sayilir
            if (!AddShape(c))
            {
                if (c.compositeOperation != Collider2D.CompositeOperation.None && c.composite != null) badComposites.Add(c.composite);
                else _unhandled.Add(c);
            }
        }
        foreach (CompositeCollider2D cc in badComposites) _unhandled.Add(cc);
    }

    private static bool AddShape(Collider2D c)
    {
        Transform t = c.transform;
        if (c is EdgeCollider2D e)
        {
            Vector2[] p = e.points;
            for (int i = 0; i + 1 < p.Length; i++) AddSeg(t.TransformPoint(p[i] + e.offset), t.TransformPoint(p[i + 1] + e.offset));
            return true;
        }
        if (c is PolygonCollider2D pc)
        {
            for (int k = 0; k < pc.pathCount; k++)
            {
                Vector2[] p = pc.GetPath(k);
                for (int i = 0; i < p.Length; i++) AddSeg(t.TransformPoint(p[i] + pc.offset), t.TransformPoint(p[(i + 1) % p.Length] + pc.offset));
            }
            return true;
        }
        if (c is BoxCollider2D bx)
        {
            Vector2 h = bx.size * 0.5f, o = bx.offset;
            Vector2 a = t.TransformPoint(o + new Vector2(-h.x, -h.y)), b = t.TransformPoint(o + new Vector2(h.x, -h.y));
            Vector2 cc = t.TransformPoint(o + new Vector2(h.x, h.y)), d = t.TransformPoint(o + new Vector2(-h.x, h.y));
            AddSeg(a, b); AddSeg(b, cc); AddSeg(cc, d); AddSeg(d, a);
            return true;
        }
        if (c is CircleCollider2D || c is CapsuleCollider2D)
        {
            Bounds bb = c.bounds;
            Vector2 a = bb.min, cc = bb.max, b = new Vector2(cc.x, a.y), d = new Vector2(a.x, cc.y);
            AddSeg(a, b); AddSeg(b, cc); AddSeg(cc, d); AddSeg(d, a);
            return true;
        }
        return false;
    }

    private static void AddSeg(Vector2 a, Vector2 b) => _walls.Add(new Vector4(a.x, a.y, b.x, b.y));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _wallsScene = -1;
        _wallsFrame = -1;
        _walls.Clear();
        _unhandled.Clear();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
    {
        _wallsScene = -1;
        _wallsFrame = -1;
    }

    // ------------------------------------------------------------------ ipucu cozucusu icin (oyunla ayni kural)
    public const float StepUnit = PartialGrid;

    public float StepDistance => stepDistance;

    /// <summary>Carpisma kutusu (su anki konum).</summary>
    public Bounds CurrentBounds => BaseBounds();

    /// <summary>Verilen kutu icin bu yondeki duvar boslugu (araba/oyuncu haric).</summary>
    public float WallFreeAt(Bounds b, Vector2 dir, float max)
    {
        EnsureWalls();
        Vector2 perp = new Vector2(-dir.y, dir.x);
        Span(b, dir, perp, out float aB, out float aF, out float l0, out float l1);
        float free = max;
        for (int i = 0; i < _walls.Count; i++) free = Mathf.Min(free, SegGap(_walls[i], dir, perp, aF, l0, l1));
        return free;
    }

    /// <summary>b kutusu dir yonune giderken o kutusuna kadar olan bosluk (yandaysa sonsuz).</summary>
    public static float BoxFree(Bounds b, Bounds o, Vector2 dir)
    {
        Vector2 perp = new Vector2(-dir.y, dir.x);
        Span(b, dir, perp, out float aB, out float aF, out float l0, out float l1);
        return BoxGap(o, dir, perp, aB, aF, l0, l1);
    }

    /// <summary>BoxGap ile ayni kural, sayilarla (ipucu aramasi icin hizli): on yuz front, yanal aralik l0..l1; digeri oa0 ondeki yuzu, ol0..ol1.</summary>
    public static float AxisGap(float front, float l0, float l1, float oa0, float ol0, float ol1)
    {
        if ((l1 < ol1 ? l1 : ol1) - (l0 > ol0 ? l0 : ol0) <= LatTol) return float.MaxValue;   // yanda
        if (oa0 < front - FrontTol) return float.MaxValue;                                    // arkada ya da ic ice
        return oa0 > front ? oa0 - front : 0f;
    }

    /// <summary>
    /// Bu bosluk icin oyunun yapacagi hamle (StepUnit cinsinden; 0 = gidemez).
    /// alongUnits: arabanin baslangictan bu yondeki uzakligi (StepUnit); siradaki yuvaya kadar gidilir.
    /// </summary>
    public int UnitsFor(float free, int alongUnits)
    {
        int stepU = Mathf.Max(1, Mathf.RoundToInt(stepDistance / PartialGrid));
        int mod = ((alongUnits % stepU) + stepU) % stepU;
        int next = mod == 0 ? stepU : stepU - mod;
        if (free >= next * PartialGrid - 0.012f) return next;
        int part = Mathf.FloorToInt((free + 0.002f) / PartialGrid);
        return part * PartialGrid >= MinPartial - 0.001f ? part : 0;
    }

    // ------------------------------------------------------------------ cekici (guclendirici)
    /// <summary>Bir araba cekiciyle kaldirildi.</summary>
    public static event System.Action<PuzzleCarController> Towed;

    /// <summary>Cekiciyle kaldirildi mi (artik engel degil).</summary>
    public bool Removed { get; private set; }

    /// <summary>Arabayi tahtadan kaldirir: once havaya kalkar gibi buyur, sonra donerek kucululup kaybolur.</summary>
    public void Tow()
    {
        if (Removed || _moving) return;
        Removed = true;
        if (_col != null) _col.enabled = false;
        Towed?.Invoke(this);
        StartCoroutine(TowRoutine());
    }

    private IEnumerator TowRoutine()
    {
        Sfx.CarPop(transform.position);
        float t = 0f;
        const float up = 0.18f, away = 0.42f;
        while (t < up)
        {
            t += Time.unscaledDeltaTime;
            SetVisualScale(1f + 0.22f * Mathf.Sin(Mathf.Clamp01(t / up) * Mathf.PI * 0.5f));
            yield return null;
        }
        Fx.Puff(transform.position, Vector2.up, 6, 0.4f);
        Sfx.BalloonPop();
        Quaternion baseRot = transform.localRotation;
        t = 0f;
        while (t < away)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / away);
            SetVisualScale(Mathf.Lerp(1.22f, 0.01f, u * u));
            transform.localRotation = baseRot * Quaternion.Euler(0f, 0f, u * 200f);
            yield return null;
        }
        gameObject.SetActive(false);
    }

    /// <summary>Kilavuz icin: araba bu yone (sign &gt; 0 ileri) TAM bir adim gidebilir mi?</summary>
    public bool CanFullStepAlong(int sign)
    {
        if (_moving || sign == 0 || !isActiveAndEnabled) return false;
        return StepLength(QuantizeFacingDirection() * (sign > 0 ? 1f : -1f)) >= stepDistance - 0.001f;
    }

    /// <summary>Kilavuz icin: tam adimi engelleyen sey oyuncunun arabasi mi?</summary>
    public bool BlockedByPlayer(int sign)
    {
        TopDownStepMove2D player = TopDownStepMove2D.Instance;
        if (player == null || !player.isActiveAndEnabled || _col == null) return false;
        Vector2 dir = QuantizeFacingDirection() * (sign > 0 ? 1f : -1f);
        Vector2 perp = new Vector2(-dir.y, dir.x);
        Span(BaseBounds(), dir, perp, out float aB, out float aF, out float l0, out float l1);
        return BoxGap(player.OccupiedBounds, dir, perp, aB, aF, l0, l1) < stepDistance - 0.012f;
    }

    private void ApplyButtonState(Button b, bool canMove)
    {
        if (b == null) return;

        b.interactable = canMove;
        if (hideUnavailableDirections) b.gameObject.SetActive(canMove);
        else b.gameObject.SetActive(true);
    }

    private void ApplyFacingArrow(bool canMove)
    {
        if (_up != null) _up.gameObject.SetActive(false);
        if (_down != null) _down.gameObject.SetActive(false);
        if (_left != null) _left.gameObject.SetActive(false);
        if (_right != null) _right.gameObject.SetActive(false);

        if (useRotatingSingleArrow)
        {
            if (_arrowButton == null) return;

            if (hideUnavailableDirections) _arrowButton.gameObject.SetActive(canMove);
            else _arrowButton.gameObject.SetActive(true);
            _arrowButton.interactable = canMove;

            float angle = 0f;
            if (_cachedFacingDir == Vector2.right) angle = -90f;
            else if (_cachedFacingDir == Vector2.left) angle = 90f;
            else if (_cachedFacingDir == Vector2.down) angle = 180f;
            else angle = 0f;

            RectTransform rt = _arrowButton.transform as RectTransform;
            if (rt != null) rt.localRotation = Quaternion.Euler(0f, 0f, angle + arrowBaseRotationDeg);
            return;
        }

        Button active = null;
        if (_cachedFacingDir == Vector2.up) active = _up;
        else if (_cachedFacingDir == Vector2.down) active = _down;
        else if (_cachedFacingDir == Vector2.left) active = _left;
        else if (_cachedFacingDir == Vector2.right) active = _right;

        if (active == null) return;

        if (hideUnavailableDirections) active.gameObject.SetActive(canMove);
        else active.gameObject.SetActive(true);
        active.interactable = canMove;
    }

    private void NormalizeArrowUi()
    {
        if (_controlsCanvas == null) return;

        bool center = faceDirectionOnly;
        NormalizeButtonRect(_up, center);
        NormalizeButtonRect(_down, center);
        NormalizeButtonRect(_left, center);
        NormalizeButtonRect(_right, center);

        if (faceDirectionOnly && useRotatingSingleArrow && _arrowButton != null)
        {
            RectTransform rt = _arrowButton.transform as RectTransform;
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
            }

            Image img = _arrowButton.targetGraphic as Image;
            if (img != null)
            {
                if (arrowSprite != null) img.sprite = arrowSprite;
                img.preserveAspect = false;
            }
        }

        if (faceDirectionOnly)
        {
            if (_up != null) _up.gameObject.SetActive(false);
            if (_down != null) _down.gameObject.SetActive(false);
            if (_left != null) _left.gameObject.SetActive(false);
            if (_right != null) _right.gameObject.SetActive(false);
        }
    }

    private void NormalizeButtonRect(Button b, bool center)
    {
        if (b == null) return;
        RectTransform rt = b.transform as RectTransform;
        if (rt == null) return;

        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        if (center) rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = arrowSize;
        rt.localScale = Vector3.one;
    }

    private Vector3 ComputeControlsLocalOffset()
    {
        return controlsLocalOffset;
    }

    private Vector3 ComputeCanvasLocalScale()
    {
        Vector3 s = transform.lossyScale;
        float sx = Mathf.Abs(s.x) < 0.0001f ? 0.0001f : s.x;
        float sy = Mathf.Abs(s.y) < 0.0001f ? 0.0001f : s.y;
        float sz = Mathf.Abs(s.z) < 0.0001f ? 0.0001f : s.z;

        return new Vector3(controlsWorldScale.x / sx, controlsWorldScale.y / sy, controlsWorldScale.z / sz);
    }
}

