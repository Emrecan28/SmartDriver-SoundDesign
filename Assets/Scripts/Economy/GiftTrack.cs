using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HEDIYE KUTUSU: ilk kez gecilen her 5 bolumde bir hediye (altin + bir guclendirici / ipucu). Kazanma ekraninda dolan
/// bir cubukla gosterilir; oyuncu hep yaklasan bir odul gorur ve guclendiricileri denemis olur.
/// </summary>
public static class GiftTrack
{
    private const string Key = "gift_n";

    public struct Result
    {
        public int Before, After, Every;
        public bool Opened;
        public int Coins;
        public BoosterStock.Kind Extra;
        public int ExtraCount;
    }

    /// <summary>Yeni bir bolum gecildi. Kutu dolduysa hediye hemen verilir.</summary>
    public static Result Advance()
    {
        MonetizationConfig c = Economy.C;
        int total = PlayerPrefs.GetInt(Key, 0), every = c.giftEvery;
        Result r = new Result { Before = total % every, Every = every };
        PlayerPrefs.SetInt(Key, total + 1);
        r.After = r.Before + 1;
        if (r.After < every) return r;
        r.Opened = true;
        r.Coins = c.giftCoins;
        switch (total / every % 3)
        {
            case 0: r.Extra = BoosterStock.Kind.Moves; r.ExtraCount = 1; break;
            case 1: r.Extra = BoosterStock.Kind.Hint; r.ExtraCount = 3; break;
            default: r.Extra = BoosterStock.Kind.Tow; r.ExtraCount = 1; break;
        }
        Wallet.Add(r.Coins, "gift");
        BoosterStock.Add(r.Extra, r.ExtraCount);
        MonAnalytics.Log("gift_opened", "n", total / every + 1, "extra", r.Extra.ToString());
        return r;
    }

    /// <summary>Kazanma panelindeki satir: kutu simgesi + dolan cubuk; dolunca icindekiler.</summary>
    public static void AddRow(KitPanel p, RectTransform v, Result r)
    {
        RectTransform row = p.AddRow(v, 44f, UIKit.DarkTint, 250f);
        Image box = UIKit.NewImage("Gift", row, MonetArt.Gift(), Color.white);
        UIKit.Place(box.rectTransform, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(46f, 46f), new Vector2(-24f, 2f));
        Image track = UIKit.NewImage("Track", row, UIKit.GetSprite("ui_round"), new Color(0f, 0f, 0f, 0.45f));
        track.type = Image.Type.Sliced;
        track.pixelsPerUnitMultiplier = 4f;
        UIKit.Place(track.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(186f, 16f), new Vector2(12f, -7f));
        Image fill = UIKit.NewImage("Fill", track.rectTransform, UIKit.GetSprite("ui_round"), new Color32(255, 200, 45, 255));
        fill.type = Image.Type.Sliced;
        fill.pixelsPerUnitMultiplier = 4f;
        UIKit.Place(fill.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 16f), Vector2.zero);
        TMP_Text t = UIKit.NewText("Text", row, r.Opened ? "GIFT BOX OPENED!" : "GIFT BOX  " + r.After + " / " + r.Every, 12f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Place(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(186f, 16f), new Vector2(12f, 10f));
        OfferPanel.Fit(t, 8f, 12f);
        TMP_Text got = null;
        if (r.Opened)
        {
            string extra = r.Extra == BoosterStock.Kind.Tow ? "TOW TRUCK" : r.Extra == BoosterStock.Kind.Hint ? "HINTS" : "EXTRA MOVES";
            got = p.AddLabel(v, "+" + r.Coins + " COINS   +" + r.ExtraCount + " " + extra, 14f, 18f, new Color32(255, 214, 70, 255));
        }
        p.StartCoroutine(Play(p, r, fill.rectTransform, box.rectTransform, got));
    }

    private static IEnumerator Play(KitPanel p, Result r, RectTransform fill, RectTransform box, TMP_Text got)
    {
        const float full = 186f;
        float a = Mathf.Max(0.09f, (float)r.Before / r.Every), b = (float)r.After / r.Every;
        fill.sizeDelta = new Vector2(full * a, 16f);
        if (got != null) got.rectTransform.localScale = Vector3.zero;
        for (float t = 0f; t < 1.5f; t += Time.unscaledDeltaTime) yield return null;
        for (float t = 0f; t < 0.5f && fill != null; t += Time.unscaledDeltaTime)
        {
            fill.sizeDelta = new Vector2(full * Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t / 0.5f)), 16f);
            yield return null;
        }
        if (fill == null) yield break;
        fill.sizeDelta = new Vector2(full * b, 16f);
        p.StartCoroutine(KitPanel.Punch(box, r.Opened ? 0.45f : 0.2f));
        if (!r.Opened) yield break;
        Sfx.Celebrate();
        Fx.Confetti(40);
        Haptics.Medium();
        got.rectTransform.localScale = Vector3.one;
        p.StartCoroutine(KitPanel.PopElement(got.rectTransform, 0f, 0.35f));
    }
}
