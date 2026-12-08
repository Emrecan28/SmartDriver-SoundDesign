using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Her bolumun bilgisayarla bulunup dogrulanmis cozum adimlari (Resources/Puzzle/hints.txt).
/// Satir: bolum;araba merkezleri "x,y x,y ...";adimlar "araba,isaret[|x0,y0,x1,y1|...] ..."
///  * araba: merkezler listesindeki sira (sahnede en yakin trafik arabasi)
///  * isaret: +1 arabanin baktigi yone (dokun), -1 geri (kaydir)
///  * |...: bu hamleden once oyuncunun arabasinin bulunmasi gereken bolge (oyuncu merkezi, dunya birimi)
/// </summary>
public static class PuzzleHints
{
    public sealed class Step
    {
        public int Car;
        public int Sign;
        public Rect[] Region;
    }

    public sealed class Plan
    {
        public Vector2[] Cars;
        public Step[] Steps;
    }

    private static Dictionary<int, Plan> _plans;

    public static Plan For(int level)
    {
        if (_plans == null) Load();
        return _plans.TryGetValue(level, out Plan p) ? p : null;
    }

    private static void Load()
    {
        _plans = new Dictionary<int, Plan>();
        TextAsset t = Resources.Load<TextAsset>("Puzzle/hints");
        if (t == null) return;
        CultureInfo ci = CultureInfo.InvariantCulture;
        string[] lines = t.text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            string[] p = line.Split(';');
            if (p.Length < 3) continue;
            try
            {
                int level = int.Parse(p[0], ci);
                string[] cs = p[1].Split(' ');
                Vector2[] cars = new Vector2[cs.Length];
                for (int k = 0; k < cs.Length; k++)
                {
                    string[] v = cs[k].Split(',');
                    cars[k] = new Vector2(float.Parse(v[0], ci), float.Parse(v[1], ci));
                }
                List<Step> steps = new List<Step>();
                if (p[2].Length > 0)
                {
                    string[] ss = p[2].Split(' ');
                    for (int k = 0; k < ss.Length; k++)
                    {
                        string[] parts = ss[k].Split('|');
                        string[] cv = parts[0].Split(',');
                        Step st = new Step { Car = int.Parse(cv[0], ci), Sign = int.Parse(cv[1], ci) };
                        if (parts.Length > 1)
                        {
                            st.Region = new Rect[parts.Length - 1];
                            for (int r = 1; r < parts.Length; r++)
                            {
                                string[] rv = parts[r].Split(',');
                                st.Region[r - 1] = Rect.MinMaxRect(float.Parse(rv[0], ci), float.Parse(rv[1], ci),
                                                                   float.Parse(rv[2], ci), float.Parse(rv[3], ci));
                            }
                        }
                        steps.Add(st);
                    }
                }
                _plans[level] = new Plan { Cars = cars, Steps = steps.ToArray() };
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[PuzzleHints] satir okunamadi: " + i + " " + e.Message);
            }
        }
    }
}
