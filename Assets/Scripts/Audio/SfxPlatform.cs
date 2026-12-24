using UnityEngine;

/// <summary>Robotik platform bolumlerinin sesleri: alarm, donme, kilitlenme, ortam ugultusu.</summary>
public static partial class Sfx
{
    /// <summary>Alarmin bir vurusu (saniye); ikaz isiklari da ayni aralikla yanar.</summary>
    public const float AlarmBeat = 0.56f;

    public static void PlatformAlarm() => Play(Get("pf_alarm", MakePlatformAlarm), 0.42f, 1f);
    public static void PlatformTurn() => Play(Get("pf_turn", MakePlatformTurn), 0.6f, 1f);
    public static void PlatformLock() => Play(Get("pf_lock", MakePlatformLock), 0.8f, 1f);

    /// <summary>Kesintisiz donen makine ugultusu.</summary>
    public static AudioClip PlatformHumClip => Get("pf_hum", MakePlatformHum);

    /// <summary>Sesleri bolum acilirken hazirlar; ilk donuste takilma olmaz.</summary>
    public static void PreparePlatform()
    {
        Get("pf_alarm", MakePlatformAlarm);
        Get("pf_turn", MakePlatformTurn);
        Get("pf_lock", MakePlatformLock);
        Get("pf_hum", MakePlatformHum);
    }

    /// <summary>Fabrika ikazi: iki perdeli korna, uc vurus, hangar yankisi.</summary>
    private static float[] MakePlatformAlarm()
    {
        SoundLab s = new SoundLab(AlarmBeat * 3f + 0.7f, 301);
        float[] h = { 1f, 0.75f, 0.6f, 0.42f, 0.3f, 0.2f, 0.13f, 0.08f };
        for (int i = 0; i < 3; i++)
        {
            float len = AlarmBeat * 0.8f, half = AlarmBeat * 0.4f;
            s.Tone(i * AlarmBeat, len, 0.36f, h, t => Mathf.Lerp(466f, 349f, Mathf.Clamp01((t - half) / 0.02f)) * (1f - 0.03f * Mathf.Exp(-t * 60f)),
                t => Mathf.Min(1f, t / 0.014f) * Mathf.Clamp01((len - t) / 0.05f), 0f, 0.05f);
        }
        return s.Drive(1.2f).Slap(0.09f, 0.22f, 1800f).Room(0.24f, 0.95f, 0.5f, 0.02f).Finish(0.2f, 0.4f);
    }

    /// <summary>Agir doner tabla: servo hizlanir, disliler sayar, yavaslar (donus suresiyle ayni).</summary>
    private static float[] MakePlatformTurn()
    {
        const float len = 1.75f;
        SoundLab s = new SoundLab(len + 0.35f, 302);
        System.Func<float, float> speed = t => { float v = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.7f)); return v * v; };
        System.Func<float, float> env = t => Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((len - t) / 0.16f) * (0.3f + 0.7f * speed(t));
        s.Tone(0f, len, 0.24f, new[] { 1f, 0.6f, 0.4f, 0.3f, 0.16f, 0.1f }, t => 84f + 190f * speed(t), env, 0f, 0.07f);
        s.Tone(0f, len, 0.07f, new[] { 1f, 0.3f, 0.15f }, t => 640f + 1450f * speed(t), env, 0.15f, 0.04f);
        s.Sweep(0f, len, 0.5f, 300f, 340f, 0.7f, 0.5f, -0.3f, 0.3f);
        float at = 0.05f;
        while (at < len - 0.06f)
        {
            float v = speed(at);
            s.Modes(at, 0.05f + 0.13f * v, new[] { 410f, 930f, 1720f, 2900f }, new[] { 1f, 0.7f, 0.4f, 0.2f }, new[] { 0.05f, 0.035f, 0.022f, 0.014f }, 1f + 0.03f * s.Rnd(), 0.3f * s.Rnd());
            at += Mathf.Lerp(0.13f, 0.038f, v);
        }
        return s.Drive(1.3f).Room(0.2f, 0.9f, 0.5f, 0.015f).Finish(0.22f, 0.3f);
    }

    /// <summary>Yerine oturma: celik kilit, govdenin tok darbesi, sonra basincli havanin tahliyesi.</summary>
    private static float[] MakePlatformLock() => new SoundLab(1.1f, 303)
        .Modes(0f, 1.1f, new[] { 51f, 83f, 131f, 207f }, new[] { 1f, 0.8f, 0.5f, 0.3f }, new[] { 0.4f, 0.3f, 0.2f, 0.13f }, 1f, 0f, 0.2f, 0.001f)
        .Modes(0f, 0.4f, new[] { 372f, 611f, 987f, 1490f, 2260f, 3180f }, new[] { 1f, 0.8f, 0.6f, 0.4f, 0.25f, 0.15f }, new[] { 0.38f, 0.3f, 0.22f, 0.15f, 0.1f, 0.06f }, 1f, 0f, 0.7f)
        .Burst(0f, 0.06f, 0.8f, 200f, 4500f, 0.01f, 0.0004f)
        .Burst(0.12f, 0.6f, 0.34f, 1600f, 9500f, 0.12f, 0.02f, 0.15f, 0.25f)
        .Drive(1.2f).Room(0.26f, 0.95f, 0.5f, 0.015f).Finish(0.28f, 0.3f);

    /// <summary>Uzaktaki makine dairesi: trafo tinisi + havalandirma (dongu 4 sn, tonlar tam sayida titrer).</summary>
    private static float[] MakePlatformHum()
    {
        SoundLab s = new SoundLab(4.5f, 304)
            .Tone(0f, 4.5f, 0.3f, new[] { 1f, 0.6f, 0.25f, 0.2f, 0.06f, 0.08f }, t => 55f, t => 0.85f + 0.15f * Mathf.Sin(t * 1.5707963f), -0.2f)
            .Tone(0f, 4.5f, 0.2f, new[] { 1f, 0.5f, 0.2f }, t => 82.5f, t => 0.8f + 0.2f * Mathf.Sin(t * 3.1415927f + 1f), 0.25f)
            .Burst(0f, 4.5f, 0.8f, 220f, 1100f, 99f, 0.001f, 0f, 0.2f);
        return s.FinishLoop(0.11f, 0.5f, true);
    }
}
