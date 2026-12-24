using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// DIL SECENEGI: Turkce / Ingilizce.
/// Oyundaki tum yazilar Ingilizce yazildi; bu sinif onlari ekrana cikmadan hemen once Turkceye cevirir.
/// Hicbir sahneye ya da eski koda dokunmak gerekmez:
///  - UIKit.NewText ile kurulan yazilar kurulurken cevrilir,
///  - sahnelerdeki ve kodun sonradan degistirdigi yazilar her karede, cizimden once kontrol edilir (LocRunner).
/// Ceviri tablosu LocTr.cs icinde (ek dosya / paket yok, yalnizca kod).
/// Sayilar korunur: "NEED 1,200 MORE COINS" -> "1,200 COIN DAHA GEREK". Tabloda olmayan yazi oldugu gibi kalir.
/// Varsayilan dil telefonun dilidir; oyuncu Ayarlar'dan degistirebilir.
/// </summary>
public static class Loc
{
    private const string PrefKey = "lang";
    private const string TurkishLetters = "ĞÜŞİÖÇğüşıöç";

    private static bool _init, _turkish;
    private static Dictionary<string, string> _exact, _exactUpper, _norm, _normUpper;
    private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>(512);
    private static readonly Dictionary<TMP_FontAsset, bool> FontOk = new Dictionary<TMP_FontAsset, bool>();
    private static readonly List<string> Nums = new List<string>(8);
    private static readonly StringBuilder Sb = new StringBuilder(256);

    /// <summary>Dil degisince (Ayarlar) cagrilir.</summary>
    public static event System.Action Changed;

    public static bool Turkish
    {
        get { Init(); return _turkish; }
    }

    private static void Init()
    {
        if (_init) return;
        _init = true;
        _turkish = PlayerPrefs.HasKey(PrefKey)
            ? PlayerPrefs.GetInt(PrefKey) == 1
            : Application.systemLanguage == SystemLanguage.Turkish;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        Init();
        LocRunner.Ensure();
    }

    public static void SetTurkish(bool turkish)
    {
        Init();
        if (_turkish == turkish) return;
        _turkish = turkish;
        PlayerPrefs.SetInt(PrefKey, turkish ? 1 : 0);
        PlayerPrefs.Save();
        Cache.Clear();
        LocRunner.LanguageChanged();
        Changed?.Invoke();
    }

    /// <summary>Ingilizce yaziyi secili dile cevirir (Ingilizce seciliyse aynen doner).</summary>
    public static string T(string english) => T(english, null);

    /// <param name="font">Yazinin cizilecegi font (biliniyorsa); Turkce harf kontrolu buna gore yapilir.</param>
    public static string T(string english, TMP_FontAsset font)
    {
        if (string.IsNullOrEmpty(english)) return english;
        Init();
        return _turkish ? Translate(english, font) : english;
    }

    /// <summary>Cevrilmeyen ama Turkce harf iceren yazi (or. dil adi): font harfleri tasimiyorsa sadelestirir.</summary>
    public static string Native(string s) => string.IsNullOrEmpty(s) ? s : Glyphs(s, null, false);

    // ------------------------------------------------------------------ ceviri
    internal static string Translate(string s, TMP_FontAsset font)
    {
        if (string.IsNullOrEmpty(s)) return s;
        bool letter = false, digit = false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c >= '0' && c <= '9') digit = true;
            else if (char.IsLetter(c)) letter = true;
        }
        if (!letter) return s;
        Load();

        string r;
        if (digit || !Cache.TryGetValue(s, out r))
        {
            r = Whole(s) ?? Pieces(s);
            if (!digit)
            {
                if (Cache.Count > 3000) Cache.Clear();
                Cache[s] = r;
            }
        }
        if (ReferenceEquals(r, s)) return s;        // cevrilmedi: oldugu gibi
        return Glyphs(r, font, true);
    }

    /// <summary>Yazinin tamami tabloda var mi (bas / son bosluklari korunur)?</summary>
    private static string Whole(string s)
    {
        int a = 0, b = s.Length;
        while (a < b && char.IsWhiteSpace(s[a])) a++;
        while (b > a && char.IsWhiteSpace(s[b - 1])) b--;
        if (b <= a) return null;
        string core = a == 0 && b == s.Length ? s : s.Substring(a, b - a);
        string t = Lookup(core);
        if (t == null) return null;
        return a == 0 && b == s.Length ? t : s.Substring(0, a) + t + s.Substring(b);
    }

    private static string Lookup(string core)
    {
        string t;
        if (_exact.TryGetValue(core, out t)) return t;
        Nums.Clear();
        string key = Normalize(core, Nums);
        if (Nums.Count > 0 && _norm.TryGetValue(key, out t)) return Fill(t, Nums);
        if (_exactUpper.TryGetValue(core.ToUpperInvariant(), out t)) return t;
        if (Nums.Count > 0 && _normUpper.TryGetValue(key.ToUpperInvariant(), out t)) return Fill(t, Nums);
        return null;
    }

    /// <summary>
    /// Tamami bulunamayan yazi parcalara ayrilir (renk etiketleri, satir sonlari, " · ", " | ", ": ", cift bosluk,
    /// sayilar) ve her parca ayri cevrilir. Kodun birlestirerek kurdugu yazilar ("BEST " + sayi) boyle cevrilir.
    /// </summary>
    private static string Pieces(string s)
    {
        StringBuilder o = new StringBuilder(s.Length + 16);
        int start = 0, n = s.Length;
        bool any = false;
        int i = 0;
        while (i <= n)
        {
            int sepLen = 0;
            if (i == n) sepLen = -1;
            else
            {
                char c = s[i];
                if (c == '<')
                {
                    int e = s.IndexOf('>', i);
                    if (e > i && e - i < 40) sepLen = e - i + 1;
                }
                else if (c == '\n' || c == '|' || c == '·' || c == '•' || c == '(' || c == ')') sepLen = 1;
                else if (c == ':' && (i + 1 == n || char.IsWhiteSpace(s[i + 1]))) sepLen = 1;
                else if (c == '.' && i > 0 && s[i - 1] >= '0' && s[i - 1] <= '9' && i + 1 < n && s[i + 1] == ' ') sepLen = 2;   // "1. BASLIK"
                else if (c == ' ' && i + 1 < n && s[i + 1] == ' ') { sepLen = 2; while (i + sepLen < n && s[i + sepLen] == ' ') sepLen++; }
                else if (c == ' ' && i + 2 < n && s[i + 1] == '-' && s[i + 2] == ' ') sepLen = 3;
            }
            if (sepLen == 0) { i++; continue; }
            if (i > start) any |= Piece(s, start, i, o);
            if (sepLen < 0) break;
            // iki kelimeyi baglayan " - " Turkcede virgul olur (sayi araligi haric)
            if (sepLen == 3 && s[i + 1] == '-' && i > 0 && i + 3 < n && !(char.IsDigit(s[i - 1]) && char.IsDigit(s[i + 3]))) o.Append(", ");
            else o.Append(s, i, sepLen);
            i += sepLen;
            start = i;
        }
        return any ? o.ToString() : s;
    }

    /// <summary>Tek parca: once tamami, olmazsa sayilarin arasindaki kelimeler.</summary>
    private static bool Piece(string s, int from, int to, StringBuilder o)
    {
        string seg = s.Substring(from, to - from);
        string t = Whole(seg);
        if (t != null) { o.Append(t); return true; }

        bool any = false;
        int start = 0, n = seg.Length, i = 0;
        while (i <= n)
        {
            int numLen = i < n ? NumberAt(seg, i) : -1;
            if (numLen == 0) { i++; continue; }
            if (i > start)
            {
                string word = seg.Substring(start, i - start);
                string w = Whole(word);
                if (w != null) { o.Append(w); any = true; } else o.Append(word);
            }
            if (numLen < 0) break;
            o.Append(seg, i, numLen);
            i += numLen;
            start = i;
        }
        return any;
    }

    /// <summary>i konumunda bir sayi basliyorsa uzunlugu (1,200 / 12.5 / 01:30 tek sayi sayilir), yoksa 0.</summary>
    private static int NumberAt(string s, int i)
    {
        char c = s[i];
        if (c < '0' || c > '9') return 0;
        if (i > 0)
        {
            char p = s[i - 1];
            if (p == '#') return 0;
            if (char.IsLetter(p))
            {
                // "x4" (carpan) sayidir; "FL350", "A3" degildir
                bool multiplier = (p == 'x' || p == 'X') && (i < 2 || !char.IsLetter(s[i - 2]));
                if (!multiplier) return 0;
            }
        }
        int j = i + 1, n = s.Length;
        while (j < n)
        {
            char d = s[j];
            if (d >= '0' && d <= '9') { j++; continue; }
            if ((d == '.' || d == ',' || d == ':') && j + 1 < n && s[j + 1] >= '0' && s[j + 1] <= '9') { j += 2; continue; }
            break;
        }
        return j - i;
    }

    /// <summary>Sayilari '#' ile degistirir (renk etiketlerinin ici haric) ve sayilari listeye ekler.</summary>
    private static string Normalize(string s, List<string> nums)
    {
        bool has = false;
        for (int i = 0; i < s.Length; i++) if (s[i] >= '0' && s[i] <= '9') { has = true; break; }
        if (!has) return s;
        Sb.Length = 0;
        int n = s.Length, k = 0;
        while (k < n)
        {
            char c = s[k];
            if (c == '<')
            {
                int e = s.IndexOf('>', k);
                if (e > k && e - k < 40) { Sb.Append(s, k, e - k + 1); k = e + 1; continue; }
            }
            int len = NumberAt(s, k);
            if (len > 0)
            {
                if (nums != null) nums.Add(s.Substring(k, len));
                Sb.Append('#');
                k += len;
                continue;
            }
            // sayinin devami olan rakamlar (harfe yapisik) aynen kalir
            Sb.Append(c);
            k++;
        }
        return Sb.ToString();
    }

    /// <summary>Sablondaki '#' yerlerine sayilari sirayla koyar; {0} {1} ile sira degistirilebilir.</summary>
    private static string Fill(string template, List<string> nums)
    {
        StringBuilder o = new StringBuilder(template.Length + 16);
        int next = 0, n = template.Length, k = 0;
        while (k < n)
        {
            char c = template[k];
            if (c == '<')
            {
                int e = template.IndexOf('>', k);
                if (e > k && e - k < 40) { o.Append(template, k, e - k + 1); k = e + 1; continue; }
            }
            if (c == '#' && next < nums.Count) { o.Append(nums[next++]); k++; continue; }
            if (c == '{' && k + 2 < n && template[k + 2] == '}' && template[k + 1] >= '0' && template[k + 1] <= '9')
            {
                int idx = template[k + 1] - '0';
                if (idx < nums.Count) o.Append(nums[idx]);
                k += 3;
                continue;
            }
            o.Append(c);
            k++;
        }
        return o.ToString();
    }

    private static int Count(string s, char ch)
    {
        int c = 0;
        for (int i = 0; i < s.Length; i++) if (s[i] == ch) c++;
        return c;
    }

    private static void Load()
    {
        if (_exact != null) return;
        string[] p = LocTr.Pairs;
        int n = p.Length / 2;
        _exact = new Dictionary<string, string>(n);
        _exactUpper = new Dictionary<string, string>(n);
        _norm = new Dictionary<string, string>(n / 3);
        _normUpper = new Dictionary<string, string>(n / 3);
        for (int i = 0; i + 1 < p.Length; i += 2)
        {
            string en = p[i], tr = p[i + 1];
            if (string.IsNullOrEmpty(en) || tr == null) continue;
            _exact[en] = tr;
            _exactUpper[en.ToUpperInvariant()] = tr;
            string ek = Normalize(en, null);
            if (ReferenceEquals(ek, en)) continue;                      // sayi yok
            bool indexed = tr.IndexOf('{') >= 0;
            string tk = indexed ? tr : Normalize(tr, null);
            if (!indexed && Count(ek, '#') != Count(tk, '#')) continue; // sayi adedi tutmuyorsa yalnizca birebir eslesir
            _norm[ek] = tk;
            _normUpper[ek.ToUpperInvariant()] = tk;
        }
    }

    // ------------------------------------------------------------------ Turkce harfler
    /// <summary>
    /// Yaziyi fonta uydurur:
    ///  - Oyunun fontu (Bungee) yalnizca buyuk harf cizer; kucuk "i" noktasiz "I" gibi gorunurdu. Cevrilmis yazida
    ///    i -> İ, ı -> I yapilir (renk etiketlerinin ici haric).
    ///  - Fontta Turkce harfler yoksa (eski, sabit atlas) kare kutu cikmasin diye harfler sadelestirilir (Ş -> S ...).
    ///    Editor'deki LocFontSetup harfleri atlasa ekler; ekledikten sonra bu ikinci adim hic devreye girmez.
    /// </summary>
    private static string Glyphs(string s, TMP_FontAsset font, bool translated)
    {
        if (font == null) font = UIKit.Font;
        if (font == null) return s;
        bool caps = translated && IsGameFont(font);
        bool fold = !HasTurkish(font);
        if (!caps && !fold) return s;

        bool need = false;
        for (int i = 0; i < s.Length && !need; i++)
        {
            char c = s[i];
            need = (caps && (c == 'i' || c == 'ı')) || (fold && TurkishLetters.IndexOf(c) >= 0);
        }
        if (!need) return s;

        StringBuilder o = new StringBuilder(s.Length);
        int n = s.Length, k = 0;
        while (k < n)
        {
            char c = s[k];
            if (c == '<')
            {
                int e = s.IndexOf('>', k);
                if (e > k && e - k < 40) { o.Append(s, k, e - k + 1); k = e + 1; continue; }
            }
            if (caps)
            {
                if (c == 'i') c = 'İ';
                else if (c == 'ı') c = 'I';
            }
            if (fold)
            {
                switch (c)
                {
                    case 'Ğ': c = 'G'; break;
                    case 'Ü': c = 'U'; break;
                    case 'Ş': c = 'S'; break;
                    case 'İ': c = 'I'; break;
                    case 'Ö': c = 'O'; break;
                    case 'Ç': c = 'C'; break;
                    case 'ğ': c = 'g'; break;
                    case 'ü': c = 'u'; break;
                    case 'ş': c = 's'; break;
                    case 'ı': c = 'i'; break;
                    case 'ö': c = 'o'; break;
                    case 'ç': c = 'c'; break;
                }
            }
            o.Append(c);
            k++;
        }
        return o.ToString();
    }

    private static bool IsGameFont(TMP_FontAsset font) => font.name.IndexOf("bungee", System.StringComparison.OrdinalIgnoreCase) >= 0;

    private static bool HasTurkish(TMP_FontAsset font)
    {
        bool ok;
        if (FontOk.TryGetValue(font, out ok)) return ok;
        ok = true;
        try
        {
            bool own = IsGameFont(font);
            for (int i = 0; i < TurkishLetters.Length && ok; i++)
            {
                char c = TurkishLetters[i];
                // oyunun fontunda harf baska bir yazi tipinden gelirse goruntu bozulur: yalnizca kendi atlasi ya da
                // ayni fonttan uretilmis ek atlas (LocFontSetup) kabul; diger fontlarda her yedek kabul
                if (!own) { ok = font.HasCharacter(c, true, true); continue; }
                ok = font.HasCharacter(c, false, true);
                List<TMP_FontAsset> fb = font.fallbackFontAssetTable;
                for (int k = 0; !ok && fb != null && k < fb.Count; k++)
                    ok = fb[k] != null && IsGameFont(fb[k]) && fb[k].HasCharacter(c, false, true);
            }
        }
        catch (System.Exception)
        {
            ok = false;
        }
        FontOk[font] = ok;
        return ok;
    }
}
