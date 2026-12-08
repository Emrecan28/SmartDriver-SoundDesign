using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Ucus ve deniz kariyerlerinin ortak parcalari: arayuz sprite'lari, yeni sahnede mod baslatma,
/// yumusatma / yildiz hesabi ve kalkis tablosu tarzi gorev panosu (CareerBoard).
/// </summary>
public static class CareerKit
{
    private static Sprite _white, _soft, _ring;

    public static Sprite White
    {
        get
        {
            if (_white != null) return _white;
            Texture2D t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[16];
            for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
            t.SetPixels32(px);
            t.Apply();
            _white = Sprite.Create(t, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
            return _white;
        }
    }

    /// <summary>Yumusak kenarli daire (isik, golge, toz).</summary>
    public static Sprite Soft
    {
        get
        {
            if (_soft != null) return _soft;
            const int n = 64;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            _soft = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n);
            return _soft;
        }
    }

    /// <summary>Keskin kenarli dolu daire (isik noktasi, tekerlek).</summary>
    public static Sprite Disc
    {
        get
        {
            if (_ring != null) return _ring;
            const int n = 64;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((1f - d) * n * 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            _ring = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n);
            return _ring;
        }
    }

    public static void PlayClip(string path, float vol, float pitch = 1f)
    {
        if (!GameSettings.Sound) return;
        AudioClip c = Resources.Load<AudioClip>(path);
        if (c != null) SfxPlayer.Instance.Play(c, vol, pitch);
    }

    /// <summary>Ayri bir sahne olusturup mod nesnesini kurar (WorldRunGame ile ayni yontem).</summary>
    public static T LaunchInNewScene<T>(string sceneName) where T : MonoBehaviour
    {
        _ = UIKit.Font;
        Time.timeScale = 1f;
        Scene prev = SceneManager.GetActiveScene();
        Scene s = SceneManager.GetSceneByName(sceneName);
        if (!s.IsValid()) s = SceneManager.CreateScene(sceneName);
        SceneManager.SetActiveScene(s);
        T comp = new GameObject(typeof(T).Name).AddComponent<T>();
        if (prev.IsValid() && prev != s && prev.isLoaded) SceneManager.UnloadSceneAsync(prev);
        return comp;
    }

    /// <summary>Onceki sahne kapaninca ses dinleyicisi ve EventSystem yoksa ekler.</summary>
    public static IEnumerator EnsureSceneServices(Transform owner, Camera cam)
    {
        yield return null;
        float t = 0f;
        while (SceneManager.sceneCount > 1 && t < 1f)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        if (Object.FindFirstObjectByType<AudioListener>() == null && cam != null) cam.gameObject.AddComponent<AudioListener>();
        if (EventSystem.current == null)
        {
            GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(owner, false);
        }
    }

    public static float EaseInOut(float x) => x * x * (3f - 2f * x);

    public static int StarsFrom(float score) => score >= 0.86f ? 3 : score >= 0.6f ? 2 : 1;
}

/// <summary>Kalkis tablosu tarzi gorev listesi (havalimani panosu / liman panosu).</summary>
public sealed class CareerBoard : MonoBehaviour
{
    public struct Entry
    {
        public string Code, Title, Tag;
        public Color TagColor;
        public int Stars;
        public bool Locked;
    }

    public static CareerBoard Current { get; private set; }
    private System.Action _onBack;

    public static CareerBoard Show(string header, string sub, Color accent, IList<Entry> entries, int focus, System.Action<int> onPick, System.Action onBack)
    {
        if (Current != null) Destroy(Current.gameObject);
        GameObject go = new GameObject("CareerBoard");
        CareerBoard b = go.AddComponent<CareerBoard>();
        Current = b;
        b._onBack = onBack;
        b.Build(header, sub, accent, entries, focus, onPick, onBack);
        return b;
    }

    /// <summary>Android geri tusu: panoyu kapatir (oyun icindeyse menuye doner).</summary>
    public void Back()
    {
        if (_onBack != null) _onBack();
        else Close();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    private void Build(string header, string sub, Color accent, IList<Entry> entries, int focus, System.Action<int> onPick, System.Action onBack)
    {
        UIKit.CreateCanvas(gameObject, 800);
        RectTransform root = (RectTransform)transform;
        Canvas.ForceUpdateCanvases();
        float safeTop = UIKit.SafeTop(root), safeBottom = UIKit.SafeBottom(root);

        Image bg = UIKit.NewImage("Bg", root, null, new Color32(14, 18, 28, 255), true);
        UIKit.Stretch(bg.rectTransform);
        Image glow = UIKit.NewImage("Glow", root, CareerKit.Soft, new Color(accent.r, accent.g, accent.b, 0.22f));
        UIKit.Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(520f, 300f), new Vector2(0f, -40f));

        TMP_Text h = UIKit.NewText("Header", root, header, 28f, new Color32(255, 214, 90, 255), TextAlignmentOptions.Center, true);
        UIKit.Place(h.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(320f, 40f), new Vector2(0f, -56f - safeTop));
        TMP_Text s = UIKit.NewText("Sub", root, sub, 11f, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.Center, true);
        UIKit.Place(s.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(320f, 18f), new Vector2(0f, -94f - safeTop));

        Button back = UIKit.IconButton(root, "ui_btn_back", 40f, () => { onBack?.Invoke(); });
        UIKit.Place((RectTransform)back.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, 40f), new Vector2(10f, -10f - safeTop));

        // kaydirilabilir liste
        RectTransform view = UIKit.NewRect("View", root);
        view.anchorMin = new Vector2(0f, 0f);
        view.anchorMax = new Vector2(1f, 1f);
        view.offsetMin = new Vector2(10f, 14f + safeBottom);
        view.offsetMax = new Vector2(-10f, -120f - safeTop);
        Image vimg = view.gameObject.AddComponent<Image>();
        vimg.color = new Color(0f, 0f, 0f, 0.01f);
        view.gameObject.AddComponent<RectMask2D>();
        ScrollRect sr = view.gameObject.AddComponent<ScrollRect>();
        sr.horizontal = false;
        sr.movementType = ScrollRect.MovementType.Elastic;
        sr.scrollSensitivity = 20f;

        RectTransform content = UIKit.NewRect("Content", view);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        const float rowH = 58f, gap = 6f;
        content.sizeDelta = new Vector2(0f, entries.Count * (rowH + gap) + 10f);
        content.anchoredPosition = Vector2.zero;
        sr.content = content;
        sr.viewport = view;

        for (int i = 0; i < entries.Count; i++)
        {
            Entry e = entries[i];
            int index = i;
            Image row = UIKit.NewImage("Row" + i, content, UIKit.GetSprite("ui_round"), e.Locked ? new Color(1f, 1f, 1f, 0.05f) : new Color(1f, 1f, 1f, 0.1f), !e.Locked);
            row.type = Image.Type.Sliced;
            row.pixelsPerUnitMultiplier = 2.5f;
            RectTransform rr = row.rectTransform;
            rr.anchorMin = new Vector2(0f, 1f);
            rr.anchorMax = new Vector2(1f, 1f);
            rr.pivot = new Vector2(0.5f, 1f);
            rr.sizeDelta = new Vector2(0f, rowH);
            rr.anchoredPosition = new Vector2(0f, -(i * (rowH + gap)) - 4f);

            TMP_Text code = UIKit.NewText("Code", rr, e.Code, 13f, e.Locked ? new Color(1f, 1f, 1f, 0.35f) : new Color32(255, 214, 90, 255), TextAlignmentOptions.Left, true);
            UIKit.Place(code.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(70f, 22f), new Vector2(12f, 10f));
            TMP_Text title = UIKit.NewText("Title", rr, e.Title, 12f, e.Locked ? new Color(1f, 1f, 1f, 0.35f) : Color.white, TextAlignmentOptions.Left, true);
            UIKit.Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(200f, 20f), new Vector2(12f, -11f));
            TMP_Text tag = UIKit.NewText("Tag", rr, e.Tag, 10f, e.Locked ? new Color(1f, 1f, 1f, 0.3f) : e.TagColor, TextAlignmentOptions.Right, true);
            UIKit.Place(tag.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(110f, 18f), new Vector2(-12f, 12f));

            if (e.Locked)
            {
                Image lk = UIKit.NewIcon("Lock", rr, "ui_icon_lock", 22f);
                UIKit.Place(lk.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(22f, 22f), new Vector2(-14f, -10f));
            }
            else
            {
                for (int k = 0; k < 3; k++)
                {
                    Image st = UIKit.NewIcon("Star" + k, rr, "ui_icon_star", 18f);
                    if (st.sprite == null) st.sprite = CareerKit.Disc;
                    st.color = k < e.Stars ? Color.white : new Color(0.2f, 0.22f, 0.3f, 0.9f);
                    UIKit.Place(st.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(18f, 18f), new Vector2(-12f - (2 - k) * 20f, -10f));
                }
                Button btn = row.gameObject.AddComponent<Button>();
                btn.targetGraphic = row;
                btn.onClick.AddListener(() =>
                {
                    UIKit.PlayClick();
                    onPick?.Invoke(index);
                });
            }
        }

        // odaktaki satiri gorunur yap
        StartCoroutine(ScrollTo(sr, content, view, focus, rowH + gap));
    }

    private static IEnumerator ScrollTo(ScrollRect sr, RectTransform content, RectTransform view, int focus, float pitch)
    {
        yield return null;
        float vh = view.rect.height;
        float y = Mathf.Max(0f, focus * pitch - vh * 0.35f);
        float max = Mathf.Max(0f, content.sizeDelta.y - vh);
        content.anchoredPosition = new Vector2(0f, Mathf.Min(y, max));
        sr.velocity = Vector2.zero;
    }

    public void Close()
    {
        Destroy(gameObject);
    }
}
