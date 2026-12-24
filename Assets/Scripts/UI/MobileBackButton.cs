using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Mobil davranislar (MobileBootstrap otomatik ekler, sahneye eklemeye gerek yok):
/// - Android geri tusu: oyunda pause acar/kapatir, oyun bittiyse level ekranina doner,
///   level ekranindan menuye doner, menude ayarlar aciksa kapatir, degilse oyundan cikar.
/// - Uygulama arka plana alinirsa (telefon kilitlenir, arama gelir) oyun otomatik duraklar.
/// Input System'de Android geri tusu Keyboard.escapeKey olarak gelir.
/// </summary>
[DisallowMultipleComponent]
public sealed class MobileBackButton : MonoBehaviour
{
    private const string MenuSceneName = "Menuscenes";
    private const string LevelSceneName = "LevelScenes";

    private float _lastBackTime = -10f;

    private void Update()
    {
        Keyboard k = Keyboard.current;
        if (k == null || !k.escapeKey.wasPressedThisFrame) return;
        if (Time.unscaledTime - _lastBackTime < 0.3f) return;
        _lastBackTime = Time.unscaledTime;
        HandleBack();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) AutoPause();
    }

    private static void HandleBack()
    {
        // can / devam / magaza pencereleri en ustte durur: once onlar
        if (OfferPanel.HandleBack()) return;

        // ayarlar paneli aciksa once onu kapat (alt sayfadaysa ana sayfaya don)
        if (SettingsPanel.IsOpen)
        {
            SettingsPanel.HandleBack();
            return;
        }

        // garaj aciksa kapat
        if (GarageScreen.IsOpen)
        {
            GarageScreen.Hide();
            return;
        }

        // ucak / gemi dunyalari
        if (CareerBoard.Current != null)
        {
            CareerBoard.Current.Back();
            return;
        }
        if (FlightGame3D.Instance != null)
        {
            FlightGame3D.Instance.HandleBack();
            return;
        }
        if (SeGame.Instance != null)
        {
            SeGame.Instance.HandleBack();
            return;
        }

        // taksi modu
        if (TaxiGame.Instance != null)
        {
            TaxiGame.Instance.HandleBack();
            return;
        }

        // Driver (sonsuz surus) modu
        if (DriverGame.Instance != null)
        {
            DriverGame.Instance.HandleBack();
            return;
        }

        // ogretici el animasyonu oynarken geri tusu bir sey yapmasin
        if (FindFirstObjectByType<TutorialHand>() != null) return;

        string scene = SceneManager.GetActiveScene().name;

        if (GameplaySceneResolver.TryGetLevelFromSceneName(scene, out _))
        {
            GameplayTimerAndLevelUI timer = GameplayTimerAndLevelUI.Instance;
            if (timer != null && timer.IsEnded)
            {
                Load(LevelSceneName);
                return;
            }

            PauseMenuController pause = FindFirstObjectByType<PauseMenuController>();
            if (pause == null) return;
            if (pause.IsOpen) pause.Resume();
            else pause.Open();
            return;
        }

        if (scene == LevelSceneName)
        {
            Load(MenuSceneName);
            return;
        }

        if (scene == MenuSceneName)
        {
            Application.Quit();
        }
    }

    private static void AutoPause()
    {
        if (!GameplaySceneResolver.TryGetLevelFromSceneName(SceneManager.GetActiveScene().name, out _)) return;
        if (FindFirstObjectByType<TutorialHand>() != null) return;
        GameplayTimerAndLevelUI timer = GameplayTimerAndLevelUI.Instance;
        if (timer != null && timer.IsEnded) return;

        PauseMenuController pause = FindFirstObjectByType<PauseMenuController>();
        if (pause != null && !pause.IsOpen) pause.Open();
    }


    private static void Load(string sceneName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }
}
