/// <summary>
/// Eski cagrilar icin yonlendirici: FLY / SAIL artik serbest ucus / serbest seyir acar
/// (kariyer gorevleri MAP'ten, siradaki gorev START'tan).
/// </summary>
public static class WorldRunGame
{
    public static void Launch(GameWorld world)
    {
        if (world == GameWorld.Ship) SeGame.LaunchFree();
        else FlightGame3D.LaunchFree();
    }
}
