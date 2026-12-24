/// <summary>O anki levelin istatistikleri (her sahne acilisinda sifirlanir).</summary>
public static class GameStats
{
    /// <summary>Bir levelde en fazla kac kez arabaya carpilabilir; sonuncusunda level kaybedilir.</summary>
    public const int MaxCrashes = 3;

    /// <summary>Bu levelde yapilan hamle sayisi (arabaya dokunus + surus).</summary>
    public static int Moves { get; private set; }

    /// <summary>Bu levelde onu kapali arabaya surulme sayisi.</summary>
    public static int Crashes { get; private set; }

    private static int _bonusMoves;
    private static int _limitLevel = -1;
    private static int _limit;

    /// <summary>
    /// Bu levelin hamle siniri: tablo degeri, oyuncuya gore ayarlanir (AdaptiveDifficulty; bu levelde takildiysa
    /// biraz daha fazla, cok rahat geciyorsa fazladan payin bir kismi kisilir) + odullu "devam" ile gelen hamleler.
    /// Level icinde degismesin diye levelin ilk sorgusunda hesaplanip saklanir.
    /// </summary>
    public static int MoveLimit
    {
        get
        {
            int level = LevelProgression.GetCurrentLevel();
            if (level != _limitLevel)
            {
                _limitLevel = level;
                _limit = AdaptiveDifficulty.ScaleRounded(LevelMoveLimits.ForLevel(level), AdaptiveDifficulty.Puzzle, level, 0.35f, 0.08f, 5);
            }
            return _limit == int.MaxValue ? _limit : _limit + _bonusMoves;
        }
    }

    /// <summary>Bu levelde hamle siniri var mi? (ilk levellerde yok)</summary>
    public static bool HasMoveLimit => LevelMoveLimits.HasLimit(LevelProgression.GetCurrentLevel());

    public static int MovesLeft => HasMoveLimit ? System.Math.Max(0, MoveLimit - Moves) : int.MaxValue;

    public static bool OutOfMoves => HasMoveLimit && Moves >= MoveLimit;

    public static int HeartsLeft => System.Math.Max(0, MaxCrashes - Crashes);

    public static void Reset()
    {
        Moves = 0;
        Crashes = 0;
        _bonusMoves = 0;
        _limitLevel = -1;
    }

    /// <summary>"Devam": geri verilen carpisma hakki (kalkan).</summary>
    public static void RestoreShields(int n) => Crashes = System.Math.Max(0, Crashes - System.Math.Max(0, n));

    /// <summary>Odullu "devam": hamle hakkina ekleme (sadece bu level).</summary>
    public static void AddBonusMoves(int n) => _bonusMoves += System.Math.Max(0, n);

    public static void AddMove() { Moves++; PuzzleRun.Moves++; }

    public static void AddCrash() { Crashes++; PuzzleRun.Crashes++; }
}
