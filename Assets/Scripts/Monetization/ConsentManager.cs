using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Reklam SDK'sina init'ten ONCE uygulanan gizlilik durumu.</summary>
[Serializable]
public sealed class ConsentState
{
    public bool answered;           // oyuncu riza penceresinde bir secim yapti mi
    public bool personalizedAds;    // kisisellestirilmis reklam izni (GDPR rizasi / CCPA "satma" itirazi yok)
    public bool childDirected;      // COPPA: bu kullanici cocuk olarak isaretli (uygulama ayari VEYA yas kapisi)
    public long answeredUnix;
    public bool ageAsked;           // yas kapisi soruldu mu
    public int ageBucket;           // 0 bilinmiyor, 1 = 13 alti, 2 = 13-15, 3 = 16+ (dogum yili SAKLANMAZ)
    public bool analytics;          // analitik verisi cihaz disina (analitik servisine) gonderilebilir mi
}

/// <summary>
/// Ilk acilista tek bir gizlilik / izin ekrani (KVKK + GDPR aydinlatma metni, iki esit secenek); iOS'ta kabul
/// edilirse ardindan Apple ATT penceresi. Yas sorulmaz (askAgeOnFirstLaunch=false). Ileride magazada hedef kitleye
/// 13 alti eklenirse yas kapisi uzaktan ayarla acilabilir: 13 alti COPPA cocuk, 13-15 kisisellestirme yok.
/// Hayir diyen oyuncu her seyi oynayabilir.
/// NOT: AB/EEA'da Google talebi icin IAB TCF uyumlu sertifikali bir CMP gerekebilir - dokumandaki kontrol listesine bak.
/// </summary>
public static class ConsentManager
{
    public const int AgeUnknown = 0, AgeChild = 1, AgeTeen = 2, AgeAdult = 3;

    private const string Key = "mon_consent_v1";
    private static ConsentState _state;

    public static ConsentState State
    {
        get
        {
            if (_state != null) return _state;
            string json = PlayerPrefs.GetString(Key, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { _state = JsonUtility.FromJson<ConsentState>(json); }
                catch (Exception) { _state = null; }
            }
            if (_state == null) _state = new ConsentState();
            return _state;
        }
    }

    /// <summary>Bu oyuncu cocuk olarak mi ele alinmali (uygulama ayari veya yas kapisi)?</summary>
    public static bool IsChild
    {
        get
        {
            ConsentState s = State;
            return s.childDirected || s.ageBucket == AgeChild || (AdManager.Config != null && AdManager.Config.childDirected);
        }
    }

    /// <summary>16 yas alti (kisisellestirilmis reklam yok).</summary>
    public static bool IsMinor => IsChild || State.ageBucket == AgeTeen;

    public static void Set(bool personalized, bool childDirected, bool analytics = false)
    {
        ConsentState s = State;
        s.answered = true;
        s.analytics = analytics && !childDirected && s.ageBucket != AgeChild;
        s.childDirected = childDirected || s.ageBucket == AgeChild;
        s.personalizedAds = personalized && !s.childDirected && s.ageBucket != AgeTeen;
        s.answeredUnix = PlayerSessionAnalytics.NowUnix;
        Save();
        MonAnalytics.Log("consent_updated", "personalized", s.personalizedAds, "child_directed", s.childDirected, "age_bucket", s.ageBucket);
        AdManager.OnConsentChanged();
    }

    /// <summary>Dogum yilindan yas grubunu belirler; yil saklanmaz. Sinirda kalanlar kucuk grupta sayilir.</summary>
    public static void SetAge(int birthYear)
    {
        ConsentState s = State;
        int age = DateTime.UtcNow.Year - birthYear;      // dogum gunu bilinmedigi icin gercek yas age veya age-1
        s.ageAsked = true;
        s.ageBucket = age <= 13 ? AgeChild : age <= 16 ? AgeTeen : AgeAdult;
        Save();
        MonAnalytics.Log("age_gate_answered", "age_bucket", s.ageBucket);
    }

    private static void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(State));
        PlayerPrefs.Save();
    }

    /// <summary>SDK'ya verilecek etkin durum: kisisellestirme = yetiskin VE oyuncu izni VE (iOS'ta) ATT izni.</summary>
    public static ConsentState Effective()
    {
        ConsentState s = State;
        bool child = IsChild;
        return new ConsentState
        {
            answered = s.answered,
            personalizedAds = s.personalizedAds && !IsMinor &&
                              (!AttPermission.Applies || AttPermission.Status == AttPermission.Authorized),
            childDirected = child,
            answeredUnix = s.answeredUnix,
            ageAsked = s.ageAsked,
            ageBucket = s.ageBucket,
            analytics = s.analytics
        };
    }

    // ------------------------------------------------------------------ yas kapisi
    /// <summary>
    /// Yonlendirmesiz yas kapisi: dort haneli dogum yili tus takimiyla girilir. Varsayilan yil yok,
    /// "yetiskin ol" ipucu yok. done gecerli bir yil girilince cagrilir.
    /// </summary>
    public static void ShowAgeGate(Action done)
    {
        MonUi.EnsureEventSystem();
        Color gold = new Color32(255, 214, 70, 255);
        KitPanel panel = KitPanel.Create("AgeGate", 1200, "WELCOME!", false, false);
        RectTransform v = panel.NewView("Main");
        panel.Y = KitPanel.TopPad + 4f;
        panel.AddLabel(v, "What year were you born?", 15f, 26f, Color.white);
        TMP_Text disp = panel.AddLabel(v, "_ _ _ _", 30f, 44f, gold);

        string entry = "";
        bool finished = false;
        Action refresh = () =>
        {
            string t = "";
            for (int i = 0; i < 4; i++)
            {
                t += i < entry.Length ? entry[i].ToString() : "_";
                if (i < 3) t += " ";
            }
            disp.text = t;
            disp.color = gold;
        };
        Action<string> press = d =>
        {
            if (finished || entry.Length >= 4) return;
            entry += d;
            refresh();
        };

        string[] rows = { "123", "456", "789" };
        foreach (string r in rows)
        {
            for (int i = 0; i < 3; i++)
            {
                string d = r[i].ToString();
                panel.AddButton(v, "ui_btn_blue", d, 70f, (i - 1) * 80f, () => press(d), null, 44f, 20f, i == 2);
            }
        }
        panel.AddButton(v, "ui_btn_red", "<", 70f, -80f, () =>
        {
            if (finished || entry.Length == 0) return;
            entry = entry.Substring(0, entry.Length - 1);
            refresh();
        }, null, 44f, 20f, false);
        panel.AddButton(v, "ui_btn_blue", "0", 70f, 0f, () => press("0"), null, 44f, 20f, false);
        panel.AddButton(v, "ui_btn_green", "OK", 70f, 80f, () =>
        {
            if (finished) return;
            int now = DateTime.UtcNow.Year;
            if (entry.Length == 4 && int.TryParse(entry, out int y) && y >= now - 100 && y <= now)
            {
                finished = true;
                SetAge(y);
                panel.Close();
                done?.Invoke();
                return;
            }
            entry = "";
            disp.text = "TRY AGAIN";
            disp.color = new Color(1f, 0.5f, 0.45f, 1f);
        }, null, 44f, 20f, true);
        panel.SetHeight(panel.Y + 14f);
    }

    // ------------------------------------------------------------------ gizlilik / izin ekrani
    /// <summary>
    /// Ilk acilista tek ekran: KVKK / GDPR aydinlatma metni (kaydirilabilir) + iki ESIT secenek.
    /// KABUL = kisisellestirilmis reklam + analitik; SADECE ZORUNLU = kisisellestirilmemis reklam, analitik cihaz disina cikmaz.
    /// Iki durumda da oyunun tamami oynanir. Cihaz dili Turkce ise metin Turkce, degilse Ingilizce.
    /// </summary>
    public static void ShowDialog(Action done)
    {
        MonUi.EnsureEventSystem();
        MonetizationConfig cfg = AdManager.Config;
        bool appChild = cfg != null && cfg.childDirected;
        bool tr = Loc.Turkish;      // Ayarlar'da secilen dil (varsayilan: telefonun dili)

        KitPanel panel = KitPanel.Create("ConsentPanel", 1200, tr ? TrSafe("GİZLİLİK VE İZİNLER") : "PRIVACY & CONSENT", false, false);
        RectTransform v = panel.NewView("Main");
        panel.Y = KitPanel.TopPad + 2f;

        // kaydirilabilir metin kutusu
        RectTransform box = panel.AddRow(v, 250f, UIKit.DarkTint, 292f);
        RectTransform viewport = UIKit.NewRect("Viewport", box);
        UIKit.Stretch(viewport);
        viewport.offsetMin = new Vector2(12f, 8f);
        viewport.offsetMax = new Vector2(-12f, -8f);
        Image hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();

        TMP_Text body = UIKit.NewText("Body", viewport, PrivacyText(tr, cfg), 11.5f, Color.white, TextAlignmentOptions.TopLeft);
        RectTransform br = body.rectTransform;
        br.anchorMin = new Vector2(0f, 1f);
        br.anchorMax = new Vector2(1f, 1f);
        br.pivot = new Vector2(0.5f, 1f);
        br.anchoredPosition = Vector2.zero;
        br.sizeDelta = Vector2.zero;
        body.richText = true;
        ContentSizeFitter fit = body.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect sr = box.gameObject.AddComponent<ScrollRect>();
        sr.viewport = viewport;
        sr.content = br;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 24f;

        TMP_Text hint = panel.AddLabel(v, tr ? TrSafe("Okumak için kaydır") : "Scroll to read", 10.5f, 14f, new Color(1f, 1f, 1f, 0.6f));
        hint.fontStyle = FontStyles.Italic;

        bool finished = false;
        panel.AddButton(v, "ui_btn_green", tr ? TrSafe("KABUL EDİYORUM") : "ACCEPT ALL", 236f, 0f, () =>
        {
            if (finished) return;
            finished = true;
            Set(true, appChild, true);
            panel.Close();
            done?.Invoke();
        }, null, 46f, 17f);
        panel.AddButton(v, "ui_btn_blue", tr ? "SADECE ZORUNLU" : "ONLY NECESSARY", 236f, 0f, () =>
        {
            if (finished) return;
            finished = true;
            Set(false, appChild, false);
            panel.Close();
            done?.Invoke();
        }, null, 46f, 17f);

        if (cfg != null && !string.IsNullOrEmpty(cfg.privacyPolicyUrl))
        {
            string url = cfg.privacyPolicyUrl;
            Button link = panel.AddButton(v, "ui_round", tr ? TrSafe("Gizlilik Politikası") : "Privacy Policy", 160f, 0f,
                () => Application.OpenURL(url), null, 26f, 12f);
            Image li = link.GetComponent<Image>();
            if (li != null) li.color = new Color(1f, 1f, 1f, 0.12f);
        }
        panel.SetHeight(panel.Y + 10f);
    }

    /// <summary>Aydinlatma metni. Not: yayindan once bir hukukcuya kontrol ettir; gizlilik politikasi adresini ayarlara yaz.</summary>
    private static string PrivacyText(bool tr, MonetizationConfig cfg)
    {
        string mail = cfg != null ? cfg.privacyContactEmail : "";
        if (tr)
        {
            string t =
                "Oyunu ücretsiz tutmak için reklam gösteriyoruz. 6698 sayılı KVKK ve AB GDPR kapsamında seni bilgilendirmek ve onayını almak istiyoruz.\n\n" +
                "<b>Hangi veriler işlenir?</b>\n" +
                "- Oyun içi istatistikler: bitirilen seviyeler, oturum süreleri, izlenen reklam sayısı. Adın, e-postan, rehberin veya hassas verilerin TOPLANMAZ.\n" +
                "- Cihazında oluşturulan rastgele bir oyun kimliği.\n" +
                "- Reklam ortaklarımız (Unity LevelPlay ve aracılık ettiği reklam ağları, ör. Google AdMob, Unity Ads) reklam göstermek için cihaz bilgisi, IP adresi ve izin verirsen reklam kimliğini işler.\n\n" +
                "<b>Ne amaçla?</b>\n" +
                "- Reklamları makul sıklıkta ve uygun anda göstermek, ödüllü reklam ödüllerini vermek, oyunu geliştirmek.\n" +
                "- İzin verirsen: ilgi alanına göre kişiselleştirilmiş reklam ve oyun analitiği.\n\n" +
                "<b>Yurt dışına aktarım</b>\n" +
                "Reklam ortaklarının sunucuları yurt dışında olabilir. Kişiselleştirilmiş reklam ve analitik için bu aktarım açık rızana dayanır.\n\n" +
                "<b>Seçimin</b>\n" +
                "- KABUL EDİYORUM: kişiselleştirilmiş reklam + analitik.\n" +
                "- SADECE ZORUNLU: kişiselleştirilmemiş reklam; analitik verin cihaz dışına gönderilmez.\n" +
                "İki durumda da oyunun tamamını oynayabilirsin. Seçimini istediğin zaman Ayarlar'dan değiştirebilirsin.\n\n" +
                "<b>Hakların</b>\n" +
                "KVKK m.11 ve GDPR kapsamında verilerine erişme, düzeltme, silme ve itiraz etme hakkın var." +
                (string.IsNullOrEmpty(mail) ? "" : "\nİletişim: " + mail);
            return TrSafe(t);
        }
        return
            "We show ads to keep this game free. Under the GDPR (EU) and KVKK (Turkey) we want to inform you and ask for your consent.\n\n" +
            "<b>What data is processed?</b>\n" +
            "- In-game statistics: levels finished, session length, ads watched. We do NOT collect your name, e-mail, contacts or sensitive data.\n" +
            "- A random game ID created on your device.\n" +
            "- Our ad partners (Unity LevelPlay and the ad networks it mediates, e.g. Google AdMob, Unity Ads) process device information, IP address and, if you allow it, your advertising ID to show ads.\n\n" +
            "<b>Why?</b>\n" +
            "- To show ads at sensible times and frequency, deliver rewarded-ad rewards and improve the game.\n" +
            "- If you allow it: personalized ads and game analytics.\n\n" +
            "<b>International transfers</b>\n" +
            "Our ad partners may process data outside your country. For personalized ads and analytics this relies on your consent.\n\n" +
            "<b>Your choice</b>\n" +
            "- ACCEPT ALL: personalized ads + analytics.\n" +
            "- ONLY NECESSARY: non-personalized ads; analytics never leave your device.\n" +
            "You can play the whole game either way, and change your choice anytime in Settings.\n\n" +
            "<b>Your rights</b>\n" +
            "You can access, correct, delete or object to the processing of your data." +
            (string.IsNullOrEmpty(mail) ? "" : "\nContact: " + mail);
    }

    /// <summary>Oyun fontunda Turkce harfler yoksa (fallback dahil) metni ASCII'ye cevirir; kare kutu gorunmesin.</summary>
    private static string TrSafe(string s)
    {
        TMP_FontAsset f = UIKit.Font;
        if (f != null && f.HasCharacters("ıİşŞğĞçÇöÖüÜ", out uint[] missing, true, true)) return s;
        System.Text.StringBuilder b = new System.Text.StringBuilder(s.Length);
        foreach (char c in s)
        {
            switch (c)
            {
                case 'ı': b.Append('i'); break;
                case 'İ': b.Append('I'); break;
                case 'ş': b.Append('s'); break;
                case 'Ş': b.Append('S'); break;
                case 'ğ': b.Append('g'); break;
                case 'Ğ': b.Append('G'); break;
                case 'ç': b.Append('c'); break;
                case 'Ç': b.Append('C'); break;
                case 'ö': b.Append('o'); break;
                case 'Ö': b.Append('O'); break;
                case 'ü': b.Append('u'); break;
                case 'Ü': b.Append('U'); break;
                default: b.Append(c); break;
            }
        }
        return b.ToString();
    }
}
