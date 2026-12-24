using UnityEngine;

/// <summary>
/// Gercek para ile satin alma icin magaza arayuzu. Su an yer tutucu (PlaceholderStore) bagli:
/// editorde satin alma basarili sayilir (test icin), telefonda "yakinda" der.
/// Unity IAP (In-App Purchasing) paketi eklenince bu arayuzu uygulayan bir sinif yazilip
/// PurchaseService.Store'a atanir; garaj kodu degismez.
/// </summary>
public interface IPremiumStore
{
    bool IsReady { get; }
    /// <summary>Magazadaki yerel fiyat yazisi (or. "₺49,99"); bilinmiyorsa null.</summary>
    string GetLocalizedPrice(string productId);
    void Purchase(string productId, System.Action<bool, string> done);
    /// <summary>Onceki kalici satin almalari geri yukler: her biri icin deliver(productId), sonunda done(basarili, mesaj).</summary>
    void Restore(System.Action<string> deliver, System.Action<bool, string> done);
}

public sealed class PlaceholderStore : IPremiumStore
{
    /// <summary>Editor ve gelistirici surumu: satin alma deneme olarak basarili sayilir. Yayin surumunde kapali.</summary>
    private static bool Test => Application.isEditor || Debug.isDebugBuild;

    public bool IsReady => Test;
    public string GetLocalizedPrice(string productId) => null;

    public void Purchase(string productId, System.Action<bool, string> done)
    {
        if (Test)
        {
            done?.Invoke(true, "TEST PURCHASE (EDITOR)");
            return;
        }
        done?.Invoke(false, "STORE COMING SOON!");
    }

    public void Restore(System.Action<string> deliver, System.Action<bool, string> done)
        => done?.Invoke(Test, Test ? "NOTHING TO RESTORE" : "STORE COMING SOON!");
}

/// <summary>Garajdaki satin alma islemleri tek yerden: coin veya magaza.</summary>
public static class PurchaseService
{
    public static IPremiumStore Store = new PlaceholderStore();

    public static string PriceText(CarDef car)
    {
        if (car == null) return "";
        switch (car.PriceType)
        {
            case CarPriceType.Free: return "FREE";
            case CarPriceType.Coins: return car.CoinPrice.ToString("N0");
            default:
                string p = Store != null ? Store.GetLocalizedPrice(car.ProductId) : null;
                return string.IsNullOrEmpty(p) ? car.PriceLabel : p;
        }
    }

    /// <summary>Araci satin almaya calisir. done(basarili, mesaj).</summary>
    public static void Buy(CarDef car, System.Action<bool, string> done)
    {
        if (car == null) { done?.Invoke(false, "UNKNOWN CAR"); return; }
        if (Garage.IsOwned(car.Id)) { done?.Invoke(true, null); return; }

        switch (car.PriceType)
        {
            case CarPriceType.Free:
                Garage.Unlock(car.Id);
                done?.Invoke(true, null);
                return;
            case CarPriceType.Coins:
                if (!Wallet.TrySpend(car.CoinPrice, "vehicle"))
                {
                    done?.Invoke(false, "NOT ENOUGH COINS");
                    return;
                }
                Garage.Unlock(car.Id);
                done?.Invoke(true, null);
                return;
            default:
                if (Store == null) { done?.Invoke(false, "STORE NOT AVAILABLE"); return; }
                Store.Purchase(car.ProductId, (ok, msg) =>
                {
                    if (ok) Garage.Unlock(car.Id);
                    done?.Invoke(ok, msg);
                });
                return;
        }
    }
}
