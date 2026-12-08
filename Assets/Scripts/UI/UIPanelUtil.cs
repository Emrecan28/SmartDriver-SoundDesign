using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Win / Lose / Pause panellerinin ortak kullandigi yardimci fonksiyonlar
/// (pop animasyonu, karartma perdesi, isimle child bulma).
/// </summary>
public static class UIPanelUtil
{
    // ---------- Isimler ----------

    /// <summary>
    /// Isim karsilastirmasi icin normalize eder: bosluklari kirpar, kucuk harfe cevirir,
    /// Turkce i/ı/İ farklarini yok sayar ("MaınMenuscene" == "mainmenuscene").
    /// </summary>
    public static string NormalizeName(string name)
    {
        if (string.IsNullOrEmpty(name)) return string.Empty;
        return name.Trim()
            .Replace('İ', 'i') // İ
            .Replace('ı', 'i') // ı
            .ToLowerInvariant();
    }

    public static Transform FindChild(Transform root, string name)
    {
        if (root == null || string.IsNullOrWhiteSpace(name)) return null;
        string want = NormalizeName(name);

        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t != null && NormalizeName(t.name) == want) return t;
        }

        return null;
    }

    public static RectTransform FindRect(Transform root, string name)
    {
        Transform t = FindChild(root, name);
        return t != null ? t as RectTransform : null;
    }

    // ---------- Animasyon ----------

    public static IEnumerator AnimatePop(RectTransform t, Vector2 endPos, Vector3 endScale, float duration)
    {
        float d = Mathf.Max(0.01f, duration);
        float time = 0f;

        Vector2 startPos = t.anchoredPosition;
        Vector3 startScale = t.localScale;

        while (time < d)
        {
            if (t == null) yield break;
            time += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(time / d);
            float e = EaseOutBack(u);
            t.anchoredPosition = Vector2.LerpUnclamped(startPos, endPos, e);
            t.localScale = Vector3.LerpUnclamped(startScale, endScale, e);
            yield return null;
        }

        if (t == null) yield break;
        t.anchoredPosition = endPos;
        t.localScale = endScale;
    }

    public static IEnumerator WaitUnscaled(float seconds)
    {
        float end = Time.unscaledTime + seconds;
        while (Time.unscaledTime < end) yield return null;
    }

    public static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float t = x - 1f;
        return 1f + c3 * t * t * t + c1 * t * t;
    }

    // ---------- Karartma perdesi (blocker) ----------

    /// <summary>
    /// Tum ekrani kaplayan, tiklamalari engelleyen yari saydam bir perde olusturur.
    /// Perde, owner'in bagli oldugu en ust (root) Canvas'in altina eklenir.
    /// </summary>
    public static GameObject CreateBlocker(Component owner, string blockerName, float alpha)
    {
        if (owner == null) return null;

        Canvas canvas = owner.GetComponentInParent<Canvas>(true);
        if (canvas != null) canvas = canvas.rootCanvas;
        if (canvas == null) canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null) return null;

        GameObject blocker = new GameObject(blockerName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        blocker.transform.SetParent(canvas.transform, false);

        RectTransform rt = (RectTransform)blocker.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        rt.localScale = Vector3.one;

        Image img = blocker.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, alpha);
        img.raycastTarget = true;

        blocker.SetActive(false);
        return blocker;
    }

    /// <summary>
    /// Perdeyi gosterir/gizler. Gosterirken paneli (veya panelin canvas altindaki
    /// en ust atasini) en uste, perdeyi de hemen onun altina yerlestirir.
    /// Panel canvas'in dogrudan cocugu olmasa bile dogru calisir.
    /// </summary>
    public static void ShowBlocker(GameObject blocker, Transform panel, bool show)
    {
        if (blocker == null) return;

        if (show && panel != null)
        {
            Transform blockerParent = blocker.transform.parent;
            Transform top = panel;
            while (top != null && top.parent != blockerParent) top = top.parent;

            if (top != null)
            {
                blocker.transform.SetAsLastSibling();
                top.SetAsLastSibling();
            }
        }

        blocker.SetActive(show);
    }
}
