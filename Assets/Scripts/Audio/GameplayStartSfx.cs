using System.Collections;
using UnityEngine;

/// <summary>
/// Bolum acilisi: oyuncunun arabasi motor sesiyle ekranin altindan gelip baslangic noktasina yanasir, dururken
/// kisa bir korna calar. Bu sirada (Playing) oyuncu hamle yapamaz ve sure islemez; sesler bitince oyun baslar.
/// Arabanin carpisma kutusu bastan beri baslangic noktasindadir; sadece goruntusu kayar (OffsetY). Boylece ipucu,
/// kamera ve duvar hesaplari etkilenmez. Her gameplay sahnesinde kendi kopyasi vardir.
/// </summary>
[DisallowMultipleComponent]
public sealed class GameplayStartSfx : MonoBehaviour
{
    [SerializeField] private bool playOnStart = true;

    private const float Distance = 5.5f;      // kac birim asagidan gelir (ekranin disi)
    private const float DriveSeconds = 1.3f;  // yanasma suresi (motor sesiyle ayni)
    private const float HornAt = 0.7f;        // korna, araba dururken biter (korna.mp3 ~0.6 sn)

    private static GameplayStartSfx _owner;

    /// <summary>Araba su an iceri giriyor: hamle yapilamaz, sure islemez.</summary>
    public static bool Playing => _owner != null;

    /// <summary>Oyuncu arabasinin goruntusunun dikey kaymasi (oyun birimi; giris bitince 0).</summary>
    public static float OffsetY { get; private set; }

    /// <summary>Goruntu yerlesti ve araba yola cikti mi (kamera suzulmesi bununla baslar).</summary>
    public static bool Rolling { get; private set; }

    private void Awake()
    {
        // sadece araba bulmacasinda (oyuncunun arabasi varsa); ucak / gemi / menu ekranlarinda calmaz
        if (!playOnStart || WorldState.Current != GameWorld.Car || FindFirstObjectByType<TopDownStepMove2D>() == null) return;
        _owner = this;
        OffsetY = -Distance;
        Rolling = false;
    }

    private void Start()
    {
        if (_owner == this) StartCoroutine(Entrance());
    }

    private void OnDisable() { Finish(); }

    private void Finish()
    {
        if (_owner != this) return;
        _owner = null;
        OffsetY = 0f;
        Rolling = false;
    }

    private IEnumerator Entrance()
    {
        yield return null;

        // sahne yuklenirken olan takilma bitsin: ses goruntuyle ayni anda baslasin (gec / ust uste calmasin)
        int calm = 0;
        float waited = 0f;
        while (calm < 3 && waited < 2f)
        {
            waited += Time.unscaledDeltaTime;
            calm = Time.unscaledDeltaTime < 0.05f ? calm + 1 : 0;
            yield return null;
        }

        TopDownStepMove2D player = TopDownStepMove2D.Instance;
        bool horn = !LevelTier.IsRescue(LevelProgression.GetCurrentLevel());   // ambulans gorevinde zaten siren calar
        Rolling = true;
        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayEngineStart();

        float t = 0f, puff = 0f;
        while (t < DriveSeconds)
        {
            float dt = Time.timeScale > 0f ? Mathf.Min(Time.unscaledDeltaTime, 0.05f) : 0f;
            t += dt;
            puff -= dt;
            float u = Mathf.Clamp01(t / DriveSeconds);
            OffsetY = -Distance * (1f - u) * (1f - u);   // hizli gelir, frenleyerek durur
            if (player != null && puff <= 0f && u > 0.3f && u < 0.8f)
            {
                puff = 0.1f;
                Fx.Puff(player.transform.position + Vector3.up * (OffsetY - 0.6f), Vector2.up, 2, 0.2f);
            }
            if (horn && t >= HornAt)
            {
                horn = false;
                if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayHorn();
            }
            yield return null;
        }
        Finish();
    }
}
