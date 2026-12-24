using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Dokunmatik kontroller (fare ile de calisir):
/// - Bir arabaya dokun: araba baktigi yone (ileri) bir adim gider (gidemiyorsa sallanir).
/// - Bir arabanin uzerinden kendi ekseni boyunca kaydir: o yone (ileri veya geri) bir adim gider.
/// - Baska yerde (veya arabanin uzerinde yana dogru) kaydir: kendi araban o yone 1 araba boyu gider.
/// Arayuz (buton, panel) uzerindeki dokunuslar yok sayilir.
/// MobileBootstrap gameplay sahnelerinde otomatik kurar.
/// </summary>
[DisallowMultipleComponent]
public sealed class TouchControls : MonoBehaviour
{
    private const float TapMaxSeconds = 0.6f;
    private const float TapRadiusWorld = 0.32f; // parmak payi

    private static readonly List<RaycastResult> UiHits = new List<RaycastResult>();

    private TopDownStepMove2D _player;
    private Vector2 _start;
    private float _startTime;
    private bool _tracking;
    private bool _swiped;
    private PuzzleCarController _pressedCar;

    private static System.Action<PuzzleCarController> _picker;
    private static int _pickerFrame = -1;
    private int _pressFrame;

    /// <summary>Doluysa (or. cekici guclendiricisi) bir sonraki dokunus arabayi oynatmaz, buna verilir (bos yer: null).
    /// Secimi acan dokunusun kendisi (ayni karede basilip birakilsa bile) secime sayilmaz.</summary>
    public static System.Action<PuzzleCarController> CarPicker
    {
        get => _picker;
        set { _picker = value; _pickerFrame = Time.frameCount; }
    }

    /// <summary>Bu dokunus secim acildiktan sonra mi basladi?</summary>
    private bool PressAfterPicker => _pressFrame > _pickerFrame;

    public static void Ensure()
    {
        if (FindFirstObjectByType<TouchControls>() != null) return;
        new GameObject("TouchControls").AddComponent<TouchControls>();
    }

    private void Start()
    {
        CarPicker = null;
        _player = FindFirstObjectByType<TopDownStepMove2D>();
        _playerCols = _player != null ? _player.GetComponentsInChildren<Collider2D>() : new Collider2D[0];
    }

    private Collider2D[] _playerCols = new Collider2D[0];

    /// <summary>Dokunulan noktaya kendi arabamizin uzakligi (ustundeyse 0).</summary>
    private float PlayerDistance(Vector2 world)
    {
        float best = float.MaxValue;
        for (int i = 0; i < _playerCols.Length; i++)
        {
            Collider2D c = _playerCols[i];
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
            best = Mathf.Min(best, Vector2.Distance(c.ClosestPoint(world), world));
        }
        return best;
    }

    private float SwipeThreshold => Mathf.Max(28f, Mathf.Min(Screen.width, Screen.height) * 0.06f);

    private bool CanPlay
    {
        get
        {
            if (Time.timeScale <= 0f) return false;
            if (BoardSpin.Locked) return false;           // platform donuyor
            if (GameplayStartSfx.Playing) return false;   // bolum acilisi: araba iceri giriyor
            if (_player == null || !_player.isActiveAndEnabled) return false;
            GameplayTimerAndLevelUI t = GameplayTimerAndLevelUI.Instance;
            return t == null || !t.IsEnded;
        }
    }

    private void Update()
    {
        Pointer p = Pointer.current;
        if (p == null) return;

        if (p.press.wasPressedThisFrame)
        {
            _start = p.position.ReadValue();
            _startTime = Time.unscaledTime;
            _pressFrame = Time.frameCount;
            _swiped = false;
            _tracking = CanPlay && !IsOverUi(_start);
            _pressedCar = _tracking ? CarAt(_start) : null;
        }

        if (BoardSpin.Locked) _tracking = false;   // donmeden once basilmis parmak, donusten sonra hamle yapmasin
        if (!_tracking) return;

        // kaydirma esigi asilinca hemen sur (parmagi kaldirmayi beklemeden)
        // (cok hizli kaydirmada parmak ayni karede kalkmis olabilir: o da kaydirmadir, dokunma degil)
        if (!_swiped && (p.press.isPressed || p.press.wasReleasedThisFrame))
        {
            Vector2 delta = p.position.ReadValue() - _start;
            if (delta.magnitude >= SwipeThreshold)
            {
                _swiped = true;
                if (CanPlay) Swipe(BoardSpin.Map(Quantize(delta)));   // platform ters dururken yon de ters
            }
        }

        if (p.press.wasReleasedThisFrame)
        {
            _tracking = false;
            if (_swiped) return;
            if (Time.unscaledTime - _startTime > TapMaxSeconds) return;
            if (CanPlay)
            {
                PuzzleCarController car = _pressedCar != null ? _pressedCar : CarAt(p.position.ReadValue());
                if (CarPicker != null)
                {
                    if (PressAfterPicker) CarPicker(car);
                    return;
                }
                if (car != null) car.TapMove();
                else if (Ambience.Instance != null && TryWorld(p.position.ReadValue(), out Vector2 w))
                    Ambience.Instance.TryTap(w); // kus / balon / helikopter ile eglence
            }
        }
    }

    private void Swipe(Vector2 dir)
    {
        if (CarPicker != null)   // secim sirasinda kaydirma: vazgec
        {
            if (PressAfterPicker) CarPicker(null);
            return;
        }
        // arabanin uzerinden, arabanin ekseni boyunca kaydirildiysa o araba ileri/geri gider
        if (_pressedCar != null)
        {
            float dot = Vector2.Dot(dir, _pressedCar.FacingAxis);
            if (Mathf.Abs(dot) > 0.5f)
            {
                _pressedCar.MoveAlong(dot > 0f ? 1 : -1);
                return;
            }
        }
        _player.Drive(dir);
    }

    private PuzzleCarController CarAt(Vector2 screenPos)
    {
        if (!Board3D.ScreenToBoard(screenPos, out Vector2 world)) return null;

        PuzzleCarController best = null;
        float bestDist = float.MaxValue;
        Collider2D[] hits = Physics2D.OverlapCircleAll(world, TapRadiusWorld);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D c = hits[i];
            if (c == null) continue;
            PuzzleCarController car = c.GetComponentInParent<PuzzleCarController>();
            if (car == null || !car.isActiveAndEnabled || car.Removed) continue;
            float d = Vector2.Distance(c.ClosestPoint(world), world);
            if (d < bestDist)
            {
                bestDist = d;
                best = car;
            }
        }

        // kendi arabamiz iki arabanin arasindaysa: parmak bize daha yakinsa (ya da ustumuzdeyse) yandaki araba degil,
        // kendi arabamiz oynar (kaydirma -> biz gideriz)
        if (best != null && PlayerDistance(world) <= bestDist) return null;
        return best;
    }

    private static bool TryWorld(Vector2 screenPos, out Vector2 world)
    {
        return Board3D.ScreenToBoard(screenPos, out world);
    }

    private static Vector2 Quantize(Vector2 v)
    {
        if (Mathf.Abs(v.x) >= Mathf.Abs(v.y)) return v.x >= 0f ? Vector2.right : Vector2.left;
        return v.y >= 0f ? Vector2.up : Vector2.down;
    }

    private static bool IsOverUi(Vector2 screenPos)
    {
        EventSystem es = EventSystem.current;
        if (es == null) return false;
        PointerEventData ped = new PointerEventData(es) { position = screenPos };
        UiHits.Clear();
        es.RaycastAll(ped, UiHits);
        for (int i = 0; i < UiHits.Count; i++)
        {
            GameObject go = UiHits[i].gameObject;
            if (go != null && go.GetComponentInParent<Canvas>() is Canvas c && c.renderMode != RenderMode.WorldSpace) return true;
        }
        return false;
    }
}
