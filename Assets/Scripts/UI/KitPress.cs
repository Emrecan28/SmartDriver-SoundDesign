using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Dokunma hissi: basinca dugme hizla ezilir (biraz yayvanlasarak) ve parmakta cok kisa bir titresim olur;
/// birakinca yay gibi buyuyup yerine oturur.
/// </summary>
[DisallowMultipleComponent]
public sealed class KitPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private const float PressTime = 0.05f, SpringTime = 0.38f;

    private Selectable _selectable;
    private Vector3 _baseScale = Vector3.one;
    private bool _down;
    private float _press;       // 0..1 ezilme
    private float _t = 1f;      // birakma yayi (1 = durdu)
    private Vector3 _rest = Vector3.one, _last;     // baska bir animasyon yokken dugmenin durdugu boyut

    public bool IsDown => _down;

    /// <summary>true ise tiklama sesi butonun kendi kodunda calinir; ButtonClickSoundInstaller ses eklemez.</summary>
    public bool HandlesClickSound;

    private void Awake()
    {
        _selectable = GetComponent<Selectable>();
        _rest = transform.localScale;
    }

    // Belirme animasyonu surerken basilirsa yarim boyut "asil boyut" sanilmasin: yalniz duragan boyut hatirlanir.
    private void LateUpdate()
    {
        Vector3 s = transform.localScale;
        if (!_down && _t >= 1f && s == _last && s.x > 0.3f) _rest = s;
        _last = s;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (_selectable != null && !_selectable.IsInteractable()) return;
        if (!_down && _t >= 1f) _baseScale = _rest;
        _down = true;
        _t = 1f;
        Haptics.Light();
        Apply();
    }

    public void OnPointerUp(PointerEventData eventData) => Release();

    public void OnPointerExit(PointerEventData eventData) => Release();

    private void OnDisable()
    {
        bool moving = _down || _t < 1f;
        _down = false;
        _t = 1f;
        _press = 0f;
        if (moving) transform.localScale = _baseScale;
    }

    private void Release()
    {
        if (!_down) return;
        _down = false;
        _press = 0f;
        _t = 0f;
    }

    private void Apply()
    {
        transform.localScale = new Vector3(_baseScale.x * (1f - 0.05f * _press), _baseScale.y * (1f - 0.11f * _press), _baseScale.z);
    }

    private void Update()
    {
        if (_down)
        {
            if (_press >= 1f) return;
            _press = Mathf.Min(1f, _press + Time.unscaledDeltaTime / PressTime);
            Apply();
            return;
        }
        if (_t >= 1f) return;
        _t = Mathf.Min(1f, _t + Time.unscaledDeltaTime / SpringTime);
        float u = 1f - _t;
        float w = -Mathf.Cos(_t * Mathf.PI * 3.2f) * u * u;         // ezik -> tasma -> yerine otur
        transform.localScale = new Vector3(_baseScale.x * (1f + 0.06f * w), _baseScale.y * (1f + 0.11f * w), _baseScale.z);
        if (_t >= 1f) transform.localScale = _baseScale;
    }
}
