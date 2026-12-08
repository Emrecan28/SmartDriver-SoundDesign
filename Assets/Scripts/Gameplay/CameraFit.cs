using UnityEngine;

/// <summary>
/// Ortografik kamerayi ekrana gore ayarlar:
/// - Oyun alani (oyuncunun baslangici .. bitis cizgisi) ust bardaki sure/hamle/pause
///   alaninin ALTINA sigar; bitis cizgisi hic bir zaman arayuzun arkasinda kalmaz.
/// - Yolun genisligi (minHalfWidth) her zaman gorunur; uzun telefonlarda kenarlar kesilmez.
/// - Centik (notch) ve alttaki guvenli alan hesaba katilir.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class CameraFit : MonoBehaviour
{
    [SerializeField] private float baseOrthoSize = 5f;
    [SerializeField] private float minHalfWidth = 2.45f;
    [Tooltip("Ust barin kapladigi yukseklik (360 genislikli arayuz biriminde, bosluklar dahil).")]
    [SerializeField] private float hudHeightUnits = 58f;
    [Tooltip("Bitis cizgisinin (FINISH yazisi dahil) ustunde birakilacak pay (dunya birimi).")]
    [SerializeField] private float topPadding = 0.45f;
    [Tooltip("Oyuncunun baslangicinin altinda birakilacak pay (dunya birimi).")]
    [SerializeField] private float bottomPadding = 0.2f;
    [SerializeField] private Color backgroundColor = new Color(0.07f, 0.09f, 0.08f, 1f);

    private const float ReferenceWidth = 360f;

    private Camera _cam;
    private int _lastW, _lastH;
    private Rect _lastSafe;
    private bool _hasContent;
    private float _contentTop, _contentBottom;

    private void Awake()
    {
        _cam = GetComponent<Camera>();
        // harita disinda kalabilecek ince serit (ust barin arkasi) koyu gorunsun
        _cam.backgroundColor = backgroundColor;
        CacheContent();
        Apply();
    }

    private void Update()
    {
        if (Screen.width != _lastW || Screen.height != _lastH || Screen.safeArea != _lastSafe) Apply();
    }

    /// <summary>Oyun alaninin dikey sinirlari: bitis cizgisi (ust) ve oyuncunun baslangici (alt).</summary>
    private void CacheContent()
    {
        FinishLine finish = FindFirstObjectByType<FinishLine>();
        TopDownStepMove2D player = FindFirstObjectByType<TopDownStepMove2D>();
        Collider2D fc = finish != null ? finish.GetComponentInChildren<Collider2D>() : null;
        Collider2D pc = player != null ? player.GetComponent<Collider2D>() : null;
        if (fc == null || pc == null) return;

        // bitis tetikleyicisi cizginin ustune tasiyor; cizgi tetikleyicinin alt kismindadir
        _contentTop = fc.bounds.min.y + topPadding;
        _contentBottom = pc.bounds.min.y - bottomPadding;
        _hasContent = _contentTop > _contentBottom;
    }

    private void Apply()
    {
        if (_cam == null) return;
        _lastW = Screen.width;
        _lastH = Screen.height;
        _lastSafe = Screen.safeArea;
        if (_lastW <= 0 || _lastH <= 0) return;
        float aspect = (float)_lastW / _lastH;

        if (!_hasContent)
        {
            _cam.orthographicSize = Mathf.Max(baseOrthoSize, minHalfWidth / aspect);
            return;
        }

        // ekranin ust (bar + centik) ve alt (guvenli alan) kisimlari, ekran yuksekliginin orani olarak
        float uiScale = MobileBootstrap.UiScale(_lastW, _lastH); // telefonda = genislik / 360
        float safeTopPx = Mathf.Max(0f, _lastH - _lastSafe.yMax);
        float safeBottomPx = Mathf.Max(0f, _lastSafe.yMin);
        float top = Mathf.Clamp01((safeTopPx + hudHeightUnits * uiScale) / _lastH);
        float bottom = Mathf.Clamp01(safeBottomPx / _lastH);
        float usable = Mathf.Max(0.3f, 1f - top - bottom);

        float needed = _contentTop - _contentBottom;
        float ortho = Mathf.Max(needed / (2f * usable), minHalfWidth / aspect);
        _cam.orthographicSize = ortho;

        // oyun alaninin ortasini kullanilabilir alanin ortasina hizala
        float mid = (_contentTop + _contentBottom) * 0.5f;
        float midFrac = bottom + usable * 0.5f;           // ekranda (alttan) oran
        float camY = mid + ortho - 2f * ortho * midFrac;
        Vector3 p = transform.position;
        transform.position = new Vector3(p.x, camY, p.z);
    }
}
