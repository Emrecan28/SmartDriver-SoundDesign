using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Resimli dugme ve afislerin yazisi. Resimlerde yazi yoktur; yazi oyunun kendi fontuyla ustune konur, boylece
/// secili dile (Turkce / Ingilizce) uyar. Iki katman: altta koyu kenar + kalinlik, ustte harf. arc: afis gibi kavis.
/// </summary>
public sealed class SignText : MonoBehaviour
{
    public enum Look { Blue, Gold, Red }

    private static readonly Dictionary<Look, Material[]> Mats = new Dictionary<Look, Material[]>();

    private readonly TextMeshProUGUI[] _t = new TextMeshProUGUI[2];
    private float _arc;

    /// <summary>area: resmin icindeki yer (0..1, sol alt kose 0,0). arc: ortanin yukselmesi / alan genisligi.</summary>
    public static SignText Add(Transform image, string text, Rect area, float size, Look look = Look.Blue, float arc = 0f)
    {
        RectTransform r = UIKit.NewRect("Sign", image);
        r.anchorMin = area.min;
        r.anchorMax = area.max;
        r.offsetMin = r.offsetMax = Vector2.zero;
        // dugme sahnede enine / boyuna farkli olceklenmisse harfler ezilmesin
        Vector3 ls = image.localScale;
        float k = Mathf.Abs(ls.x) > 0.001f ? Mathf.Abs(ls.y / ls.x) : 1f;
        if (Mathf.Abs(k - 1f) > 0.01f)
        {
            float c = area.center.x, half = area.width * 0.5f / k;
            r.anchorMin = new Vector2(c - half, area.yMin);
            r.anchorMax = new Vector2(c + half, area.yMax);
            r.localScale = new Vector3(k, 1f, 1f);
        }
        SignText s = r.gameObject.AddComponent<SignText>();
        s._arc = arc;
        for (int i = 0; i < 2; i++)
        {
            TextMeshProUGUI t = UIKit.NewText(i == 0 ? "Edge" : "Face", r, text, size, Color.white);
            UIKit.Stretch(t.rectTransform);
            if (i == 0) t.rectTransform.anchoredPosition = new Vector2(0f, -size * 0.07f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMin = size * 0.4f;
            t.fontSizeMax = size;
            t.fontSharedMaterial = MaterialFor(look, t.font)[i];
            t.extraPadding = true;
            if (i == 1 && look == Look.Gold)
            {
                t.enableVertexGradient = true;
                t.colorGradient = new VertexGradient(new Color32(255, 250, 205, 255), new Color32(255, 250, 205, 255), new Color32(255, 196, 70, 255), new Color32(255, 196, 70, 255));
            }
            if (arc != 0f) t.OnPreRenderText += s.Bend;
            s._t[i] = t;
        }
        return s;
    }

    public void Set(string text)
    {
        for (int i = 0; i < 2; i++) if (_t[i] != null && _t[i].text != text) _t[i].text = text;
    }

    private void Bend(TMP_TextInfo info)
    {
        float w = Mathf.Max(1f, ((RectTransform)transform).rect.width);
        for (int m = 0; m < info.meshInfo.Length; m++)
        {
            Vector3[] v = info.meshInfo[m].vertices;
            if (v == null) continue;
            for (int i = 0; i < v.Length; i++)
            {
                float u = v[i].x / (w * 0.5f);
                v[i].y += _arc * w * (0.5f - u * u);
            }
        }
    }

    private static Material[] MaterialFor(Look look, TMP_FontAsset font)
    {
        if (Mats.TryGetValue(look, out Material[] m) && m[0] != null) return m;
        Color32 rim = look == Look.Blue ? new Color32(27, 96, 205, 255) : look == Look.Gold ? new Color32(150, 78, 8, 255) : new Color32(140, 22, 32, 255);
        Color32 deep = look == Look.Blue ? new Color32(14, 56, 140, 255) : look == Look.Gold ? new Color32(104, 50, 4, 255) : new Color32(96, 10, 20, 255);
        m = new Material[2];
        for (int i = 0; i < 2; i++)
        {
            m[i] = new Material(font.material) { name = "Sign " + look + i, hideFlags = HideFlags.DontSave };
            m[i].EnableKeyword(ShaderUtilities.Keyword_Outline);
            m[i].SetColor(ShaderUtilities.ID_OutlineColor, i == 0 ? deep : rim);
            if (i == 0) m[i].SetColor(ShaderUtilities.ID_FaceColor, deep);
            m[i].SetFloat(ShaderUtilities.ID_OutlineWidth, 0.4f);
            m[i].SetFloat(ShaderUtilities.ID_FaceDilate, 0.34f);
        }
        Mats[look] = m;
        return m;
    }
}
