using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Butona basilinca hafifce kuculur, birakinca eski boyutuna doner (dokunma hissi).</summary>
[DisallowMultipleComponent]
public sealed class KitPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private const float PressedScale = 0.93f;

    private Selectable _selectable;
    private Vector3 _baseScale = Vector3.one;
    private bool _down;

    public bool IsDown => _down;

    /// <summary>true ise tiklama sesi butonun kendi kodunda calinir; ButtonClickSoundInstaller ses eklemez.</summary>
    public bool HandlesClickSound;

    private void Awake()
    {
        _selectable = GetComponent<Selectable>();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (_selectable != null && !_selectable.IsInteractable()) return;
        if (!_down) _baseScale = transform.localScale;
        _down = true;
        transform.localScale = _baseScale * PressedScale;
    }

    public void OnPointerUp(PointerEventData eventData) => Release();

    public void OnPointerExit(PointerEventData eventData) => Release();

    private void OnDisable() => Release();

    private void Release()
    {
        if (!_down) return;
        _down = false;
        transform.localScale = _baseScale;
    }
}
