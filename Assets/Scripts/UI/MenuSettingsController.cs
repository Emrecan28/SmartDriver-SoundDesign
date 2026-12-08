using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ana menudeki ayarlar butonu. Eski sahne paneli (settingpanel) artik kullanilmiyor ve gizlenir;
/// butona basinca kodla kurulan yeni SettingsPanel acilir (oyun icinde de ayni panel kullanilir).
/// </summary>
[DisallowMultipleComponent]
public sealed class MenuSettingsController : MonoBehaviour
{
    private const string OpenSettingsKey = "open_settings";

    [SerializeField] private string settingsButtonName = "Settingsbuton";
    [SerializeField] private string settingsPanelName = "settingpanel";

    private Button _settingsButton;

    public bool IsOpen => SettingsPanel.IsOpen;

    private void Awake()
    {
        GameObject oldPanel = FindByName(settingsPanelName);
        if (oldPanel != null) oldPanel.SetActive(false);

        GameObject btn = FindByName(settingsButtonName);
        _settingsButton = btn != null ? btn.GetComponent<Button>() : null;
        if (_settingsButton != null) _settingsButton.onClick.AddListener(Open);
    }

    private void Start()
    {
        GameSettings.ApplyAudioToScene();

        // eski surumden kalmis "ayarlari ac" istegi varsa temizle ve paneli ac
        if (PlayerPrefs.GetInt(OpenSettingsKey, 0) == 1)
        {
            PlayerPrefs.DeleteKey(OpenSettingsKey);
            Open();
        }
    }

    private void OnDestroy()
    {
        if (_settingsButton != null) _settingsButton.onClick.RemoveListener(Open);
    }

    public void Open() => SettingsPanel.Show(false);

    public void Close() => SettingsPanel.Hide();

    private static GameObject FindByName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == name) return all[i].gameObject;
        }
        return null;
    }
}
