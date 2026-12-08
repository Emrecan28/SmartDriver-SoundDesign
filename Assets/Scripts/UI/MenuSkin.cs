using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ana menu butonlarini ortak stile cevirir. Sahnedeki eski butonlar (Startbuton, Mapbuton,
/// Settingsbuton) gizlenir ama calismaya devam eder; yeni butonlar onlarin tiklama olayini tetikler.
/// MobileBootstrap ana menu sahnesinde otomatik kurar.
/// </summary>
[DisallowMultipleComponent]
public sealed class MenuSkin : MonoBehaviour
{
    private const int SortingOrder = 20;

    [SerializeField] private string startButtonName = "Startbuton";
    [SerializeField] private string mapButtonName = "Mapbuton";
    [SerializeField] private string settingsButtonName = "Settingsbuton";

    private RectTransform _stack;
    private RectTransform _play;

    public static void Ensure()
    {
        if (FindFirstObjectByType<MenuSkin>() != null) return;
        new GameObject("MenuSkin").AddComponent<MenuSkin>();
    }

    private void Awake()
    {
        Button start = FindButton(startButtonName);
        Button map = FindButton(mapButtonName);
        Button settings = FindButton(settingsButtonName);
        if (start == null && map == null && settings == null)
        {
            Destroy(gameObject);
            return;
        }

        UIKit.CreateCanvas(gameObject, SortingOrder);

        _stack = UIKit.NewRect("Buttons", transform);
        UIKit.Place(_stack, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(260f, 220f), new Vector2(0f, 24f));

        float y = 0f;
        if (settings != null)
        {
            Hide(settings);
            Button b = UIKit.PillButton(_stack, "ui_btn_blue", "SETTINGS", new Vector2(220f, 46f), 18f, () => settings.onClick.Invoke(), "ui_g_gear", false);
            UIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(220f, 46f), new Vector2(0f, y));
            y += 56f;
        }
        if (map != null)
        {
            Hide(map);
            Button b = UIKit.PillButton(_stack, "ui_btn_yellow", "LEVELS", new Vector2(220f, 46f), 18f, () => map.onClick.Invoke(), "ui_g_flag", false);
            UIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(220f, 46f), new Vector2(0f, y));
            y += 58f;
        }
        if (start != null)
        {
            Hide(start);
            Button b = UIKit.PillButton(_stack, "ui_btn_green", "PLAY", new Vector2(250f, 66f), 28f, () => start.onClick.Invoke(), "ui_g_play", false);
            _play = (RectTransform)b.transform;
            UIKit.Place(_play, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(250f, 66f), new Vector2(0f, y));

            // PLAY yazisini biraz yukari al, altina devam edilecek leveli yaz
            TMP_Text label = _play.Find("Text").GetComponent<TMP_Text>();
            label.rectTransform.offsetMax = new Vector2(0f, -4f);
            label.alignment = TextAlignmentOptions.Top;
            label.margin = new Vector4(0f, 6f, 0f, 0f);
            int lvl = Mathf.Clamp(LevelProgression.GetMaxUnlockedLevel(), 1, GameSettings.TotalLevels);
            TMP_Text sub = UIKit.NewText("Sub", _play, "LEVEL " + lvl, 12f, new Color(1f, 1f, 1f, 0.9f), TextAlignmentOptions.Bottom, true);
            UIKit.Stretch(sub.rectTransform);
            sub.rectTransform.offsetMin = new Vector2(_play.sizeDelta.y * 0.43f, 8f);
            y += 66f;
        }
        _stack.sizeDelta = new Vector2(260f, y);
    }

    private void Start()
    {
        Canvas.ForceUpdateCanvases();
        float bottom = UIKit.SafeBottom((RectTransform)transform);
        _stack.anchoredPosition = new Vector2(0f, 24f + bottom);
        if (_play != null) StartCoroutine(Breathe(_play));
    }

    /// <summary>PLAY butonu hafifce nefes alir (dikkat ceker).</summary>
    private static IEnumerator Breathe(RectTransform r)
    {
        KitPress press = r != null ? r.GetComponent<KitPress>() : null;
        while (r != null)
        {
            float s = 1f + 0.035f * Mathf.Sin(Time.unscaledTime * 3.2f);
            // basiliyken KitPress kucultsun; sadece basilmiyorsa nefes al
            if (press == null || !press.IsDown) r.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
    }

    private static void Hide(Button b)
    {
        // eski butonun gorseli gizlenir; onClick olayi (sahne yukleme vb.) calismaya devam eder
        Graphic[] gs = b.GetComponentsInChildren<Graphic>(false);
        for (int i = 0; i < gs.Length; i++) if (gs[i] != null) gs[i].enabled = false;
        b.enabled = false;
    }

    private static Button FindButton(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        Button[] all = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].gameObject.name.Trim() == name) return all[i];
        }
        return null;
    }
}
