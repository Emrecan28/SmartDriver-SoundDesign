using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Mobil icin genel ayarlar. Sahneye eklenmesi gerekmez; oyun basladiginda otomatik calisir.
/// - 60 FPS, ekran kapanmaz, dikey ekran.
/// - Her sahnedeki ekran-uzayi Canvas'lar telefon cozunurlugune gore olceklenir
///   (arayuz 360x640 referansinda tasarlandi; her telefonda ayni oranda gorunur).
/// - Gameplay sahnelerinde kamera, ekran orani ne olursa olsun yolun tamamini gosterecek sekilde ayarlanir.
/// - Android geri tusu ve uygulama arka plana alininca otomatik duraklatma (MobileBackButton).
/// </summary>
public static class MobileBootstrap
{
    public static readonly Vector2 ReferenceResolution = new Vector2(360f, 640f);

    /// <summary>
    /// CanvasScaler genislik/yukseklik dengesi. Telefonlarda (16:9 ve daha uzun, en/boy >= 1.70) her zaman 0
    /// (genislige gore) -> telefonlardaki gorunum hic degismez. iPad gibi daha kare ekranlarda (4:3 = 1.33)
    /// yavasca yukseklige gecer; boylece ust ve alt arayuz ogeleri ortada birbirinin ustune binmez.
    /// </summary>
    public static float UiMatch(float w, float h)
    {
        if (w <= 0f || h <= 0f) return 0f;
        float r = h / w;
        return Mathf.Clamp01((1.70f - r) / (1.70f - 1.333f));
    }

    /// <summary>Ekran pikseli / arayuz birimi (CanvasScaler'in kullandigi formulun aynisi).</summary>
    public static float UiScale(float w, float h)
    {
        if (w <= 0f || h <= 0f) return 1f;
        float m = UiMatch(w, h);
        float lw = Mathf.Log(w / ReferenceResolution.x, 2f), lh = Mathf.Log(h / ReferenceResolution.y, 2f);
        return Mathf.Pow(2f, Mathf.Lerp(lw, lh, m));
    }
    private const string MenuSceneName = "Menuscenes";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Screen.orientation = ScreenOrientation.Portrait;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyCanvasScalers();
        ApplyCameraFit();
        EnsureBackButton();
        ApplyUiSkin();
        TutorialHand.TryStart();
    }

    public static void ApplyCanvasScalers()
    {
        CanvasScaler[] scalers = Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < scalers.Length; i++)
        {
            CanvasScaler s = scalers[i];
            if (s == null) continue;
            Canvas c = s.GetComponent<Canvas>();
            if (c == null || c.renderMode == RenderMode.WorldSpace) continue;
            if (!c.isRootCanvas) continue;

            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = ReferenceResolution;
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            s.matchWidthOrHeight = UiMatch(Screen.width, Screen.height); // telefon: 0 (genislik), tablet: yukseklige dogru
        }
    }

    private static void ApplyCameraFit()
    {
        if (Object.FindFirstObjectByType<TopDownStepMove2D>() == null) return; // sadece gameplay
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic) return;
        if (cam.GetComponent<CameraFit>() == null) cam.gameObject.AddComponent<CameraFit>();
    }

    /// <summary>Ortak arayuz stilini oyun ici sahnelerde kurar (ust bar).</summary>
    private static void ApplyUiSkin()
    {
        // ana menu ve level ekrani bilerek eski gorunumunde birakildi
        if (Object.FindFirstObjectByType<TopDownStepMove2D>() != null)
        {
            GeneratedLevels.ApplyToScene(); // 51+ : bu haritaya uretilen bolumun arabalarini diz
            GameStats.Reset();
            GameHud.Ensure();
            TouchControls.Ensure();
            PlayerCarSkin.Apply();      // garajda secilen arac
            CarView3D.Ensure();         // 3D gorunum (varsayilan; renderer yoksa 2D yedek)
            Ambience.Ensure();          // sadece 2D yedek modda
            return;
        }

        // ana menu: GARAGE / DRIVE butonlari ve coin bakiyesi (eski gorunume dokunmadan)
        if (SceneManager.GetActiveScene().name == MenuSceneName) MenuExtras.Ensure();
    }

    private static void EnsureBackButton()
    {
        if (Object.FindFirstObjectByType<MobileBackButton>() != null) return;
        GameObject go = new GameObject("MobileBackButton");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<MobileBackButton>();
        go.AddComponent<ScreenSizeWatcher>();
    }
}

/// <summary>
/// Ekran boyutu oyun sirasinda degisirse (katlanabilir telefon acilip kapanirsa, Android'de pencere modu)
/// arayuz olceklerini yeniden uygular.
/// </summary>
public sealed class ScreenSizeWatcher : MonoBehaviour
{
    private int _w, _h;

    private void Start()
    {
        _w = Screen.width;
        _h = Screen.height;
    }

    private void Update()
    {
        if (Screen.width == _w && Screen.height == _h) return;
        _w = Screen.width;
        _h = Screen.height;
        MobileBootstrap.ApplyCanvasScalers();
    }
}
