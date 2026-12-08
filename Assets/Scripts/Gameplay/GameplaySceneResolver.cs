using System;
using UnityEngine;

public static class GameplaySceneResolver
{
    public const string DefaultBaseName = "Gameplayscene";

    public static string ResolveGameplaySceneName(int level, string baseGameplaySceneName)
    {
        string baseName = string.IsNullOrWhiteSpace(baseGameplaySceneName) ? DefaultBaseName : baseGameplaySceneName.Trim();
        // 51+ : uretilen bolum, mevcut bir haritanin sahnesinde kurulur
        if (GeneratedLevels.IsGenerated(level)) return GeneratedLevels.SceneFor(level, baseName);
        if (level <= 1) return baseName;

        string a = baseName + "_Level" + level;
        string b = baseName + level;
        if (Application.CanStreamedLevelBeLoaded(a)) return a;
        if (Application.CanStreamedLevelBeLoaded(b)) return b;
        return a;
    }

    /// <summary>
    /// Sahne adindan level numarasini cikarir.
    /// "Gameplayscene" -> 1, "Gameplayscene_Level3" -> 3, "Gameplayscene3" -> 3.
    /// Gameplay sahnesi degilse false doner.
    /// </summary>
    public static bool TryGetLevelFromSceneName(string sceneName, out int level, string baseGameplaySceneName = DefaultBaseName)
    {
        level = 0;
        if (string.IsNullOrWhiteSpace(sceneName)) return false;

        string baseName = string.IsNullOrWhiteSpace(baseGameplaySceneName) ? DefaultBaseName : baseGameplaySceneName.Trim();
        string s = sceneName.Trim();
        if (!s.StartsWith(baseName, StringComparison.OrdinalIgnoreCase)) return false;

        string tail = s.Substring(baseName.Length);
        if (tail.Length == 0)
        {
            level = 1;
            return true;
        }

        if (tail.StartsWith("_Level", StringComparison.OrdinalIgnoreCase)) tail = tail.Substring("_Level".Length);

        if (int.TryParse(tail, out int parsed) && parsed >= 1)
        {
            level = parsed;
            return true;
        }

        return false;
    }
}
