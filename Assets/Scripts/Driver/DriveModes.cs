using UnityEngine;

/// <summary>
/// DRIVE modlari (Traffic Rider tarzi):
///  - ONE-WAY: tek yonlu 4 seritli otoyol, sonsuz.
///  - TWO-WAY: cift yonlu yol; sol iki seritten karsi trafik gelir. Karsi seritte gitmek ekstra puan ve coin verir.
///  - TIME TRIAL: sure biterse kosu biter; her checkpoint sure ekler; carpismak kosuyu bitirmez, sure kaybettirir.
///  - MISSIONS: sirayla acilan gorevler (mesafe, yakin gecis, karsi serit, hiz, coin, checkpoint, kombo).
/// Kontrol tercihi de burada saklanir:
///  - ONE THUMB (varsayilan): tek elle dikey oyun. Basili tut = gaz, saga sola kaydir = direksiyon,
///    parmagi kaldirip ekranin sol tarafina basmak = fren (kaydirirken sola gecmek fren yapmaz).
///  - BUTTONS: iki basparmakla; sol altta oklar, sag altta fren / gaz.
///  - TILT: telefonu egerek direksiyon; gaz / fren yine tek basparmakla.
/// </summary>
public static class DriveModes
{
    public enum Mode { OneWay, TwoWay, TimeTrial, Mission }
    public enum Goal { Distance, ClosePasses, OppositeMeters, TopSpeed, Coins, Checkpoints, Combo }
    public enum Control { Thumb, Buttons, Tilt }

    public sealed class Mission
    {
        public string Title;
        public Goal Goal;
        public int Target;
        public bool TwoWay;
        public float TimeLimit;     // 0 = sure yok
        public int Reward;

        public Mission(string title, Goal goal, int target, bool twoWay, float timeLimit, int reward)
        {
            Title = title; Goal = goal; Target = target; TwoWay = twoWay; TimeLimit = timeLimit; Reward = reward;
        }

        public bool UsesCheckpoints => Goal == Goal.Checkpoints;
    }

    public static readonly Mission[] Missions =
    {
        new Mission("DRIVE 1,000 M", Goal.Distance, 1000, false, 0f, 60),
        new Mission("5 CLOSE PASSES", Goal.ClosePasses, 5, false, 0f, 80),
        new Mission("REACH 150 KM/H", Goal.TopSpeed, 150, false, 0f, 80),
        new Mission("COLLECT 20 COINS", Goal.Coins, 20, false, 0f, 100),
        new Mission("200 M IN THE OPPOSITE LANE", Goal.OppositeMeters, 200, true, 0f, 120),
        new Mission("10 CLOSE PASSES IN 60 S", Goal.ClosePasses, 10, false, 60f, 140),
        new Mission("PASS 2 CHECKPOINTS", Goal.Checkpoints, 2, false, 0f, 150),
        new Mission("x4 CLOSE PASS COMBO", Goal.Combo, 4, false, 0f, 160),
        new Mission("DRIVE 2,500 M ON A TWO-WAY ROAD", Goal.Distance, 2500, true, 0f, 180),
        new Mission("600 M IN THE OPPOSITE LANE", Goal.OppositeMeters, 600, true, 0f, 220),
        new Mission("15 CLOSE PASSES ON A TWO-WAY ROAD", Goal.ClosePasses, 15, true, 0f, 240),
        new Mission("PASS 4 CHECKPOINTS", Goal.Checkpoints, 4, false, 0f, 260),
        new Mission("DRIVE 5,000 M", Goal.Distance, 5000, false, 0f, 300),
        new Mission("x6 COMBO ON A TWO-WAY ROAD", Goal.Combo, 6, true, 0f, 350),
        new Mission("1,500 M IN THE OPPOSITE LANE", Goal.OppositeMeters, 1500, true, 0f, 400),
    };

    private const string DoneKey = "drv_missions_done";
    private const string TiltKey = "drv_tilt";          // eski (sadece gecis icin okunur)
    private const string ControlKey = "drv_controls";
    private const string LastModeKey = "drv_last_mode";

    /// <summary>Sonraki kosuda kullanilacak secim (yeniden baslatmada menu atlanir).</summary>
    public static Mode Selected = Mode.OneWay;
    public static int SelectedMission;
    public static bool SkipMenuOnce;

    public static int MissionsDone
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(DoneKey, 0), 0, Missions.Length);
        set { PlayerPrefs.SetInt(DoneKey, Mathf.Clamp(value, 0, Missions.Length)); PlayerPrefs.Save(); }
    }

    public static Control Controls
    {
        get
        {
            if (!PlayerPrefs.HasKey(ControlKey)) return PlayerPrefs.GetInt(TiltKey, 0) == 1 ? Control.Tilt : Control.Thumb;
            return (Control)Mathf.Clamp(PlayerPrefs.GetInt(ControlKey, 0), 0, 2);
        }
        set { PlayerPrefs.SetInt(ControlKey, (int)value); PlayerPrefs.Save(); }
    }

    public static bool Tilt => Controls == Control.Tilt;
    public static bool Thumb => Controls != Control.Buttons;     // gaz / fren tek basparmakla (Thumb ve Tilt)

    public static string ControlTitle(Control c)
    {
        switch (c)
        {
            case Control.Buttons: return "BUTTONS";
            case Control.Tilt: return "TILT";
            default: return "ONE THUMB";
        }
    }

    public static Mode LastMode
    {
        get => (Mode)Mathf.Clamp(PlayerPrefs.GetInt(LastModeKey, 0), 0, 3);
        set => PlayerPrefs.SetInt(LastModeKey, (int)value);
    }

    public static bool IsTwoWay(Mode m, int mission) =>
        m == Mode.TwoWay || (m == Mode.Mission && mission >= 0 && mission < Missions.Length && Missions[mission].TwoWay);

    public static bool HasCheckpoints(Mode m, int mission) =>
        m == Mode.TimeTrial || (m == Mode.Mission && mission >= 0 && mission < Missions.Length && Missions[mission].UsesCheckpoints);

    public static string BestKey(Mode m) => m == Mode.OneWay ? "driver_best" : "driver_best_" + m.ToString().ToLowerInvariant();

    public static string ModeTitle(Mode m)
    {
        switch (m)
        {
            case Mode.OneWay: return "ONE-WAY";
            case Mode.TwoWay: return "TWO-WAY";
            case Mode.TimeTrial: return "TIME TRIAL";
            default: return "MISSION";
        }
    }

    public static string GoalUnit(Goal g)
    {
        switch (g)
        {
            case Goal.Distance:
            case Goal.OppositeMeters: return " m";
            case Goal.TopSpeed: return " km/h";
            default: return "";
        }
    }
}
