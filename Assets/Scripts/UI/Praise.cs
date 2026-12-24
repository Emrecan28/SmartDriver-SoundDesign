using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kutlama sozleri. Hacimli harfler tek tek ziplayarak gelir, ustlerinden bir parilti gecer; arkada isik huzmesi, halka ve
/// yildizlar vardir. Basari buyudukce (kademe 1-4) yazi, isik, yildiz, ses ve titresim de buyur. Dokunmayi engellemez.
/// </summary>
public sealed class Praise : MonoBehaviour
{
    private struct Look
    {
        public Color Top, Bottom, Edge, Light;
        public float Size, Rays;
        public int Stars;
    }

    private static readonly Look[] Looks =
    {
        new Look { Top = C(255, 255, 255), Bottom = C(130, 214, 255), Edge = C(22, 78, 158), Light = C(150, 220, 255), Size = 40f, Rays = 0f, Stars = 6 },
        new Look { Top = C(240, 255, 170), Bottom = C(76, 206, 84), Edge = C(12, 92, 48), Light = C(170, 255, 150), Size = 45f, Rays = 0.3f, Stars = 10 },
        new Look { Top = C(255, 250, 170), Bottom = C(255, 176, 26), Edge = C(150, 66, 4), Light = C(255, 236, 160), Size = 50f, Rays = 0.42f, Stars = 14 },
        new Look { Top = C(255, 240, 120), Bottom = C(255, 92, 70), Edge = C(126, 14, 62), Light = C(255, 226, 170), Size = 55f, Rays = 0.55f, Stars = 20 }
    };

    private static readonly int[] StreakAt = { 3, 6, 10, 15, 20, 30 };
    private static readonly string[][] StreakWords =
    {
        new[] { "NICE!", "SMOOTH!" }, new[] { "GREAT!", "SUPER!" }, new[] { "AWESOME!", "BRILLIANT!" }, new[] { "INCREDIBLE!", "LEGENDARY!" }
    };

    private static Color C(byte r, byte g, byte b) => new Color32(r, g, b, 255);

    private static Praise _inst;
    private RectTransform _root, _box;
    private CanvasGroup _group;
    private Image _band, _rays, _glow, _ring;
    private readonly TextMeshProUGUI[] _word = new TextMeshProUGUI[3];      // 0 golge govdesi, 1 kenar govdesi, 2 yuz
    private TextMeshProUGUI _why;
    private readonly List<Image> _stars = new List<Image>();
    private readonly List<Vector2> _vel = new List<Vector2>();
    private readonly List<Image> _arrows = new List<Image>();
    private Coroutine _run, _lane;

    // ------------------------------------------------------------------ disaridan kullanim

    /// <summary>Arka arkaya dogru hamle: belli sayilarda bir ovgu, her seferinde daha buyuk. at: hamlesi yapilan araba.</summary>
    public static void Streak(int good, Vector3 at)
    {
        int i = Array.IndexOf(StreakAt, good);
        if (i < 0) return;
        int tier = Mathf.Min(i, 3) + 1;
        string[] words = StreakWords[tier - 1];
        Get().Play(words[UnityEngine.Random.Range(0, words.Length)], good + " PERFECT MOVES", tier, false, at);
    }

    /// <summary>Oyuncunun arabasi icin cikis yolu acildi: soz + yol boyunca bitise akan oklar.</summary>
    public static void RoadClear(List<Vector2> path, Func<bool> stop)
    {
        Praise p = Get();
        p.Play("ROAD IS CLEAR!", "DRIVE TO THE FINISH!", 2, false, null);
        if (p._lane != null) p.StopCoroutine(p._lane);
        if (path != null && path.Count > 1) p._lane = p.StartCoroutine(p.Lane(path, stop));
    }

    /// <summary>Araba bitisten cikarken: bu bolumun nasil kazanildigini soyleyen buyuk kutlama.</summary>
    public static void Finish(WinFeat f) => Get().Play(f.Title, f.Why, f.Tier, true, null);

    /// <summary>Ucak / gemi gorevinde ara basari: ust uste halka / kapi (3, 6, 10 ...) .</summary>
    public static void Combo(int n, string what)
    {
        int i = Array.IndexOf(StreakAt, n);
        if (i < 0) return;
        int tier = Mathf.Min(i, 3) + 1;
        string[] words = StreakWords[tier - 1];
        Get().Play(words[UnityEngine.Random.Range(0, words.Length)], n + " " + what, tier, false, null);
    }

    /// <summary>Gorev icindeki tek buyuk an (vurulan hedef, kurtarilan kisi ...).</summary>
    public static void Moment(string word, string why, int tier) => Get().Play(word, why, Mathf.Clamp(tier, 1, 4), false, null);

    // ------------------------------------------------------------------ kurulum
    private static Praise Get()
    {
        if (_inst != null) return _inst;
        GameObject go = new GameObject("Praise");
        UIKit.CreateCanvas(go, 120);
        go.GetComponent<GraphicRaycaster>().enabled = false;
        _inst = go.AddComponent<Praise>();
        _inst.Build();
        return _inst;
    }

    private void Build()
    {
        _root = (RectTransform)transform;
        _box = UIKit.NewRect("Box", _root);
        UIKit.Place(_box, new Vector2(0.5f, 0.7f), new Vector2(0.5f, 0.5f), new Vector2(340f, 120f), Vector2.zero);
        _group = _box.gameObject.AddComponent<CanvasGroup>();
        _band = Layer("Band", BandSprite(), new Vector2(900f, 150f));
        _rays = Layer("Rays", RaySprite(), new Vector2(330f, 330f));
        _glow = Layer("Glow", GlowSprite(), new Vector2(380f, 190f));
        _ring = Layer("Ring", RingSprite(), new Vector2(120f, 120f));
        for (int i = 0; i < 20; i++) { _stars.Add(UIKit.NewIcon("S", _box, "ui_icon_star", 20f)); _vel.Add(Vector2.zero); }
        for (int i = 0; i < 3; i++)
        {
            TextMeshProUGUI t = UIKit.NewText("Word" + i, _box, "", 40f, Color.white, TextAlignmentOptions.Center, true);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(326f, 78f), Vector2.zero);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.outlineWidth = 0.4f;
            t.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.34f);
            t.extraPadding = true;
            t.UpdateMeshPadding();
            _word[i] = t;
        }
        _why = UIKit.NewText("Why", _box, "", 16f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Place(_why.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(310f, 24f), new Vector2(0f, -40f));
        _why.textWrappingMode = TextWrappingModes.NoWrap;
        _why.outlineWidth = 0.4f;
        _why.outlineColor = new Color32(28, 32, 70, 255);
        _why.fontMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.34f);
        _why.extraPadding = true;
        _why.UpdateMeshPadding();
    }

    private Image Layer(string name, Sprite s, Vector2 size)
    {
        Image i = UIKit.NewImage(name, _box, s, Color.white);
        UIKit.Place(i.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), size, Vector2.zero);
        return i;
    }

    // ------------------------------------------------------------------ soz
    private void Play(string word, string why, int tier, bool finish, Vector3? at)
    {
        if (_run != null) StopCoroutine(_run);
        _run = StartCoroutine(Show(word, why, tier, finish, at));
        StartCoroutine(Notes(tier));
        if (tier >= 4) Haptics.Heavy(); else if (tier >= 2) Haptics.Medium(); else Haptics.Light();
        if (finish && tier >= 3) Fx.Shake(tier >= 4 ? 0.07f : 0.04f, 0.25f);
    }

    /// <summary>Yukselen kisa arpej; kademe buyudukce daha tiz ve uzun.</summary>
    private static IEnumerator Notes(int tier)
    {
        int[] step = { 0, 4, 7, 12, 16, 19 };
        for (int i = 0; i < tier + 2; i++)
        {
            Sfx.Note(step[i] - 5 + tier, 0.3f + 0.04f * tier);
            for (float t = 0f; t < 0.075f; t += Time.unscaledDeltaTime) yield return null;
        }
    }

    private IEnumerator Show(string word, string why, int tier, bool finish, Vector3? at)
    {
        Look k = Looks[tier - 1];
        float size = k.Size + (finish ? 6f : 0f), life = finish ? 1.7f : 1.15f + 0.1f * tier;
        _box.anchorMin = _box.anchorMax = new Vector2(0.5f, finish ? 0.6f : 0.7f);

        TextMeshProUGUI face = _word[2];
        string shown = Loc.T(word, face.font);
        face.text = shown;
        OfferPanel.Fit(face, 18f, size);
        face.ForceMeshUpdate();
        float fs = face.fontSize;
        Color shade = Color.Lerp(k.Edge, Color.black, 0.45f);
        for (int i = 0; i < 3; i++)
        {
            TextMeshProUGUI t = _word[i];
            t.enableAutoSizing = false;
            t.fontSize = fs;
            t.text = shown;
            t.outlineColor = i == 0 ? shade : k.Edge;
            t.color = i == 0 ? shade : i == 1 ? k.Edge : Color.white;
            t.enableVertexGradient = i == 2;
            if (i == 2) t.colorGradient = new VertexGradient(k.Top, k.Top, k.Bottom, k.Bottom);
            t.rectTransform.anchoredPosition = new Vector2(0f, (i - 2) * fs * 0.055f);       // alta dogru kalinlik
            t.ForceMeshUpdate();
        }
        TMP_MeshInfo[][] rest = new TMP_MeshInfo[3][];
        for (int i = 0; i < 3; i++) rest[i] = _word[i].textInfo.CopyMeshInfoVertexData();

        _why.text = why == null ? "" : Loc.T(why, _why.font);
        OfferPanel.Fit(_why, 9f, finish ? 18f : 16f);
        _why.rectTransform.anchoredPosition = new Vector2(0f, -fs * 0.62f - 14f);

        int n = Mathf.Max(1, face.textInfo.characterCount), stars = k.Stars;
        for (int i = 0; i < _stars.Count; i++)
        {
            _stars[i].enabled = i < stars;
            float a = (i + UnityEngine.Random.value * 0.6f) / stars * Mathf.PI * 2f;
            _vel[i] = new Vector2(Mathf.Cos(a) * 1.35f, Mathf.Sin(a)) * UnityEngine.Random.Range(130f, 230f + 25f * tier);
        }
        float popEnd = 0.045f * n + 0.26f;
        for (float t = 0f; t < life; t += Time.unscaledDeltaTime)
        {
            float outU = Mathf.Clamp01((t - life + 0.22f) / 0.22f), inU = Mathf.Clamp01(t / 0.2f), ease = 1f - (1f - inU) * (1f - inU);
            _group.alpha = 1f - outU;
            _box.localScale = Vector3.one * ((1f + 0.03f * t) * (1f + 0.12f * outU));
            _box.anchoredPosition = new Vector2(0f, 18f * outU * outU);
            Letters(rest, t, n, popEnd, k);

            Tint(_band, new Color(0.07f, 0.09f, 0.24f), finish ? 0.62f * ease : 0.3f * ease);
            _band.rectTransform.localScale = new Vector3(1f, finish ? ease : 0.8f * ease, 1f);
            Tint(_rays, k.Light, k.Rays * ease);
            _rays.rectTransform.localEulerAngles = new Vector3(0f, 0f, -22f * t);
            _rays.rectTransform.localScale = Vector3.one * (0.5f + 0.5f * ease) * (finish ? 1.35f : 1f);
            Tint(_glow, k.Light, 0.4f * ease + 0.35f * Mathf.Clamp01(1f - t / 0.35f));

            // halka: hamlesi yapilan arabada (yoksa yazinin arkasinda) acilir
            float r = Mathf.Clamp01(t / 0.5f);
            if (at.HasValue && Local(at.Value, out Vector2 c)) _ring.rectTransform.localPosition = (Vector2)_box.InverseTransformPoint(_root.TransformPoint(c));
            else _ring.rectTransform.anchoredPosition = Vector2.zero;
            _ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.3f, at.HasValue ? 1.1f : 2.6f, 1f - (1f - r) * (1f - r));
            Tint(_ring, k.Light, 0.9f * (1f - r));

            for (int i = 0; i < stars; i++)
            {
                float s = Mathf.Clamp01((t - 0.08f) / 0.95f), d = 1f - (1f - s) * (1f - s);
                RectTransform sr = _stars[i].rectTransform;
                sr.anchoredPosition = _vel[i] * (d * 0.8f) + new Vector2(0f, -70f * s * s);
                sr.localEulerAngles = new Vector3(0f, 0f, _vel[i].x * s * 1.6f);
                sr.localScale = Vector3.one * (Mathf.Sin(Mathf.Clamp01(s * 1.02f) * Mathf.PI) * (0.6f + 0.5f * (i % 3) * 0.5f));
            }

            float w = UIPanelUtil.EaseOutBack(Mathf.Clamp01((t - popEnd * 0.7f) / 0.22f));
            _why.rectTransform.localScale = Vector3.one * Mathf.Max(0f, w);
            yield return null;
        }
        _group.alpha = 0f;
        _run = null;
    }

    private static void Tint(Image i, Color c, float a) { c.a = a; i.color = c; }

    /// <summary>Harfler soldan saga tek tek buyuyup yerine oturur; hepsi gelince ustlerinden bir parilti gecer.</summary>
    private void Letters(TMP_MeshInfo[][] rest, float time, int n, float popEnd, Look k)
    {
        for (int l = 0; l < 3; l++)
        {
            TMP_TextInfo info = _word[l].textInfo;
            for (int c = 0; c < info.characterCount; c++)
            {
                TMP_CharacterInfo ch = info.characterInfo[c];
                if (!ch.isVisible || ch.materialReferenceIndex >= rest[l].Length) continue;
                Vector3[] src = rest[l][ch.materialReferenceIndex].vertices, dst = info.meshInfo[ch.materialReferenceIndex].vertices;
                int v = ch.vertexIndex;
                if (src == null || v + 3 >= src.Length || v + 3 >= dst.Length) continue;
                float u = Mathf.Clamp01((time - 0.045f * c) / 0.26f), s = u <= 0f ? 0f : UIPanelUtil.EaseOutBack(u);
                float wave = Mathf.Clamp01(1f - Mathf.Abs((time - popEnd) / 0.045f - c) / 1.6f);
                Vector3 mid = (src[v] + src[v + 2]) * 0.5f;
                mid.y = src[v].y;
                Quaternion q = Quaternion.Euler(0f, 0f, (1f - u) * 24f);
                for (int j = 0; j < 4; j++) dst[v + j] = mid + q * ((src[v + j] - mid) * (s * (1f + 0.1f * wave)));
                if (l != 2) continue;
                Color32[] col = info.meshInfo[ch.materialReferenceIndex].colors32;
                col[v] = col[v + 3] = Color.Lerp(k.Bottom, Color.white, wave);
                col[v + 1] = col[v + 2] = Color.Lerp(k.Top, Color.white, wave);
            }
            _word[l].UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }
    }

    private bool Local(Vector3 board, out Vector2 local)
    {
        local = Vector2.zero;
        Vector2? s = Board3D.BoardToScreen(board, 0.4f);
        return s.HasValue && RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, s.Value, null, out local);
    }

    // ------------------------------------------------------------------ acilan yol
    /// <summary>Arabadan bitise uzanan oklar; isik uc kez arabadan bitise dogru akar. Araba yurumeye baslayinca soner.</summary>
    private IEnumerator Lane(List<Vector2> path, Func<bool> stop)
    {
        const float gap = 0.62f, life = 2.4f;
        float len = 0f;
        for (int i = 1; i < path.Count; i++) len += (path[i] - path[i - 1]).magnitude;
        int n = Mathf.Clamp(Mathf.FloorToInt((len - 0.9f) / gap), 0, 40);
        while (_arrows.Count < n)
        {
            Image a = UIKit.NewImage("Arrow", _root, ArrowSprite(), Color.white);
            a.rectTransform.sizeDelta = new Vector2(44f, 44f);
            a.rectTransform.SetAsFirstSibling();
            _arrows.Add(a);
        }
        for (int i = 0; i < _arrows.Count; i++) _arrows[i].enabled = false;
        float end = 1f;
        for (float t = 0f; t < life && end > 0f; t += Time.unscaledDeltaTime)
        {
            if (stop != null && stop()) end -= Time.unscaledDeltaTime / 0.15f;
            float fade = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((life - t) / 0.4f) * Mathf.Clamp01(end);
            float head = Mathf.Repeat(t / 0.8f, 1f) * (n + 5) - 2f;
            for (int i = 0; i < n; i++)
            {
                At(path, 0.9f + gap * i, out Vector2 p, out Vector2 dir);
                bool ok = Local(p, out Vector2 a);
                ok &= Local(p + dir * 0.2f, out Vector2 b);
                _arrows[i].enabled = ok;
                if (!ok) continue;
                float glow = Mathf.Clamp01(1f - Mathf.Abs(head - i) / 2.6f);
                RectTransform r = _arrows[i].rectTransform;
                r.localPosition = a;
                r.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg - 90f);
                r.localScale = Vector3.one * (0.85f + 0.3f * glow);
                Tint(_arrows[i], Color.Lerp(new Color(0.45f, 0.95f, 0.45f), Color.white, glow * 0.6f), (0.5f + 0.5f * glow) * fade);
            }
            yield return null;
        }
        for (int i = 0; i < _arrows.Count; i++) _arrows[i].enabled = false;
        _lane = null;
    }

    private static void At(List<Vector2> path, float s, out Vector2 p, out Vector2 dir)
    {
        p = path[0];
        dir = Vector2.up;
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 d = path[i] - path[i - 1];
            float m = d.magnitude;
            if (m < 0.001f) continue;
            dir = d / m;
            if (s <= m || i == path.Count - 1) { p = path[i - 1] + dir * Mathf.Min(s, m); return; }
            s -= m;
        }
    }

    // ------------------------------------------------------------------ kodla cizilen gorseller
    private static Sprite _raySprite, _glowSprite, _ringSprite, _bandSprite, _arrowSprite;

    private static Sprite RaySprite() => _raySprite != null ? _raySprite : _raySprite = BoosterArt.Draw(128, p =>
    {
        Vector2 d = (p - new Vector2(64f, 64f)) / 64f;
        float r = d.magnitude, wedge = Mathf.Cos(Mathf.Atan2(d.y, d.x) * 14f);
        float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(wedge * 1.1f + 0.35f)) * Mathf.Pow(Mathf.Clamp01(1f - r), 1.5f);
        return new Color(1f, 1f, 1f, a);
    });

    private static Sprite GlowSprite() => _glowSprite != null ? _glowSprite : _glowSprite = BoosterArt.Draw(48, p =>
    {
        float a = Mathf.Clamp01(1f - (p - new Vector2(24f, 24f)).magnitude / 24f);
        return new Color(1f, 1f, 1f, a * a);
    });

    private static Sprite RingSprite() => _ringSprite != null ? _ringSprite : _ringSprite = BoosterArt.Draw(96, p =>
    {
        float a = Mathf.Clamp01(1f - Mathf.Abs((p - new Vector2(48f, 48f)).magnitude - 40f) / 6f);
        return new Color(1f, 1f, 1f, a * a);
    });

    /// <summary>Yazinin arkasindaki koyu serit: ust, alt ve yanlardan yumusakca kaybolur.</summary>
    private static Sprite BandSprite() => _bandSprite != null ? _bandSprite : _bandSprite = BoosterArt.Draw(64, p =>
    {
        float y = 1f - Mathf.Abs(p.y - 32f) / 32f, x = 1f - Mathf.Abs(p.x - 32f) / 32f;
        return new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, y * 1.6f) * Mathf.SmoothStep(0f, 1f, x * 2.2f));
    });

    private static Sprite ArrowSprite() => _arrowSprite != null ? _arrowSprite : _arrowSprite = BoosterArt.Draw(48, p =>
    {
        float x = Mathf.Abs(p.x - 24f), d = Mathf.Abs(p.y - (33f - x * 0.8f)) * 0.78f - 4.2f;
        d = Mathf.Max(d, x - 15f);
        Color c = BoosterArt.Over(BoosterArt.Clear, new Color(0.05f, 0.25f, 0.12f, 0.75f), BoosterArt.Cover(d - 2.5f));
        return BoosterArt.Over(c, Color.white, BoosterArt.Cover(d));
    });
}
