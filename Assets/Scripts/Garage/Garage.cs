using System.Collections.Generic;
using UnityEngine;

/// <summary>Hangi araclar oyuncuya ait ve hangisi secili (PlayerPrefs).</summary>
public static class Garage
{
    private const string OwnedKey = "garage_owned";
    private const string SelectedKey = "garage_selected";

    public static event System.Action<string> SelectedChanged;
    public static event System.Action<string> CarUnlocked;

    private static HashSet<string> _owned;

    private static HashSet<string> Owned
    {
        get
        {
            if (_owned != null) return _owned;
            _owned = new HashSet<string>();
            string raw = PlayerPrefs.GetString(OwnedKey, "");
            if (!string.IsNullOrEmpty(raw))
                foreach (string s in raw.Split(','))
                    if (!string.IsNullOrEmpty(s)) _owned.Add(s);
            return _owned;
        }
    }

    public static bool IsOwned(string id)
    {
        CarDef car = CarCatalog.Get(id);
        if (car == null) return false;
        return car.PriceType == CarPriceType.Free || Owned.Contains(id);
    }

    public static void Unlock(string id)
    {
        if (CarCatalog.Get(id) == null || Owned.Contains(id)) return;
        Owned.Add(id);
        PlayerPrefs.SetString(OwnedKey, string.Join(",", Owned));
        PlayerPrefs.Save();
        CarUnlocked?.Invoke(id);
    }

    public static string SelectedId
    {
        get
        {
            string id = PlayerPrefs.GetString(SelectedKey, CarCatalog.DefaultId);
            return IsOwned(id) ? id : CarCatalog.DefaultId;
        }
    }

    public static CarDef Selected => CarCatalog.Get(SelectedId) ?? CarCatalog.Get(CarCatalog.DefaultId);

    private static string KeyFor(GameWorld w) => w == GameWorld.Car ? SelectedKey : WorldState.Prefix(w) + "_garage_selected";

    /// <summary>Dunyanin secili araci (ucak / tekne / araba).</summary>
    public static string SelectedIdFor(GameWorld w)
    {
        if (w == GameWorld.Car) return SelectedId;
        string def = CarCatalog.DefaultFor(w);
        string id = PlayerPrefs.GetString(KeyFor(w), def);
        CarDef c = CarCatalog.Get(id);
        return c != null && c.World == w && IsOwned(id) ? id : def;
    }

    public static CarDef SelectedFor(GameWorld w) => CarCatalog.Get(SelectedIdFor(w)) ?? CarCatalog.Get(CarCatalog.DefaultFor(w));

    public static bool Select(string id)
    {
        if (!IsOwned(id)) return false;
        CarDef c = CarCatalog.Get(id);
        PlayerPrefs.SetString(KeyFor(c != null ? c.World : GameWorld.Car), id);
        PlayerPrefs.Save();
        SelectedChanged?.Invoke(id);
        if (c != null && c.World == GameWorld.Car) EngineSynth.RevPreview(id);   // secilen arabanin motorunu duyur
        return true;
    }

    public static int OwnedCount
    {
        get
        {
            int n = 0;
            foreach (CarDef c in CarCatalog.All) if (IsOwned(c.Id)) n++;
            return n;
        }
    }
}
