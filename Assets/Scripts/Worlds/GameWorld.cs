using UnityEngine;

/// <summary>Oyundaki uc dunya: araba (asil oyun), havalimani ve liman. Hepsi ayni coin cuzdanini kullanir.</summary>
public enum GameWorld
{
    Car = 0,
    Plane = 1,
    Ship = 2
}

/// <summary>Secili dunya (ana menude oklarla degisir) ve dunya bilgileri.</summary>
public static class WorldState
{
    private const string Key = "game_world";

    /// <summary>Dunya degisince (yeni dunya ile) cagrilir.</summary>
    public static event System.Action<GameWorld> Changed;

    public static GameWorld Current
    {
        get => (GameWorld)Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, 2);
        set
        {
            if (value == Current) return;
            PlayerPrefs.SetInt(Key, (int)value);
            PlayerPrefs.Save();
            Changed?.Invoke(value);
        }
    }

    /// <summary>Kayit anahtarlari ve kaynak klasorleri icin kisa ad.</summary>
    public static string Prefix(GameWorld w) => w == GameWorld.Plane ? "plane" : w == GameWorld.Ship ? "ship" : "car";

    public static string Title(GameWorld w) => w == GameWorld.Plane ? "AIRPORT" : w == GameWorld.Ship ? "HARBOR" : "CITY";

    /// <summary>Sonsuz modun adi (DRIVE butonu).</summary>
    public static string RunTitle(GameWorld w) => w == GameWorld.Plane ? "SKY RUN" : w == GameWorld.Ship ? "SEA RUN" : "DRIVE";

    public static Color Accent(GameWorld w) =>
        w == GameWorld.Plane ? new Color32(70, 170, 255, 255) : w == GameWorld.Ship ? new Color32(30, 200, 200, 255) : new Color32(255, 180, 40, 255);
}
