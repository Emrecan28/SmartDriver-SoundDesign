/// <summary>
/// Her levelin hamle siniri. Bilerek cok comert: en kisa cozumun (bilgisayarla bulundu)
/// ilk levellerde ~3 kati, son levellerde ~2.2 kati + 10 yedek hamle, 5'in katina yuvarlanir.
/// </summary>
public static class LevelMoveLimits
{
    /// <summary>Bu levele kadar (dahil) hamle siniri yoktur; oyuncu rahatca ogrenir.</summary>
    public const int UnlimitedUpToLevel = 5;

    public static bool HasLimit(int level) => level > UnlimitedUpToLevel;

    private static readonly int[] Limits =
    {
        40, 50, 40, 40, 50, 55, 55, 50, 60, 50,
        60, 55, 55, 60, 60, 55, 65, 55, 55, 60,
        70, 60, 55, 70, 60, 60, 70, 70, 70, 70,
        70, 70, 70, 65, 70, 65, 65, 75, 75, 70,
        75, 85, 75, 75, 65, 75, 80, 75, 85, 80
    };

    /// <summary>Hamle siniri; sinirsiz levellerde int.MaxValue.</summary>
    public static int ForLevel(int level)
    {
        if (level < 1) level = 1;
        if (!HasLimit(level)) return int.MaxValue;
        if (GeneratedLevels.IsGenerated(level)) return GeneratedLevels.MoveLimit(level);
        if (level <= Limits.Length) return Limits[level - 1];
        return Limits[Limits.Length - 1];
    }
}
