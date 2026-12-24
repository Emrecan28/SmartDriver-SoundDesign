using UnityEngine;

/// <summary>Bolum temalarinin sesleri: lav kabarmasi, buzda kayma.</summary>
public static partial class Sfx
{
    public static void LavaSurge() => Play(Get("lava", MakeLavaSurge), 0.6f, Random.Range(0.94f, 1.04f));
    public static void PrepareLava() => Get("lava", MakeLavaSurge);

    /// <summary>Buzda kayis: ince, parlak surtunme.</summary>
    public static void IceSlide() => Take("ice", 2, MakeIceSlide, 0.34f, 0.06f);

    /// <summary>Lav: derinden gelen gumburtu, agir kabarciklar ve ustteki kabugun citirtisi.</summary>
    private static float[] MakeLavaSurge()
    {
        SoundLab s = new SoundLab(1.9f, 311)
            .Sweep(0f, 1.5f, 2.4f, 55f, 95f, 0.8f, 0.5f, -0.2f, 0.2f)
            .Sweep(0.1f, 1.4f, 0.5f, 260f, 520f, 0.7f, 0.5f, 0.3f, -0.3f);
        for (int i = 0; i < 13; i++)
        {
            float at = 0.12f + 0.1f * i + 0.04f * s.Rnd(), hz = 95f + 75f * Mathf.Abs(s.Rnd()), g = Mathf.Sin(Mathf.PI * Mathf.Clamp01(at / 1.5f));
            s.Tone(at, 0.16f, 0.5f * g, new[] { 1f, 0.25f, 0.08f }, t => hz * (1f + 5.5f * t), t => Mathf.Min(1f, t / 0.01f) * Mathf.Exp(-t * 22f), 0.7f * s.Rnd());
            s.Burst(at + 0.05f, 0.05f, 0.2f * g, 300f, 2200f, 0.012f, 0.002f, 0.6f * s.Rnd());
        }
        for (int i = 0; i < 16; i++) s.Burst(0.2f + 0.075f * i + 0.03f * s.Rnd(), 0.02f, 0.1f, 1500f, 7000f, 0.003f, 0.0003f, 0.8f * s.Rnd());
        return s.Drive(1.2f).Room(0.2f, 1f, 0.6f, 0.02f).Finish(0.24f, 0.4f);
    }

    /// <summary>Buz: lastigin altinda ezilen kristaller, hafif cam gibi tini.</summary>
    private static float[] MakeIceSlide(int k)
    {
        SoundLab s = new SoundLab(0.8f, (uint)(321 + k))
            .Sweep(0f, 0.55f, 0.9f, 5200f, 2600f, 0.8f, 0.12f, -0.25f, 0.25f)
            .Sweep(0f, 0.45f, 0.3f, 900f, 500f, 0.8f, 0.15f, 0.1f, -0.1f);
        for (int i = 0; i < 16; i++)
        {
            float u = i / 16f, hz = 3100f + 1900f * s.Rnd();
            s.Modes(0.02f + 0.45f * u, 0.07f * (1f - 0.8f * u), new[] { hz, hz * 1.71f }, new[] { 1f, 0.5f }, new[] { 0.06f, 0.035f }, 1f, 0.7f * s.Rnd());
        }
        return s.Room(0.2f, 0.7f, 0.25f, 0.012f).Finish(0.16f, 0.2f);
    }
}
