using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ana menu acilisinda calisir. Menu duzeni (ayar / coin / MAP-DRIVE-GARAGE) normalde sahneye kalici kuruludur
/// (MenuLayout, editorde otomatik). Sahnede yoksa (or. eski sahne kopyasi) ayni duzeni calisma aninda kurar.
/// MobileBootstrap menu sahnesinde Ensure() cagirir.
/// </summary>
[DisallowMultipleComponent]
public sealed class MenuExtras : MonoBehaviour
{
    public static void Ensure()
    {
        if (FindFirstObjectByType<MenuExtras>() != null) return;
        new GameObject("MenuExtras").AddComponent<MenuExtras>();
    }

    private void Start()
    {
        // Driver sahnesinde yazi olmadigindan fontu simdiden bul ve sakla
        _ = UIKit.Font;

        Scene scene = gameObject.scene;
        GameObject old = MenuLayout.FindRoot(scene);
        if (old != null && !MenuLayout.IsCurrent(old))
        {
            // sahnede eski surum duzen kayitli: yenisiyle degistir
            old.name = "OldMenuLayout";
            Destroy(old);
            old = null;
        }
        if (old == null)
        {
            RectTransform canvas = MenuLayout.FindMenuCanvas(scene);
            if (canvas != null) old = MenuLayout.Build(canvas, UIKit.Font);
        }
        HomeOffers.Attach(old);     // canlar, NO ADS, magaza (calisma aninda; sahneye kayitli degil)
        Destroy(gameObject);
    }
}
