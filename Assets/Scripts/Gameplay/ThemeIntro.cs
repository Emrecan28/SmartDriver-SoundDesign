using System.Collections;
using UnityEngine;

/// <summary>Kurali olan temalarda (buz pisti, volkan) bolum basinda kisa aciklama; ilk iki seferde gosterilir.</summary>
[DisallowMultipleComponent]
public sealed class ThemeIntro : MonoBehaviour
{
    public static void Attach(GameObject host, int level)
    {
        if (GeneratedLevels.IsIce(level) || GeneratedLevels.IsVolcano(level)) host.AddComponent<ThemeIntro>();
    }

    private IEnumerator Start()
    {
        bool ice = GeneratedLevels.IsIce(LevelProgression.GetCurrentLevel());
        string key = ice ? "theme_intro_ice" : "theme_intro_volcano";
        int seen = PlayerPrefs.GetInt(key, 0);
        if (seen >= 2) yield break;
        while (GameplayStartSfx.Playing) yield return null;
        yield return new WaitForSecondsRealtime(0.8f);
        TopDownStepMove2D p = TopDownStepMove2D.Instance;
        if (p == null || Guide.IsShowing) yield break;
        PlayerPrefs.SetInt(key, seen + 1);
        PlayerPrefs.Save();
        Guide.Say(GuideTarget.World(p.transform), ice ? "ICE! YOUR CAR SLIDES\nUNTIL SOMETHING STOPS IT" : "EVERY MOVE MAKES\nTHE LAVA RISE!", 3.2f);
    }
}
