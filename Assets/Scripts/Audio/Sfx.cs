using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyunun kisa sesleri. Hepsi SoundLab ile acilista bir kez kurulur (dosya yok): stereo, oda yankili, seviyeleri esit.
/// Ayni ses art arda calarken her seferinde baska bir kopyasi ve cok az farkli perdesi secilir; makine gibi tekrar etmez.
/// Ses ayari kapaliysa calmaz.
/// </summary>
public static partial class Sfx
{
    private const int Rate = SoundLab.Rate;
    private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
    private static readonly Dictionary<string, int> LastTake = new Dictionary<string, int>();

    private static float _lastPopTime = -10f;
    private static int _combo;

    // ---------- disaridan kullanim ----------

    // besli dizi (Do Re Mi Sol La): kombo hangi noktada kesilirse kesilsin kulaga hos gelir
    private static readonly int[] Penta = { 0, 2, 4, 7, 9, 12, 14, 16 };

    /// <summary>Araba bir adim gitti. Arka arkaya hizli hamlelerde ses hafifce yukselir (kombo).</summary>
    public static void CarPop(Vector3? at = null)
    {
        float now = Time.unscaledTime;
        _combo = (now - _lastPopTime < 1.4f) ? Mathf.Min(_combo + 1, 7) : 0;
        _lastPopTime = now;
        // game-audio final: own recording (2 variations) with the game's soft "pop" underneath
        AudioClip slide = SoundBank.Get("foley_puzzle_car_slide_0" + Random.Range(1, 3));
        if (slide != null) Play(slide, 0.42f, Random.Range(0.94f, 1.06f) * Mathf.Pow(1.03f, _combo), at);
        Play(Get("pop", MakePop), slide != null ? 0.3f : 0.6f, Semi(Penta[_combo]), at);
    }

    /// <summary>Araba gidemiyor: tampona yumusak, tok degme (3 kopya + rastgele perde).</summary>
    public static void Blocked(Vector3? at = null)
    {
        AudioClip bump = SoundBank.Get("foley_puzzle_car_bump_0" + Random.Range(1, 4));
        if (bump != null) Play(bump, 0.55f, Random.Range(0.94f, 1.06f), at);
        else Take("thud", 3, MakeThud, 0.6f, 0.04f);
    }

    /// <summary>Duvara / kaldirima dayandi: lastik + beton.</summary>
    public static void WallHit(Vector3? at = null) => Take("wall", 3, MakeWallHit, 0.7f, 0.05f, at);

    /// <summary>Kus civiltisi (kuslara dokununca).</summary>
    public static void Chirp() => Take("chirp", 3, MakeChirp, 0.4f, 0.08f);

    /// <summary>Balon patladi.</summary>
    public static void BalloonPop() => Take("bpop", 2, MakeBalloonPop, 0.75f, 0.06f);

    /// <summary>Oyuncu surmeye basladi.</summary>
    public static void Whoosh() => Take("whoosh", 3, MakeWhoosh, 0.42f, 0.06f);

    /// <summary>Yildiz kazanildi; index 0,1,2 icin giderek ince (Do - Mi - Sol).</summary>
    public static void Star(int index) => Play(Get("ding", MakeDing), 0.6f, Semi(index == 0 ? 0 : index == 1 ? 4 : 7));

    /// <summary>Can sesiyle tek nota (yarim ton olarak); kutlama arpejleri icin.</summary>
    public static void Note(int semitone, float volume) => Play(Get("note", MakeNote), volume, Semi(semitone));

    /// <summary>Konfeti / kutlama.</summary>
    public static void Celebrate() => Play(Get("chime", MakeChime), 0.6f, 1f);

    /// <summary>Ambulans sireni (iki tonlu, sonunda soner).</summary>
    public static void Siren() => Play(Get("siren", MakeSiren), 0.4f, 1f);

    /// <summary>Zor bolum girisi: buyuk davul + dizi halinde teller.</summary>
    public static void ToughIntro() => Play(Get("tough", MakeToughIntro), 0.65f, 1f);

    /// <summary>Saat tik-taki (sure azalirken). tock: daha kalin ikinci vurus.</summary>
    public static void ClockTick(bool tock, float volume) =>
        Play(tock ? Get("tock", MakeTock) : Get("tick", MakeTick), volume, Random.Range(0.99f, 1.01f));

    /// <summary>Kaybetme muzigi: kisa ve sevimli; ceza gibi degil, "bir daha dene" gibi.</summary>
    public static AudioClip LoseJingleClip => Get("lose_jingle", MakeLoseJingle);

    /// <summary>Kazanma muzigi.</summary>
    public static AudioClip WinJingleClip => Get("win_jingle", MakeWinJingle);

    /// <summary>Dugme sesi.</summary>
    public static AudioClip ClickClip => Get("click", MakeClick);

    /// <summary>Oyuncunun kornasi: iki tonlu, kisa cift basma.</summary>
    public static AudioClip HornClip => Get("horn", MakeHorn);

    /// <summary>Bolum acilisi: araba gaza basip gelir, yavaslar ve rolantiye duser.</summary>
    public static AudioClip EngineArriveClip { get { string id = Garage.Selected != null ? Garage.Selected.Id : "bolt"; return Get("arrive_" + id, () => MakeEngineArrive(id)); } }

    public static AudioClip CoinClip => Get("coin", MakeCoin);
    public static AudioClip BeepClip => Get("beep", () => Pip(784f, 0.16f));
    public static AudioClip BeepGoClip => Get("beep_go", () => Pip(1174.7f, 0.55f));
    public static AudioClip PassClip => Get("pass", MakePass);
    public static AudioClip BlowoffClip => Get("blowoff", MakeBlowoff);
    public static AudioClip BrakeClip => Get("brake", MakeBrake);
    public static AudioClip CrashClip => Get("crash", MakeCrash);
    public static AudioClip SkidLoop => Get("skid", MakeSkidLoop);
    public static AudioClip WindLoop => Get("wind", MakeWindLoop);
    public static AudioClip BrakeRubLoop => Get("brake_rub", MakeBrakeRub);

    /// <summary>Hazir klibi ses ayarina bakarak calar.</summary>
    public static void Clip(AudioClip clip, float volume, float pitch = 1f) => Play(clip, volume, pitch);

    /// <summary>Hep kullanilan sesleri acilista kurar; ilk dokunusta gecikme olmaz.</summary>
    public static void Warm()
    {
        _ = ClickClip;
        Get("pop", MakePop);
        for (int i = 0; i < 3; i++) { int k = i; Get("thud" + k, () => MakeThud(k)); Get("whoosh" + k, () => MakeWhoosh(k)); }
        Get("ding", MakeDing);
        Get("note", MakeNote);
    }

    /// <summary>Verilen sesleri kare basina bir tane kurar (acilista takilma olmaz).</summary>
    private static void Prepare(params System.Action[] jobs) => SfxPlayer.Instance.StartCoroutine(OnePerFrame(jobs));

    private static System.Collections.IEnumerator OnePerFrame(System.Action[] jobs)
    {
        foreach (System.Action a in jobs) { a(); yield return null; }
    }

    // ---------- calma ----------

    private static float Semi(float n) => Mathf.Pow(2f, n / 12f);

    private static void Play(AudioClip clip, float volume, float pitch, Vector3? at = null)
    {
        if (clip == null || !GameSettings.Sound) return;
        SfxPlayer.Instance.Play(clip, volume, pitch, 0f, at);
    }

    /// <summary>Ayni sesin birkac kopyasindan, bir oncekinden farkli birini calar.</summary>
    private static void Take(string name, int takes, System.Func<int, float[]> make, float volume, float spread, Vector3? at = null)
    {
        if (!GameSettings.Sound) return;
        LastTake.TryGetValue(name, out int last);
        int k = takes < 2 ? 0 : (last + Random.Range(1, takes)) % takes;
        LastTake[name] = k;
        Play(Get(name + k, () => make(k)), volume, 1f + Random.Range(-spread, spread), at);
    }

    private static AudioClip Get(string name, System.Func<float[]> make)
    {
        if (Clips.TryGetValue(name, out AudioClip c) && c != null) return c;
        float[] data = make();
        c = AudioClip.Create("sfx_" + name, data.Length / 2, 2, Rate, false);
        c.SetData(data, 0);
        Clips[name] = c;
        return c;
    }

    // ---------- bulmaca ----------

    /// <summary>Hamle: kucuk ahsap tokmak + hafif hava; tahta oyunu tasi gibi sicak.</summary>
    private static float[] MakePop() => new SoundLab(0.42f, 3)
        .Marimba(0f, 76f, 0.8f, 0.3f)
        .Modes(0f, 0.5f, new[] { 310f, 742f, 1390f }, new[] { 1f, 0.45f, 0.2f }, new[] { 0.07f, 0.045f, 0.03f })
        .Burst(0f, 0.05f, 0.35f, 500f, 3500f, 0.012f)
        .Room(0.16f, 0.3f, 0.5f).Finish(0.2f);

    /// <summary>Tampon degmesi: plastik govde + suspansiyonun kisa salinimi.</summary>
    private static float[] MakeThud(int k) => new SoundLab(0.34f, (uint)(70 + k))
        .Modes(0f, 1f, new[] { 92f, 171f, 288f, 415f, 690f }, new[] { 1f, 0.7f, 0.42f, 0.25f, 0.12f }, new[] { 0.16f, 0.12f, 0.08f, 0.06f, 0.04f }, 1f + 0.05f * k, 0f, 0.2f, 0.0012f)
        .Burst(0f, 0.09f, 0.7f, 120f, 1600f, 0.018f, 0.0008f)
        .Burst(0.055f, 0.08f, 0.16f, 900f, 4200f, 0.014f, 0.002f, 0.2f)
        .Drive(1.3f).Room(0.12f, 0.35f, 0.6f).Finish(0.24f);

    /// <summary>Kaldirim: tok darbe, beton tikirtisi ve birkac cakil.</summary>
    private static float[] MakeWallHit(int k)
    {
        SoundLab s = new SoundLab(0.55f, (uint)(140 + k))
            .Modes(0f, 1f, new[] { 58f, 104f, 163f, 251f, 540f }, new[] { 1f, 0.85f, 0.5f, 0.3f, 0.12f }, new[] { 0.24f, 0.17f, 0.11f, 0.08f, 0.04f }, 1f + 0.04f * k, 0f, 0.15f, 0.001f)
            .Burst(0f, 0.12f, 0.95f, 200f, 2600f, 0.02f, 0.0005f)
            .Burst(0f, 0.02f, 0.4f, 3000f, 9000f, 0.004f, 0.0003f);
        for (int i = 0; i < 6; i++)
            s.Modes(0.05f + 0.028f * i + 0.012f * s.Rnd(), 0.09f / (1f + i * 0.4f), new[] { 2300f + 700f * s.Rnd(), 4100f + 900f * s.Rnd() }, new[] { 1f, 0.6f }, new[] { 0.02f, 0.012f }, 1f, 0.7f * s.Rnd());
        return s.Drive(1.4f).Room(0.18f, 0.5f, 0.5f).Finish(0.27f);
    }

    /// <summary>Serce: her hece hizla inip cikan perde, ikinci kanatta hafif titreme.</summary>
    private static float[] MakeChirp(int k)
    {
        SoundLab s = new SoundLab(0.75f, (uint)(210 + k));
        float at = 0f;
        int notes = 2 + k;
        for (int i = 0; i < notes; i++)
        {
            float d = 0.055f + 0.02f * Mathf.Abs(s.Rnd()), hi = 5200f + 700f * s.Rnd(), lo = 3300f + 300f * s.Rnd();
            bool up = (i + k) % 2 == 0;
            s.Tone(at, d, 0.7f, new[] { 1f, 0.09f, 0.03f },
                t => { float u = t / d; return Mathf.Lerp(up ? lo : hi, up ? hi : lo, u * u * (3f - 2f * u)) * (1f + 0.02f * Mathf.Sin(t * 420f)); },
                t => Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / d)), 1.5f), 0.25f, 0.02f);
            at += d + 0.035f + 0.03f * Mathf.Abs(s.Rnd());
        }
        return s.Slap(0.045f, 0.25f, 5000f).Room(0.22f, 0.8f, 0.25f, 0.02f).Finish(0.13f, 0.1f);
    }

    private static float[] MakeBalloonPop(int k) => new SoundLab(0.4f, (uint)(260 + k))
        .Burst(0f, 0.05f, 1.6f, 250f, 14000f, 0.0045f, 0.0001f, 0f, 0.8f)
        .Modes(0f, 0.7f, new[] { 420f, 910f, 1730f }, new[] { 1f, 0.6f, 0.4f }, new[] { 0.03f, 0.022f, 0.014f }, 1f + 0.12f * k)
        .Burst(0.012f, 0.16f, 0.12f, 1500f, 7000f, 0.03f, 0.004f, 0.3f)
        .Drive(1.6f).Room(0.3f, 0.55f, 0.35f).Finish(0.24f, 0.08f);

    /// <summary>Arabanin yola cikisi: lastik hisirtisi + yandan gecen hava.</summary>
    private static float[] MakeWhoosh(int k) => new SoundLab(0.5f, (uint)(300 + k))
        .Sweep(0f, 0.42f, 1f, 420f + 60f * k, 1500f + 150f * k, 0.9f, 0.35f, -0.35f, 0.35f)
        .Sweep(0.03f, 0.36f, 0.35f, 2200f, 5200f, 0.7f, 0.4f, -0.2f, 0.4f)
        .Room(0.1f, 0.5f, 0.5f).Finish(0.17f, 0.08f);

    // ---------- odul ----------

    private static float[] MakeDing() => new SoundLab(1.5f, 21)
        .Bell(0f, 84f, 0.8f, 1.3f).Bell(0.004f, 96f, 0.22f, 0.7f, 0.3f)
        .Marimba(0f, 72f, 0.45f, 0.45f)
        .Room(0.25f, 0.75f, 0.3f, 0.015f).Finish(0.2f, 0.25f);

    private static float[] MakeNote() => new SoundLab(1f, 22)
        .Bell(0f, 84f, 0.6f, 0.8f).Marimba(0f, 84f, 0.6f, 0.4f)
        .Room(0.2f, 0.6f, 0.35f, 0.01f).Finish(0.18f, 0.2f);

    /// <summary>Altin: iki metal pul birbirine deger (kucuk, parlak, kisa).</summary>
    private static float[] MakeCoin()
    {
        float[] f = { 1f, 1.51f, 2.33f, 3.12f }, a = { 1f, 0.55f, 0.35f, 0.18f }, d = { 0.42f, 0.28f, 0.16f, 0.09f };
        return new SoundLab(0.7f, 31)
            .Modes(0f, 0.55f, f, a, d, 2093f, -0.15f, 0.5f)
            .Modes(0.062f, 0.8f, f, a, d, 2793.8f, 0.15f, 0.5f)
            .Burst(0f, 0.01f, 0.25f, 6000f, 15000f, 0.002f, 0.0001f).Burst(0.062f, 0.01f, 0.3f, 6000f, 15000f, 0.002f, 0.0001f)
            .Room(0.14f, 0.45f, 0.3f).Finish(0.18f, 0.15f);
    }

    /// <summary>Kutlama: alkis gibi konfeti patlamasi ustune hizli can arpeji.</summary>
    private static float[] MakeChime()
    {
        SoundLab s = new SoundLab(2.1f, 41)
            .Burst(0f, 0.12f, 0.8f, 180f, 5000f, 0.02f, 0.0004f)
            .Modes(0f, 0.5f, new[] { 130f, 260f }, new[] { 1f, 0.4f }, new[] { 0.12f, 0.07f });
        int[] n = { 72, 76, 79, 84, 88 };
        for (int i = 0; i < n.Length; i++) s.Bell(0.04f + i * 0.062f, n[i], 0.42f, 1.2f, -0.4f + 0.2f * i).Marimba(0.04f + i * 0.062f, n[i], 0.35f, 0.5f, 0.4f - 0.2f * i);
        for (int i = 0; i < 16; i++) s.Burst(0.05f + 0.045f * i + 0.02f * s.Rnd(), 0.02f, 0.1f * (1f - i / 18f), 4000f, 12000f, 0.004f, 0.0005f, 0.8f * s.Rnd());
        return s.Room(0.3f, 0.85f, 0.3f, 0.015f).Finish(0.22f, 0.4f);
    }

    /// <summary>
    /// Kazanma: Do major, uc vuruslu yukselen cagri ve genis bitis akoru (marimba + tel + can + bas + hafif davul).
    /// </summary>
    private static float[] MakeWinJingle()
    {
        SoundLab s = new SoundLab(3.3f, 51);
        const float q = 0.135f;
        int[] mel = { 67, 72, 76, 79 };
        for (int i = 0; i < mel.Length; i++)
        {
            float at = i * q;
            s.Marimba(at, mel[i], 0.62f, 0.5f, -0.15f).Pluck(at, mel[i], 0.42f, 0.5f, 0.6f, 0.25f).Bell(at, mel[i] + 12, 0.16f, 0.6f, 0.3f);
            s.Burst(at, 0.04f, i % 2 == 0 ? 0.1f : 0.06f, 5000f, 13000f, 0.008f, 0.0008f, 0.3f);
        }
        s.Marimba(4.5f * q, 76, 0.45f, 0.4f, 0.1f).Pluck(4.5f * q, 76, 0.3f, 0.4f);
        float end = 6f * q;
        foreach (int n in new[] { 60, 67, 72, 76, 79, 84 })
        {
            float pan = (n - 72) / 16f;
            s.Pluck(end + 0.008f * (n - 60) / 4f, n, 0.42f, 1.7f, 0.55f, pan).Marimba(end, n, 0.3f, 1f, -pan);
        }
        s.Bell(end, 84, 0.4f, 2f, 0.1f).Bell(end + 0.09f, 91, 0.2f, 1.6f, 0.4f).Bell(end + 0.18f, 96, 0.16f, 1.6f, -0.4f);
        foreach (float at in new[] { 0f, 2f * q, end })
        {
            bool big = at == end;
            s.Modes(at, big ? 0.95f : 0.5f, new[] { 65.4f, 130.8f, 196f }, new[] { 1f, 0.35f, 0.12f }, new[] { big ? 0.8f : 0.22f, 0.25f, 0.12f }, 1f, 0f, 0.1f, 0.003f);
            s.Burst(at, 0.06f, big ? 0.3f : 0.12f, 150f, 1800f, 0.012f);
        }
        s.Burst(end, 1.3f, 0.13f, 4500f, 15000f, 0.3f, 0.002f, 0f, 0.1f);       // zil
        return s.Room(0.26f, 0.8f, 0.35f, 0.018f).Finish(0.23f, 0.6f);
    }

    /// <summary>Kaybetme: inen dort nota, altinda tel; sonda tekrar yukari bakan tek nota.</summary>
    private static float[] MakeLoseJingle()
    {
        SoundLab s = new SoundLab(3f, 61);
        int[] mel = { 76, 74, 71, 67 };
        float[] at = { 0f, 0.2f, 0.4f, 0.66f };
        for (int i = 0; i < mel.Length; i++)
            s.Marimba(at[i], mel[i], 0.6f, i == 3 ? 1f : 0.5f, -0.1f).Pluck(at[i] + 0.004f, mel[i] - 12, 0.4f, i == 3 ? 1.1f : 0.5f, 0.35f, 0.2f);
        s.Modes(0.66f, 0.7f, new[] { 98f, 196f }, new[] { 1f, 0.3f }, new[] { 0.9f, 0.4f }, 1f, 0f, 0.1f, 0.004f);
        foreach (int n in new[] { 57, 60, 64 }) s.Pluck(1.2f + 0.02f * (n - 57), n, 0.42f, 1.5f, 0.3f, (n - 60) / 8f);
        s.Marimba(1.72f, 71, 0.4f, 0.5f, 0.2f).Marimba(1.92f, 76, 0.42f, 0.9f, 0.2f).Bell(1.92f, 88, 0.12f, 0.9f, 0.3f);
        return s.Room(0.24f, 0.7f, 0.45f, 0.015f).Finish(0.2f, 0.5f);
    }

    /// <summary>Ambulans: iki perdeli hava kornasi (435 / 580 Hz), sokaktan gelip uzaklasir.</summary>
    private static float[] MakeSiren()
    {
        const float len = 2.4f, beat = 0.4f;
        SoundLab s = new SoundLab(len + 0.5f, 73);
        s.Tone(0f, len, 0.3f, HornH, t => { float u = Mathf.Repeat(t, beat * 2f), k = Mathf.Clamp01(u / 0.025f) - Mathf.Clamp01((u - beat) / 0.025f); return Mathf.Lerp(435f, 580f, k) * (1.02f - 0.035f * t / len); },
            t => Mathf.Min(1f, t / 0.05f) * Mathf.Clamp01((len - t) / 0.9f), 0f, 0.04f);
        return s.Slap(0.075f, 0.25f, 2400f).Room(0.24f, 0.95f, 0.45f, 0.02f).Finish(0.18f, 0.4f);
    }

    /// <summary>Buyuk davul, altinda gerilen teller (La minor), en ustte tek can.</summary>
    private static float[] MakeToughIntro()
    {
        SoundLab s = new SoundLab(2.1f, 71);
        foreach (float at in new[] { 0f, 0.19f })
        {
            float g = at > 0f ? 1f : 0.6f;
            s.Modes(at, g, new[] { 55f, 87f, 124f, 171f }, new[] { 1f, 0.55f, 0.3f, 0.15f }, new[] { 0.75f, 0.4f, 0.25f, 0.15f }, 1f, 0f, 0.3f, 0.0015f);
            s.Burst(at, 0.12f, 0.6f * g, 120f, 2400f, 0.02f, 0.0008f);
        }
        int[] n = { 57, 60, 64, 69 };
        for (int i = 0; i < n.Length; i++) s.Pluck(0.4f + i * 0.085f, n[i], 0.42f, 1f, 0.6f, -0.45f + 0.3f * i).Marimba(0.4f + i * 0.085f, n[i], 0.22f, 0.6f);
        return s.Bell(0.74f, 81f, 0.2f, 1.2f, 0.2f).Room(0.32f, 0.95f, 0.4f, 0.02f).Finish(0.24f, 0.5f);
    }

    // ---------- arayuz ----------

    /// <summary>Dugme: kisa, yumusak plastik tik; gunde yuzlerce kez duyulur, yormamali.</summary>
    private static float[] MakeClick() => new SoundLab(0.12f, 81)
        .Modes(0f, 0.8f, new[] { 640f, 1290f, 2480f }, new[] { 1f, 0.5f, 0.22f }, new[] { 0.034f, 0.024f, 0.014f }, 1f, 0f, 0.2f)
        .Burst(0f, 0.012f, 0.35f, 1500f, 8000f, 0.0028f, 0.0002f)
        .Modes(0.036f, 0.3f, new[] { 980f, 2100f }, new[] { 1f, 0.35f }, new[] { 0.022f, 0.012f }, 1f, 0.1f)
        .Finish(0.1f, 0.03f);

    private static float[] Pip(float hz, float dur) => new SoundLab(dur + 0.22f, 91)
        .Tone(0f, dur, 0.55f, new[] { 1f, 0.28f, 0.16f, 0.05f }, t => hz, t => Mathf.Min(1f, t / 0.004f) * Mathf.Clamp01((dur - t) / 0.03f) * (0.65f + 0.35f * Mathf.Exp(-t * 18f)), 0f, 0.03f)
        .Modes(0f, 0.3f, new[] { hz * 2f, hz * 3.01f }, new[] { 1f, 0.5f }, new[] { 0.08f, 0.05f })
        .Room(0.14f, 0.4f, 0.4f).Finish(0.18f, 0.06f);

    private static float[] MakeTick() => Escapement(1f, 95);
    private static float[] MakeTock() => Escapement(0.74f, 96);

    /// <summary>Mekanik saat: carkin iki kucuk vurusu ve kasanin ahsap tinisi.</summary>
    private static float[] Escapement(float p, uint seed) => new SoundLab(0.2f, seed)
        .Modes(0f, 0.8f, new[] { 1840f, 3120f, 5230f, 7600f }, new[] { 1f, 0.7f, 0.4f, 0.2f }, new[] { 0.03f, 0.022f, 0.013f, 0.008f }, p, 0f, 0.4f, 0.0002f)
        .Modes(0f, 0.6f, new[] { 420f, 760f }, new[] { 1f, 0.5f }, new[] { 0.05f, 0.03f }, p)
        .Modes(0.021f, 0.35f, new[] { 2600f, 4400f }, new[] { 1f, 0.5f }, new[] { 0.016f, 0.01f }, p, 0.15f)
        .Burst(0f, 0.006f, 0.5f, 2500f, 11000f, 0.0012f, 0.0001f)
        .Room(0.12f, 0.3f, 0.5f).Finish(0.13f, 0.04f);

    // ---------- arac ----------

    private static readonly float[] HornH = { 1f, 0.92f, 0.85f, 0.7f, 0.62f, 0.5f, 0.42f, 0.33f, 0.27f, 0.2f, 0.16f, 0.12f, 0.09f, 0.07f, 0.05f, 0.04f };

    /// <summary>Otomobil kornasi: iki disk (415 ve 523 Hz), zar vuruslu parlak ses, sokak yansimasi.</summary>
    private static float[] MakeHorn()
    {
        SoundLab s = new SoundLab(0.95f, 101);
        foreach (Vector2 b in new[] { new Vector2(0f, 0.11f), new Vector2(0.17f, 0.26f) })
        {
            float len = b.y;
            System.Func<float, float> env = t => Mathf.Min(1f, t / 0.009f) * Mathf.Clamp01((len - t) / 0.018f) * (0.9f + 0.1f * Mathf.Exp(-t * 30f));
            s.Tone(b.x, len, 0.34f, HornH, t => 415f * (1f - 0.02f * Mathf.Exp(-t * 90f)), env, -0.12f, 0.02f);
            s.Tone(b.x, len, 0.34f, HornH, t => 523f * (1f - 0.02f * Mathf.Exp(-t * 90f)), env, 0.12f, -0.02f);
        }
        return s.Drive(1.2f).Slap(0.062f, 0.22f, 2600f).Room(0.2f, 0.85f, 0.45f, 0.02f).Finish(0.2f, 0.2f);
    }

    /// <summary>
    /// Bolum acilisi: secili arabanin kendi motoru. Gaza basip yaklasir, fren yapar, rolantiye duser.
    /// </summary>
    private static float[] MakeEngineArrive(string carId)
    {
        const float len = 1.45f;
        SoundLab s = new SoundLab(len, 111);
        EngineSynth.Profile p = EngineSynth.For(carId);
        EngineVoice v = new EngineVoice(p, Rate);
        SoundLab.Svf airL = default, airR = default;
        airL.Set(1500f, 0.7f, Rate); airR.Set(1650f, 0.7f, Rate);
        float idle = p.Electric ? 300f : p.Idle, top = p.Electric ? 6500f : Mathf.Lerp(p.Idle, p.Redline, 0.46f);
        for (int i = 0; i < s.N; i++)
        {
            float t = i / (float)Rate;
            float up = Mathf.SmoothStep(0f, 1f, t / 0.24f), down = Mathf.SmoothStep(0f, 1f, (t - 0.42f) / 0.6f);
            float load = up * (1f - 0.9f * down);
            v.Tick(Mathf.Lerp(idle, top, up * (1f - 0.98f * down)), load, 0f, out float l, out float r);
            airL.Tick(s.Rnd()); airR.Tick(s.Rnd());
            float env = Mathf.Min(1f, t / 0.07f) * (0.45f + 0.55f * load) * Mathf.Clamp01((len - t) / 0.35f), road = 0.03f * Mathf.Clamp01(t / 0.3f) * (1f - down);
            s.L[i] += (l + airL.Band * road) * env;
            s.R[i] += (r + airR.Band * road) * env;
        }
        s.Squeal(0.78f, 0.24f, 0.015f, 880f, t => Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.24f)), 0.8f);      // durusta lastik
        return s.Room(0.14f, 0.7f, 0.5f, 0.01f).Finish(0.2f, 0.25f);
    }

    /// <summary>Yakin gecis: yandan gecen aracin itttigi hava + lastik ugultusu.</summary>
    private static float[] MakePass() => new SoundLab(0.75f, 121)
        .Sweep(0f, 0.68f, 1f, 1300f, 380f, 0.8f, 0.38f, -0.75f, 0.75f)
        .Sweep(0f, 0.6f, 0.8f, 260f, 120f, 0.9f, 0.4f, -0.6f, 0.6f)
        .Sweep(0.1f, 0.4f, 0.22f, 4200f, 2400f, 0.7f, 0.35f, -0.8f, 0.8f)
        .Finish(0.22f, 0.12f);

    /// <summary>Turbo tahliye: "pssst"in icinde hizla sonen kanat titremesi.</summary>
    private static float[] MakeBlowoff()
    {
        SoundLab s = new SoundLab(0.6f, 131)
            .Burst(0f, 0.5f, 0.9f, 2400f, 11000f, 0.09f, 0.006f, 0f, 0.35f)
            .Sweep(0f, 0.4f, 0.8f, 3600f, 1500f, 2.2f, 0.08f, -0.1f, 0.2f);
        for (int i = 0; i < s.N; i++)
        {
            float t = i / (float)Rate, f = 1f - 0.45f * Mathf.Clamp01((t - 0.05f) * 9f) * (0.5f + 0.5f * Mathf.Sin(t * 6.2831853f * 27f));
            s.L[i] *= f; s.R[i] *= f;
        }
        return s.Room(0.08f, 0.4f, 0.5f).Finish(0.16f, 0.15f);
    }

    private static float[] MakeBrake() => new SoundLab(0.55f, 141)
        .Burst(0f, 0.5f, 0.7f, 500f, 3800f, 0.16f, 0.03f, 0f, 0.3f)
        .Squeal(0.03f, 0.42f, 0.28f, 760f, t => Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(t / 0.42f), 0.6f)), 0.5f)
        .Room(0.1f, 0.6f, 0.5f).Finish(0.19f, 0.12f);

    /// <summary>Balata surtunmesi: orta bantta yumusak hisirti, diskin donusuyle hafif dalgali (dongu 1.4 sn).</summary>
    private static float[] MakeBrakeRub()
    {
        SoundLab s = new SoundLab(1.7f, 152).Burst(0f, 1.7f, 0.8f, 450f, 1900f, 99f, 0.001f, 0f, 0.4f).Burst(0f, 1.7f, 0.12f, 2600f, 6500f, 99f, 0.001f, 0f, 0.2f);
        for (int i = 0; i < s.N; i++) { float w = 0.82f + 0.18f * Mathf.Sin(i / (float)Rate * 6.2831853f * 10f); s.L[i] *= w; s.R[i] *= w; }
        return s.FinishLoop(0.2f, 0.3f);
    }

    private static float[] MakeSkidLoop() => new SoundLab(2.6f, 151)
        .Squeal(0f, 2.6f, 0.5f, 905f, t => 1f, 0.55f)
        .FinishLoop(0.2f, 0.4f);

    /// <summary>Ruzgar: alcak ugultu + orta hisirti; yavas esintiler dongu suresine tam sayida sigar.</summary>
    private static float[] MakeWindLoop()
    {
        const float loop = 4f;
        SoundLab s = new SoundLab(loop + 0.6f, 161);
        SoundLab.Svf[] f = new SoundLab.Svf[6];
        for (int i = 0; i < s.N; i++)
        {
            float t = i / (float)Rate, w = 6.2831853f * t / loop;
            float gust = 0.72f + 0.18f * Mathf.Sin(w) + 0.1f * Mathf.Sin(w * 3f + 1.2f);
            if ((i & 63) == 0)
            {
                f[0].Set(170f, 0.6f, Rate); f[1].Set(185f, 0.6f, Rate);
                f[2].Set(620f * gust + 120f, 0.7f, Rate); f[3].Set(690f * gust + 120f, 0.7f, Rate);
                f[4].Set(2600f, 0.6f, Rate); f[5].Set(2800f, 0.6f, Rate);
            }
            float a = s.Rnd(), b = s.Rnd(), c = s.Rnd() * 0.3f;
            for (int k = 0; k < 6; k++) f[k].Tick(((k & 1) == 0 ? a : b) + c);
            s.L[i] = (f[0].Band * 1.1f + f[2].Band * 0.8f + f[4].Band * 0.14f) * gust;
            s.R[i] = (f[1].Band * 1.1f + f[3].Band * 0.8f + f[5].Band * 0.14f) * gust;
        }
        return s.FinishLoop(0.18f, 0.6f);
    }

    /// <summary>
    /// Carpisma: (1) tok govde darbesi, (2) burusan sac (birbirine katli olmayan 14 titresim), (3) plastik catirti,
    /// (4) cam ve dokulen parcalar, (5) sokagin yankisi.
    /// </summary>
    private static float[] MakeCrash()
    {
        SoundLab s = new SoundLab(2.4f, 171);
        s.Modes(0f, 1.3f, new[] { 47f, 76f, 118f, 167f }, new[] { 1f, 0.8f, 0.5f, 0.3f }, new[] { 0.42f, 0.3f, 0.2f, 0.14f }, 1f, 0f, 0.2f, 0.0008f);
        s.Burst(0f, 0.3f, 1.6f, 90f, 6500f, 0.035f, 0.0003f, 0f, 0.6f);
        foreach (float at in new[] { 0.012f, 0.085f, 0.17f })
        {
            float[] f = new float[14], a = new float[14], d = new float[14];
            for (int i = 0; i < 14; i++) { f[i] = 210f * Mathf.Pow(1.235f, i) * (1f + 0.09f * s.Rnd()); a[i] = 0.5f / Mathf.Sqrt(1f + i) * (0.7f + 0.3f * s.Rnd()); d[i] = 0.34f / (1f + i * 0.22f); }
            s.Modes(at, at < 0.05f ? 0.6f : 0.32f, f, a, d, 1f, at < 0.05f ? 0f : 0.35f * s.Rnd(), 0.8f);
        }
        for (int i = 0; i < 22; i++) s.Burst(0.02f + 0.3f * i / 22f + 0.01f * s.Rnd(), 0.05f, 0.42f * (1f - i / 26f), 500f, 5200f, 0.009f, 0.0006f, 0.5f * s.Rnd());
        s.Drive(1.5f);
        s.Burst(0.03f, 0.5f, 0.32f, 4500f, 15000f, 0.08f, 0.002f, 0f, 0.1f);
        for (int i = 0; i < 30; i++)
        {
            float q = i / 30f, at = 0.05f + 1.25f * q * q + 0.02f * Mathf.Abs(s.Rnd()), hz = 3300f + 2600f * Mathf.Abs(s.Rnd());
            s.Modes(at, 0.13f * (1f - 0.75f * q), new[] { hz, hz * 1.62f, hz * 2.34f }, new[] { 1f, 0.6f, 0.3f }, new[] { 0.09f, 0.05f, 0.03f }, 1f, 0.8f * s.Rnd());
        }
        return s.Slap(0.11f, 0.2f, 1800f).Room(0.26f, 0.95f, 0.5f, 0.02f).Finish(0.3f, 0.5f);
    }
}
