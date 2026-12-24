using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>TAKSI modunun arayuzu: gosterge, durak (baslangic) paneli, duraklatma, teklif ve vardiya sonu.</summary>
public sealed partial class TaxiGame
{
    private static readonly Color Gold = new Color32(255, 212, 70, 255), Green = new Color32(130, 255, 150, 255), Red = new Color32(255, 120, 105, 255),
        Blue = new Color32(130, 220, 255, 255), Purple = new Color32(214, 160, 255, 255);
    private const int Order = 900;
    private const float ExtraSeconds = 25f, StartBonus = 20f;

    private RectTransform _hud, _card, _hornRt, _pauseRt, _fill;
    private TMP_Text _timeText, _coinText, _goText, _placeText, _distText, _say, _goalText;
    private readonly Image[] _stars = new Image[5];
    private Image _flash, _cardBg, _sayPlate;
    private float _sayT, _sayDur;
    private KitPanel _panel;
    private int _shownCoins = -1, _shownTime = -1, _shownDist = -1;

    // ------------------------------------------------------------------ gosterge
    private Image Plate(string name, Transform parent, Color c)
    {
        Image i = UIKit.NewImage(name, parent, UIKit.GetSprite("ui_round"), c);
        i.type = Image.Type.Sliced;
        i.pixelsPerUnitMultiplier = 2.6f;
        return i;
    }

    private void BuildHud()
    {
        GameObject go = new GameObject("TaxiHud");
        go.transform.SetParent(transform, false);
        UIKit.CreateCanvas(go, 50);
        _hud = (RectTransform)go.transform;
        Canvas.ForceUpdateCanvases();
        float top = UIKit.SafeTop(_hud), bottom = UIKit.SafeBottom(_hud);
        Color dark = new Color(0.05f, 0.08f, 0.15f, 0.8f);

        _flash = UIKit.NewImage("Flash", _hud, null, Color.clear);
        UIKit.Stretch(_flash.rectTransform);

        // sol ust: bu vardiyanin kazanci ve hedef cubugu
        Image money = Plate("Money", _hud, dark);
        UIKit.Place(money.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(104f, 46f), new Vector2(10f, -10f - top));
        Image coin = UIKit.NewIcon("Coin", money.rectTransform, "ui_icon_coin", 24f);
        UIKit.Place(coin.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, 24f), new Vector2(7f, -5f));
        _coinText = UIKit.NewText("Earned", money.rectTransform, "0", 18f, Color.white, TextAlignmentOptions.MidlineLeft, true);
        UIKit.Place(_coinText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(66f, 24f), new Vector2(35f, -5f));
        Image bar = Plate("Bar", money.rectTransform, new Color(1f, 1f, 1f, 0.2f));
        UIKit.Place(bar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(90f, 9f), new Vector2(7f, 6f));
        Image fill = Plate("Fill", bar.rectTransform, Gold);
        _fill = fill.rectTransform;
        UIKit.Place(_fill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(9f, 9f), Vector2.zero);
        _goalText = UIKit.NewText("Goal", bar.rectTransform, "", 7.5f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Stretch(_goalText.rectTransform);

        // orta ust: sure
        Image clock = Plate("Clock", _hud, dark);
        UIKit.Place(clock.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(92f, 46f), new Vector2(0f, -10f - top));
        _timeText = UIKit.NewText("Time", clock.rectTransform, "", 26f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Stretch(_timeText.rectTransform);

        Button pause = UIKit.IconButton(_hud, "ui_btn_pause", 46f, Pause);
        _pauseRt = (RectTransform)pause.transform;
        UIKit.Place(_pauseRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(46f, 46f), new Vector2(-10f, -10f - top));

        // gorev karti: nereye, ne kadar kaldi, yolcu memnuniyeti
        _cardBg = Plate("Task", _hud, dark);
        _card = _cardBg.rectTransform;
        UIKit.Place(_card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(236f, 48f), new Vector2(0f, -64f - top));
        _goText = UIKit.NewText("Go", _card, "", 9.5f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.MidlineLeft, true);
        UIKit.Place(_goText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, 14f), new Vector2(12f, -6f));
        _placeText = UIKit.NewText("Place", _card, "", 17f, Color.white, TextAlignmentOptions.MidlineLeft, true);
        UIKit.Place(_placeText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(142f, 23f), new Vector2(12f, -20f));
        _placeText.enableAutoSizing = true;
        _placeText.fontSizeMin = 9f;
        _placeText.fontSizeMax = 17f;
        _placeText.textWrappingMode = TextWrappingModes.NoWrap;
        _distText = UIKit.NewText("Dist", _card, "", 16f, Color.white, TextAlignmentOptions.MidlineRight, true);
        UIKit.Place(_distText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(80f, 20f), new Vector2(-12f, -6f));
        for (int i = 0; i < 5; i++)
        {
            _stars[i] = UIKit.NewIcon("Star", _card, "ui_icon_star", 14f);
            UIKit.Place(_stars[i].rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(14f, 14f), new Vector2(-12f - (4 - i) * 14.5f, 6f));
        }

        // sag alt: korna
        Button horn = UIKit.IconButton(_hud, "ui_tile_gold", 58f, Horn, false);
        _hornRt = (RectTransform)horn.transform;
        UIKit.Place(_hornRt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(58f, 58f), new Vector2(-14f, 24f + bottom));
        Image hi = UIKit.NewIcon("Icon", _hornRt, "ui_icon_sound", 30f);
        UIKit.Place(hi.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30f, 30f), new Vector2(0f, 6f));
        TMP_Text ht = UIKit.NewText("Label", _hornRt, "HORN", 9f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Place(ht.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(56f, 12f), new Vector2(0f, 7f));

        _sayPlate = Plate("SayPlate", _hud, Color.clear);      // yazi gokyuzunde / binada kaybolmasin
        _say = UIKit.NewText("Say", _hud, "", 21f, Color.white, TextAlignmentOptions.Center, true);
        _say.outlineWidth = 0.2f;
        _say.outlineColor = new Color32(12, 18, 40, 255);
        UIKit.Place(_say.rectTransform, new Vector2(0.5f, 0.7f), new Vector2(0.5f, 0.5f), new Vector2(330f, 60f), Vector2.zero);
        UIKit.Place(_sayPlate.rectTransform, new Vector2(0.5f, 0.7f), new Vector2(0.5f, 0.5f), new Vector2(200f, 36f), Vector2.zero);
        ShowHud(false);
    }

    private void ShowHud(bool on) => _hud.gameObject.SetActive(on);

    private bool OverButton(Vector2 p) =>
        RectTransformUtility.RectangleContainsScreenPoint(_hornRt, p) || RectTransformUtility.RectangleContainsScreenPoint(_pauseRt, p) || _panel != null;

    private void Say(string text, Color c, float dur)
    {
        _say.text = text;
        _say.color = c;
        _sayT = _sayDur = dur;
    }

    private void Flash(Color c) => _flash.color = c;

    private void RefreshHud(bool force)
    {
        if (_hud == null) return;
        if (force) { _shownCoins = _shownTime = _shownDist = -1; }
        if (_rider != null)
        {
            _goText.text = _rider.Vip ? "VIP PASSENGER" : "TAKE THE PASSENGER TO";
            _placeText.text = _to.Place;
            _cardBg.color = Color.Lerp(new Color(0.05f, 0.08f, 0.15f, 0.88f), TaxiCity.PlaceColor(_to.Place), 0.3f);
        }
        else
        {
            _goText.text = "FREE TAXI";
            _placeText.text = "PICK UP A PASSENGER";
            _cardBg.color = new Color(0.05f, 0.08f, 0.15f, 0.88f);
        }
    }

    private void TickHud(float dt)
    {
        if (!_hud.gameObject.activeSelf) return;
        if (_flash.color.a > 0f) _flash.color = new Color(_flash.color.r, _flash.color.g, _flash.color.b, Mathf.Max(0f, _flash.color.a - dt * 0.7f));
        if (_sayT > 0f)
        {
            _sayT -= dt;
            float age = _sayDur - _sayT, s = age < 0.18f ? Mathf.Lerp(0.6f, 1.12f, age / 0.18f) : Mathf.Lerp(1.12f, 1f, (age - 0.18f) / 0.12f);
            _say.rectTransform.localScale = Vector3.one * s;
            _say.alpha = Mathf.Clamp01(_sayT / 0.3f);
            _sayPlate.rectTransform.sizeDelta = new Vector2(Mathf.Min(330f, _say.preferredWidth) + 26f, _say.preferredHeight + 12f);
            _sayPlate.rectTransform.localScale = _say.rectTransform.localScale;
            _sayPlate.color = new Color(0.05f, 0.08f, 0.15f, 0.72f * _say.alpha);
        }
        if (_shownCoins != _earned)
        {
            _shownCoins = _earned;
            int goal = TaxiProgress.Goal(TaxiProgress.Shift);
            _coinText.text = _earned.ToString("N0");
            _goalText.text = _earned + " / " + goal;
            float k = Mathf.Clamp01(_earned / (float)goal);
            _fill.sizeDelta = new Vector2(Mathf.Max(9f, 90f * k), 9f);
            _fill.gameObject.SetActive(_earned > 0);
            _fill.GetComponent<Image>().color = k >= 1f ? new Color32(70, 210, 110, 255) : new Color32(236, 160, 24, 255);
        }
        int sec = Mathf.CeilToInt(_time);
        if (sec != _shownTime)
        {
            _shownTime = sec;
            _timeText.text = sec / 60 + ":" + (sec % 60).ToString("00");
            _timeText.color = sec <= 10 ? Red : Color.white;
        }
        int dist = Mathf.RoundToInt(GoalDistance / 5f) * 5;
        if (dist != _shownDist)
        {
            _shownDist = dist;
            _distText.text = NearGoal(26f) ? "STOP!" : dist + " M";
            _distText.color = NearGoal(26f) ? Green : Color.white;
        }
        for (int i = 0; i < 5; i++)
        {
            bool on = _rider != null;
            if (_stars[i].gameObject.activeSelf != on) _stars[i].gameObject.SetActive(on);
            if (on) _stars[i].color = _mood > i * 20f ? Color.white : new Color(0.2f, 0.22f, 0.3f, 0.7f);
        }
    }

    private void Teach()
    {
        GuideTarget pad = GuideTarget.Screen01(0.5f, 0.13f);
        Guide.Sequence(this, new[]
        {
            new GuideStep { Target = pad, Gesture = GuideGesture.Hold, Text = "HOLD TO DRIVE\nRELEASE TO BRAKE" },
            new GuideStep { Target = pad, Gesture = GuideGesture.Swipe, SwipeDir = Vector2.right, SwipeBothWays = true, SwipeLength = 70f, Text = "SWIPE LEFT OR RIGHT\nTO CHANGE LANES!" },
            new GuideStep { Target = pad, Gesture = GuideGesture.None, Text = "FOLLOW THE ARROWS AND\nSTOP INSIDE THE MARKED AREA" }
        }, 3.2f);
    }

    // ------------------------------------------------------------------ paneller
    private void ClosePanel()
    {
        if (_panel == null) return;
        _panel.Closed = null;
        _panel.Close();
        _panel = null;
    }

    private KitPanel Open(string title, bool close, UnityEngine.Events.UnityAction onClose, out RectTransform v)
    {
        ClosePanel();
        KitPanel p = KitPanel.Create("Taxi", Order, title, close, false, onClose);
        p.Closed = () => { if (_panel == p) _panel = null; };
        v = p.NewView("Main");
        p.Y = KitPanel.TopPad + 2f;
        _panel = p;
        return p;
    }

    /// <summary>Taksi duragi: vardiya hedefi, arac secimi, gelistirmeler, basla.</summary>
    private void ShowGarage()
    {
        _state = State.Ready;
        ShowHud(false);
        KitPanel p = Open("TAXI", true, ExitToMenu, out RectTransform v);
        int shift = TaxiProgress.Shift, fares = TaxiProgress.Fares, rank = TaxiProgress.RankIndex(fares), next = TaxiProgress.NextRankAt(fares);

        p.AddLabel(v, TaxiProgress.RankName(rank), 17f, 20f, Gold);
        if (next > 0) p.AddLabel(v, "PASSENGERS " + fares + " / " + next, 10f, 12f, new Color(1f, 1f, 1f, 0.85f));

        RectTransform goal = p.AddRow(v, 42f, UIKit.DarkTint);
        RowText(goal, "SHIFT " + shift, "GOAL " + TaxiProgress.Goal(shift) + "  <color=#FFD246>+" + TaxiProgress.GoalReward(shift) + "</color>", 14f);
        Image c = UIKit.NewIcon("Coin", goal, "ui_icon_coin", 20f);
        UIKit.Place(c.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(20f, 20f), new Vector2(-10f, 0f));

        // arac: klasik taksi <-> garajdaki araba (daha cok kazandirir)
        RectTransform car = p.AddRow(v, 42f, UIKit.RowTint);
        CarDef sel = Garage.Selected;
        bool own = TaxiProgress.OwnCar;
        int pct = Mathf.RoundToInt((TaxiProgress.FareBonus() - 1f) * 100f);
        RowText(car, own && sel != null ? sel.Name : "CLASSIC TAXI", (pct > 0 ? "<color=#8CFF9C>+" + pct + "%</color>  " : "") + "CHANGE", 13f);
        car.GetComponent<Image>().raycastTarget = true;
        Button cb = car.gameObject.AddComponent<Button>();
        cb.onClick.AddListener(() =>
        {
            UIKit.PlayClick();
            TaxiProgress.OwnCar = !TaxiProgress.OwnCar;
            BuildCar();
            PoseCar();
            ShowGarage();
        });
        p.AddLabel(v, "Own car: coin car +20%, premium +50%", 9f, 12f, new Color(1f, 1f, 1f, 0.8f));

        UpgradeRow(p, v, TaxiProgress.Upgrade.Engine, "ENGINE");
        UpgradeRow(p, v, TaxiProgress.Upgrade.Brakes, "BRAKES");
        UpgradeRow(p, v, TaxiProgress.Upgrade.Comfort, "COMFORT");

        p.Y += 2f;
        p.AddButton(v, "ui_btn_green", "START SHIFT", 230f, 0f, () => StartShift(0f), "ui_g_play", 50f, 20f);
        RewardedAdController.AddRewardedButton(p, v, AdPlacements.StartBoost, "START +" + StartBonus.ToString("0") + " SEC", () => StartShift(StartBonus), 230f, 42f, 15f);
        p.AddButton(v, "ui_btn_blue", "GARAGE", 230f, 0f, () => { GarageScreen.Show(); StartCoroutine(AfterGarage()); }, null, 40f, 15f);
        p.SetHeight(p.Y + 8f);
    }

    /// <summary>Garajda araba degismis veya coin harcanmis olabilir: kapaninca paneli ve araci yenile.</summary>
    private IEnumerator AfterGarage()
    {
        yield return null;
        while (GarageScreen.IsOpen) yield return null;
        if (_state != State.Ready) yield break;
        BuildCar();
        PoseCar();
        ShowGarage();
    }

    private static void RowText(RectTransform row, string left, string right, float size)
    {
        TMP_Text l = UIKit.NewText("Left", row, left, size, Color.white, TextAlignmentOptions.MidlineLeft, true);
        UIKit.Stretch(l.rectTransform);
        l.rectTransform.offsetMin = new Vector2(14f, 0f);
        l.rectTransform.offsetMax = new Vector2(-146f, 0f);
        TMP_Text r = UIKit.NewText("Right", row, right, size, Color.white, TextAlignmentOptions.MidlineRight, true);
        UIKit.Stretch(r.rectTransform);
        r.rectTransform.offsetMin = new Vector2(130f, 0f);
        r.rectTransform.offsetMax = new Vector2(-34f, 0f);
        foreach (TMP_Text t in new[] { l, r }) { t.enableAutoSizing = true; t.fontSizeMin = 8f; t.fontSizeMax = size; t.textWrappingMode = TextWrappingModes.NoWrap; }
    }

    private void UpgradeRow(KitPanel p, RectTransform v, TaxiProgress.Upgrade u, string label)
    {
        RectTransform row = p.AddRow(v, 38f, UIKit.RowTint);
        p.Y -= 3f;
        int lv = TaxiProgress.Level(u), price = TaxiProgress.Price(u);
        TMP_Text l = UIKit.NewText("Label", row, label, 12f, Color.white, TextAlignmentOptions.MidlineLeft, true);
        UIKit.Place(l.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(84f, 20f), new Vector2(14f, 0f));
        l.enableAutoSizing = true; l.fontSizeMin = 8f; l.fontSizeMax = 12f; l.textWrappingMode = TextWrappingModes.NoWrap;
        for (int i = 0; i < TaxiProgress.MaxLevel; i++)
        {
            Image pip = Plate("Pip", row, i < lv ? Green : new Color(0f, 0f, 0f, 0.35f));
            UIKit.Place(pip.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(13f, 10f), new Vector2(102f + i * 16f, 0f));
        }
        if (price == 0)
        {
            TMP_Text m = UIKit.NewText("Max", row, "MAX", 13f, Green, TextAlignmentOptions.Center, true);
            UIKit.Place(m.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(84f, 24f), new Vector2(-8f, 0f));
            return;
        }
        bool can = Wallet.CanAfford(price);
        Button b = UIKit.PillButton(row, can ? "ui_btn_green" : "ui_btn_purple", price.ToString("N0"), new Vector2(84f, 32f), 13f, () => Upgrade(u), "ui_icon_coin");
        UIKit.Place((RectTransform)b.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(84f, 32f), new Vector2(-6f, 0f));
    }

    private void Upgrade(TaxiProgress.Upgrade u)
    {
        if (TaxiProgress.Buy(u))
        {
            Sfx.Celebrate();
            ApplyUpgrades();
            ShowGarage();
            return;
        }
        Sfx.Blocked();
        CoinOffer.Show(Order + 60, () => { if (this != null && _state == State.Ready) ShowGarage(); });
    }

    private void Pause()
    {
        if (_panel != null || !Running) return;
        Time.timeScale = 0f;
        Guide.Hide();
        KitPanel p = Open("PAUSED", true, Resume, out RectTransform v);
        p.Y += 4f;
        PauseKit.AddButtons(p, v, Resume, () => { Bank(); ResetShift(); StartShift(0f); }, () => SettingsPanel.Show(true),
            () => { Bank(); ExitToMenu(); }, () => { Bank(); PauseKit.GoCareer(); });
        p.SetHeight(p.Y + 14f);
    }

    private void Resume()
    {
        ClosePanel();
        Time.timeScale = 1f;
        _down = true; _ignore = true;       // dugmeye basan parmak gaz sayilmasin
    }

    public void HandleBack()
    {
        if (_state == State.Offer) return;
        if (!Running) { ExitToMenu(); return; }
        if (_panel != null) Resume(); else Pause();
    }

    /// <summary>Yarida birakilan vardiyada kazanilan para yanmaz.</summary>
    private void Bank()
    {
        if (!Running || _earned + _fares == 0) return;
        Wallet.Add(Economy.Arcade(_earned) + TaxiProgress.Finish(_fares, _earned, false), "taxi");
        AdManager.LevelFail(Mode, TaxiProgress.Shift, "quit");
        _earned = _fares = 0;
    }

    private void GoalReached()
    {
        Fx.Confetti(40);
        Say("SHIFT GOAL REACHED!", Gold, 2.4f);
    }

    private void EndShift()
    {
        _state = State.Offer;
        _speed = 0f;
        Guide.Hide();
        if (!_extended && _run > 20f && RewardedAdController.ShowOfferPanel(AdPlacements.Revive, "TIME'S UP!",
                _rider != null ? "Your passenger is still in the car!\nWatch a short ad for <color=#FFD246>+" + ExtraSeconds.ToString("0") + " SECONDS</color>"
                    : "Watch a short ad for <color=#FFD246>+" + ExtraSeconds.ToString("0") + " SECONDS</color>",
                "+" + ExtraSeconds.ToString("0") + " SEC", Order,
                () =>
                {
                    if (this == null) return;
                    _extended = true;
                    _time = ExtraSeconds;
                    _state = State.Driving;
                    _ghost = 1.5f;
                }, FinishShift))
            return;
        FinishShift();
    }

    private void FinishShift()
    {
        if (this == null) return;
        _state = State.Over;
        ShowHud(false);
        int shift = TaxiProgress.Shift, goal = TaxiProgress.Goal(shift), best = TaxiProgress.Best;
        bool done = _earned >= goal, record = _earned > best && best > 0;
        int reward = done ? TaxiProgress.GoalReward(shift) : 0;
        int rank = TaxiProgress.Finish(_fares, _earned, done);
        int paid = Economy.Arcade(_earned + reward);
        int total = paid + rank;
        Wallet.Add(total, "taxi");
        if (done) AdManager.LevelComplete(Mode, shift, 0, total); else AdManager.LevelFail(Mode, shift, "time");
        if (UIAudioManager.Instance != null) { if (done) UIAudioManager.Instance.PlayWin(); else UIAudioManager.Instance.PlayLose(); }

        KitPanel p = Open(done ? "SHIFT COMPLETE" : "SHIFT OVER", false, null, out RectTransform v);
        TMP_Text big = p.AddLabel(v, _earned + " / " + goal, 34f, 40f, done ? Green : Color.white);
        p.StartCoroutine(KitPanel.PopElement(big.rectTransform, 0.1f, 0.3f));
        p.AddLabel(v, done ? "<color=#FFCD3C>GOAL REWARD +" + reward + "</color>" : record ? "<color=#FFCD3C>NEW BEST!</color>" : _earned * 10 >= goal * 7 ? "SO CLOSE!  TRY AGAIN" : "KEEP GOING!", 13f, 18f, new Color(1f, 1f, 1f, 0.9f));
        p.AddLabel(v, "PASSENGERS " + _fares + "   ·   BEST " + Mathf.Max(best, _earned), 11f, 15f, new Color(1f, 1f, 1f, 0.85f));
        if (rank > 0)
        {
            RectTransform rr = p.AddRow(v, 40f, new Color(0.45f, 0.25f, 0.75f, 0.65f), 250f);
            TMP_Text rt = UIKit.NewText("Rank", rr, "<color=#FFD246>+" + rank + "</color>  " + TaxiProgress.RankName(TaxiProgress.RankIndex(TaxiProgress.Fares)), 15f, Color.white, TextAlignmentOptions.Center, true);
            UIKit.Stretch(rt.rectTransform);
        }
        if (done || rank > 0 || record) { Sfx.Celebrate(); Fx.Confetti(60); }

        RectTransform row = p.AddRow(v, 40f, UIKit.DarkTint, 230f);
        Image ic = UIKit.NewIcon("Coin", row, "ui_icon_coin", 32f);
        UIKit.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(32f, 32f), new Vector2(10f, 0f));
        TMP_Text ct = UIKit.NewText("Text", row, "+" + total + " COINS", 17f, Color.white, TextAlignmentOptions.Center, true);
        UIKit.Stretch(ct.rectTransform);
        ct.rectTransform.offsetMin = new Vector2(30f, 0f);
        Economy.AddCutNote(p, v, _earned + reward, paid);

        p.Y += 4f;
        RewardedAdController.AddDoubleCoinsButton(p, v, paid, null, bonus => { if (ct != null) ct.text = "+" + (total + bonus) + " COINS"; });
        p.AddButton(v, "ui_btn_green", done ? "NEXT SHIFT" : "TRY AGAIN", 230f, 0f, () => AdManager.BreakPoint(AdPlacements.RunEnd, !done, () => { ResetShift(); ShowGarage(); }),
            done ? "ui_g_play" : "ui_g_restart", 50f, 19f);
        p.AddButton(v, "ui_btn_blue", "MODES", 110f, -60f, () => AdManager.BreakPoint(AdPlacements.RunEnd, !done, () => { Time.timeScale = 1f; DriverGame.Launch(); }), null, 42f, 15f, false);
        p.AddButton(v, "ui_btn_red", "MENU", 110f, 60f, () => AdManager.BreakPoint(AdPlacements.RunEnd, !done, ExitToMenu), null, 42f, 15f);
        p.SetHeight(p.Y + 14f);
    }
}
