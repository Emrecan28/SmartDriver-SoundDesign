using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UCAK ve GEMI gorevlerinin bulmacayla ortak kurallari: can, "nasil kazandin" kutlamasi, hediye kutusu, kaldigi yerden
/// devam teklifi ve sonuc ekrani. Can havuzu ucu icin birdir. Ilk iki gorev ve serbest mod can istemez.
/// </summary>
public static class SimRun
{
    private const int FreeMissions = 2;
    private const float RiskAfter = 10f;        // bu kadar oynadiktan sonra birakmak can goturur

    private static int _level, _continues;
    private static float _played;

    /// <summary>Gorevin can sistemindeki numarasi (bulmaca bolumleriyle karismaz). 0 = can istemez.</summary>
    public static int Level(int index, int free) => index >= free || index < FreeMissions ? 0 : Lives.MissionBase + index;

    /// <summary>Gorev basliyor. Devam hakki sayaci sifirlanir.</summary>
    public static void Begin(int index, int free)
    {
        _level = Level(index, free);
        _continues = 0;
        _played = 0f;
        if (_level > 0) Lives.BeginAttempt(_level); else Lives.WinAttempt();
    }

    public static void Tick(float dt)
    {
        if (_played >= RiskAfter) return;
        _played += dt;
        if (_played >= RiskAfter) Lives.Touch();
    }

    /// <summary>Gorevi yarida birakma / bastan baslatma: can gidecekse once sorulur.</summary>
    public static void Leave(Action go)
    {
        if (!Lives.AtRisk) { go(); return; }
        LeaveConfirm.Show(() => { Lives.FailAttempt(); go(); }, 1010);
    }

    /// <summary>Kaldigi yerden devam (reklam / altin / kurtarma paketi). false: teklif edilemiyor, dogrudan sonuc ekrani.</summary>
    public static bool Continue(bool crashed, string title, string gain, string keep, int fails, Action onContinue, Action onGiveUp)
    {
        if (_level <= 0) return false;
        Time.timeScale = 0f;
        bool ok = ContinuePanel.Show(crashed ? LoseReason.Crashed : LoseReason.Timeout, title, gain, _continues, fails,
            () => { _continues++; Time.timeScale = 1f; onContinue(); }, onGiveUp, keep);
        if (!ok) Time.timeScale = 1f;
        return ok;
    }

    // ------------------------------------------------------------------ kutlama
    public static WinFeat Feat(int tier, string title, string why) => new WinFeat { Tier = tier, Title = title, Why = why };

    /// <summary>En buyuk basari secilir; special = gorevin kendi basarisi (yoksa bos).</summary>
    public static WinFeat Judge(int index, int free, bool first, int fails, int stars, WinFeat special)
    {
        WinFeat f = Feat(1, stars == 2 ? "GREAT JOB!" : "WELL DONE!", "MISSION COMPLETE");
        if (stars >= 3) f = Feat(2, "PERFECT!", "ALL 3 STARS");
        if (special.Title != null && special.Tier >= f.Tier) f = special;
        if (fails >= 3) f = Feat(4, "YOU DID IT!", "YOU NEVER GAVE UP");
        if (first && index == free - 1) f = Feat(4, "CHAMPION!", "YOU FINISHED EVERY MISSION");
        WinFeat.Last = f;
        return f;
    }

    // ------------------------------------------------------------------ sonuc ekrani
    public sealed class Result
    {
        public string Mode, NextTitle, Reason, Tip;
        public int Index, Free, Stars, Gained, Coins, Fails;
        public bool Success, First, Help, LifeLost;
        public List<string> Lines;
        public GiftTrack.Result Gift;
        public Action<int> Launch;
        public Action Exit, Skip, Easy;
    }

    public static KitPanel Show(Result r)
    {
        KitPanel p = KitPanel.Create("SimResult", 1000, null, false, false, null, r.Success ? "ui_panel" : "ui_panel_purple");
        FlUiKit.FitScaler(p.GetComponent<CanvasScaler>());
        p.SetBanner(r.Success, 270f);
        RectTransform v = p.NewView("Main");
        if (r.Success) Won(p, v, r); else Lost(p, v, r);
        p.SetHeight(p.Y + 14f);
        return p;
    }

    private static void Won(KitPanel p, RectTransform v, Result r)
    {
        Fx.Confetti();
        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayWin();
        WinPanelController.Stars(p, v, r.Stars);
        p.Y = 146f;
        TMP_Text head = p.AddLabel(v, WinFeat.Last.Title, 28f, 32f, WinFeat.Last.Tier >= 3 ? (Color)new Color32(255, 214, 70, 255) : Color.white);
        OfferPanel.Fit(head, 14f, 28f);
        p.StartCoroutine(KitPanel.PopElement(head.rectTransform, 0.2f, 0.3f));

        if (r.Lines != null && r.Lines.Count > 0)
        {
            const float lh = 17f;
            RectTransform box = p.AddRow(v, r.Lines.Count * lh + 10f, UIKit.DarkTint);
            for (int i = 0; i < r.Lines.Count; i++) Line(box, r.Lines[i], -5f - i * lh, lh);
        }
        RectTransform coinRow = p.AddRow(v, 32f, UIKit.DarkTint, 150f);
        Image ci = UIKit.NewIcon("Coin", coinRow, "ui_icon_coin", 28f);
        UIKit.Place(ci.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 28f), new Vector2(10f, 0f));
        TMP_Text ct = UIKit.NewText("Text", coinRow, "+" + r.Coins + " COINS", 15f, new Color32(255, 214, 70, 255), TextAlignmentOptions.Center, true);
        UIKit.Stretch(ct.rectTransform);
        ct.rectTransform.offsetMin = new Vector2(26f, 0f);
        p.StartCoroutine(KitPanel.PopElement(coinRow, 1.1f, 0.3f));
        p.StartCoroutine(WinPanelController.CountCoins(ct, r.Coins, 1.15f));
        if (r.First) GiftTrack.AddRow(p, v, r.Gift);

        p.Y += 4f;
        RewardedAdController.AddDoubleCoinsButton(p, v, r.Coins, ct);
        if (r.NextTitle != null)
            Fit(p.AddButton(v, "ui_btn_green", "NEXT MISSION", 230f, 0f, () => After(false, () => r.Launch(r.Index + 1)), "ui_g_next", 48f, 18f));
        p.AddButton(v, "ui_btn_yellow", "REPLAY", 110f, -60f, () => After(false, () => r.Launch(r.Index)), null, 42f, 15f, false);
        p.AddButton(v, "ui_btn_red", "EXIT", 110f, 60f, () => After(false, r.Exit), null, 42f, 15f);
    }

    private static void Lost(KitPanel p, RectTransform v, Result r)
    {
        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayLose();
        p.Y = 62f;
        Fit(p.AddLabel(v, r.Reason, 21f, 28f, Color.white), 21f);
        TMP_Text tip = p.AddLabel(v, r.Tip, 13f, 54f, new Color(1f, 1f, 1f, 0.9f));
        OfferPanel.Fit(tip, 9f, 13f);
        int level = Level(r.Index, r.Free);
        if (level > 0 && (r.LifeLost || Lives.Costs(level))) LivesPanel.Hearts(p, v, Lives.Count, 28f, r.LifeLost ? Lives.Count : -1);
        if (r.Help) p.AddLabel(v, "Next try: a little more leeway.", 11f, 18f, new Color(0.55f, 1f, 0.6f, 1f));
        p.Y += 6f;
        if (r.Easy != null)
            Fit(p.AddButton(v, "ui_btn_purple", "RETRY WITH EASY ASSIST", 230f, 0f, () => After(true, r.Easy), null, 42f, 14f));
        p.AddButton(v, "ui_btn_green", "TRY AGAIN", 230f, 0f, () => After(true, () => r.Launch(r.Index)), "ui_g_restart", 50f, 18f);
        // ayni gorevde 3 kayip: istege bagli, odullu "gorevi atla" (tek yildizla gecilmis sayilir)
        if (r.Skip != null && r.Fails >= 3)
            RewardedAdController.AddRewardedButton(p, v, AdPlacements.SkipLevel, "SKIP MISSION", () =>
            {
                if (!Lives.CanPlay(Level(r.Index + 1, r.Free))) Lives.Add(1);     // reklam izledi: ikinci bir reklam istenmez
                r.Skip();
            }, 230f, 44f, 16f);
        p.AddButton(v, "ui_btn_red", "EXIT", 230f, 0f, () => After(true, r.Exit), null, 40f, 14f);
    }

    private static void After(bool fail, Action go) => AdManager.BreakPoint(AdPlacements.LevelEnd, fail, go);

    private static void Fit(Button b)
    {
        TMP_Text t = b != null ? b.GetComponentInChildren<TMP_Text>() : null;
        if (t != null) Fit(t, t.fontSize);
    }

    private static void Fit(TMP_Text t, float max)
    {
        t.textWrappingMode = TextWrappingModes.NoWrap;
        OfferPanel.Fit(t, 9f, max);
    }

    /// <summary>"Ad  deger" satiri: ad solda, deger sagda. Cift bosluk yoksa ortada.</summary>
    private static void Line(RectTransform box, string text, float y, float h)
    {
        text = Loc.T(text);
        int cut = text.IndexOf("  ", StringComparison.Ordinal);
        string a = cut > 0 ? text.Substring(0, cut).Trim() : text, b = cut > 0 ? text.Substring(cut).Trim() : null;
        TMP_Text l = Cell(box, a, y, h, b == null ? TextAlignmentOptions.Center : TextAlignmentOptions.Left, new Color(1f, 1f, 1f, 0.8f), 0f, 1f);
        if (b == null) return;
        TMP_Text v = Cell(box, b, y, h, TextAlignmentOptions.Right, Color.white, 0f, 1f);
        // satir iki yaziya uzunluklari oraninda bolunur: uzun deger adin ustune binmez
        float wa = l.GetPreferredValues(l.text).x, wb = v.GetPreferredValues(v.text).x;
        float cutX = Mathf.Clamp(wa / Mathf.Max(1f, wa + wb), 0.2f, 0.8f);
        l.rectTransform.anchorMax = new Vector2(cutX, 1f);
        l.rectTransform.offsetMax = new Vector2(-4f, y);
        v.rectTransform.anchorMin = new Vector2(cutX, 1f);
        v.rectTransform.offsetMin = new Vector2(4f, y - h);
    }

    private static TMP_Text Cell(RectTransform box, string s, float y, float h, TextAlignmentOptions al, Color c, float x0, float x1)
    {
        TMP_Text t = UIKit.NewText("Line", box, s, 12.5f, c, al, true);
        RectTransform r = t.rectTransform;
        r.anchorMin = new Vector2(x0, 1f);
        r.anchorMax = new Vector2(x1, 1f);
        r.pivot = new Vector2(0.5f, 1f);
        r.offsetMin = new Vector2(x0 > 0f ? 0f : 12f, y - h);
        r.offsetMax = new Vector2(x1 < 1f ? 0f : -12f, y);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        OfferPanel.Fit(t, 7f, 12.5f);
        return t;
    }
}
