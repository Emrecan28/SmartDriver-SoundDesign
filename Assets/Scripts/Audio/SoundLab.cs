using UnityEngine;

/// <summary>
/// Oyunun ses atolyesi: kisa seslerin hepsi buradaki parcalardan kurulur, dosya gerekmez.
///  - Modes: vurulan cisim (ahsap, metal, cam). Her cisim kendi titresim oranlariyla calar.
///  - Burst / Sweep: hava, su, kum, lastik. Sol ve sag kanal ayri gurultu kullanir, ses genis duyulur.
///  - Tone: korna, siren, motor gibi surekli sesler. Harmonikler 16 kHz ustunde kesilir (cizirti olmaz).
///  - Room: kisa oda yankisi. Finish: alt gurultuyu temizler, tepeleri yumusatir, seviyeyi esitler.
/// </summary>
public sealed class SoundLab
{
    public const int Rate = 44100;
    private const float Tau = 6.2831853f;

    public readonly float[] L, R;
    public readonly int N;
    private uint _s;

    public SoundLab(float seconds, uint seed)
    {
        N = Mathf.CeilToInt(seconds * Rate);
        L = new float[N];
        R = new float[N];
        _s = seed * 2654435761u + 12345u;
        if (_s == 0) _s = 1;
    }

    /// <summary>-1..1 gurultu.</summary>
    public float Rnd()
    {
        _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5;
        return (_s & 0xFFFFFF) / 8388608f - 1f;
    }

    private float Near(float v, float by) => v * (1f + by * Rnd());

    /// <summary>Durum degiskenli filtre: ayni anda alcak, bant ve yuksek geciren cikis; hizli frekans degisiminde kararli.</summary>
    public struct Svf
    {
        private float _a, _b, _g, _k, _d;
        public float Low, Band, High;

        public void Set(float hz, float q, float rate)
        {
            _g = Mathf.Tan(Mathf.PI * Mathf.Clamp(hz, 10f, rate * 0.45f) / rate);
            _k = 1f / Mathf.Max(0.3f, q);
            _d = 1f / (1f + _g * (_g + _k));
        }

        public void Tick(float x)
        {
            High = (x - (_g + _k) * _a - _b) * _d;
            Band = _g * High + _a;
            _a = _g * High + Band;
            Low = _g * Band + _b;
            _b = _g * Band + Low;
            if (_a < 1e-15f && _a > -1e-15f) _a = 0f;
            if (_b < 1e-15f && _b > -1e-15f) _b = 0f;
        }
    }

    // ------------------------------------------------------------------ vurulan cisim
    /// <summary>
    /// Vurulan cisim. f: titresim frekanslari, a: gucleri, d: 60 dB sonme sureleri (sn). wide: titresimler iki kanala ne kadar yayilir.
    /// </summary>
    public SoundLab Modes(float at, float amp, float[] f, float[] a, float[] d, float pitch = 1f, float pan = 0f, float wide = 0.35f, float attack = 0.0006f)
    {
        int s0 = (int)(at * Rate);
        for (int k = 0; k < f.Length; k++)
        {
            float hz = Near(f[k] * pitch, 0.0015f);
            if (hz > 17000f) continue;
            float w = Tau * hz / Rate, r = Mathf.Exp(-6.9078f / (d[k] * Rate));
            float p = Mathf.Clamp(pan + wide * ((k & 1) == 0 ? -0.5f : 0.5f) * Mathf.Min(1f, k), -1f, 1f);
            float gl = amp * a[k] * Mathf.Sqrt(0.5f * (1f - p)) * 1.414f, gr = amp * a[k] * Mathf.Sqrt(0.5f * (1f + p)) * 1.414f;
            float c = 2f * Mathf.Cos(w) * r, r2 = r * r, y1 = 0f, y2 = -Mathf.Sin(w) / r;
            int n = Mathf.Min(N - s0, (int)(d[k] * 1.3f * Rate) + 64);
            float at1 = Mathf.Exp(-1f / (attack * Rate)), e = 1f;
            for (int i = 0; i < n; i++)
            {
                float y = c * y1 - r2 * y2;
                y2 = y1; y1 = y;
                e *= at1;
                float v = y * (1f - e);
                L[s0 + i] += v * gl;
                R[s0 + i] += v * gr;
            }
        }
        return this;
    }

    private static readonly float[] BarF = { 1f, 3.93f, 9.4f }, BarA = { 1f, 0.32f, 0.11f };
    private static readonly float[] BellF = { 1f, 2f, 2.756f, 5.404f, 8.93f }, BellA = { 1f, 0.12f, 0.42f, 0.2f, 0.07f };

    /// <summary>Marimba: sicak ahsap nota.</summary>
    public SoundLab Marimba(float at, float midi, float amp, float ring = 0.7f, float pan = 0f)
    {
        Modes(at, amp, BarF, BarA, new[] { ring, ring * 0.22f, ring * 0.07f }, Hz(midi), pan);
        return Burst(at, 0.012f, amp * 0.25f, 900f, 5200f, 0.006f, 0.0004f, pan);
    }

    /// <summary>Glockenspiel: parlak metal nota.</summary>
    public SoundLab Bell(float at, float midi, float amp, float ring = 1.3f, float pan = 0f)
    {
        Modes(at, amp, BellF, BellA, new[] { ring, ring * 0.7f, ring * 0.45f, ring * 0.22f, ring * 0.1f }, Hz(midi), pan, 0.5f);
        return Burst(at, 0.006f, amp * 0.18f, 5000f, 15000f, 0.003f, 0.0002f, pan);
    }

    /// <summary>Tel cekme (pizzicato): geciktirme hattinda sonen tel.</summary>
    public SoundLab Pluck(float at, float midi, float amp, float ring = 0.6f, float bright = 0.5f, float pan = 0f)
    {
        float len = Rate / Hz(midi) - 0.5f;
        int m = (int)len;
        float frac = len - m, lp = 0f, fb = Mathf.Exp(-6.9078f * len / (ring * Rate));
        float[] d = new float[m + 2];
        for (int i = 0; i < d.Length; i++) { lp += (Rnd() - lp) * Mathf.Lerp(0.15f, 0.9f, bright); d[i] = lp; }
        // tel ortalama etrafinda titresin (alt kayma olmasin)
        float mean = 0f;
        for (int i = 0; i < d.Length; i++) mean += d[i] / d.Length;
        for (int i = 0; i < d.Length; i++) d[i] -= mean;
        int s0 = (int)(at * Rate), n = Mathf.Min(N - s0, (int)(ring * 1.3f * Rate)), w = 0;
        float prev = 0f, gl = amp * Mathf.Sqrt(1f - pan), gr = amp * Mathf.Sqrt(1f + pan);
        for (int i = 0; i < n; i++)
        {
            int a = (w + d.Length - m) % d.Length, b = (a + d.Length - 1) % d.Length;
            float y = d[a] * (1f - frac) + d[b] * frac;
            d[w] = (y + prev) * 0.5f * fb;
            prev = y;
            w = (w + 1) % d.Length;
            float e = Mathf.Min(1f, i / 40f);
            L[s0 + i] += y * gl * e;
            R[s0 + i] += y * gr * e;
        }
        return this;
    }

    // ------------------------------------------------------------------ hava, su, surtunme
    /// <summary>Kisa gurultu: lo..hi Hz arasi, decay sn'de 1/e'ye iner. mono 0 = iki kanal bagimsiz, 1 = ortada.</summary>
    public SoundLab Burst(float at, float dur, float amp, float lo, float hi, float decay, float attack = 0.001f, float pan = 0f, float mono = 0.5f)
    {
        int s0 = (int)(at * Rate), n = Mathf.Min(N - s0, (int)(dur * Rate));
        Svf hl = default, hr = default, ll = default, lr = default;
        hl.Set(lo, 0.7f, Rate); hr.Set(lo, 0.7f, Rate); ll.Set(hi, 0.7f, Rate); lr.Set(hi, 0.7f, Rate);
        float gl = amp * Mathf.Sqrt(1f - pan), gr = amp * Mathf.Sqrt(1f + pan);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, c = Rnd() * mono, u = 1f - mono;
            hl.Tick(c + Rnd() * u); hr.Tick(c + Rnd() * u);
            ll.Tick(hl.High); lr.Tick(hr.High);
            float e = Mathf.Min(1f, t / attack) * Mathf.Exp(-t / decay) * Mathf.Min(1f, (n - i) / 200f);
            L[s0 + i] += ll.Low * e * gl;
            R[s0 + i] += lr.Low * e * gr;
        }
        return this;
    }

    /// <summary>Suzulen hava: bant geciren gurultu f0'dan f1'e kayar (tepe: peak 0..1 aninda), pan soldan saga gider.</summary>
    public SoundLab Sweep(float at, float dur, float amp, float f0, float f1, float q, float peak, float pan0, float pan1)
    {
        int s0 = (int)(at * Rate), n = Mathf.Min(N - s0, (int)(dur * Rate));
        Svf fl = default, fr = default;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            if ((i & 15) == 0) { float hz = f0 * Mathf.Pow(f1 / f0, u); fl.Set(hz, q, Rate); fr.Set(hz * 1.07f, q, Rate); }
            float c = Rnd() * 0.4f;
            fl.Tick(c + Rnd() * 0.6f); fr.Tick(c + Rnd() * 0.6f);
            float e = u < peak ? Mathf.Sin(u / peak * Mathf.PI * 0.5f) : Mathf.Cos((u - peak) / (1f - peak) * Mathf.PI * 0.5f);
            e *= e * amp;
            float p = Mathf.Lerp(pan0, pan1, u);
            L[s0 + i] += fl.Band * e * Mathf.Sqrt(1f - p);
            R[s0 + i] += fr.Band * e * Mathf.Sqrt(1f + p);
        }
        return this;
    }

    // ------------------------------------------------------------------ surekli ton
    /// <summary>Harmonik ton: hz(t) ve env(t) disaridan; h: harmonik gucleri. detune: ikinci kanalin yarim ton cinsinden farki.</summary>
    public SoundLab Tone(float at, float dur, float amp, float[] h, System.Func<float, float> hz, System.Func<float, float> env, float pan = 0f, float detune = 0f)
    {
        int s0 = (int)(at * Rate), n = Mathf.Min(N - s0, (int)(dur * Rate));
        double pl = 0.0, pr = 0.0;
        float dt = Mathf.Pow(2f, detune / 12f), gl = amp * Mathf.Sqrt(1f - pan), gr = amp * Mathf.Sqrt(1f + pan);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, f = hz(t), e = env(t), a = 0f, b = 0f;
            pl += f / Rate; pr += f * dt / Rate;
            float x = (float)(pl % 1.0) * Tau, y = (float)(pr % 1.0) * Tau;
            // sin(kx) bir oncekinden bulunur (30 harmonik icin 60 yerine 4 trigonometri)
            double cx = 2.0 * System.Math.Cos(x), cy = 2.0 * System.Math.Cos(y), sx = System.Math.Sin(x), sy = System.Math.Sin(y), px = 0.0, py = 0.0;
            for (int k = 0; k < h.Length; k++)
            {
                if (f * (k + 1) > 16000f) break;
                a += h[k] * (float)sx;
                b += h[k] * (float)sy;
                double nx = cx * sx - px, ny = cy * sy - py;
                px = sx; sx = nx; py = sy; sy = ny;
            }
            // iki ses iki kanala da karisir: tek hoparlorlu telefonda birbirini sondurmez
            L[s0 + i] += (a * 0.72f + b * 0.28f) * e * gl;
            R[s0 + i] += (b * 0.72f + a * 0.28f) * e * gr;
        }
        return this;
    }

    /// <summary>
    /// Asfaltta kayan lastik: kaucuk saniyede ~1000 kez tutunup birakir. Perde kucuk kucuk oynar, uzerine asfalt hisirtisi biner.
    /// </summary>
    public SoundLab Squeal(float at, float dur, float amp, float hz, System.Func<float, float> env, float hiss = 0.35f)
    {
        int s0 = (int)(at * Rate), n = Mathf.Min(N - s0, (int)(dur * Rate));
        for (int v = 0; v < 3; v++)      // uc tekerlek: birbirine yakin ama ayni olmayan perdeler
        {
            float f = hz * (v == 0 ? 1f : v == 1 ? 1.083f : 0.914f), g = amp * (v == 0 ? 0.55f : 0.36f), wob = 0f, wob2 = 0f, am = 0f;
            float p = v == 0 ? 0f : v == 1 ? -0.6f : 0.6f, gl = g * Mathf.Sqrt(1f - p), gr = g * Mathf.Sqrt(1f + p);
            double ph = v * 0.37;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, r = Rnd();
                wob += (r - wob) * 0.0012f; wob2 += (r - wob2) * 0.02f; am += (Rnd() - am) * 0.004f;
                ph += f * (1f + wob * 1.5f + wob2 * 0.22f) / Rate;
                float x = (float)(ph % 1.0) * Tau;
                float s = Mathf.Sin(x) + 0.5f * Mathf.Sin(2f * x + 0.6f) + 0.3f * Mathf.Sin(3f * x + 1.1f) + 0.17f * Mathf.Sin(4f * x) + 0.09f * Mathf.Sin(6f * x);
                float e = env(t) * Mathf.Clamp(0.75f + am * 7f, 0.2f, 1.4f);
                L[s0 + i] += s * e * gl;
                R[s0 + i] += s * e * gr;
            }
        }
        Svf a = default, b = default;
        a.Set(3200f, 0.6f, Rate); b.Set(3500f, 0.6f, Rate);
        for (int i = 0; i < n; i++)
        {
            float e = env(i / (float)Rate) * amp * hiss;
            a.Tick(Rnd()); b.Tick(Rnd());
            L[s0 + i] += a.Band * e;
            R[s0 + i] += b.Band * e;
        }
        return this;
    }

    // ------------------------------------------------------------------ mekan ve bitis
    private static readonly int[] Comb = { 1116, 1277, 1422, 1617 }, Pass = { 556, 341 };

    /// <summary>Yanki: size 0.3 (kucuk oda) .. 1 (hangar), damp 0..1 tizlerin duvarda sonmesi.</summary>
    public SoundLab Room(float mix, float size = 0.5f, float damp = 0.45f, float pre = 0.006f)
    {
        float[] send = new float[N];
        int pd = (int)(pre * Rate);
        for (int i = pd; i < N; i++) send[i] = (L[i - pd] + R[i - pd]) * 0.5f;
        Wet(L, send, 0, mix, size, damp);
        Wet(R, send, 23, mix, size, damp);
        return this;
    }

    private void Wet(float[] ch, float[] x, int spread, float mix, float size, float damp)
    {
        float[] w = new float[N];
        float scale = 0.45f + 0.75f * size, fb = 0.62f + 0.26f * size;
        for (int k = 0; k < Comb.Length; k++)
        {
            float[] d = new float[(int)((Comb[k] + spread) * scale)];
            int p = 0;
            float lp = 0f;
            for (int i = 0; i < N; i++)
            {
                float y = d[p];
                lp += (y - lp) * (1f - damp * 0.8f);
                d[p] = x[i] + lp * fb;
                if (++p == d.Length) p = 0;
                w[i] += y * 0.25f;
            }
        }
        for (int k = 0; k < Pass.Length; k++)
        {
            float[] d = new float[(int)((Pass[k] + spread) * scale)];
            int p = 0;
            for (int i = 0; i < N; i++)
            {
                float y = d[p], v = w[i] + y * 0.5f;
                d[p] = v;
                w[i] = y - v * 0.5f;
                if (++p == d.Length) p = 0;
            }
        }
        Svf hp = default;
        hp.Set(220f, 0.7f, Rate);       // yankida bas ugultusu birikmesin
        for (int i = 0; i < N; i++) { hp.Tick(w[i]); ch[i] += hp.High * mix; }
    }

    /// <summary>Uzak duvardan tek yansima (sokak, liman).</summary>
    public SoundLab Slap(float delay, float gain, float cutHz = 2500f)
    {
        int k = (int)(delay * Rate);
        float a = 1f - Mathf.Exp(-Tau * cutHz / Rate), l = 0f, r = 0f;
        float[] sl = (float[])L.Clone(), sr = (float[])R.Clone();
        for (int i = k; i < N; i++)
        {
            l += (sr[i - k] - l) * a; r += (sl[i - k] - r) * a;      // karsi kanaldan doner: genislik
            L[i] += l * gain; R[i] += r * gain;
        }
        return this;
    }

    /// <summary>Doygunluk: sesi sikilastirir (metal, motor, patlama).</summary>
    public SoundLab Drive(float k)
    {
        for (int i = 0; i < N; i++) { L[i] = (float)System.Math.Tanh(L[i] * k); R[i] = (float)System.Math.Tanh(R[i] * k); }
        return this;
    }

    /// <summary>
    /// Bitis: 30 Hz alti temizlenir, en gurultulu 50 ms'lik parca hedef seviyeye (level) getirilir, tepeler yumusak sinirlanir,
    /// son `fade` saniyede sessizlige iner. Donus: sol / sag sirali ornekler.
    /// </summary>
    public float[] Finish(float level = 0.25f, float fade = 0.03f)
    {
        Clean();
        float top = 0f;
        for (int i = 0; i < N; i++) top = Mathf.Max(top, Mathf.Max(Mathf.Abs(L[i]), Mathf.Abs(R[i])));
        float g = Mathf.Min(level / Mathf.Max(1e-5f, Loudest()), 0.95f / Mathf.Max(1e-5f, top));      // kisa darbeler ezilmesin
        int nf = Mathf.Max(1, (int)(fade * Rate));
        float[] o = new float[N * 2];
        for (int i = 0; i < N; i++)
        {
            float e = Mathf.Min(1f, i / 24f) * Mathf.Min(1f, (N - 1 - i) / (float)nf);
            o[i * 2] = Soft(L[i] * g) * e;
            o[i * 2 + 1] = Soft(R[i] * g) * e;
        }
        return o;
    }

    /// <summary>Kesintisiz dongu: sondaki `cross` saniye basa karistirilir, ek yeri duyulmaz. tonal: iki uc ayni fazda (tonlu ses).</summary>
    public float[] FinishLoop(float level = 0.25f, float cross = 0.25f, bool tonal = false)
    {
        Clean();
        float g = level / Mathf.Max(1e-5f, Loudest());
        int c = (int)(cross * Rate), n = N - c;
        float[] o = new float[n * 2];
        for (int i = 0; i < n; i++)
        {
            float l = L[i], r = R[i];
            if (i < c)
            {
                float v = i / (float)c, u = v * Mathf.PI * 0.5f, a = tonal ? v : Mathf.Sin(u), b = tonal ? 1f - v : Mathf.Cos(u);
                l = l * a + L[n + i] * b; r = r * a + R[n + i] * b;
            }
            o[i * 2] = Soft(l * g);
            o[i * 2 + 1] = Soft(r * g);
        }
        return o;
    }

    private void Clean()
    {
        Svf a = default, b = default;
        a.Set(30f, 0.7f, Rate); b.Set(30f, 0.7f, Rate);
        for (int i = 0; i < N; i++) { a.Tick(L[i]); b.Tick(R[i]); L[i] = a.High; R[i] = b.High; }
        // telefon hoparloru 200 Hz altini veremez: bas biraz kisilir, yer orta frekanslara kalir
        a.Set(170f, 0.55f, Rate); b.Set(170f, 0.55f, Rate);
        for (int i = 0; i < N; i++) { a.Tick(L[i]); b.Tick(R[i]); L[i] -= a.Low * 0.5f; R[i] -= b.Low * 0.5f; }
    }

    private float Loudest()
    {
        int w = Rate / 20;
        float best = 0f;
        // seviye, telefonda duyulan kisma (200 Hz ustu) gore olculur
        Svf a = default, b = default;
        a.Set(200f, 0.7f, Rate); b.Set(200f, 0.7f, Rate);
        float[] p = new float[N];
        for (int i = 0; i < N; i++) { a.Tick(L[i]); b.Tick(R[i]); p[i] = 0.8f * (a.High * a.High + b.High * b.High) + 0.2f * (L[i] * L[i] + R[i] * R[i]); }
        for (int s = 0; s < N; s += w / 2)
        {
            float e = 0f;
            int m = Mathf.Min(N, s + w);
            for (int i = s; i < m; i++) e += p[i];
            best = Mathf.Max(best, e / (2f * w));
        }
        return Mathf.Sqrt(best);
    }

    /// <summary>0.7'ye kadar dokunmaz, ustunu 0.98'e dogru yumusatir.</summary>
    public static float Soft(float x)
    {
        float a = x < 0f ? -x : x;
        if (a <= 0.7f) return x;
        float y = 0.7f + 0.28f * (float)System.Math.Tanh((a - 0.7f) / 0.28f);
        return x < 0f ? -y : y;
    }

    public static float Hz(float midi) => 440f * Mathf.Pow(2f, (midi - 69f) / 12f);
}
