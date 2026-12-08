using System.Collections.Generic;
using UnityEngine;

/// <summary>Bir arac nasil elde edilir.</summary>
public enum CarPriceType
{
    Free,       // bastan acik
    Coins,      // oyun ici coin ile
    Premium     // gercek para ile (magaza / IAP)
}

/// <summary>Garajdaki bir aracin tanimi. Tum gorseller bu projede uretilmistir (bize ait).</summary>
public sealed class CarDef
{
    public string Id;
    public string Name;
    public string Tagline;
    public CarPriceType PriceType;
    public int CoinPrice;
    /// <summary>Magaza urun kimligi (Google Play / App Store'da ayni kimlikle tanimlanmali).</summary>
    public string ProductId;
    /// <summary>Magaza baglanana kadar gosterilecek fiyat yazisi.</summary>
    public string PriceLabel;
    /// <summary>Driver modu icin 1..5: azami hiz, direksiyon, hizlanma.</summary>
    public int Speed, Handling, Accel;
    /// <summary>Hangi dunyanin araci (araba / ucak / tekne).</summary>
    public GameWorld World = GameWorld.Car;

    public string SpritePath => World == GameWorld.Plane ? "Worlds/Garage/plane_" + Id
        : World == GameWorld.Ship ? "Worlds/Garage/ship_" + Id
        : "Garage/Cars/car_" + Id;
}

/// <summary>
/// Arac katalogu: fiyatlar ve ozellikler burada tek yerden ayarlanir.
/// Yeni arac eklemek: gorseli Resources/Garage/Cars/car_ID.png olarak koy, buraya bir satir ekle.
/// </summary>
public static class CarCatalog
{
    public const string DefaultId = "rookie";

    // Arabalar: gercek araclarin SINIFINDAN ilham alan, tamamen bize ait tasarimlar (logo, marka adi, markaya ozgu
    // imza detay yok). Sinif sirasina gore: van -> kompakt sedan -> sehir hatch -> sportif hatch -> elektrikli ->
    // premium sport sedan -> luks SUV -> performans coupe -> pist arabasi.
    public static readonly List<CarDef> All = new List<CarDef>
    {
        new CarDef { Id = "rookie",    Name = "TOURA",    Tagline = "THE FAMILY VAN",         PriceType = CarPriceType.Free,                       Speed = 2, Handling = 2, Accel = 2 },
        new CarDef { Id = "bolt",      Name = "ELARA",    Tagline = "COMFY COMPACT SEDAN",    PriceType = CarPriceType.Coins,   CoinPrice = 600,   Speed = 2, Handling = 3, Accel = 2 },
        new CarDef { Id = "frost",     Name = "LUMA",     Tagline = "NIMBLE CITY HATCH",      PriceType = CarPriceType.Coins,   CoinPrice = 1200,  Speed = 2, Handling = 4, Accel = 3 },
        new CarDef { Id = "desertfox", Name = "ZEPHRA",   Tagline = "SPORTY HATCH COUPE",     PriceType = CarPriceType.Coins,   CoinPrice = 2000,  Speed = 3, Handling = 4, Accel = 4 },
        new CarDef { Id = "redhawk",   Name = "QUANTA",   Tagline = "SILENT ELECTRIC POWER",  PriceType = CarPriceType.Coins,   CoinPrice = 3000,  Speed = 4, Handling = 3, Accel = 5 },
        new CarDef { Id = "midnight",  Name = "VIRTUA",   Tagline = "PREMIUM SPORT SEDAN",    PriceType = CarPriceType.Coins,   CoinPrice = 4500,  Speed = 4, Handling = 4, Accel = 4 },
        new CarDef { Id = "apex",      Name = "FJORDA",   Tagline = "LUXURY SEVEN-SEATER",    PriceType = CarPriceType.Coins,   CoinPrice = 6500,  Speed = 4, Handling = 4, Accel = 4 },
        new CarDef { Id = "stormgt",   Name = "VANTA",    Tagline = "PERFORMANCE COUPE",      PriceType = CarPriceType.Coins,   CoinPrice = 9000,  Speed = 5, Handling = 4, Accel = 5 },
        new CarDef { Id = "phantom",   Name = "ZENITH R", Tagline = "BORN ON THE TRACK",      PriceType = CarPriceType.Premium, ProductId = "car_phantom", PriceLabel = "$1.99", Speed = 5, Handling = 5, Accel = 5 },
    };

    // ucaklar (HANGAR): her biri farkli model. SPEED = hiz, HANDLING = yatis / manevra, ACCEL = yakit verimi
    public static readonly List<CarDef> Planes = new List<CarDef>
    {
        new CarDef { World = GameWorld.Plane, Id = "p_rookie",   Name = "SKY ROOKIE", Tagline = "THE TRUSTY TWIN JET",   PriceType = CarPriceType.Free,                        Speed = 2, Handling = 3, Accel = 3 },
        new CarDef { World = GameWorld.Plane, Id = "p_sunset",   Name = "ARROW",      Tagline = "SLIM AND ELEGANT",      PriceType = CarPriceType.Coins,   CoinPrice = 800,   Speed = 3, Handling = 3, Accel = 3 },
        new CarDef { World = GameWorld.Plane, Id = "p_acro", Name = "ACRO", Tagline = "AEROBATIC STUNT PLANE", PriceType = CarPriceType.Coins, CoinPrice = 1200, Speed = 2, Handling = 5, Accel = 3 },
        new CarDef { World = GameWorld.Plane, Id = "p_arctic",   Name = "SPARROW",    Tagline = "CLASSIC JET AGE",       PriceType = CarPriceType.Coins,   CoinPrice = 1500,  Speed = 3, Handling = 4, Accel = 3 },
        new CarDef { World = GameWorld.Plane, Id = "p_jungle",   Name = "DOLPHIN",    Tagline = "FOUR PROPS, TRIPLE TAIL", PriceType = CarPriceType.Coins, CoinPrice = 2500,  Speed = 3, Handling = 4, Accel = 4 },
        new CarDef { World = GameWorld.Plane, Id = "p_atlas", Name = "ATLAS", Tagline = "HEAVY CARGO LIFTER", PriceType = CarPriceType.Coins, CoinPrice = 3000, Speed = 2, Handling = 2, Accel = 2 },
        new CarDef { World = GameWorld.Plane, Id = "p_royal",    Name = "QUEEN",      Tagline = "QUEEN OF THE SKIES",    PriceType = CarPriceType.Coins,   CoinPrice = 4000,  Speed = 4, Handling = 3, Accel = 4 },
        new CarDef { World = GameWorld.Plane, Id = "p_falcon", Name = "FALCON", Tagline = "TWIN-TAIL FIGHTER JET", PriceType = CarPriceType.Coins, CoinPrice = 6000, Speed = 5, Handling = 5, Accel = 5 },
        new CarDef { World = GameWorld.Plane, Id = "p_stealth",  Name = "SUPERSONIC", Tagline = "FASTER THAN SOUND",     PriceType = CarPriceType.Premium, ProductId = "plane_stealth",  PriceLabel = "$1.99", Speed = 5, Handling = 4, Accel = 5 },
        new CarDef { World = GameWorld.Plane, Id = "p_goldwing", Name = "TITAN",      Tagline = "DOUBLE-DECK GIANT",     PriceType = CarPriceType.Premium, ProductId = "plane_goldwing", PriceLabel = "$2.99", Speed = 5, Handling = 5, Accel = 5 },
    };

    // tekneler (MARINA): her biri farkli model. SPEED = hiz, HANDLING = dumen, ACCEL = guc
    public static readonly List<CarDef> Ships = new List<CarDef>
    {
        new CarDef { World = GameWorld.Ship, Id = "s_rookie", Name = "DOLCE",     Tagline = "CLASSIC WOODEN RUNABOUT", PriceType = CarPriceType.Free,                        Speed = 2, Handling = 3, Accel = 2 },
        new CarDef { World = GameWorld.Ship, Id = "s_coral",  Name = "SPRINT",    Tagline = "WEEKEND BOWRIDER",        PriceType = CarPriceType.Coins,   CoinPrice = 600,   Speed = 3, Handling = 3, Accel = 3 },
        new CarDef { World = GameWorld.Ship, Id = "s_lemon",  Name = "AXE",       Tagline = "SHARP BOW, T-TOP",        PriceType = CarPriceType.Coins,   CoinPrice = 1200,  Speed = 3, Handling = 4, Accel = 3 },
        new CarDef { World = GameWorld.Ship, Id = "s_grape",  Name = "MARLIN",    Tagline = "SPORT FISHER",            PriceType = CarPriceType.Coins,   CoinPrice = 2200,  Speed = 3, Handling = 4, Accel = 4 },
        new CarDef { World = GameWorld.Ship, Id = "s_orca",   Name = "HAWK",      Tagline = "SLEEK SPORTS CRUISER",    PriceType = CarPriceType.Coins,   CoinPrice = 3600,  Speed = 4, Handling = 4, Accel = 4 },
        new CarDef { World = GameWorld.Ship, Id = "s_bulldog", Name = "BULLDOG",  Tagline = "HARBOR TUGBOAT",          PriceType = CarPriceType.Coins,   CoinPrice = 1800,  Speed = 2, Handling = 4, Accel = 4 },
        new CarDef { World = GameWorld.Ship, Id = "s_mistral", Name = "MISTRAL",  Tagline = "OCEAN SAILING YACHT",     PriceType = CarPriceType.Coins,   CoinPrice = 2800,  Speed = 2, Handling = 3, Accel = 2 },
        new CarDef { World = GameWorld.Ship, Id = "s_titan",   Name = "TITAN",    Tagline = "CONTAINER CARGO SHIP",    PriceType = CarPriceType.Coins,   CoinPrice = 4500,  Speed = 2, Handling = 2, Accel = 1 },
        new CarDef { World = GameWorld.Ship, Id = "s_aurora",  Name = "AURORA",   Tagline = "LUXURY SUPERYACHT",       PriceType = CarPriceType.Coins,   CoinPrice = 6500,  Speed = 3, Handling = 3, Accel = 2 },
        new CarDef { World = GameWorld.Ship, Id = "s_empress", Name = "EMPRESS",  Tagline = "EXPLORER MEGA YACHT",     PriceType = CarPriceType.Coins,   CoinPrice = 9000,  Speed = 4, Handling = 3, Accel = 3 },
        new CarDef { World = GameWorld.Ship, Id = "s_neon",   Name = "JETSTREAM", Tagline = "JET HYDROPLANE",          PriceType = CarPriceType.Premium, ProductId = "ship_neon", PriceLabel = "$1.99", Speed = 5, Handling = 4, Accel = 5 },
        new CarDef { World = GameWorld.Ship, Id = "s_gold",   Name = "FUTURA",    Tagline = "FUTURE SUPERBOAT",        PriceType = CarPriceType.Premium, ProductId = "ship_gold", PriceLabel = "$2.99", Speed = 5, Handling = 5, Accel = 5 },
    };

    public static List<CarDef> ForWorld(GameWorld w) => w == GameWorld.Plane ? Planes : w == GameWorld.Ship ? Ships : All;

    public static string DefaultFor(GameWorld w) => w == GameWorld.Plane ? "p_rookie" : w == GameWorld.Ship ? "s_rookie" : DefaultId;

    private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

    /// <summary>Kimlige gore arac (tum dunyalarda; kimlikler benzersiz).</summary>
    public static CarDef Get(string id)
    {
        for (int i = 0; i < All.Count; i++)
            if (All[i].Id == id) return All[i];
        for (int i = 0; i < Planes.Count; i++)
            if (Planes[i].Id == id) return Planes[i];
        for (int i = 0; i < Ships.Count; i++)
            if (Ships[i].Id == id) return Ships[i];
        return null;
    }

    public static int IndexOf(string id) => IndexOf(All, id);

    public static int IndexOf(List<CarDef> list, string id)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i].Id == id) return i;
        return 0;
    }

    private static readonly Dictionary<string, Sprite> Thumbs = new Dictionary<string, Sprite>();

    /// <summary>Garaj seridindeki kucuk resim: varsa 3B gorunum (Resources/Garage/Thumbs/id), yoksa oyun ici resmi.</summary>
    public static Sprite GetThumb(CarDef car)
    {
        if (car == null) return null;
        if (Thumbs.TryGetValue(car.Id, out Sprite s) && s != null) return s;
        s = Resources.Load<Sprite>("Garage/Thumbs/" + car.Id);
        if (s == null) s = GetSprite(car);
        Thumbs[car.Id] = s;
        return s;
    }

    public static Sprite GetSprite(CarDef car)
    {
        if (car == null) return null;
        if (Sprites.TryGetValue(car.Id, out Sprite s) && s != null) return s;
        s = Resources.Load<Sprite>(car.SpritePath);
        Sprites[car.Id] = s;
        return s;
    }

    /// <summary>Carpisma kutusu boyu (dunya birimi). Sprite'lar 600 PPU; her araba bu kutunun ICINDE cizildi
    /// (kucuk arabalar daha kisa / dar, hicbiri kutudan tasmaz, carpisma alani hep ayni).</summary>
    public const float BodyLength = 1.423f;
    public const float BodyWidth = 0.7038f;
}
