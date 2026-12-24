using UnityEngine;

/// <summary>Can / kalkan / No Ads simgeleri (kodla cizilir, oyunun boyutu buyumez).</summary>
public static class MonetArt
{
    private static Sprite _noAds, _shieldOn, _shieldOff, _inf, _plus, _gift;

    /// <summary>Kirmizi hediye kutusu, sari kurdele.</summary>
    public static Sprite Gift()
    {
        if (_gift != null) return _gift;
        _gift = BoosterArt.Draw(96, p =>
        {
            float body = BoosterArt.Box(p - new Vector2(48f, 32f), new Vector2(31f, 24f), 5f);
            float lid = BoosterArt.Box(p - new Vector2(48f, 60f), new Vector2(36f, 9f), 4f);
            float x = Mathf.Abs(p.x - 48f);
            Vector2 bow = new Vector2((x - 13f) * 0.8f, p.y - 77f);
            float loop = Mathf.Abs(bow.magnitude - 8f) - 3.6f;
            float all = Mathf.Min(Mathf.Min(body, lid), loop);
            Color gold = new Color32(255, 206, 58, 255);
            Color c = BoosterArt.Over(BoosterArt.Clear, BoosterArt.Navy, BoosterArt.Cover(all - 4f));
            c = BoosterArt.Over(c, Color.Lerp(new Color32(190, 34, 52, 255), new Color32(232, 62, 74, 255), p.y / 56f), BoosterArt.Cover(body));
            c = BoosterArt.Over(c, new Color32(150, 22, 40, 255), BoosterArt.Cover(Mathf.Max(body, Mathf.Abs(p.y - 49f) - 2.5f)));
            c = BoosterArt.Over(c, new Color32(246, 84, 92, 255), BoosterArt.Cover(lid));
            c = BoosterArt.Over(c, gold, BoosterArt.Cover(Mathf.Max(Mathf.Min(body, lid), x - 6.5f)));
            return BoosterArt.Over(c, gold, BoosterArt.Cover(loop));
        });
        return _gift;
    }

    /// <summary>Beyaz video karti + kirmizi yasak isareti.</summary>
    public static Sprite NoAds()
    {
        if (_noAds != null) return _noAds;
        Color navy = BoosterArt.Navy, red = new Color32(232, 52, 50, 255);
        _noAds = BoosterArt.Draw(96, p =>
        {
            float card = BoosterArt.Box(p - new Vector2(48f, 48f), new Vector2(34f, 25f), 8f);
            Color c = BoosterArt.Over(BoosterArt.Clear, navy, BoosterArt.Cover(card - 4f));
            c = BoosterArt.Over(c, Color.Lerp(new Color32(196, 222, 255, 255), Color.white, Mathf.InverseLerp(24f, 70f, p.y)), BoosterArt.Cover(card));
            // oynat ucgeni
            Vector2 q = p - new Vector2(46f, 48f);
            float tri = Mathf.Max(-q.x - 8f, q.x * 0.55f + Mathf.Abs(q.y) * 0.835f - 9f);
            c = BoosterArt.Over(c, new Color32(58, 122, 226, 255), BoosterArt.Cover(tri));
            // yasak halkasi
            Vector2 r = p - new Vector2(48f, 48f);
            float ring = Mathf.Abs(r.magnitude - 37f) - 5.5f;
            float slash = Mathf.Max(Mathf.Abs(r.x + r.y) * 0.7071f - 5f, r.magnitude - 37f);
            float ban = Mathf.Min(ring, slash);
            c = BoosterArt.Over(c, navy, BoosterArt.Cover(ban - 3f));
            c = BoosterArt.Over(c, red, BoosterArt.Cover(ban));
            float shine = Mathf.Max(Mathf.Abs(r.magnitude - 39f) - 1.2f, 20f - r.y);
            return BoosterArt.Over(c, new Color(1f, 1f, 1f, 0.45f), BoosterArt.Cover(shine));
        });
        return _noAds;
    }

    /// <summary>Bolum ici carpma hakki: dolu mavi kalkan / bos gri kalkan (canlarla karismasin diye kalp degil).</summary>
    public static Sprite Shield(bool on)
    {
        if (on && _shieldOn != null) return _shieldOn;
        if (!on && _shieldOff != null) return _shieldOff;
        Sprite s = BoosterArt.Draw(64, p =>
        {
            float d = Body(p);
            Color c = BoosterArt.Over(BoosterArt.Clear, BoosterArt.Navy, BoosterArt.Cover(d - 1f));
            Color lo = on ? new Color32(30, 104, 216, 255) : new Color32(62, 68, 84, 255), hi = on ? new Color32(92, 188, 255, 255) : new Color32(96, 104, 122, 255);
            c = BoosterArt.Over(c, p.x < 32f ? hi : Color.Lerp(lo, hi, 0.35f), BoosterArt.Cover(d + 3.5f));
            if (on) return BoosterArt.Over(c, new Color(1f, 1f, 1f, 0.55f), BoosterArt.Cover(Mathf.Max(Mathf.Abs(d + 8f) - 1.2f, p.x - 30f)));
            // bosalmis: ortada catlak
            float zig = Mathf.Abs(p.x - 32f - 5f * Mathf.Sign(Mathf.Sin(p.y * 0.42f)) * Mathf.PingPong(p.y, 7f) / 7f) - 1.6f;
            return BoosterArt.Over(c, new Color32(24, 28, 40, 255), BoosterArt.Cover(Mathf.Max(zig, d + 5f)));
        });
        if (on) _shieldOn = s; else _shieldOff = s;
        return s;
    }

    private static float Body(Vector2 p)
    {
        // ust kenar duz (ortasi hafif sivri), alta dogru daralip uca iner
        float x = Mathf.Abs(p.x - 32f);
        float half = p.y > 34f ? 25f : 25f * Mathf.Sqrt(Mathf.Clamp01((p.y - 4f) / 30f));
        float top = p.y - (58f - x * 0.18f);
        return Mathf.Max((x - half) * 0.85f, top);
    }

    /// <summary>Sonsuzluk isareti.</summary>
    public static Sprite Infinity()
    {
        if (_inf != null) return _inf;
        _inf = BoosterArt.Draw(64, p =>
        {
            Vector2 q = p - new Vector2(32f, 32f);
            float d = Mathf.Min(Mathf.Abs((q - new Vector2(-13f, 0f)).magnitude - 11.5f), Mathf.Abs((q - new Vector2(13f, 0f)).magnitude - 11.5f)) - 3.6f;
            Color c = BoosterArt.Over(BoosterArt.Clear, BoosterArt.Navy, BoosterArt.Cover(d - 3.5f));
            return BoosterArt.Over(c, Color.white, BoosterArt.Cover(d));
        });
        return _inf;
    }

    /// <summary>Yesil daire icinde arti (bakiye / can kapsulunun ucunda "daha al").</summary>
    public static Sprite Plus()
    {
        if (_plus != null) return _plus;
        _plus = BoosterArt.Draw(64, p =>
        {
            Vector2 q = p - new Vector2(32f, 32f);
            float disc = q.magnitude - 27f;
            float cross = Mathf.Min(BoosterArt.Box(q, new Vector2(15f, 4.6f), 2f), BoosterArt.Box(q, new Vector2(4.6f, 15f), 2f));
            Color c = BoosterArt.Over(BoosterArt.Clear, BoosterArt.Navy, BoosterArt.Cover(disc - 3.5f));
            c = BoosterArt.Over(c, Color.Lerp(new Color32(52, 160, 62, 255), new Color32(122, 214, 74, 255), p.y / 64f), BoosterArt.Cover(disc));
            return BoosterArt.Over(c, Color.white, BoosterArt.Cover(cross));
        });
        return _plus;
    }
}
