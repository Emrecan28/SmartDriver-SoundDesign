using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Oyun hissi efektleri: toz bulutu, kamera sallanmasi, ekran flasi, konfeti,
/// level baslangic afisi ve kisa ağır çekim. Hepsi kodla, dosya gerektirmeden calisir.
/// </summary>
public static class Fx
{
    private static Sprite _soft;

    // ---------- toz ----------

    /// <summary>Verilen noktada, yonun tersine dagilan kucuk toz bulutlari.</summary>
    public static void Puff(Vector3 worldPos, Vector2 moveDir, int count = 3, float size = 0.28f)
    {
        if (Board3D.Current != null) { Board3D.Current.Puff(worldPos, moveDir, count, size); return; }
        FxRunner r = FxRunner.Get();
        for (int i = 0; i < count; i++)
        {
            Vector2 back = -moveDir.normalized;
            Vector2 side = new Vector2(-back.y, back.x);
            Vector2 vel = back * Random.Range(0.4f, 0.9f) + side * Random.Range(-0.5f, 0.5f);
            r.StartCoroutine(PuffRoutine(worldPos + (Vector3)(side * Random.Range(-0.12f, 0.12f)), vel, size * Random.Range(0.8f, 1.25f)));
        }
    }

    private static IEnumerator PuffRoutine(Vector3 pos, Vector2 vel, float size)
    {
        GameObject go = new GameObject("Puff");
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = SoftSprite();
        sr.sortingOrder = -5; // haritanin ustunde, arabalarin altinda
        Color c = new Color(0.92f, 0.9f, 0.86f, 0.55f);
        const float life = 0.45f;
        float t = 0f;
        while (t < life && go != null)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / life);
            go.transform.position += (Vector3)(vel * Time.unscaledDeltaTime * (1f - u));
            float s = size * Mathf.Lerp(0.6f, 1.5f, u);
            go.transform.localScale = new Vector3(s, s, 1f);
            sr.color = new Color(c.r, c.g, c.b, c.a * (1f - u));
            yield return null;
        }
        if (go != null) Object.Destroy(go);
    }

    // ---------- kamera ----------

    public static void Shake(float strength, float duration)
    {
        if (Board3D.Current != null) { Board3D.Current.Shake(strength, duration); return; }
        Camera cam = Camera.main;
        if (cam == null) return;
        FxRunner.Get().Shake(cam.transform, strength, duration);
    }

    // ---------- ekran ----------

    /// <summary>Tum ekrani kisa sureligine renkle parlatir.</summary>
    public static void Flash(Color color, float duration)
    {
        FxRunner.Get().StartCoroutine(FlashRoutine(color, duration));
    }

    private static IEnumerator FlashRoutine(Color color, float duration)
    {
        GameObject go = new GameObject("Flash");
        UIKit.CreateCanvas(go, 990);
        go.GetComponent<GraphicRaycaster>().enabled = false;
        Image img = UIKit.NewImage("Img", go.transform, null, color);
        UIKit.Stretch(img.rectTransform);
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            img.color = new Color(color.r, color.g, color.b, color.a * (1f - Mathf.Clamp01(t / duration)));
            yield return null;
        }
        Object.Destroy(go);
    }

    /// <summary>Ekranin ustunden renkli konfeti yagar (paneller dahil her seyin ustunde).</summary>
    public static void Confetti(int count = 70)
    {
        FxRunner.Get().StartCoroutine(ConfettiRoutine(count));
    }

    private static IEnumerator ConfettiRoutine(int count)
    {
        GameObject go = new GameObject("Confetti");
        UIKit.CreateCanvas(go, 1050);
        go.GetComponent<GraphicRaycaster>().enabled = false;
        RectTransform root = (RectTransform)go.transform;
        yield return null;
        float w = root.rect.width, h = root.rect.height;

        Color[] palette =
        {
            new Color32(255, 200, 45, 255), new Color32(80, 200, 120, 255), new Color32(70, 170, 255, 255),
            new Color32(255, 95, 110, 255), new Color32(190, 110, 255, 255), new Color32(255, 255, 255, 255)
        };
        RectTransform[] bits = new RectTransform[count];
        Vector2[] vel = new Vector2[count];
        float[] spin = new float[count];
        float[] wobble = new float[count];
        for (int i = 0; i < count; i++)
        {
            Image img = UIKit.NewImage("C", root, null, palette[i % palette.Length]);
            RectTransform r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 0f);
            r.sizeDelta = new Vector2(Random.Range(5f, 9f), Random.Range(8f, 14f));
            // iki yandan yukari dogru firlat
            bool left = i % 2 == 0;
            r.anchoredPosition = new Vector2(left ? Random.Range(-10f, w * 0.25f) : Random.Range(w * 0.75f, w + 10f), Random.Range(-20f, h * 0.15f));
            vel[i] = new Vector2((left ? 1f : -1f) * Random.Range(60f, 220f), Random.Range(520f, 880f));
            spin[i] = Random.Range(-540f, 540f);
            wobble[i] = Random.Range(0f, 10f);
            r.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            bits[i] = r;
        }

        const float life = 2.6f;
        float t = 0f;
        while (t < life)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            float fade = t > life - 0.6f ? (life - t) / 0.6f : 1f;
            for (int i = 0; i < count; i++)
            {
                RectTransform r = bits[i];
                vel[i].y -= 900f * dt;
                vel[i].x *= 1f - 0.9f * dt;
                if (vel[i].y < -160f) vel[i].y = -160f; // havada suzulsun
                r.anchoredPosition += new Vector2(vel[i].x + Mathf.Sin(t * 6f + wobble[i]) * 25f, vel[i].y) * dt;
                r.localRotation = Quaternion.Euler(0f, 0f, r.localEulerAngles.z + spin[i] * dt);
                float sx = Mathf.Abs(Mathf.Sin(t * 5f + wobble[i])); // donerken daralir
                r.localScale = new Vector3(Mathf.Max(0.2f, sx), 1f, 1f);
                Image img = r.GetComponent<Image>();
                Color c = img.color; c.a = fade; img.color = c;
            }
            yield return null;
        }
        Object.Destroy(go);
    }

    /// <summary>Level basinda ekranin ortasinda buyuyup kaybolan "LEVEL 7" yazisi.</summary>
    public static void LevelIntro(int level)
    {
        FxRunner.Get().StartCoroutine(LevelIntroRoutine(level));
    }

    private static IEnumerator LevelIntroRoutine(int level)
    {
        GameObject go = new GameObject("LevelIntro");
        UIKit.CreateCanvas(go, 60);
        go.GetComponent<GraphicRaycaster>().enabled = false;
        CanvasGroup g = go.AddComponent<CanvasGroup>();
        g.blocksRaycasts = false;

        // sol ustteki level hapi ile ayni mavi stil
        LevelTier.Kind tier = LevelTier.For(level);
        bool rescue = LevelTier.IsRescue(level);
        string sprite = tier == LevelTier.Kind.SuperHard ? "ui_btn_red" : tier == LevelTier.Kind.Hard ? "ui_btn_yellow" : "ui_btn_blue";
        Image ribbon = UIKit.NewImage("Ribbon", go.transform, UIKit.GetSprite(sprite), Color.white);
        UIKit.Place(ribbon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(220f, 62f), new Vector2(0f, 60f));
        UIKit.SetSliced(ribbon, 62f);
        TMP_Text t = UIKit.NewText("Text", ribbon.rectTransform, "LEVEL " + level, 28f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Stretch(t.rectTransform);
        RectTransform r = ribbon.rectTransform;

        // altinda bu levelin hamle hakki
        string movesLine = LevelMoveLimits.HasLimit(level) ? LevelMoveLimits.ForLevel(level) + " MOVES" : "NO MOVE LIMIT";
        TMP_Text moves = UIKit.NewText("Moves", r, movesLine, 17f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Place(moves.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(220f, 26f), new Vector2(0f, -4f));

        // zor bolum / ambulans gorevi: ust etiket + ses
        if (tier != LevelTier.Kind.Normal || rescue)
        {
            Image tag = UIKit.NewImage("Tag", r, UIKit.GetSprite("ui_round"), rescue ? LevelTier.RescueColor : LevelTier.TierColor(tier));
            tag.type = Image.Type.Sliced;
            tag.pixelsPerUnitMultiplier = 2f;
            UIKit.Place(tag.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(210f, 28f), new Vector2(0f, 4f));
            string label = rescue ? "AMBULANCE RESCUE!" : LevelTier.Label(tier) + (tier == LevelTier.Kind.SuperHard ? "  x2 REWARD" : "  x1.5 REWARD");
            TMP_Text tt = UIKit.NewText("Text", tag.rectTransform, label, 14f, Color.white, TextAlignmentOptions.Center, true);
            UIKit.Stretch(tt.rectTransform);
            if (rescue) Sfx.Siren(); else Sfx.ToughIntro();
            if (tier == LevelTier.Kind.SuperHard) Shake(0.12f, 0.35f);
        }

        float time = 0f;
        float dur = tier != LevelTier.Kind.Normal || rescue ? 2.2f : 1.5f;
        while (time < dur)
        {
            time += Time.unscaledDeltaTime;
            float u = time / dur;
            float s = u < 0.2f ? UIPanelUtil.EaseOutBack(u / 0.2f) : 1f + (u - 0.2f) * 0.08f;
            r.localScale = new Vector3(s, s, 1f);
            g.alpha = u < 0.7f ? 1f : 1f - (u - 0.7f) / 0.3f;
            yield return null;
        }
        Object.Destroy(go);
    }

    /// <summary>Kisa sureligine oyunu yavaslatir (kazanma ani gibi). Sonra eski hiza doner.</summary>
    public static IEnumerator SlowMo(float scale, float realSeconds)
    {
        float prev = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = scale;
        float t = 0f;
        while (t < realSeconds)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }
        if (Time.timeScale == scale) Time.timeScale = prev;
    }

    // ---------- yardimci ----------

    private static Sprite SoftSprite()
    {
        if (_soft != null) return _soft;
        const int res = 48;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[res * res];
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float dx = (x + 0.5f) / res - 0.5f, dy = (y + 0.5f) / res - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                px[y * res + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        _soft = Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), res);
        return _soft;
    }
}
