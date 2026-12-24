using UnityEngine;
using UnityEngine.UI;

/// <summary>Panelin ana dugmesinden arada bir gecen yumusak isik (gozu basilacak yere ceker, surekli yanip sonmez).</summary>
public sealed class KitShine : MonoBehaviour
{
    private const float Every = 3.6f, Sweep = 0.75f;
    private RectTransform _bar;
    private float _w, _t;
    private static Sprite _soft;

    /// <summary>Kenarlari yumusak dikey isik seridi.</summary>
    private static Sprite Soft()
    {
        if (_soft != null) return _soft;
        const int n = 32;
        Texture2D tex = new Texture2D(n, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Sin((i + 0.5f) / n * Mathf.PI);
            tex.SetPixel(i, 0, new Color(1f, 1f, 1f, a * a));
        }
        tex.Apply();
        _soft = Sprite.Create(tex, new Rect(0, 0, n, 1), new Vector2(0.5f, 0.5f), n);
        _soft.hideFlags = HideFlags.HideAndDontSave;
        return _soft;
    }

    public static void Add(Button b)
    {
        Image face = b != null ? b.targetGraphic as Image : null;
        if (face == null) return;
        // dugmenin kendi biciminde maske: isik yuvarlak kenarlardan tasmaz
        Image mask = UIKit.NewImage("Shine", face.rectTransform, face.sprite, Color.white);
        mask.type = face.type;
        mask.pixelsPerUnitMultiplier = face.pixelsPerUnitMultiplier;
        UIKit.Stretch(mask.rectTransform);
        mask.rectTransform.SetAsFirstSibling();                 // yazi ve simge isigin ustunde kalir
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        Image bar = UIKit.NewImage("Bar", mask.rectTransform, Soft(), new Color(1f, 1f, 1f, 0.34f));
        Vector2 size = face.rectTransform.sizeDelta;
        UIKit.Place(bar.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(size.y * 0.9f, size.y * 1.8f), new Vector2(-size.y, 0f));
        bar.rectTransform.localEulerAngles = new Vector3(0f, 0f, -22f);
        KitShine s = mask.gameObject.AddComponent<KitShine>();
        s._bar = bar.rectTransform;
        s._w = size.x + size.y * 2f;
        s._t = Every - 1f;
    }

    private void Update()
    {
        _t += Time.unscaledDeltaTime;
        if (_t < Every) return;
        float u = (_t - Every) / Sweep;
        if (u >= 1f) { _t = 0f; u = 0f; }
        float h = _bar.sizeDelta.y / 1.8f;
        _bar.anchoredPosition = new Vector2(-h + _w * u, 0f);
    }
}
