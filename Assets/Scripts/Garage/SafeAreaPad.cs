using UnityEngine;

/// <summary>
/// Kalici arayuz ogesini telefonun centigi (ust) veya sistem cubugu (alt) kadar iceri kaydirir.
/// Oyun basinda bir kez uygulanir; ustundeki "durtme" animasyonu varsa yeni yeri temel alir.
/// </summary>
[DisallowMultipleComponent]
public sealed class SafeAreaPad : MonoBehaviour
{
    public enum Side
    {
        Top,
        Bottom
    }

    [SerializeField] private Side side = Side.Top;

    private bool _applied;

    public Side Edge
    {
        get => side;
        set => side = value;
    }

    private void Start()
    {
        if (_applied) return;
        _applied = true;

        RectTransform rt = transform as RectTransform;
        Canvas c = GetComponentInParent<Canvas>();
        if (rt == null || c == null) return;
        RectTransform root = (RectTransform)c.rootCanvas.transform;
        float pad = side == Side.Top ? UIKit.SafeTop(root) : UIKit.SafeBottom(root);
        if (pad <= 0.5f) return;

        rt.anchoredPosition += new Vector2(0f, side == Side.Top ? -pad : pad);
        UIPoke poke = GetComponent<UIPoke>();
        if (poke != null) poke.Rebase();
    }
}
