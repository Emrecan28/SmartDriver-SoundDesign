using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Teklif pencerelerinin (can, devam, magaza, No Ads, ipucu) ortak govdesi. Icerik, durumu degisince (reklam hazir oldu,
/// altin geldi, can doldu) kendiliginden yenilenir; geri tusu en ustteki pencereyi kapatir.
/// </summary>
public sealed class OfferPanel : MonoBehaviour
{
    private static readonly List<OfferPanel> Open = new List<OfferPanel>();

    public KitPanel Kit { get; private set; }
    private Func<string> _state;
    private Action<OfferPanel, RectTransform> _build;
    private Action _back;
    private RectTransform _view;
    private string _last;
    private float _next;
    private string _note;
    private bool _busy;

    /// <summary>Her karede calisir (or. geri sayim yazisi).</summary>
    public Action Tick;

    public static bool AnyOpen => Open.Count > 0;

    /// <param name="back">Kapat dugmesi / geri tusu. null: kapatilamaz (oyuncu bir secenek secmeli).</param>
    public static OfferPanel Create(string name, int order, string title, Func<string> state, Action<OfferPanel, RectTransform> build, Action back)
    {
        MonUi.EnsureEventSystem();
        KitPanel k = KitPanel.Create(name, order, title, back != null, false, back == null ? null : new UnityAction(back));
        OfferPanel p = k.gameObject.AddComponent<OfferPanel>();
        p.Kit = k;
        p._state = state;
        p._build = build;
        p._back = back;
        Open.Add(p);
        p.Rebuild();
        return p;
    }

    private void OnDestroy() => Open.Remove(this);

    public void Close()
    {
        Open.Remove(this);
        if (Kit != null) Kit.Close();
    }

    /// <summary>Android geri tusu. Donus: acik teklif penceresi vardi (tus kullanildi).</summary>
    public static bool HandleBack()
    {
        for (int i = Open.Count - 1; i >= 0; i--)
        {
            if (Open[i] == null) { Open.RemoveAt(i); continue; }
            if (!Open[i]._busy) Open[i]._back?.Invoke();
            return true;
        }
        return false;
    }

    public void Rebuild()
    {
        if (Kit == null) return;
        if (_view != null) Destroy(_view.gameObject);
        _view = Kit.NewView("Main");
        Kit.Y = KitPanel.TopPad + 2f;
        Tick = null;
        _last = _state();
        _build(this, _view);
        if (!string.IsNullOrEmpty(_note)) Kit.AddLabel(_view, _note, 13f, 18f, new Color(1f, 0.85f, 0.4f, 1f));
        Kit.SetHeight(Kit.Y + 12f);
    }

    /// <summary>Pencerenin altinda kisa bilgi (or. magaza cevabi).</summary>
    public void Say(string note)
    {
        _note = note;
        Rebuild();
    }

    private void Update()
    {
        if (AdManager.IsShowing || _busy || !Open.Contains(this)) return;
        Tick?.Invoke();
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.7f;
        if (_state() != _last) Rebuild();
    }

    // ------------------------------------------------------------------ parcalar
    /// <summary>Gercek para dugmesinin ortak akisi: kilitle, satin al, kutla ya da cevabi yaz.</summary>
    public void Buy(StoreItem item, Action onOk)
    {
        if (_busy) return;
        _busy = true;
        StoreCatalog.Buy(item, (ok, msg) =>
        {
            _busy = false;
            if (this == null) { if (ok) onOk?.Invoke(); return; }
            if (ok)
            {
                Sfx.Celebrate();
                Fx.Confetti(50);
                GameSettings.Vibrate();
                _note = null;
                onOk?.Invoke();
                if (this != null && Open.Contains(this)) Rebuild();
            }
            else
            {
                Sfx.Blocked();
                Say(string.IsNullOrEmpty(msg) ? "PURCHASE FAILED" : msg);
            }
        });
    }

    /// <summary>Simge + baslik + aciklama + sagda fiyat dugmesi olan satir.</summary>
    public Button Row(RectTransform v, Sprite icon, string title, string desc, string button, string label, string buttonIcon, UnityAction click,
        float height = 58f, Color? tint = null, string iconText = null)
    {
        RectTransform row = Kit.AddRow(v, height, tint ?? UIKit.RowTint);
        Image ic = UIKit.NewImage("Icon", row, icon, Color.white);
        ic.preserveAspect = true;
        UIKit.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(42f, 42f), new Vector2(30f, 0f));
        if (!string.IsNullOrEmpty(iconText))
        {
            TMP_Text it = UIKit.NewText("T", ic.rectTransform, iconText, 17f, BoosterArt.Navy, TextAlignmentOptions.Center);
            UIKit.Stretch(it.rectTransform);
        }
        bool two = !string.IsNullOrEmpty(desc);
        TMP_Text n = UIKit.NewText("Name", row, title, 15f, Color.white, two ? TextAlignmentOptions.BottomLeft : TextAlignmentOptions.MidlineLeft, true);
        UIKit.Place(n.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, two ? 0f : 0.5f), new Vector2(124f, 22f), new Vector2(58f, two ? 1f : 0f));
        Fit(n, 9f, 15f);
        n.textWrappingMode = TextWrappingModes.NoWrap;
        if (two)
        {
            TMP_Text d = UIKit.NewText("Desc", row, desc, 11f, new Color(1f, 1f, 1f, 0.92f), TextAlignmentOptions.TopLeft);
            UIKit.Place(d.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(124f, height * 0.5f - 4f), new Vector2(58f, -1f));
            Fit(d, 7.5f, 11f);
        }
        Button b = UIKit.PillButton(row, button, label, new Vector2(86f, 38f), 15f, click, buttonIcon);
        UIKit.Place((RectTransform)b.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(86f, 38f), new Vector2(-8f, 0f));
        TMP_Text bt = b.GetComponentInChildren<TMP_Text>();
        if (bt != null) { bt.textWrappingMode = TextWrappingModes.NoWrap; Fit(bt, 8f, 15f); }
        return b;
    }

    public static void Fit(TMP_Text t, float min, float max)
    {
        t.enableAutoSizing = true;
        t.fontSizeMin = min;
        t.fontSizeMax = max;
    }

    /// <summary>Kapsulde altin bakiyesi.</summary>
    public void Balance(RectTransform v)
    {
        CoinCounter.Create(v, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -Kit.Y), 24f);
        Kit.Y += 34f;
    }

    /// <summary>Yan yana icerik kutulari (paketin icinde ne var).</summary>
    public void Chips(RectTransform v, List<(Sprite icon, string text)> items, int perRow = 3)
    {
        float w = (KitPanel.RowWidth - (perRow - 1) * 6f) / perRow;
        for (int i = 0; i < items.Count; i++)
        {
            int c = i % perRow, inRow = Mathf.Min(perRow, items.Count - (i - c));
            float x = (c - (inRow - 1) * 0.5f) * (w + 6f);
            bool last = c == perRow - 1 || i == items.Count - 1;
            RectTransform r = Kit.AddRow(v, 62f, new Color(0f, 0f, 0f, 0.26f), w, x, last);
            Image ic = UIKit.NewImage("Icon", r, items[i].icon, Color.white);
            ic.preserveAspect = true;
            UIKit.Place(ic.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(34f, 34f), new Vector2(0f, -4f));
            TMP_Text t = UIKit.NewText("Text", r, items[i].text, 11f, Color.white, TextAlignmentOptions.Center, true);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(w - 10f, 22f), new Vector2(0f, 2f));
            Fit(t, 7f, 11f);
        }
    }

    public static List<(Sprite, string)> Contents(StoreItem i)
    {
        List<(Sprite, string)> l = new List<(Sprite, string)>();
        if (i.NoAds) l.Add((MonetArt.NoAds(), "NO FORCED ADS"));
        if (i.Coins > 0) l.Add((UIKit.GetSprite("ui_icon_coin"), i.Coins.ToString("N0") + " COINS"));
        if (i.LifeHours > 0f) l.Add((UIKit.GetSprite("ui_icon_heart"), "UNLIMITED LIVES " + i.LifeHours.ToString("0") + " H"));
        if (i.Tow > 0) l.Add((BoosterArt.Hook(), i.Tow + " TOW TRUCKS"));
        if (i.Moves > 0) l.Add((UIKit.GetSprite("ui_icon_star"), i.Moves + " EXTRA MOVES"));
        if (i.Hints > 0) l.Add((WatchArt.Bulb(), i.Hints + " HINTS"));
        return l;
    }

    /// <summary>12:34 ya da 1:02:03.</summary>
    public static string Clock(int sec) => sec >= 3600
        ? (sec / 3600) + ":" + (sec / 60 % 60).ToString("00") + ":" + (sec % 60).ToString("00")
        : (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00");
}
