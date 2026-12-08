using UnityEngine;
using UnityEngine.UI;

public enum MenuAction
{
    Settings,
    Garage,
    Drive
}

/// <summary>
/// Ana menudeki kalici butonlarin ne yapacagi (sahnede kayitli). Tiklama sesi burada calinir.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class MenuActionButton : MonoBehaviour
{
    [SerializeField] private MenuAction action;

    private Button _button;

    public MenuAction Action
    {
        get => action;
        set => action = value;
    }

    private void Awake()
    {
        _button = GetComponent<Button>();
        _button.onClick.AddListener(Run);
    }

    private void OnDestroy()
    {
        if (_button != null) _button.onClick.RemoveListener(Run);
    }

    private void Run()
    {
        UIKit.PlayClick();
        switch (action)
        {
            case MenuAction.Settings:
                SettingsPanel.Show(false);
                break;
            case MenuAction.Garage:
                WorldRouter.Garage();
                break;
            case MenuAction.Drive:
                WorldRouter.Run();
                break;
        }
    }
}
