using UnityEditor;
using UnityEngine;

/// <summary>
/// Unity ust menusu: Smart Driver > Developer. Oyun calisirken de calismiyorken de kullanilabilir
/// (ayarlar PlayerPrefs'e yazilir; oyun calisiyorsa bolum / harita ekranini yeniden acinca gorunur).
/// </summary>
public static class DevMenu
{
    private const string Root = "Smart Driver/Developer/";

    [MenuItem(Root + "Unlock Everything (levels, flights, missions, vehicles)", false, 1)]
    private static void UnlockEverything()
    {
        DevTools.UnlockEverything();
        EditorUtility.DisplayDialog("Smart Driver", "All levels, flights, missions and vehicles are unlocked.", "OK");
    }

    [MenuItem(Root + "Add 10,000 Coins", false, 2)]
    private static void AddCoins() => DevTools.AddCoins(10000);

    [MenuItem(Root + "Always Show Tutorials", false, 20)]
    private static void ToggleForce() => DevTools.ForceTutorials = !DevTools.ForceTutorials;

    [MenuItem(Root + "Always Show Tutorials", true)]
    private static bool ToggleForceValidate()
    {
        Menu.SetChecked(Root + "Always Show Tutorials", DevTools.ForceTutorials);
        return true;
    }

    [MenuItem(Root + "In-Game DEV Button", false, 21)]
    private static void ToggleButton() => DevTools.Enabled = !DevTools.Enabled;

    [MenuItem(Root + "In-Game DEV Button", true)]
    private static bool ToggleButtonValidate()
    {
        Menu.SetChecked(Root + "In-Game DEV Button", DevTools.Enabled);
        return true;
    }

    [MenuItem(Root + "Reset Tutorials", false, 40)]
    private static void ResetTutorials() => DevTools.ResetTutorials();

    [MenuItem(Root + "Reset Level Progress (keeps coins and vehicles)", false, 41)]
    private static void ResetProgress()
    {
        if (EditorUtility.DisplayDialog("Smart Driver", "Reset all level, flight and mission progress?", "Reset", "Cancel"))
            DevTools.ResetProgress();
    }

    [MenuItem(Root + "Reset Ads Consent and Ad Stats", false, 42)]
    private static void ResetAds() => DevTools.ResetAdsAndConsent();

    [MenuItem(Root + "Delete ALL Saved Data (fresh player)", false, 60)]
    private static void DeleteAll()
    {
        if (!EditorUtility.DisplayDialog("Smart Driver", "Delete ALL saved data (coins, vehicles, progress, settings)?\nThe game will start like a brand-new player.", "Delete", "Cancel")) return;
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
    }
}
