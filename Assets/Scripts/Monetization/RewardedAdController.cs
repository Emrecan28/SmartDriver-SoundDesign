using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Odullu reklam arayuzu. Kurallar:
/// * Buton her zaman ne verecegini acikca yazar ("x2 COINS", "+120 COINS", "CONTINUE") ve uzerinde "AD" etiketi vardir.
/// * Reklam hazir degilse veya limit dolduysa buton HIC gosterilmez (bos vaat yok).
/// * Basinca buton hemen kilitlenir; odul en fazla bir kez verilir; izlenmezse odul yok.
/// </summary>
public static class RewardedAdController
{
    /// <summary>Panele odullu buton ekler. Teklif uygun degilse null doner ve hicbir sey eklemez.</summary>
    public static Button AddRewardedButton(KitPanel panel, RectTransform v, string placement, string label, Action onReward,
        float width = 230f, float height = 48f, float fontSize = 18f)
    {
        if (panel == null || !AdManager.CanOffer(placement)) return null;

        Button b = null;
        b = panel.AddButton(v, "ui_btn_yellow", label, width, 0f, () =>
        {
            if (b == null || !b.interactable) return;
            b.interactable = false;
            AdManager.ShowRewarded(placement,
                () =>
                {
                    if (b != null) b.gameObject.SetActive(false);
                    onReward?.Invoke();
                },
                outcome =>
                {
                    if (b == null || !b.gameObject.activeSelf) return;
                    // izlenmedi: tekrar denenebilir (reklam hazirsa), degilse butonu kaldir
                    if (outcome != AdShowOutcome.Completed && AdManager.CanOffer(placement)) b.interactable = true;
                    else if (outcome != AdShowOutcome.Completed) b.gameObject.SetActive(false);
                });
        }, "ui_g_play", height, fontSize);
        AddAdTag(b.transform, height);
        AdManager.NotifyOffered(placement);
        return b;
    }

    /// <summary>
    /// Seviye sonu "x2 COINS" butonu. Odul zaten verilmis olmali (reward); izlenirse ayni miktar (ust sinirla) EKLENIR.
    /// coinText verilirse yazisi yeni toplamla guncellenir. Kucuk odullerde teklif edilmez.
    /// </summary>
    public static Button AddDoubleCoinsButton(KitPanel panel, RectTransform v, int reward, TMP_Text coinText, Action<int> onGranted = null)
    {
        MonetizationConfig cfg = AdManager.Config;
        if (cfg == null || reward < cfg.doubleCoinsMinReward) return null;
        int bonus = Mathf.Min(reward, cfg.doubleCoinsMaxBonus);
        return AddRewardedButton(panel, v, AdPlacements.DoubleCoins, "x2  +" + bonus + " COINS", () =>
        {
            Wallet.Add(bonus, "ad_double");
            if (coinText != null) coinText.text = "+" + (reward + bonus) + " COINS";
            Sfx.Celebrate();
            onGranted?.Invoke(bonus);
        });
    }

    /// <summary>
    /// Tek amacli teklif penceresi (or. garajda ucretsiz coin, surus modunda devam).
    /// Iki secenek esit agirlikta: izle / hayir tesekkurler. Uygun degilse hic acilmaz ve false doner.
    /// </summary>
    public static bool ShowOfferPanel(string placement, string title, string body, string acceptLabel, int sortingOrder,
        Action onReward, Action onDeclineOrFail)
    {
        if (!AdManager.CanOffer(placement)) return false;
        MonUi.EnsureEventSystem();

        KitPanel panel = KitPanel.Create("AdOffer_" + placement, sortingOrder, title, false, false);
        RectTransform v = panel.NewView("Main");
        panel.Y = KitPanel.TopPad + 4f;
        panel.AddLabel(v, body, 14f, 58f, Color.white);
        bool finished = false;

        Button watch = null;
        watch = panel.AddButton(v, "ui_btn_yellow", acceptLabel, 230f, 0f, () =>
        {
            if (finished || watch == null || !watch.interactable) return;
            watch.interactable = false;
            AdManager.ShowRewarded(placement,
                () =>
                {
                    if (finished) return;
                    finished = true;
                    panel.Close();
                    onReward?.Invoke();
                },
                outcome =>
                {
                    if (finished) return;
                    finished = true;
                    panel.Close();
                    if (outcome != AdShowOutcome.Completed) onDeclineOrFail?.Invoke();
                });
        }, "ui_g_play", 50f, 18f);
        AddAdTag(watch.transform, 50f);

        panel.AddButton(v, "ui_btn_blue", "NO, THANKS", 230f, 0f, () =>
        {
            if (finished) return;
            finished = true;
            AdManager.NotifyDeclined(placement);
            panel.Close();
            onDeclineOrFail?.Invoke();
        }, null, 44f, 16f);
        panel.SetHeight(panel.Y + 14f);
        AdManager.NotifyOffered(placement);
        return true;
    }

    /// <summary>Butonun sag ucuna kucuk "AD" etiketi: oyuncu reklam izleyecegini her zaman bilir.</summary>
    public static void AddAdTag(Transform button, float height)
    {
        if (button == null) return;
        Image tag = UIKit.NewImage("AdTag", button, UIKit.GetSprite("ui_round"), new Color(0f, 0f, 0f, 0.45f));
        tag.type = Image.Type.Sliced;
        tag.pixelsPerUnitMultiplier = 3f;
        float h = Mathf.Round(height * 0.46f);
        UIKit.Place(tag.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(h * 1.5f, h), new Vector2(-height * 0.22f, 1f));
        TMP_Text t = UIKit.NewText("T", tag.rectTransform, "AD", h * 0.6f, Color.white, TextAlignmentOptions.Center);
        UIKit.Stretch(t.rectTransform);
        // buton yazisi etikete binmesin
        Transform label = button.Find("Text");
        if (label is RectTransform lr) lr.offsetMax = new Vector2(-(h * 1.5f + height * 0.22f + 4f), lr.offsetMax.y);
        TMP_Text lt = label != null ? label.GetComponent<TMP_Text>() : null;
        if (lt != null) lt.margin = new Vector4(lt.margin.x, lt.margin.y, 2f, lt.margin.w);   // sag pay etiketle saglandi
    }
}
