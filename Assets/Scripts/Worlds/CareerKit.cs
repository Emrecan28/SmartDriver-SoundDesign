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
        public bool Locked, Free;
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
        Color gold = new Color32(255, 214, 90, 255);

        // zemin: dunyanin renginde yumusak gecis
        Image bg = UIKit.NewImage("Bg", root, null, Color.Lerp(new Color32(12, 18, 34, 255), accent, 0.1f), true);
        UIKit.Stretch(bg.rectTransform);
        Image glow = UIKit.NewImage("Glow", root, CareerKit.Soft, new Color(accent.r, accent.g, accent.b, 0.5f));
        UIKit.Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(760f, 460f), new Vector2(0f, -30f));

        TMP_Text h = UIKit.NewText("Header", root, header, 28f, gold, TextAlignmentOptions.Center, true);
        UIKit.Place(h.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(320f, 36f), new Vector2(0f, -52f - safeTop));
        TMP_Text s = UIKit.NewText("Sub", root, sub, 11f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Center, true);
        UIKit.Place(s.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(330f, 16f), new Vector2(0f, -87f - safeTop));
        s.textWrappingMode = TextWrappingModes.NoWrap;
        OfferPanel.Fit(s, 7f, 11f);

        // toplanan yildizlar
        int stars = 0, most = 0;
        foreach (Entry e in entries) if (!e.Free) { stars += e.Stars; most += 3; }
        Image track = UIKit.NewImage("Track", root, UIKit.GetSprite("ui_round"), new Color(0f, 0f, 0f, 0.4f));
        track.type = Image.Type.Sliced;
        track.pixelsPerUnitMultiplier = 4f;
        UIKit.Place(track.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(196f, 16f), new Vector2(12f, -110f - safeTop));
        Image fill = UIKit.NewImage("Fill", track.rectTransform, UIKit.GetSprite("ui_round"), new Color32(255, 200, 45, 255));
        fill.type = Image.Type.Sliced;
        fill.pixelsPerUnitMultiplier = 4f;
        UIKit.Place(fill.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(196f * Mathf.Max(0.09f, stars / (float)Mathf.Max(1, most)), 16f), Vector2.zero);
        Image big = UIKit.NewIcon("BigStar", track.rectTransform, "ui_icon_star", 30f);
        UIKit.Place(big.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30f, 30f), new Vector2(-4f, 1f));
        TMP_Text cnt = UIKit.NewText("Count", track.rectTransform, stars + " / " + most, 11f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Stretch(cnt.rectTransform);

        Button back = UIKit.IconButton(root, "ui_btn_back", 40f, () => { onBack?.Invoke(); });
        UIKit.Place((RectTransform)back.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, 40f), new Vector2(10f, -10f - safeTop));
        LivesPill.Create(root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -20f - safeTop), 20f);

        // kaydirilabilir liste
        RectTransform view = UIKit.NewRect("View", root);
        view.anchorMin = new Vector2(0f, 0f);
        view.anchorMax = new Vector2(1f, 1f);
        view.offsetMin = new Vector2(10f, 14f + safeBottom);
        view.offsetMax = new Vector2(-10f, -136f - safeTop);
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
        const float rowH = 64f, gap = 7f;
        content.sizeDelta = new Vector2(0f, entries.Count * (rowH + gap) + 10f);
        content.anchoredPosition = Vector2.zero;
        sr.content = content;
        sr.viewport = view;

        for (int i = 0; i < entries.Count; i++) Row(content, entries[i], i, -(i * (rowH + gap)) - 4f, rowH, accent, onPick);

        // odaktaki satiri gorunur yap
        StartCoroutine(ScrollTo(sr, content, view, focus, rowH + gap));
    }

    /// <summary>Gorev karti: sirada olan altin cerceve + OYNA dugmesi, bitenler yildizli, kilitliler soluk.</summary>
    private static void Row(RectTransform content, Entry e, int index, float y, float rowH, Color accent, System.Action<int> onPick)
    {
        Color gold = new Color32(255, 214, 90, 255);
        bool next = !e.Locked && !e.Free && e.Stars == 0;
        float dim = e.Locked ? 0.4f : 1f;
        if (next)
        {
            Image frame = Slice("Frame", content, gold, 2.4f);
            Span(frame.rectTransform, y + 2f, rowH + 4f, -1f);
        }
        Color card = next ? Color.Lerp(new Color32(24, 40, 74, 255), accent, 0.35f) : Color.Lerp(new Color32(26, 38, 66, 255), accent, e.Locked ? 0.03f : 0.13f);
        if (e.Locked) card.a = 0.6f;
        Image row = Slice("Row" + index, content, card, 2.5f);
        row.raycastTarget = !e.Locked;
        RectTransform rr = row.rectTransform;
        Span(rr, y, rowH, 1f);

        // sol rozet: gorev numarasi (kilitliyse kilit)
        Image badge = UIKit.NewImage("Badge", rr, CareerKit.Disc, e.Locked ? new Color(1f, 1f, 1f, 0.1f) : (Color)Color.Lerp(e.TagColor, Color.black, 0.25f));
        UIKit.Place(badge.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44f, 44f), new Vector2(32f, 0f));
        if (e.Locked)
        {
            Image lk = UIKit.NewIcon("Lock", badge.rectTransform, "ui_icon_lock", 24f);
            UIKit.Place(lk.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(24f, 24f), Vector2.zero);
        }
        else
        {
            Image ring = UIKit.NewImage("In", badge.rectTransform, CareerKit.Disc, e.TagColor);
            UIKit.Place(ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(38f, 38f), new Vector2(0f, 1.5f));
            if (e.Free)
            {
                Image pl = UIKit.NewIcon("Go", ring.rectTransform, "ui_g_play", 20f);
                UIKit.Place(pl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(20f, 20f), new Vector2(1f, 0f));
            }
            else
            {
                TMP_Text no = UIKit.NewText("No", ring.rectTransform, (index + 1).ToString(), 18f, Color.white, TextAlignmentOptions.Center, true);
                UIKit.Stretch(no.rectTransform);
            }
        }

        TMP_Text title = UIKit.NewText("Title", rr, e.Title, 15f, new Color(1f, 1f, 1f, dim), TextAlignmentOptions.Left, true);
        Place(title, 62f, next || e.Free ? 190f : 178f, 9f, 22f, 15f);
        TMP_Text tag = UIKit.NewText("Tag", rr, e.Tag, 10.5f, new Color(e.TagColor.r, e.TagColor.g, e.TagColor.b, dim), TextAlignmentOptions.Left, true);
        Place(tag, 62f, 150f, -12f, 16f, 10.5f);

        if (e.Locked) return;
        if (next || e.Free)
        {
            Image play = UIKit.NewImage("Play", rr, UIKit.GetSprite(next ? "ui_btn_green" : "ui_btn_blue"), Color.white);
            UIKit.SetSliced(play, 32f);
            UIKit.Place(play.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(72f, 32f), new Vector2(-10f, 0f));
            TMP_Text pt = UIKit.NewText("Text", play.rectTransform, "PLAY", 14f, Color.white, TextAlignmentOptions.Center, true);
            UIKit.Stretch(pt.rectTransform);
        }
        else
            for (int k = 0; k < 3; k++)
            {
                Image st = UIKit.NewIcon("Star" + k, rr, "ui_icon_star", 24f);
                if (st.sprite == null) st.sprite = CareerKit.Disc;
                st.color = k < e.Stars ? Color.white : new Color(0.08f, 0.1f, 0.18f, 0.7f);
                UIKit.Place(st.rectTransform, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(24f, 24f), new Vector2(-24f - (2 - k) * 25f, 0f));
            }
        Button btn = row.gameObject.AddComponent<Button>();
        btn.targetGraphic = row;
        btn.onClick.AddListener(() =>
        {
            UIKit.PlayClick();
            onPick?.Invoke(index);
        });
    }

    private static Image Slice(string name, RectTransform parent, Color c, float ppu)
    {
        Image i = UIKit.NewImage(name, parent, UIKit.GetSprite("ui_round"), c);
        i.type = Image.Type.Sliced;
        i.pixelsPerUnitMultiplier = ppu;
        return i;
    }

    private static void Span(RectTransform r, float y, float h, float pad)
    {
        r.anchorMin = new Vector2(0f, 1f);
        r.anchorMax = new Vector2(1f, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.sizeDelta = new Vector2(-2f * pad - 2f, h);
        r.anchoredPosition = new Vector2(0f, y);
    }

    private static void Place(TMP_Text t, float x, float w, float y, float h, float size)
    {
        UIKit.Place(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(w, h), new Vector2(x, y));
        t.textWrappingMode = TextWrappingModes.NoWrap;
        OfferPanel.Fit(t, 8f, size);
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
