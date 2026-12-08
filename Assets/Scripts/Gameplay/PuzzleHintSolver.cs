using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyuncu bilgisayarin cozumunden saptiginda kullanilir: oyunun kendi hareket kuraliyla (yarim hamleler dahil)
/// arabalarin su anki dizilisinden cozumun herhangi bir adimina giden en kisa hamle dizisini arar.
/// Boylece ampul her zaman oyuncunun bulundugu durumdan dogru hamleyi gosterir; bolum bastan baslamaz.
/// Arama birkac kareye bolunur (oyun takilmaz).
/// </summary>
public static class PuzzleHintSolver
{
    public struct Move
    {
        public int Car;
        public int Sign;   // +1 arabanin baktigi yone, -1 geri
    }

    public sealed class Result
    {
        public List<Move> Moves;
        public int PlanIndex;   // bu hamlelerden sonra cozumun kacinci adimindan devam edilecek
    }

    private const float FrameBudgetMs = 6f;

    /// <param name="removed">cekiciyle kaldirilan arabalar (yok sayilir)</param>
    /// <param name="blockers">su an kapali olan gecici engeller (or. bariyer kolu)</param>
    public static IEnumerator Solve(PuzzleCarController[] cars, PuzzleHints.Plan plan, Bounds player, bool[] removed,
        List<Bounds> blockers, int maxStates, System.Action<Result> done)
    {
        int n = cars.Length;
        float unit = PuzzleCarController.StepUnit;
        Vector2[] axis = new Vector2[n];
        Vector2[] c0 = new Vector2[n];
        Vector3[] size = new Vector3[n];
        sbyte[] cur = new sbyte[n];
        bool[] gone = new bool[n];
        for (int i = 0; i < n; i++)
        {
            gone[i] = (removed != null && i < removed.Length && removed[i]) || cars[i] == null || cars[i].Removed;
            if (gone[i]) { axis[i] = Vector2.up; c0[i] = plan.Cars[i]; size[i] = Vector3.zero; cur[i] = 0; continue; }
            axis[i] = cars[i].FacingAxis;
            c0[i] = plan.Cars[i];
            Bounds b = cars[i].CurrentBounds;
            size[i] = b.size;
            cur[i] = (sbyte)Mathf.Clamp(Mathf.RoundToInt(Vector2.Dot((Vector2)b.center - c0[i], axis[i]) / unit), -120, 120);
        }
        PuzzleCarController any = null;
        for (int i = 0; i < n && any == null; i++) if (!gone[i]) any = cars[i];
        if (any == null) { done(null); yield break; }
        int stepUnits = Mathf.RoundToInt(any.StepDistance / unit);

        // cozumun adimlarindaki dizilimler (hedefler)
        Dictionary<string, int> goals = new Dictionary<string, int>();
        sbyte[] s = new sbyte[n];
        goals[Key(s)] = 0;
        for (int k = 0; k < plan.Steps.Length; k++)
        {
            PuzzleHints.Step st = plan.Steps[k];
            if (gone[st.Car]) continue;
            s[st.Car] = (sbyte)(s[st.Car] + st.Sign * stepUnits);
            goals[Key(s)] = k + 1;
        }

        string start = Key(cur);
        if (goals.TryGetValue(start, out int here))
        {
            done(new Result { Moves = new List<Move>(), PlanIndex = here });
            yield break;
        }

        Dictionary<string, Link> parent = new Dictionary<string, Link>();
        Queue<sbyte[]> queue = new Queue<sbyte[]>();
        Dictionary<int, float> wallCache = new Dictionary<int, float>();
        parent[start] = new Link { Parent = null, Car = -1 };
        queue.Enqueue(cur);
        System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
        float maxFree = any.StepDistance + 0.1f;

        while (queue.Count > 0 && parent.Count < maxStates)
        {
            sbyte[] st = queue.Dequeue();
            string sk = Key(st);
            for (int i = 0; i < n; i++)
            {
                if (gone[i]) continue;
                Bounds bi = new Bounds((Vector3)(c0[i] + axis[i] * (st[i] * unit)), size[i]);
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    Vector2 dir = axis[i] * sg;
                    int ck = ((i * 2 + (sg > 0 ? 1 : 0)) << 9) + (st[i] + 256);
                    if (!wallCache.TryGetValue(ck, out float free))
                    {
                        free = cars[i].WallFreeAt(bi, dir, maxFree);
                        wallCache[ck] = free;
                    }
                    if (free < 0.1f) continue;
                    if (blockers != null)
                        for (int b = 0; b < blockers.Count && free >= 0.1f; b++)
                            free = Mathf.Min(free, PuzzleCarController.BoxFree(bi, blockers[b], dir));
                    for (int j = 0; j < n && free >= 0.1f; j++)
                    {
                        if (j == i || gone[j]) continue;
                        Bounds bj = new Bounds((Vector3)(c0[j] + axis[j] * (st[j] * unit)), size[j]);
                        free = Mathf.Min(free, PuzzleCarController.BoxFree(bi, bj, dir));
                    }
                    if (free < 0.1f) continue;
                    free = Mathf.Min(free, PuzzleCarController.BoxFree(bi, player, dir));
                    int u = cars[i].UnitsFor(free, st[i] * sg);
                    if (u == 0) continue;
                    int nv = st[i] + u * sg;
                    if (nv < -120 || nv > 120) continue;
                    sbyte[] nx = (sbyte[])st.Clone();
                    nx[i] = (sbyte)nv;
                    string nk = Key(nx);
                    if (parent.ContainsKey(nk)) continue;
                    parent[nk] = new Link { Parent = sk, Car = i, Sign = sg };
                    if (goals.TryGetValue(nk, out int gk))
                    {
                        List<Move> path = new List<Move>();
                        string at = nk;
                        while (at != null)
                        {
                            Link l = parent[at];
                            if (l.Car < 0) break;
                            path.Add(new Move { Car = l.Car, Sign = l.Sign });
                            at = l.Parent;
                        }
                        path.Reverse();
                        done(new Result { Moves = path, PlanIndex = gk });
                        yield break;
                    }
                    queue.Enqueue(nx);
                }
            }
            if (sw.Elapsed.TotalMilliseconds > FrameBudgetMs)
            {
                yield return null;
                sw.Reset();
                sw.Start();
            }
        }
        done(null);
    }

    private struct Link
    {
        public string Parent;
        public int Car;
        public int Sign;
    }

    private static string Key(sbyte[] s)
    {
        char[] c = new char[s.Length];
        for (int i = 0; i < s.Length; i++) c[i] = (char)(s[i] + 200);
        return new string(c);
    }
}
