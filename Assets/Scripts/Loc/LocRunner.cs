using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ekrandaki yazilari izler: Turkce seciliyken, oyun kodunun yazdigi Ingilizce yaziyi cizimden once cevirir;
/// dil degisince hepsini yeniden yazar. (Cok gec calisir ki diger kodlarin o karede yazdiklari da yakalansin.)
/// </summary>
[DefaultExecutionOrder(32000)]
public sealed class LocRunner : MonoBehaviour
{
    private sealed class Entry
    {
        public TMP_Text Text;
        public string Source;       // oyunun yazdigi (Ingilizce)
        public string Shown;        // bizim yazdigimiz
    }

    private static LocRunner _instance;
    private static readonly List<Entry> Items = new List<Entry>(256);
    private static readonly Dictionary<TMP_Text, Entry> ByText = new Dictionary<TMP_Text, Entry>(256);
    private static bool _hooked;

    public static void Ensure()
    {
        if (_instance != null) return;
        GameObject go = new GameObject("LocRunner");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<LocRunner>();
        if (_hooked) return;
        _hooked = true;
        SceneManager.sceneLoaded += (s, m) => ScanScene();
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
    }

    /// <summary>Kodla kurulan yazi: Ingilizce kaynagi bilinir (dil degisince geri donebilmek icin).</summary>
    public static void Track(TMP_Text t, string source, string shown)
    {
        if (t == null) return;
        Entry e;
        if (!ByText.TryGetValue(t, out e))
        {
            e = new Entry { Text = t };
            ByText[t] = e;
            Items.Add(e);
        }
        e.Source = source;
        e.Shown = shown;
    }

    private static void OnTextChanged(Object o)
    {
        TMP_Text t = o as TMP_Text;
        if (t == null || ByText.ContainsKey(t)) return;
        Track(t, null, null);
    }

    private static void ScanScene()
    {
        Prune();
        TMP_Text[] all = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null && !ByText.ContainsKey(all[i])) Track(all[i], null, null);
        if (Loc.Turkish) Pass();
    }

    private static void Prune()
    {
        for (int i = Items.Count - 1; i >= 0; i--)
        {
            if (Items[i].Text != null) continue;
            ByText.Remove(Items[i].Text);
            Items[i] = Items[Items.Count - 1];
            Items.RemoveAt(Items.Count - 1);
        }
    }

    public static void LanguageChanged()
    {
        Prune();
        bool tr = Loc.Turkish;
        for (int i = 0; i < Items.Count; i++)
        {
            Entry e = Items[i];
            // bizim yazdigimiz hala duruyorsa kaynagi (Ingilizce) geri yaz; Turkce seciliyse Pass yeniden cevirir
            if (e.Source != null && e.Shown != null && e.Text.text == e.Shown) e.Text.text = e.Source;
            e.Shown = null;
        }
        if (tr) Pass();
    }

    private void LateUpdate()
    {
        if (Loc.Turkish) Pass();
        else if (Items.Count > 4000) Prune();
    }

    private static void Pass()
    {
        for (int i = Items.Count - 1; i >= 0; i--)
        {
            Entry e = Items[i];
            TMP_Text t = e.Text;
            if (t == null)
            {
                ByText.Remove(t);
                Items[i] = Items[Items.Count - 1];
                Items.RemoveAt(Items.Count - 1);
                continue;
            }
            string cur = t.text;
            if (ReferenceEquals(cur, e.Shown)) continue;
            if (cur == e.Shown) { e.Shown = cur; continue; }
            // oyun kodu yeni bir yazi yazdi
            e.Source = cur;
            string tr = Loc.Translate(cur, t.font);
            e.Shown = tr;
            if (!ReferenceEquals(tr, cur) && tr != cur) t.text = tr;
            else e.Shown = cur;
        }
    }
}
