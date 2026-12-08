using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Ana menu duzeni (sahneye kalici kurulur; editorde Tools > Smart Driver > Ana Menuyu Yeniden Kur):
///   - Sol ust: yuvarlak ayarlar butonu (eski buyuk SETTINGS butonu gizlenir).
///   - Sag ust: coin bakiyesi.
///   - START ortada, yatay.
///   - Alt sira, esit boyut ve aralikla: MAP | DRIVE | GARAGE.
///   - Sol / sag kenarda dunya oklari (gemi / ucak) ve logonun altinda dunya seridi (WorldSwitcher).
/// Ayni kod oyun icinde de calisir: sahnede kurulu degilse MenuExtras bunu calisma aninda kurar.
/// </summary>
public static class MenuLayout
{
    public const string RootName = "MenuLayout";
    public const string MapButtonName = "Mapbuton";
    public const string SettingsButtonName = "Settingsbuton";
    public const string StartButtonName = "Startbuton";
    public const string LogoName = "logo";
    /// <summary>Duzen surumu: degisince sahnedeki eski duzen kendiliginden yenisiyle degistirilir.</summary>
    public const int Version = 8;
    public static string VersionMarker => "LayoutV" + Version;

    public const float RowSize = 78f;
    public const float RowGap = 18f;
    public const float RowBottom = 14f;
    public const float StartBottom = RowBottom + RowSize + 12f;
    public const float CornerButton = 34f;
    public const float CoinHeight = 18f;
    public const float PortalW = 68f;
    public const float PortalH = 80f;

    /// <summary>Kurulu duzen bu surumden mi?</summary>
    public static bool IsCurrent(GameObject root) => root != null && root.transform.Find(VersionMarker) != null;

    /// <summary>Sahnedeki kurulu duzen (yoksa null).</summary>
    public static GameObject FindRoot(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return null;
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform t = FindDeep(roots[i].transform, RootName);
            if (t != null) return t.gameObject;
        }
        return null;
    }

    /// <summary>Ana menu canvas'i (sahnedeki ilk ana canvas).</summary>
    public static RectTransform FindMenuCanvas(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return null;
        GameObject[] roots = scene.GetRootGameObjects();
        Canvas best = null;
        for (int i = 0; i < roots.Length; i++)
        {
            Canvas c = roots[i].GetComponent<Canvas>();
            if (c == null || c.renderMode == RenderMode.WorldSpace) continue;
            // START butonunu iceren canvas tercih edilir
            if (FindDeep(roots[i].transform, StartButtonName) != null) return (RectTransform)c.transform;
            if (best == null) best = c;
        }
        return best != null ? (RectTransform)best.transform : null;
    }

    public static Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform r = FindDeep(root.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }

    /// <summary>Duzeni kurar ve kok objeyi dondurur. font null ise oyunun fontu aranir.</summary>
    public static GameObject Build(RectTransform canvas, TMP_FontAsset font)
    {
        if (canvas == null) return null;
        if (font == null) font = UIKit.Font;

        RectTransform root = UIKit.NewRect(RootName, canvas);
        UIKit.Stretch(root);
        root.SetAsLastSibling();
        UIKit.NewRect(VersionMarker, root);

        // ---- sol ust: yuvarlak ayarlar
        Image set = ActionImage("SettingsButton", root, "Garage/UI/btn_settings_round", MenuAction.Settings);
        UIKit.Place(set.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(CornerButton, CornerButton), new Vector2(10f, -10f));
        set.gameObject.AddComponent<SafeAreaPad>().Edge = SafeAreaPad.Side.Top;
        set.raycastPadding = new Vector4(-7f, -7f, -7f, -7f);   // gorsel kucuk, dokunma alani ~48 (mobil asgari hedef)

        // ---- sag ust: coin bakiyesi
        CoinCounter coins = CoinCounter.Create(root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -18f), CoinHeight, font);
        coins.gameObject.AddComponent<SafeAreaPad>().Edge = SafeAreaPad.Side.Top;

        // ---- eski buyuk ayarlar butonu artik yok (kodu calismaya devam eder)
        Transform oldSettings = FindDeep(canvas, SettingsButtonName);
        if (oldSettings != null) oldSettings.gameObject.SetActive(false);

        // ---- logo: ust kosedeki butonlara yer acilsin diye biraz asagi
        Transform logo = FindDeep(canvas, LogoName);
        if (logo is RectTransform lr && lr.anchoredPosition.y > -50f) lr.anchoredPosition = new Vector2(lr.anchoredPosition.x, -54f);

        // ---- START: alt siranin hemen ustunde
        Transform start = FindDeep(canvas, StartButtonName);
        if (start is RectTransform sr)
        {
            sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0f);
            sr.pivot = new Vector2(0.5f, 0f);
            sr.anchoredPosition = new Vector2(0f, StartBottom);
            if (sr.GetComponent<SafeAreaPad>() == null) sr.gameObject.AddComponent<SafeAreaPad>().Edge = SafeAreaPad.Side.Bottom;
        }

        // ---- alt sira: MAP | DRIVE | GARAGE
        float step = RowSize + RowGap;
        Transform map = FindDeep(canvas, MapButtonName);
        if (map is RectTransform mr)
        {
            PlaceRow(mr, -step);
            Image mi = mr.GetComponent<Image>();
            if (mi != null) mi.preserveAspect = true;
            UIPoke poke = mr.GetComponent<UIPoke>();
            if (poke != null) poke.enabled = false;        // sira duzenli dursun, sallanmasin
            if (mr.GetComponent<SafeAreaPad>() == null) mr.gameObject.AddComponent<SafeAreaPad>().Edge = SafeAreaPad.Side.Bottom;
        }

        Image drive = ActionImage("DriveButton", root, "Garage/UI/btn_drive_sq", MenuAction.Drive);
        PlaceRow(drive.rectTransform, 0f);
        drive.gameObject.AddComponent<SafeAreaPad>().Edge = SafeAreaPad.Side.Bottom;

        Image garage = ActionImage("GarageButton", root, "Garage/UI/btn_garage", MenuAction.Garage);
        PlaceRow(garage.rectTransform, step);
        garage.gameObject.AddComponent<SafeAreaPad>().Edge = SafeAreaPad.Side.Bottom;

        // ---- dunya degistirici: solda gemi, sagda ucak; logonun altinda dunya seridi
        Button left = WorldPortal("WorldLeft", root, "Worlds/UI/portal_ship", 0f);
        Button right = WorldPortal("WorldRight", root, "Worlds/UI/portal_plane", 1f);
        Image rib = UIKit.NewImage("WorldRibbon", root, UIKit.GetSprite("ui_ribbon"), Color.white);
        UIKit.Place(rib.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(150f, 34f), new Vector2(0f, -170f));
        UIKit.SetSliced(rib, 34f);
        TMP_Text ribText = UIKit.NewText("Text", rib.rectTransform, "AIRPORT", 16f, UIKit.TitleColor);
        if (font != null) ribText.font = font;
        UIKit.Stretch(ribText.rectTransform);
        rib.gameObject.SetActive(false);
        WorldSwitcher sw = root.gameObject.AddComponent<WorldSwitcher>();
        sw.Setup(left, right, null, null, rib.rectTransform, ribText, drive, garage);

        return root.gameObject;
    }

    /// <summary>Kenardan iceri bakan "pencere": diger dunyanin 3B goruntusu, cerceveden disari tasan arac ve etiket.</summary>
    private static Button WorldPortal(string name, Transform parent, string resource, float side)
    {
        Image img = UIKit.NewImage(name, parent, Resources.Load<Sprite>(resource), Color.white, true);
        img.preserveAspect = true;
        RectTransform r = img.rectTransform;
        UIKit.Place(r, new Vector2(side, 0.5f), new Vector2(side, 0.5f), new Vector2(PortalW, PortalH), new Vector2(side < 0.5f ? 0f : 0f, 100f));
        Button b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.transition = Selectable.Transition.None;
        img.gameObject.AddComponent<KitPress>().HandlesClickSound = true;
        return b;
    }

    private static void PlaceRow(RectTransform r, float x)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
        r.pivot = new Vector2(0.5f, 0f);
        r.localScale = Vector3.one;
        r.localRotation = Quaternion.identity;
        r.sizeDelta = new Vector2(RowSize, RowSize);
        r.anchoredPosition = new Vector2(x, RowBottom);
    }

    private static Image ActionImage(string name, Transform parent, string resource, MenuAction action)
    {
        Sprite s = Resources.Load<Sprite>(resource);
        Image img = UIKit.NewImage(name, parent, s, Color.white, true);
        img.preserveAspect = true;
        Button b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.transition = Selectable.Transition.None;
        img.gameObject.AddComponent<KitPress>().HandlesClickSound = true;
        img.gameObject.AddComponent<MenuActionButton>().Action = action;
        return img;
    }
}
