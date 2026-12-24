using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// GUNLUK ODUL: oyuncu her gun ana menuye ilk geldiginde kucuk bir coin odulu alir; ust uste gelinen her gun odul
/// buyur (7 gunluk dongu). Bir gun kacirilirsa 1. gunden baslar. Ilk kurulum gununde gosterilmez (o gun karsilama ve
/// tanitim turu var); ertesi gunden itibaren baslar. Sahneye eklemek gerekmez, ek gorsel kullanmaz.
/// </summary>
public sealed class DailyReward : MonoBehaviour
{
    private const string LastKey = "daily_last";
    private const string StreakKey = "daily_streak";
    private const string FirstKey = "daily_first";
    private const string MenuScene = "Menuscenes";
    private const int SortingOrder = 1095;

    /// <summary>1..7. gun odulleri (MonetizationConfig.Economy.cs).</summary>
    private static int[] Rewards => Economy.C.dailyRewards;

    private static DailyReward _host;
    private static KitPanel _panel;

    public static bool IsOpen => _panel != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnScene;
        SceneManager.sceneLoaded += OnScene;
        Check(SceneManager.GetActiveScene());
    }

    private static void OnScene(Scene s, LoadSceneMode m) => Check(s);

    /// <summary>Bugunun gun numarasi (telefonun yerel tarihi).</summary>
    private static int Today => (int)(System.DateTime.Now.Date - new System.DateTime(2020, 1, 1)).TotalDays;

    private static void Check(Scene s)
    {
        if (s.name != MenuScene) return;
        int today = Today;
        if (!PlayerPrefs.HasKey(FirstKey))
        {
            PlayerPrefs.SetInt(FirstKey, today);
            PlayerPrefs.SetInt(LastKey, today);
            PlayerPrefs.SetInt(StreakKey, 0);
            PlayerPrefs.Save();
            return;
        }
        if (PlayerPrefs.GetInt(LastKey, 0) >= today) return;        // bugun alindi (ya da saat geri alindi)

        if (_host == null)
        {
            GameObject go = new GameObject("DailyReward");
            DontDestroyOnLoad(go);
            _host = go.AddComponent<DailyReward>();
        }
        _host.StopAllCoroutines();
        _host.StartCoroutine(_host.Offer());
    }

    private static bool Busy => SettingsPanel.IsOpen || GarageScreen.IsOpen;

    private IEnumerator Offer()
    {
        yield return new WaitForSecondsRealtime(0.9f);
        while (Busy) yield return null;
        if (_panel != null || SceneManager.GetActiveScene().name != MenuScene) yield break;

        int today = Today, last = PlayerPrefs.GetInt(LastKey, 0);
        if (last >= today) yield break;
        int day = last == today - 1 ? PlayerPrefs.GetInt(StreakKey, 0) % Rewards.Length + 1 : 1;
        Show(day, today);
    }

    private static void Show(int day, int today)
    {
        int amount = Rewards[Mathf.Clamp(day - 1, 0, Rewards.Length - 1)];
        _panel = KitPanel.Create("DailyReward", SortingOrder, "DAILY REWARD", false, false);
        _panel.Closed = () => _panel = null;
        KitPanel p = _panel;
        RectTransform v = p.NewView("Main");
        p.Y = KitPanel.TopPad;
        p.AddLabel(v, "DAY " + day, 18f, 24f, Color.white);

        // 7 gunluk takvim: gecen gunler yesil, bugun altin, gelecek gunler soluk
        float y0 = p.Y;
        for (int i = 0; i < Rewards.Length; i++)
        {
            bool past = i + 1 < day, now = i + 1 == day;
            Color tint = now ? new Color32(255, 200, 45, 255) : past ? new Color32(70, 170, 95, 255) : (Color32)new Color(0f, 0f, 0f, 0.28f);
            RectTransform chip = p.AddRow(v, 50f, tint, 36f, (i - 3) * 40f, false);
            Color ink = now ? (Color)UIKit.TitleColor : new Color(1f, 1f, 1f, past ? 0.95f : 0.6f);
            TMP_Text d = UIKit.NewText("Day", chip, (i + 1).ToString(), 10f, ink);
            UIKit.Place(d.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(36f, 16f), new Vector2(0f, -4f));
            TMP_Text a = UIKit.NewText("Amount", chip, Rewards[i].ToString(), 12f, ink);
            UIKit.Place(a.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(36f, 20f), new Vector2(0f, 6f));
        }
        p.Y = y0 + 60f;

        RectTransform row = p.AddRow(v, 44f, UIKit.DarkTint, 200f);
        Image ic = UIKit.NewIcon("Coin", row, "ui_icon_coin", 34f);
        UIKit.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(34f, 34f), new Vector2(12f, 0f));
        TMP_Text ct = UIKit.NewText("Text", row, "+" + amount + " COINS", 18f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Stretch(ct.rectTransform);
        ct.rectTransform.offsetMin = new Vector2(34f, 0f);

        p.Y += 4f;
        p.AddButton(v, "ui_btn_green", "CLAIM", 220f, 0f, () => Claim(day, today, amount), null, 50f, 20f);
        // istege bagli: reklam izleyen iki katini alir (reklam hazir degilse dugme hic gorunmez)
        RewardedAdController.AddRewardedButton(p, v, AdPlacements.DailyDouble, "x2  +" + amount * 2 + " COINS", () => Claim(day, today, amount * 2), 220f, 44f, 16f);
        p.AddLabel(v, "COME BACK TOMORROW FOR MORE!", 10f, 14f, new Color(1f, 1f, 1f, 0.7f));
        p.SetHeight(p.Y + 20f);
    }

    private static void Claim(int day, int today, int amount)
    {
        if (PlayerPrefs.GetInt(LastKey, 0) >= today) { if (_panel != null) _panel.Close(); return; }
        PlayerPrefs.SetInt(LastKey, today);
        PlayerPrefs.SetInt(StreakKey, day);
        PlayerPrefs.Save();
        Wallet.Add(amount, "daily");
        Sfx.Celebrate();
        Fx.Confetti(40);
        GameSettings.Vibrate();
        if (_panel != null) _panel.Close();
    }
}
