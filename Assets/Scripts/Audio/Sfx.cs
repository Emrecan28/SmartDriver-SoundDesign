using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kodla uretilen kisa oyun sesleri (dosya gerekmez): araba "pop", engel "tok",
/// surus "whoosh", yildiz "ding", kombo. Ses ayari kapaliysa calmaz.
/// </summary>
public static class Sfx
{
    private const int Rate = 44100;
    private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();

    private static float _lastPopTime = -10f;
    private static int _combo;

    // ---------- disaridan kullanim ----------

    /// <summary>Araba bir adim gitti. Arka arkaya hizli dokunuslarda ses her seferinde biraz incelir (kombo).</summary>
    public static void CarPop()
    {
        float now = Time.unscaledTime;
        _combo = (now - _lastPopTime < 1.4f) ? Mathf.Min(_combo + 1, 7) : 0;
        _lastPopTime = now;
        float pitch = Mathf.Pow(1.0595f, _combo * 2); // her kombo bir ton
        AudioClip slide = SoundBank.Get("foley_puzzle_car_slide_01");   // own recording
        if (slide != null) Play(slide, 0.95f, Random.Range(0.92f, 1.08f) * Mathf.Pow(1.0595f, _combo));
        else Play(Get("pop", MakePop), 0.55f, pitch);
    }

    /// <summary>Araba gidemiyor: kisa, boguk "tok".</summary>
    public static void Blocked()
    {
        // game-audio final: 3 bump variations (random clip + random pitch)
        AudioClip bump = SoundBank.Get("foley_puzzle_car_bump_0" + Random.Range(1, 4));
        if (bump != null) Play(bump, 0.95f, Random.Range(0.92f, 1.08f));
        else Play(Get("thud", MakeThud), 0.5f, Random.Range(0.95f, 1.05f));
    }

    /// <summary>Duvara / kaldirima dayandi: boguk, alcak "donk" (araba carpmasindan farkli).</summary>
    public static void WallHit() => Play(Get("wall", MakeWallHit), 0.75f, Random.Range(0.94f, 1.04f));

    /// <summary>Kus civiltisi (kuslara dokununca).</summary>
    public static void Chirp() => Play(Get("chirp", MakeChirp), 0.4f, Random.Range(0.92f, 1.12f));

    /// <summary>Balon patladi.</summary>
    public static void BalloonPop() => Play(Get("bpop", MakeBalloonPop), 0.7f, Random.Range(0.95f, 1.05f));

    /// <summary>Oyuncu surmeye basladi.</summary>
    public static void Whoosh() => Play(Get("whoosh", MakeWhoosh), 0.32f, Random.Range(0.92f, 1.08f));

    /// <summary>Yildiz kazanildi; index 0,1,2 icin giderek ince.</summary>
    public static void Star(int index) => Play(Get("ding", MakeDing), 0.5f, Mathf.Pow(1.0595f, index * 4));

    /// <summary>Konfeti / kutlama patlamasi.</summary>
    public static void Celebrate() => Play(Get("chime", MakeChime), 0.45f, 1f);

    /// <summary>Saat tik-taki (sure azalirken). tock: daha kalin ikinci vurus.</summary>
    public static void ClockTick(bool tock, float volume) =>
        Play(tock ? Get("tock", MakeTock) : Get("tick", MakeTick), volume, Random.Range(0.98f, 1.02f));

    /// <summary>Kaybetme muzigi: oyuna ozel, kodla uretilen kisa ve sevimli melodi.</summary>
    public static AudioClip LoseJingleClip => Get("lose_jingle", MakeLoseJingle);

    // ---------- calma ----------

    private static void Play(AudioClip clip, float volume, float pitch)
    {
        if (clip == null || !GameSettings.Sound) return;
        SfxPlayer.Instance.Play(clip, volume, pitch);
    }

    private static AudioClip Get(string name, System.Func<float[]> make)
    {
        if (Clips.TryGetValue(name, out AudioClip c) && c != null) return c;
        float[] data = make();
        c = AudioClip.Create("sfx_" + name, data.Length, 1, Rate, false);
        c.SetData(data, 0);
        Clips[name] = c;
        return c;
    }

    // ---------- ses uretimi ----------

    private static float[] Buffer(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];

    /// <summary>Yuvarlak, sevimli "pop": hizla yukselen sinus + hafif ust ton.</summary>
    private static float[] MakePop()
    {
        float[] d = Buffer(0.11f);
        double phase = 0;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float u = t / 0.11f;
            float f = Mathf.Lerp(420f, 900f, Mathf.Sqrt(u));
            phase += 2 * Mathf.PI * f / Rate;
            float env = Mathf.Min(1f, t * 400f) * Mathf.Exp(-u * 4.5f);
            d[i] = (float)(System.Math.Sin(phase) * 0.8 + System.Math.Sin(phase * 2) * 0.15) * env;
        }
        return d;
    }

    private static float[] MakeThud()
    {
        float[] d = Buffer(0.12f);
        double phase = 0;
        System.Random rnd = new System.Random(7);
        float noise = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float u = t / 0.12f;
            float f = Mathf.Lerp(170f, 70f, u);
            phase += 2 * Mathf.PI * f / Rate;
            noise = noise * 0.85f + (float)(rnd.NextDouble() * 2 - 1) * 0.15f; // yumusatilmis gurultu
            float env = Mathf.Min(1f, t * 600f) * Mathf.Exp(-u * 6f);
            d[i] = ((float)System.Math.Sin(phase) * 0.8f + noise * 0.5f) * env;
        }
        return d;
    }

    /// <summary>Lastik + beton: kisa tik, alcak gumburtu ve hafif kum hisirtisi.</summary>
    private static float[] MakeWallHit()
    {
        const float len = 0.2f;
        float[] d = Buffer(len);
        double phase = 0;
        System.Random rnd = new System.Random(23);
        float lp = 0f, hp = 0f, prev = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float u = t / len;
            // alcak gumburtu: 120 Hz'den 48 Hz'e hizla duser
            float f = Mathf.Lerp(48f, 120f, Mathf.Exp(-t * 35f));
            phase += 2 * Mathf.PI * f / Rate;
            float body = (float)System.Math.Sin(phase) * Mathf.Min(1f, t * 900f) * Mathf.Exp(-u * 7f);
            // ilk anda sert "tik" (yuksek geciren gurultu)
            float n = (float)(rnd.NextDouble() * 2 - 1);
            hp = 0.6f * (hp + n - prev);
            prev = n;
            float click = hp * Mathf.Exp(-t * 260f) * 0.6f;
            // kisa kum/beton hisirtisi (alcak geciren gurultu)
            lp += (n - lp) * 0.08f;
            float grit = lp * Mathf.Exp(-t * 28f) * 1.3f;
            d[i] = Mathf.Clamp(body * 0.95f + click + grit, -1f, 1f);
        }
        return d;
    }

    /// <summary>Iki kisa, yukari kayan "cik-cik".</summary>
    private static float[] MakeChirp()
    {
        const float len = 0.26f;
        float[] d = Buffer(len);
        for (int k = 0; k < 2; k++)
        {
            int start = Mathf.RoundToInt(k * 0.12f * Rate);
            double phase = 0;
            for (int i = start; i < d.Length; i++)
            {
                float t = (i - start) / (float)Rate;
                if (t > 0.09f) break;
                float u = t / 0.09f;
                float f = Mathf.Lerp(2600f, 4200f, u) + Mathf.Sin(t * 2 * Mathf.PI * 60f) * 180f;
                phase += 2 * Mathf.PI * f / Rate;
                float env = Mathf.Sin(u * Mathf.PI);
                d[i] += (float)System.Math.Sin(phase) * env * 0.55f;
            }
        }
        return d;
    }

    /// <summary>Kisa, parlak patlama: gurultu + hizla dusen ton.</summary>
    private static float[] MakeBalloonPop()
    {
        const float len = 0.14f;
        float[] d = Buffer(len);
        System.Random rnd = new System.Random(31);
        double phase = 0;
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)(rnd.NextDouble() * 2 - 1);
            lp += (n - lp) * 0.45f;
            float f = Mathf.Lerp(180f, 900f, Mathf.Exp(-t * 40f));
            phase += 2 * Mathf.PI * f / Rate;
            float env = Mathf.Min(1f, t * 3000f) * Mathf.Exp(-t * 38f);
            d[i] = Mathf.Clamp((lp * 0.9f + (float)System.Math.Sin(phase) * 0.35f) * env, -1f, 1f);
        }
        return d;
    }

    private static float[] MakeWhoosh()
    {
        float[] d = Buffer(0.32f);
        System.Random rnd = new System.Random(11);
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float u = i / (float)d.Length;
            float cutoff = Mathf.Lerp(0.04f, 0.35f, Mathf.Sin(u * Mathf.PI)); // filtre acilip kapanir
            float n = (float)(rnd.NextDouble() * 2 - 1);
            lp += (n - lp) * cutoff;
            float env = Mathf.Sin(u * Mathf.PI);
            d[i] = lp * env * 0.9f;
        }
        return d;
    }

    /// <summary>Parlak "ding": birkac harmonik, uzun sonumlu.</summary>
    private static float[] MakeDing()
    {
        float[] d = Buffer(0.5f);
        float f = 1046.5f; // C6
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Min(1f, t * 800f) * Mathf.Exp(-t * 7f);
            float s = Mathf.Sin(2 * Mathf.PI * f * t) * 0.6f
                    + Mathf.Sin(2 * Mathf.PI * f * 2.01f * t) * 0.25f * Mathf.Exp(-t * 10f)
                    + Mathf.Sin(2 * Mathf.PI * f * 3f * t) * 0.1f * Mathf.Exp(-t * 14f);
            d[i] = s * env;
        }
        return d;
    }

    /// <summary>Kisa yukselen arpej (C-E-G-C).</summary>
    private static float[] MakeChime()
    {
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
        const float step = 0.075f;
        float[] d = Buffer(step * notes.Length + 0.45f);
        for (int n = 0; n < notes.Length; n++)
        {
            int start = Mathf.RoundToInt(n * step * Rate);
            for (int i = start; i < d.Length; i++)
            {
                float t = (i - start) / (float)Rate;
                float env = Mathf.Min(1f, t * 700f) * Mathf.Exp(-t * 6f);
                d[i] += (Mathf.Sin(2 * Mathf.PI * notes[n] * t) * 0.5f + Mathf.Sin(4 * Mathf.PI * notes[n] * t) * 0.12f) * env * 0.6f;
            }
        }
        return d;
    }

    // ---------- saat ----------

    private static float[] MakeTick() => ClockClick(3100f, 0.05f, 11);
    private static float[] MakeTock() => ClockClick(2050f, 0.065f, 23);

    private static float[] ClockClick(float freq, float len, int seed)
    {
        float[] d = Buffer(len);
        System.Random r = new System.Random(seed);
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float n = (float)(r.NextDouble() * 2.0 - 1.0);
            lp += (n - lp) * 0.5f;
            float click = (n - lp) * Mathf.Exp(-t * 900f) * 0.9f;
            float body = Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * 95f) * 0.55f
                       + Mathf.Sin(2f * Mathf.PI * freq * 1.53f * t) * Mathf.Exp(-t * 160f) * 0.25f
                       + Mathf.Sin(2f * Mathf.PI * freq * 0.5f * t) * Mathf.Exp(-t * 70f) * 0.2f;
            d[i] = (click + body) * 0.8f;
        }
        return d;
    }

    // ---------- kaybetme muzigi ----------
    // Asagi inen marimba arpeji (G-E-C-A), arkasindan yumusak Re minor akor ve kayarak inen "wa-a-a" tonu,
    // sonda minik bir "plink". Tamamen kodla uretilir (dosya / lisans yok).

    private static float[] MakeLoseJingle()
    {
        float[] d = Buffer(3.0f);
        Marimba(d, 0.00f, 79, 0.55f, 0.50f);
        Marimba(d, 0.17f, 76, 0.55f, 0.50f);
        Marimba(d, 0.34f, 72, 0.55f, 0.52f);
        Marimba(d, 0.51f, 69, 0.95f, 0.58f);
        Marimba(d, 0.98f, 62, 1.7f, 0.24f);
        Marimba(d, 0.98f, 65, 1.7f, 0.22f);
        Marimba(d, 1.00f, 69, 1.7f, 0.20f);
        Bass(d, 0.98f, 50, 1.6f, 0.45f);
        Wobble(d, 0.95f, 1.15f, 65f, 57.5f, 0.36f);
        Marimba(d, 2.25f, 93, 0.6f, 0.16f);
        Echo(d, 0.113f, 0.26f);
        Echo(d, 0.171f, 0.18f);
        float peak = 0.0001f;
        for (int i = 0; i < d.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(d[i]));
        float k = 0.85f / peak;
        int fade = Rate / 5;
        for (int i = 0; i < d.Length; i++)
        {
            float g = i > d.Length - fade ? (d.Length - i) / (float)fade : 1f;
            d[i] *= k * g;
        }
        return d;
    }

    private static float Hz(float midi) => 440f * Mathf.Pow(2f, (midi - 69f) / 12f);

    private static void Marimba(float[] d, float start, float midi, float dur, float amp)
    {
        float f = Hz(midi);
        int s0 = (int)(start * Rate), n = (int)(dur * Rate);
        for (int i = 0; i < n && s0 + i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float env = (1f - Mathf.Exp(-t * 400f)) * Mathf.Exp(-t * 5.5f);
            float w = 2f * Mathf.PI * f * t;
            float v = Mathf.Sin(w) + 0.35f * Mathf.Sin(w * 4f) * Mathf.Exp(-t * 30f) + 0.12f * Mathf.Sin(w * 9.8f) * Mathf.Exp(-t * 60f);
            d[s0 + i] += v * env * amp;
        }
    }

    private static void Bass(float[] d, float start, float midi, float dur, float amp)
    {
        float f = Hz(midi);
        int s0 = (int)(start * Rate), n = (int)(dur * Rate);
        for (int i = 0; i < n && s0 + i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Clamp01(t / 0.012f) * Mathf.Exp(-t * 2.4f);
            float w = 2f * Mathf.PI * f * t;
            d[s0 + i] += (Mathf.Sin(w) + 0.3f * Mathf.Sin(w * 2f)) * env * amp;
        }
    }

    /// <summary>Kayarak inen, titreyen yumusak kare dalga (sonen balon gibi "wa-a-a").</summary>
    private static void Wobble(float[] d, float start, float dur, float fromMidi, float toMidi, float amp)
    {
        int s0 = (int)(start * Rate), n = (int)(dur * Rate);
        double ph = 0;
        for (int i = 0; i < n && s0 + i < d.Length; i++)
        {
            float t = i / (float)Rate;
            float u = t / dur;
            float m = Mathf.Lerp(fromMidi, toMidi, u * u * (3f - 2f * u));
            float f = Hz(m) * (1f + 0.022f * Mathf.Sin(2f * Mathf.PI * 5.5f * t) * Mathf.Clamp01(u * 3f));
            ph += 2.0 * System.Math.PI * f / Rate;
            float x = (float)ph;
            float bright = Mathf.Lerp(1f, 0.25f, u);
            float v = Mathf.Sin(x) + bright * 0.33f * Mathf.Sin(3f * x) + bright * bright * 0.16f * Mathf.Sin(5f * x);
            float env = Mathf.Clamp01(t / 0.03f) * (u < 0.65f ? 1f : Mathf.Max(0f, 1f - (u - 0.65f) / 0.35f));
            d[s0 + i] += v * env * amp;
        }
    }

    private static void Echo(float[] d, float delay, float gain)
    {
        int k = (int)(delay * Rate);
        for (int i = k; i < d.Length; i++) d[i] += d[i - k] * gain;
    }
}
