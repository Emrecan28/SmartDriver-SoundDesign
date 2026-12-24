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
/// Yeni araba eklemek: Tools/Cars icinde ciz (model + kucuk resim + ustten gorunus uretir), buraya bir satir ekle.
/// </summary>
public static class CarCatalog
{
    public const string DefaultId = "rookie";

    // Arabalar: gercek araclarin SINIFINDAN ilham alan, tamamen bize ait tasarimlar (logo, marka adi, markaya ozgu
    // imza detay yok). Sinif sirasina gore: minivan -> aile sedani -> sicak hatchback -> roadster -> elektrikli ->
    // is adami spor sedani -> luks SUV -> V8 kas arabasi -> luks coupe (ucretli) -> pist arabasi (ucretli).
    public static readonly List<CarDef> All = new List<CarDef>
    {
        new CarDef { Id = "rookie",    Name = "KERVAN",    Tagline = "FAMILY VAN",         PriceType = CarPriceType.Free,                       Speed = 2, Handling = 2, Accel = 2 },
        new CarDef { Id = "bolt",      Name = "POYRAZ",    Tagline = "FOUR-DOOR SEDAN",    PriceType = CarPriceType.Coins,   CoinPrice = 600,   Speed = 2, Handling = 3, Accel = 2 },
        new CarDef { Id = "frost",     Name = "PİRE 16V",     Tagline = "BUILT IN THE 90s, STILL QUICK",   PriceType = CarPriceType.Coins,   CoinPrice = 1200,  Speed = 2, Handling = 4, Accel = 3 },
        new CarDef { Id = "desertfox", Name = "MELTEM S",   Tagline = "OPEN-TOP TWO-SEATER",      PriceType = CarPriceType.Coins,   CoinPrice = 2000,  Speed = 3, Handling = 4, Accel = 4 },
        new CarDef { Id = "redhawk",   Name = "AMPER",   Tagline = "ELECTRIC, NO GEARS",  PriceType = CarPriceType.Coins,   CoinPrice = 3000,  Speed = 4, Handling = 3, Accel = 5 },
        new CarDef { Id = "midnight",  Name = "KARAYEL V6",   Tagline = "TWIN-TURBO V6 SEDAN",    PriceType = CarPriceType.Coins,   CoinPrice = 4500,  Speed = 4, Handling = 4, Accel = 4 },
        new CarDef { Id = "apex",      Name = "KAÇKAR",   Tagline = "BIG SIX-CYLINDER SUV",   PriceType = CarPriceType.Coins,   CoinPrice = 6500,  Speed = 4, Handling = 4, Accel = 4 },
        new CarDef { Id = "stormgt",   Name = "DORU V8",    Tagline = "V8, LOUD AND PROUD",          PriceType = CarPriceType.Coins,   CoinPrice = 9000,  Speed = 5, Handling = 4, Accel = 5 },
        // gercek parayla alinan iki luks araba
        new CarDef { Id = "prime",     Name = "PARS GT",  Tagline = "TWIN-TURBO COUPE", PriceType = CarPriceType.Premium, ProductId = "car_prime",   PriceLabel = "$2.99", Speed = 5, Handling = 5, Accel = 5 },
        new CarDef { Id = "phantom",   Name = "ATMACA RS", Tagline = "RACE CAR WITH PLATES",      PriceType = CarPriceType.Premium, ProductId = "car_phantom", PriceLabel = "$1.99", Speed = 5, Handling = 5, Accel = 5 },
    };

    // ucaklar (HANGAR): her biri farkli model. SPEED = hiz, HANDLING = yatis / manevra, ACCEL = yakit verimi
    public static readonly List<CarDef> Planes = new List<CarDef>
    {
        new CarDef { World = GameWorld.Plane, Id = "p_rookie",   Name = "SWALLOW", Tagline = "TWIN-ENGINE AIRLINER",   PriceType = CarPriceType.Free,                        Speed = 2, Handling = 3, Accel = 3 },
        new CarDef { World = GameWorld.Plane, Id = "p_sunset",   Name = "SPARROW 3",      Tagline = "SMALL BUSINESS JET",      PriceType = CarPriceType.Coins,   CoinPrice = 800,   Speed = 3, Handling = 3, Accel = 3 },
        new CarDef { World = GameWorld.Plane, Id = "p_acro", Name = "DRAGONFLY", Tagline = "STUNT PLANE", PriceType = CarPriceType.Coins, CoinPrice = 1200, Speed = 2, Handling = 5, Accel = 3 },
        new CarDef { World = GameWorld.Plane, Id = "p_arctic",   Name = "STORK 60",    Tagline = "AIRLINER FROM THE SIXTIES",       PriceType = CarPriceType.Coins,   CoinPrice = 1500,  Speed = 3, Handling = 4, Accel = 3 },
        new CarDef { World = GameWorld.Plane, Id = "p_jungle",   Name = "CRANE",    Tagline = "FOUR PROPS, TRIPLE TAIL", PriceType = CarPriceType.Coins, CoinPrice = 2500,  Speed = 3, Handling = 4, Accel = 4 },
        new CarDef { World = GameWorld.Plane, Id = "p_atlas", Name = "PACK MULE", Tagline = "MILITARY CARGO PLANE", PriceType = CarPriceType.Coins, CoinPrice = 3000, Speed = 2, Handling = 2, Accel = 2 },
        new CarDef { World = GameWorld.Plane, Id = "p_royal",    Name = "SULTAN 400",      Tagline = "FOUR-ENGINE JUMBO",    PriceType = CarPriceType.Coins,   CoinPrice = 4000,  Speed = 4, Handling = 3, Accel = 4 },
        new CarDef { World = GameWorld.Plane, Id = "p_falcon", Name = "HAWK F2", Tagline = "TWIN-ENGINE FIGHTER", PriceType = CarPriceType.Coins, CoinPrice = 6000, Speed = 5, Handling = 5, Accel = 5 },
        new CarDef { World = GameWorld.Plane, Id = "p_mach",     Name = "MACH 2", Tagline = "OUTRUNS ITS OWN SOUND",     PriceType = CarPriceType.Coins,   CoinPrice = 8000,  Speed = 5, Handling = 3, Accel = 4 },
        new CarDef { World = GameWorld.Plane, Id = "p_titan",    Name = "TAURUS 800",      Tagline = "TWO FULL DECKS",     PriceType = CarPriceType.Coins,   CoinPrice = 10000, Speed = 4, Handling = 2, Accel = 4 },
        // gercek parayla alinan iki luks ozel jet
        new CarDef { World = GameWorld.Plane, Id = "p_stealth",  Name = "SAPPHIRE 3",     Tagline = "THREE-ENGINE PRIVATE JET",  PriceType = CarPriceType.Premium, ProductId = "plane_stealth",  PriceLabel = "$1.99", Speed = 5, Handling = 5, Accel = 5 },
        new CarDef { World = GameWorld.Plane, Id = "p_goldwing", Name = "NIGHT OWL",       Tagline = "BLACK AND GOLD PRIVATE JET", PriceType = CarPriceType.Premium, ProductId = "plane_goldwing", PriceLabel = "$2.99", Speed = 5, Handling = 5, Accel = 5 },
    };

    // tekneler (MARINA): her biri farkli model. SPEED = hiz, HANDLING = dumen, ACCEL = guc
    public static readonly List<CarDef> Ships = new List<CarDef>
    {
        new CarDef { World = GameWorld.Ship, Id = "s_rookie", Name = "NAZLI",     Tagline = "VARNISHED WOODEN RUNABOUT", PriceType = CarPriceType.Free,                        Speed = 2, Handling = 3, Accel = 2 },
        new CarDef { World = GameWorld.Ship, Id = "s_coral",  Name = "BADEM",    Tagline = "OPEN-BOW DAY BOAT",        PriceType = CarPriceType.Coins,   CoinPrice = 600,   Speed = 3, Handling = 3, Accel = 3 },
        new CarDef { World = GameWorld.Ship, Id = "s_lemon",  Name = "ZIPKIN",       Tagline = "NARROW HULL, CUTS THE WAVES",        PriceType = CarPriceType.Coins,   CoinPrice = 1200,  Speed = 3, Handling = 4, Accel = 3 },
        new CarDef { World = GameWorld.Ship, Id = "s_grape",  Name = "LÜFER",    Tagline = "SPORT FISHING BOAT",            PriceType = CarPriceType.Coins,   CoinPrice = 2200,  Speed = 3, Handling = 4, Accel = 4 },
        new CarDef { World = GameWorld.Ship, Id = "s_orca",   Name = "YAKAMOZ",      Tagline = "SPORTS CRUISER WITH A CABIN",    PriceType = CarPriceType.Coins,   CoinPrice = 3600,  Speed = 4, Handling = 4, Accel = 4 },
        new CarDef { World = GameWorld.Ship, Id = "s_bulldog", Name = "KOCA YUSUF",  Tagline = "HARBOR TUGBOAT",          PriceType = CarPriceType.Coins,   CoinPrice = 1800,  Speed = 2, Handling = 4, Accel = 4 },
        new CarDef { World = GameWorld.Ship, Id = "s_mistral", Name = "İMBAT",  Tagline = "SAILING YACHT",     PriceType = CarPriceType.Coins,   CoinPrice = 2800,  Speed = 2, Handling = 3, Accel = 2 },
        new CarDef { World = GameWorld.Ship, Id = "s_titan",   Name = "BOĞAZİÇİ",    Tagline = "CONTAINER SHIP",    PriceType = CarPriceType.Coins,   CoinPrice = 4500,  Speed = 2, Handling = 2, Accel = 1 },
        new CarDef { World = GameWorld.Ship, Id = "s_aurora",  Name = "MEHTAP",   Tagline = "MOTOR YACHT",       PriceType = CarPriceType.Coins,   CoinPrice = 6500,  Speed = 3, Handling = 3, Accel = 2 },
        new CarDef { World = GameWorld.Ship, Id = "s_empress", Name = "PİRİ REİS",  Tagline = "EXPEDITION YACHT",     PriceType = CarPriceType.Coins,   CoinPrice = 9000,  Speed = 4, Handling = 3, Accel = 3 },
        new CarDef { World = GameWorld.Ship, Id = "s_neon",   Name = "DELİ DALGA",    Tagline = "OFFSHORE RACE BOAT",     PriceType = CarPriceType.Premium, ProductId = "ship_neon", PriceLabel = "$1.99", Speed = 5, Handling = 4, Accel = 5 },
        new CarDef { World = GameWorld.Ship, Id = "s_gold",   Name = "HÜRREM", Tagline = "YACHT WITH POOL AND HELIPAD", PriceType = CarPriceType.Premium, ProductId = "ship_gold", PriceLabel = "$2.99", Speed = 5, Handling = 5, Accel = 5 },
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
        // resimler sikistirilmis PNG olarak durur (oyunda yer kaplamasin), ilk istendiginde acilir
        TextAsset ta = Resources.Load<TextAsset>("Garage/Thumbs/" + car.Id);
        if (ta != null)
        {
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Thumb_" + car.Id, wrapMode = TextureWrapMode.Clamp };
            if (t.LoadImage(ta.bytes, true)) s = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
            Resources.UnloadAsset(ta);
        }
        if (s == null) s = GetSprite(car);
        Thumbs[car.Id] = s;
        return s;
    }

    public static Sprite GetSprite(CarDef car)
    {
        if (car == null) return null;
        if (Sprites.TryGetValue(car.Id, out Sprite s) && s != null) return s;
        if (car.World == GameWorld.Car)
        {
            // ustten gorunus: sikistirilmis PNG verisi, resmin boyu = arabanin boyu
            TextAsset ta = Resources.Load<TextAsset>(car.SpritePath);
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Car_" + car.Id, wrapMode = TextureWrapMode.Clamp };
            if (ta != null && t.LoadImage(ta.bytes, true)) s = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), t.height / BodyLength, 0, SpriteMeshType.FullRect);
            if (ta != null) Resources.UnloadAsset(ta);
        }
        else s = Resources.Load<Sprite>(car.SpritePath);
        Sprites[car.Id] = s;
        return s;
    }

    /// <summary>Carpisma kutusu boyu (dunya birimi). Her araba bu kutunun ICINDE cizildi
    /// (kucuk arabalar daha kisa / dar, hicbiri kutudan tasmaz, carpisma alani hep ayni).</summary>
    public const float BodyLength = 1.423f;
    public const float BodyWidth = 0.7038f;
}
