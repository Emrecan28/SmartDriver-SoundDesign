using UnityEngine;

/// <summary>Ucak ve gemi simulasyonunun tek seferlik sesleri (tekerlek, takim, ikazlar, telsiz, korna, marti, patlama).</summary>
public static partial class Sfx
{
    // ---------- disaridan kullanim ----------

    public static void PreparePlane() => Prepare(() => Get("gear_thump", MakeGearThump), () => Get("chirp_tyre0", () => MakeTyreChirp(0)), () => Get("chirp_tyre1", () => MakeTyreChirp(1)),
        () => Get("chirp_tyre2", () => MakeTyreChirp(2)), () => Get("sim_beep", MakeSimBeep), () => Get("radio0", () => MakeRadio(0)), () => _ = BoomClip);

    public static void PrepareBoat(string id, int deep, float f1, float f2, float seconds) => Prepare(() => Horn(id, deep, f1, f2, seconds), () => Get("sim_beep", MakeSimBeep),
        () => Get("slam0", () => MakeSlam(0)), () => Get("slam1", () => MakeSlam(1)), () => Get("slam2", () => MakeSlam(2)), () => Get("hull0", () => MakeHullThud(0)), () => Get("hull1", () => MakeHullThud(1)),
        () => Get("clunk0", () => MakeClunk(0)), () => Get("clunk1", () => MakeClunk(1)), () => Get("telegraph", MakeTelegraph), () => Get("radio0", () => MakeRadio(0)));

    /// <summary>Kisa bilgi sesi (halka, sefer noktasi): yumusak can. hz: istenen perde.</summary>
    public static void SimBeep(float hz) => Play(Get("sim_beep", MakeSimBeep), 0.4f, Mathf.Clamp(hz / 880f, 0.4f, 2.4f) * Random.Range(0.995f, 1.005f));

    /// <summary>Telsiz mandali: tik + kisa parazit.</summary>
    public static void RadioClick() => Take("radio", 3, MakeRadio, 0.4f, 0.03f);

    /// <summary>Tekerlek piste degdi. power 0..1.</summary>
    public static void Touchdown(float power)
    {
        Take("chirp_tyre", 3, MakeTyreChirp, 0.35f + 0.45f * power, 0.05f);
        Play(Get("gear_thump", MakeGearThump), 0.25f + 0.6f * power, Random.Range(0.96f, 1.04f));
    }

    /// <summary>Art yakici tutustu: derin "vuf".</summary>
    public static void AfterburnerLight() => Play(Get("ab_light", () => new SoundLab(1.1f, 435)
        .Modes(0f, 0.9f, new[] { 44f, 69f, 103f }, new[] { 1f, 0.7f, 0.4f }, new[] { 0.5f, 0.35f, 0.22f }, 1f, 0f, 0.2f, 0.012f)
        .Burst(0f, 0.9f, 1f, 90f, 1500f, 0.16f, 0.018f, 0f, 0.3f)
        .Drive(1.2f).Room(0.12f, 0.8f, 0.6f).Finish(0.26f, 0.3f)), 0.7f, 1f);

    public static AudioClip GearMotorLoop => Get("gear_motor", MakeGearMotor);
    public static AudioClip StallLoop => Get("stall", MakeStall);
    public static AudioClip GearHornLoop => Get("gear_horn", MakeGearHorn);
    public static AudioClip GunClip => Get("gun", MakeGun);
    public static AudioClip LockTone => Get("lock_tone", MakeLockTone);
    public static AudioClip MissileWarn => Get("missile_warn", MakeMissileWarn);
    public static AudioClip BoomClip => Get("boom", MakeBoom);
    public static AudioClip SonicBoomClip => Get("sonic", MakeSonicBoom);

    /// <summary>Gemi dudugu / tekne kornasi: her teknenin kendi perdesi, uzunlugu ve liman yankisi.</summary>
    public static void ShipHorn(string id, int deep, float f1, float f2, float seconds) =>
        Play(Horn(id, deep, f1, f2, seconds), deep == 2 ? 0.95f : 0.8f, 1f);

    private static AudioClip Horn(string id, int deep, float f1, float f2, float seconds) => Get("horn_" + id + Mathf.RoundToInt(seconds * 10f), () => MakeShipHorn(deep, f1, f2, seconds));

    public static void Gull(float pan, float pitch) => TakePan("gull", 4, MakeGull, 0.3f, pitch, pan);
    public static void ShipBell() => Play(Get("telegraph", MakeTelegraph), 0.4f, 1f);
    public static void Clunk() => Take("clunk", 2, MakeClunk, 0.4f, 0.05f);
    public static void HullThud(float power) => Take("hull", 2, MakeHullThud, 0.4f + 0.6f * power, 0.06f);
    public static void Slam(float power, float pan, bool big) => TakePan("slam", 3, MakeSlam, 0.25f + 0.6f * power, (big ? 0.72f : 1f) * Random.Range(0.92f, 1.08f), pan);
    public static void Splash(float power) => Take("splash", 3, MakeSplash, 0.25f + 0.55f * power, 0.12f);
    public static void SailFill() => Take("sail", 2, MakeSail, 0.6f, 0.08f);

    /// <summary>Yanasma sensoru: tek kisa bip (sikligi cagiran belirler).</summary>
    public static void ProxPip(float pan, bool close)
    {
        if (!GameSettings.Sound) return;
        SfxPlayer.Instance.Play(Get("prox", () => Pip(1046.5f, 0.07f)), 0.3f, close ? 1.19f : 1f, pan * 0.7f);
    }

    private static void TakePan(string name, int takes, System.Func<int, float[]> make, float volume, float pitch, float pan)
    {
        if (!GameSettings.Sound) return;
        LastTake.TryGetValue(name, out int last);
        int k = (last + Random.Range(1, takes)) % takes;
        LastTake[name] = k;
        SfxPlayer.Instance.Play(Get(name + k, () => make(k)), volume, pitch, pan);
    }

    // ---------- ucak ----------

    private static float[] MakeSimBeep() => new SoundLab(0.9f, 401)
        .Bell(0f, 81f, 0.7f, 0.6f).Marimba(0f, 81f, 0.6f, 0.35f)
        .Room(0.18f, 0.5f, 0.4f).Finish(0.17f, 0.2f);

    private static float[] MakeRadio(int k)
    {
        SoundLab s = new SoundLab(0.32f, (uint)(410 + k));
        s.Modes(0f, 0.6f, new[] { 1350f, 2300f, 3300f }, new[] { 1f, 0.6f, 0.3f }, new[] { 0.012f, 0.009f, 0.006f });
        s.Burst(0.004f, 0.15f + 0.03f * k, 0.55f, 700f, 2900f, 0.2f, 0.004f, 0f, 1f);
        s.Modes(0.16f + 0.03f * k, 0.45f, new[] { 1150f, 2100f }, new[] { 1f, 0.5f }, new[] { 0.012f, 0.008f });
        return s.Drive(2f).Finish(0.11f, 0.05f);
    }

    /// <summary>Teker 250 km/s ile donmeye baslar: kisa, tiz lastik cigligi + duman gibi hisirti.</summary>
    private static float[] MakeTyreChirp(int k) => new SoundLab(0.5f, (uint)(420 + k))
        .Squeal(0f, 0.2f, 0.7f, 1240f + 110f * k, t => Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t * 17f), 0.8f)
        .Squeal(0.075f + 0.02f * k, 0.15f, 0.45f, 1090f + 90f * k, t => Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t * 20f), 0.8f)
        .Burst(0f, 0.3f, 0.35f, 900f, 7000f, 0.06f, 0.003f, 0f, 0.3f)
        .Room(0.16f, 0.9f, 0.5f, 0.02f).Finish(0.2f, 0.15f);

    private static float[] MakeGearThump()
    {
        SoundLab s = new SoundLab(0.9f, 431)
            .Modes(0f, 1f, new[] { 41f, 67f, 98f, 151f, 233f }, new[] { 1f, 0.8f, 0.5f, 0.3f, 0.15f }, new[] { 0.45f, 0.32f, 0.22f, 0.15f, 0.1f }, 1f, 0f, 0.3f, 0.003f)
            .Modes(0f, 0.4f, new[] { 340f, 560f, 890f }, new[] { 1f, 0.7f, 0.4f }, new[] { 0.14f, 0.09f, 0.06f }, 1f, 0f, 0.6f)
            .Burst(0f, 0.2f, 1f, 160f, 2400f, 0.035f, 0.002f, 0f, 0.3f);
        for (int i = 0; i < 7; i++) s.Modes(0.03f + 0.045f * i, 0.08f / (1f + 0.3f * i), new[] { 720f + 260f * s.Rnd(), 1500f + 500f * s.Rnd() }, new[] { 1f, 0.5f }, new[] { 0.06f, 0.035f }, 1f, 0.6f * s.Rnd());
        return s.Drive(1.2f).Room(0.12f, 0.6f, 0.6f).Finish(0.27f, 0.2f);
    }

    /// <summary>Hidrolik pompa: disli vinlamasi + yag akisi (dongu 2 sn; butun tonlar tam sayida titrer).</summary>
    private static float[] MakeGearMotor()
    {
        SoundLab s = new SoundLab(2.3f, 441)
            .Tone(0f, 2.3f, 0.3f, new[] { 1f, 0.5f, 0.35f, 0.18f, 0.22f, 0.1f, 0.06f }, t => 212f, t => 0.85f + 0.15f * Mathf.Sin(t * 6.2831853f * 11f), 0f, 0.05f)
            .Tone(0f, 2.3f, 0.07f, new[] { 1f, 0.3f }, t => 1484f, t => 0.7f + 0.3f * Mathf.Sin(t * 6.2831853f * 22f), 0.2f, 0.04f)
            .Burst(0f, 2.3f, 0.35f, 500f, 2600f, 99f, 0.001f, 0f, 0.3f);
        return s.FinishLoop(0.14f, 0.3f, true);
    }

    /// <summary>Stall ikazi: metal dilli korna, kesik kesik.</summary>
    private static float[] MakeStall()
    {
        SoundLab s = new SoundLab(0.8f, 451);
        for (int i = 0; i < 4; i++)
            s.Tone(i * 0.2f, 0.12f, 0.4f, new[] { 1f, 0.6f, 0.55f, 0.3f, 0.2f, 0.12f }, t => 742f, t => Mathf.Min(1f, t / 0.006f) * Mathf.Clamp01((0.12f - t) / 0.012f), 0f, 0.03f);
        return s.FinishLoop(0.15f, 0.001f);
    }

    private static float[] MakeGearHorn()
    {
        SoundLab s = new SoundLab(1.2f, 461)
            .Tone(0f, 0.42f, 0.4f, new[] { 1f, 0.7f, 0.5f, 0.32f, 0.2f, 0.12f }, t => 392f, t => Mathf.Min(1f, t / 0.012f) * Mathf.Clamp01((0.42f - t) / 0.03f), -0.1f, 0.04f)
            .Tone(0f, 0.42f, 0.3f, new[] { 1f, 0.6f, 0.4f, 0.2f }, t => 494f, t => Mathf.Min(1f, t / 0.012f) * Mathf.Clamp01((0.42f - t) / 0.03f), 0.1f, 0.04f);
        return s.FinishLoop(0.14f, 0.001f);
    }

    /// <summary>Top atisi: namlu patlamasi, govdenin sarsilmasi, mekanizma.</summary>
    private static float[] MakeGun() => new SoundLab(0.3f, 471)
        .Burst(0f, 0.12f, 1.6f, 160f, 8000f, 0.011f, 0.0002f, 0f, 0.8f)
        .Modes(0f, 1f, new[] { 84f, 143f, 232f }, new[] { 1f, 0.7f, 0.4f }, new[] { 0.09f, 0.06f, 0.04f }, 1f, 0f, 0.1f, 0.0004f)
        .Modes(0.018f, 0.25f, new[] { 1900f, 3150f, 4700f }, new[] { 1f, 0.6f, 0.3f }, new[] { 0.03f, 0.02f, 0.012f })
        .Drive(2f).Room(0.18f, 0.7f, 0.5f, 0.012f).Finish(0.24f, 0.08f);

    private static float[] MakeLockTone() => new SoundLab(0.55f, 481)
        .Tone(0f, 0.55f, 0.4f, new[] { 1f, 0.2f, 0.1f }, t => 900f, t => 0.8f + 0.2f * Mathf.Sin(t * 6.2831853f * 20f), 0f, 0f)
        .FinishLoop(0.12f, 0.05f, true);

    private static float[] MakeMissileWarn()
    {
        SoundLab s = new SoundLab(0.3f, 491);
        for (int i = 0; i < 2; i++)
        {
            float hz = i == 0 ? 1174.7f : 880f;
            s.Tone(i * 0.115f, 0.105f, 0.4f, new[] { 1f, 0.35f, 0.3f, 0.12f, 0.1f }, t => hz, t => Mathf.Min(1f, t / 0.004f) * Mathf.Clamp01((0.105f - t) / 0.01f), 0f, 0.03f);
        }
        return s.Room(0.1f, 0.3f, 0.5f).Finish(0.15f, 0.05f);
    }

    /// <summary>Patlama: ani basinc, uc kademe gurleme, uzaktan donen yankilar, dokulen parcalar.</summary>
    private static float[] MakeBoom()
    {
        SoundLab s = new SoundLab(3.6f, 501)
            .Modes(0f, 1.5f, new[] { 34f, 52f, 79f, 113f }, new[] { 1f, 0.8f, 0.45f, 0.25f }, new[] { 1.1f, 0.8f, 0.5f, 0.35f }, 1f, 0f, 0.3f, 0.002f)
            .Burst(0f, 0.4f, 2f, 60f, 9000f, 0.045f, 0.0004f, 0f, 0.6f)
            .Burst(0.02f, 1.6f, 1.5f, 40f, 900f, 0.32f, 0.01f, 0f, 0.35f)
            .Burst(0.05f, 3.3f, 0.9f, 30f, 260f, 0.85f, 0.05f, 0f, 0.3f)
            .Burst(0.34f, 0.8f, 0.7f, 50f, 1800f, 0.12f, 0.004f, 0.3f, 0.4f);
        s.Drive(1.5f);
        for (int i = 0; i < 26; i++)
        {
            float at = 0.25f + 1.9f * i / 26f + 0.05f * s.Rnd(), hz = 900f + 1500f * Mathf.Abs(s.Rnd());
            s.Modes(at, 0.09f * (1f - i / 32f), new[] { hz, hz * 1.7f, hz * 2.9f }, new[] { 1f, 0.6f, 0.3f }, new[] { 0.07f, 0.04f, 0.02f }, 1f, 0.8f * s.Rnd());
        }
        return s.Slap(0.17f, 0.3f, 900f).Slap(0.31f, 0.22f, 600f).Room(0.3f, 1f, 0.65f, 0.03f).Finish(0.32f, 0.9f);
    }

    /// <summary>Ses patlamasi: N dalgasi (iki catlak) + gokten yuvarlanan gurultu.</summary>
    private static float[] MakeSonicBoom()
    {
        SoundLab s = new SoundLab(4f, 511);
        foreach (float at in new[] { 0f, 0.11f })
            s.Burst(at, 0.2f, 1.7f, 70f, 7000f, 0.014f, 0.0003f, 0f, 0.8f).Modes(at, 1.2f, new[] { 38f, 61f, 95f }, new[] { 1f, 0.7f, 0.4f }, new[] { 0.5f, 0.35f, 0.2f }, 1f, 0f, 0.2f, 0.001f);
        s.Drive(1.5f);
        for (int i = 0; i < 5; i++) s.Burst(0.2f + 0.42f * i, 1.6f, 0.75f / (1f + 0.55f * i), 60f, 900f - 110f * i, 0.42f, 0.14f, 0.5f * s.Rnd(), 0.3f);
        return s.Slap(0.23f, 0.3f, 800f).Slap(0.47f, 0.22f, 500f).Room(0.3f, 1f, 0.7f, 0.04f).Finish(0.3f, 1.2f);
    }

    // ---------- gemi ----------

    /// <summary>
    /// Korna / duduk: hava sutunu yavas acilir (once nefes, sonra ton), 30'a kadar harmonik, hafif basinc dalgalanmasi;
    /// kiyidan donen yanki. deep 2: okyanus gemisi, 1: yat / romorkor, 0: kucuk tekne.
    /// </summary>
    private static float[] MakeShipHorn(int deep, float f1, float f2, float seconds)
    {
        float tail = deep == 2 ? 2.4f : deep == 1 ? 1.6f : 0.6f, atk = deep == 2 ? 0.22f : deep == 1 ? 0.1f : 0.02f, rel = deep > 0 ? 0.16f : 0.04f;
        SoundLab s = new SoundLab(seconds + tail, (uint)(600 + (int)f1));
        float top = deep == 2 ? 1500f : deep == 1 ? 2400f : 4800f;
        float[] h = new float[deep == 0 ? 16 : 30];
        for (int i = 0; i < h.Length; i++) h[i] = 1f / Mathf.Pow(1f + i, 0.55f) / (1f + Mathf.Pow(f1 * (i + 1) / top, 4f)) * (i == 0 && deep > 0 ? 0.7f : 1f);
        float wob = 0f;
        System.Func<float, float> env = t =>
        {
            float a = 1f - Mathf.Exp(-t / atk), z = Mathf.Clamp01((seconds - t) / rel);
            return a * z * z * (3f - 2f * z);
        };
        for (int v = 0; v < 2; v++)
        {
            float f = v == 0 ? f1 : f2;
            s.Tone(0f, seconds, 0.4f, h, t => { wob += (s.Rnd() - wob) * 0.0006f; return f * (1f - 0.045f * Mathf.Exp(-t / (atk * 0.7f)) + wob * 0.05f); }, env, v == 0 ? -0.18f : 0.18f, deep > 0 ? 0.05f : 0.02f);
        }
        s.Burst(0f, seconds, deep > 0 ? 0.13f : 0.05f, 300f, 3200f, 99f, 0.02f, 0f, 0.4f);
        s.Drive(1.25f);
        if (deep > 0) s.Slap(0.39f, 0.3f, 900f).Slap(0.71f, 0.2f, 600f);
        else s.Slap(0.12f, 0.16f, 2500f);
        return s.Room(deep > 0 ? 0.3f : 0.16f, 1f, 0.55f, 0.03f).Finish(0.25f, tail * 0.6f);
    }

    /// <summary>Gumus marti: "kiiyov - kiiyov - kyav kyav": yukselip dusen, puruzlu, burundan gelen ses.</summary>
    private static float[] MakeGull(int k)
    {
        SoundLab s = new SoundLab(2.2f, (uint)(640 + k));
        int calls = 2 + k;
        float at = 0f;
        for (int i = 0; i < calls; i++)
        {
            float d = (i == 0 ? 0.42f : 0.24f) * (1f + 0.12f * s.Rnd()), hi = (i == 0 ? 1180f : 1060f) * (1f + 0.06f * s.Rnd()), g = i == 0 ? 0.5f : 0.42f;
            float rough = 0f;
            s.Tone(at, d, g, new[] { 0.5f, 1f, 0.85f, 0.5f, 0.32f, 0.2f, 0.1f, 0.06f },
                t => { float u = t / d; rough += (s.Rnd() - rough) * 0.03f; return hi * (0.72f + 0.36f * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.55f)) - 0.16f * u) * (1f + rough * 0.12f); },
                t => { float u = t / d; return Mathf.Min(1f, u / 0.12f) * Mathf.Pow(1f - u, 0.7f) * (0.78f + 0.22f * Mathf.Sin(t * 6.2831853f * 74f)); }, 0f, 0.02f);
            at += d + 0.06f + 0.05f * Mathf.Abs(s.Rnd());
        }
        return s.Slap(0.09f, 0.22f, 3000f).Room(0.34f, 1f, 0.4f, 0.03f).Finish(0.15f, 0.4f);
    }

    /// <summary>Makine telgrafi: iki vuruslu pirinc zil.</summary>
    private static float[] MakeTelegraph()
    {
        SoundLab s = new SoundLab(2f, 651);
        foreach (float at in new[] { 0f, 0.19f })
            s.Modes(at, at > 0f ? 0.8f : 0.65f, new[] { 1244f, 1251f, 2520f, 3390f, 4790f, 6700f }, new[] { 0.7f, 0.7f, 0.4f, 0.5f, 0.25f, 0.12f }, new[] { 1.3f, 1.3f, 0.8f, 0.5f, 0.3f, 0.15f }, 1f, 0.1f, 0.5f)
             .Burst(at, 0.01f, 0.35f, 2500f, 9000f, 0.002f, 0.0002f);
        return s.Room(0.2f, 0.45f, 0.4f).Finish(0.17f, 0.4f);
    }

    private static float[] MakeClunk(int k) => new SoundLab(0.35f, (uint)(660 + k))
        .Modes(0f, 1f, new[] { 118f, 214f, 377f, 730f, 1270f }, new[] { 1f, 0.7f, 0.4f, 0.2f, 0.1f }, new[] { 0.13f, 0.09f, 0.06f, 0.035f, 0.02f }, 1f + 0.08f * k, 0f, 0.2f, 0.001f)
        .Modes(0.045f, 0.35f, new[] { 160f, 480f, 980f }, new[] { 1f, 0.4f, 0.2f }, new[] { 0.07f, 0.04f, 0.02f })
        .Burst(0f, 0.03f, 0.3f, 400f, 3000f, 0.006f).Room(0.14f, 0.35f, 0.6f).Finish(0.2f, 0.08f);

    private static float[] MakeHullThud(int k)
    {
        SoundLab s = new SoundLab(1.2f, (uint)(670 + k))
            .Modes(0f, 1.2f, new[] { 49f, 83f, 127f, 196f, 305f, 488f }, new[] { 1f, 0.9f, 0.6f, 0.4f, 0.22f, 0.1f }, new[] { 0.55f, 0.42f, 0.3f, 0.2f, 0.13f, 0.08f }, 1f + 0.06f * k, 0f, 0.4f, 0.0015f)
            .Modes(0f, 0.55f, new[] { 420f, 655f, 1010f, 1540f }, new[] { 1f, 0.7f, 0.45f, 0.25f }, new[] { 0.16f, 0.11f, 0.07f, 0.045f }, 1f, 0f, 0.7f)
            .Burst(0f, 0.2f, 1.1f, 180f, 3200f, 0.03f, 0.0008f, 0f, 0.3f);
        for (int i = 0; i < 9; i++) s.Burst(0.05f + 0.05f * i + 0.02f * s.Rnd(), 0.05f, 0.18f * (1f - i / 11f), 300f, 2600f, 0.012f, 0.001f, 0.6f * s.Rnd());
        return s.Drive(1.4f).Room(0.22f, 0.8f, 0.55f, 0.015f).Finish(0.28f, 0.3f);
    }

    /// <summary>Suda patlayan kabarcik: perdesi hizla yukselen kucuk tin. Suyu su yapan ses budur.</summary>
    private static void Bubbles(SoundLab s, float from, float to, int count, float amp, float loHz, float hiHz)
    {
        for (int i = 0; i < count; i++)
        {
            float u = (i + 0.5f * (1f + s.Rnd())) / count, at = Mathf.Lerp(from, to, u), hz = loHz * Mathf.Pow(hiHz / loHz, 0.5f + 0.5f * s.Rnd()), d = 0.05f * Mathf.Sqrt(900f / hz) + 0.012f;
            s.Tone(at, d * 1.6f, amp * (1f - 0.75f * u) * (0.5f + 0.5f * Mathf.Abs(s.Rnd())), new[] { 1f, 0.05f }, t => hz * (1f + 0.55f * t / d), t => Mathf.Min(1f, t / 0.0015f) * Mathf.Exp(-t * 4.6f / d), 0.8f * s.Rnd());
        }
    }

    private static float[] MakeSlam(int k)
    {
        SoundLab s = new SoundLab(1.5f, (uint)(680 + k))
            .Modes(0f, 1f, new[] { 56f, 91f, 148f }, new[] { 1f, 0.6f, 0.3f }, new[] { 0.32f, 0.22f, 0.13f }, 1f + 0.07f * k, 0f, 0.2f, 0.004f)
            .Burst(0f, 0.25f, 0.9f, 150f, 2400f, 0.04f, 0.004f, 0f, 0.4f)
            .Burst(0.04f, 1.3f, 0.75f, 700f, 8500f, 0.2f, 0.035f, 0f, 0.15f);
        Bubbles(s, 0.12f, 1.1f, 34, 0.1f, 500f, 3200f);
        return s.Room(0.1f, 0.6f, 0.5f).Finish(0.24f, 0.4f);
    }

    private static float[] MakeSplash(int k)
    {
        SoundLab s = new SoundLab(1.1f, (uint)(690 + k))
            .Burst(0f, 0.12f, 0.8f, 350f, 5200f, 0.018f, 0.002f, 0f, 0.6f)
            .Burst(0.03f, 0.8f, 0.6f, 1100f, 10000f, 0.12f, 0.02f, 0f, 0.15f);
        s.Tone(0.03f, 0.16f, 0.5f, new[] { 1f, 0.08f }, t => 320f + 2600f * t, t => Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 26f));
        Bubbles(s, 0.06f, 0.8f, 26, 0.13f, 650f, 3800f);
        return s.Room(0.12f, 0.6f, 0.45f).Finish(0.2f, 0.3f);
    }

    private static float[] MakeSail(int k)
    {
        SoundLab s = new SoundLab(0.9f, (uint)(700 + k))
            .Burst(0f, 0.35f, 1.2f, 70f, 900f, 0.06f, 0.012f, 0f, 0.6f)
            .Modes(0f, 0.7f, new[] { 58f, 97f }, new[] { 1f, 0.5f }, new[] { 0.25f, 0.15f }, 1f, 0f, 0.1f, 0.008f);
        for (int i = 0; i < 5; i++) s.Burst(0.1f + 0.075f * i + 0.015f * s.Rnd(), 0.06f, 0.3f / (1f + i * 0.6f), 400f, 4200f, 0.012f, 0.002f, 0.5f * s.Rnd());
        return s.Room(0.1f, 0.6f, 0.5f).Finish(0.22f, 0.25f);
    }
}
