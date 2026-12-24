using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyuncu bilgisayarin cozumunden saptiginda kullanilir: oyunun kendi hareket kuraliyla (yarim hamleler dahil)
/// arabalarin su anki dizilisinden cozumun herhangi bir adimina giden en kisa hamle dizisini arar.
/// Boylece ampul her zaman oyuncunun bulundugu durumdan dogru hamleyi gosterir; bolum bastan baslamaz.
/// Arama birkac kareye bolunur (oyun takilmaz). Dizilimler iki sayiya sikistirilir (araba basina 1 bayt):
/// yazi anahtarli eski surum zor bolumlerde 8-10 saniye suruyordu.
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

    private const int MaxCars = 16;
    private const float BackgroundMs = 6f;     // kare basina: oyuncu oynarken
    private const float UrgentMs = 12f;        // kare basina: oyuncu ampule basti, bekliyor
    private const float UrgentPolish = 0.4f;   // yol bulunduysa daha kisasi icin en fazla bu kadar daha beklenir (sn)
    private const float UrgentGiveUp = 2f;     // hic yol bulunamadiysa vazgecme suresi (sn)

    /// <param name="removed">cekiciyle kaldirilan arabalar (yok sayilir)</param>
    /// <param name="blockers">su an kapali olan gecici engeller (or. bariyer kolu)</param>
    /// <param name="urgent">oyuncu ipucunu bekliyor mu (hesap hizlanir, bulunan en iyi yolla yetinilir)</param>
    /// <param name="cancelled">true olursa hesap hemen birakilir ve done cagrilmaz</param>
    public static IEnumerator Solve(PuzzleCarController[] cars, PuzzleHints.Plan plan, Bounds player, bool[] removed,
        List<Bounds> blockers, int maxStates, System.Action<Result> done,
        System.Func<bool> urgent = null, System.Func<bool> cancelled = null)
    {
        Search s = new Search();
        if (cars.Length > MaxCars || !s.Init(cars, plan, player, removed, blockers, maxStates)) { done(null); yield break; }
        float urgentFrom = -1f;
        while (true)
        {
            bool hurry = urgent != null && urgent();
            if (s.Run(hurry ? UrgentMs : BackgroundMs)) break;
            yield return null;
            if (cancelled != null && cancelled()) yield break;
            if (!hurry) { urgentFrom = -1f; continue; }
            if (urgentFrom < 0f) urgentFrom = Time.realtimeSinceStartup;
            if (Time.realtimeSinceStartup - urgentFrom > (s.Found ? UrgentPolish : UrgentGiveUp)) break;
        }
        done(s.Best());
    }

    private struct Key : System.IEquatable<Key>
    {
        public ulong A, B;
        public bool Equals(Key o) => A == o.A && B == o.B;
        public override int GetHashCode() => (int)Hash(A, B);
    }

    private static uint Hash(ulong a, ulong b)
    {
        ulong h = (a ^ (b * 0x9E3779B97F4A7C15UL)) * 0xBF58476D1CE4E5B9UL;
        h ^= h >> 32;
        h *= 0x94D049BB133111EBUL;
        return (uint)(h >> 32);
    }

    /// <summary>Enine arama. Dizilim i: _a[i], _b[i] (araba basina uzaklik + 128), nereden geldigi _from[i], hamlesi _move[i].</summary>
    private sealed class Search
    {
        private int _n, _max, _count, _head;
        private PuzzleCarController[] _cars;
        private bool[] _gone;
        private float _unit, _maxFree;
        private readonly int[] _ax = new int[MaxCars];         // hareket ekseni: 0 x, 1 y
        private readonly int[] _dir = new int[MaxCars];        // baktigi yon: +1 / -1
        private readonly Vector2[] _c0 = new Vector2[MaxCars];
        private readonly Vector2[] _half = new Vector2[MaxCars];
        private readonly Vector3[] _size = new Vector3[MaxCars];
        private float[] _wall;                                 // [araba, yon, uzaklik] duvar boslugu (NaN: hesaplanmadi)
        private Vector4[] _fixed;                              // kapali engeller + oyuncu (x0,y0,x1,y1); oyuncu en sonda
        private ulong[] _a, _b;
        private int[] _from, _slots;
        private byte[] _move;
        private ushort[] _depth;
        private int _mask;
        private Dictionary<Key, int> _goals;
        private int[] _remaining;
        private int _best = -1, _bestTotal = int.MaxValue, _bestGoal;
        private readonly int[] _st = new int[MaxCars];
        private readonly float[] _x0 = new float[MaxCars], _x1 = new float[MaxCars], _y0 = new float[MaxCars], _y1 = new float[MaxCars];

        public bool Found => _best >= 0;

        public bool Init(PuzzleCarController[] cars, PuzzleHints.Plan plan, Bounds player, bool[] removed, List<Bounds> blockers, int maxStates)
        {
            _cars = cars;
            _n = cars.Length;
            _max = maxStates;
            _unit = PuzzleCarController.StepUnit;
            _gone = new bool[_n];
            int[] cur = new int[_n];
            PuzzleCarController any = null;
            for (int i = 0; i < _n; i++)
            {
                _gone[i] = (removed != null && i < removed.Length && removed[i]) || cars[i] == null || cars[i].Removed;
                _c0[i] = plan.Cars[i];
                if (_gone[i]) continue;
                if (any == null) any = cars[i];
                Vector2 f = cars[i].FacingAxis;
                _ax[i] = Mathf.Abs(f.x) > 0.5f ? 0 : 1;
                _dir[i] = (_ax[i] == 0 ? f.x : f.y) > 0f ? 1 : -1;
                Bounds b = cars[i].CurrentBounds;
                _size[i] = b.size;
                _half[i] = (Vector2)b.size * 0.5f;
                cur[i] = Mathf.Clamp(Mathf.RoundToInt(Vector2.Dot((Vector2)b.center - _c0[i], f) / _unit), -120, 120);
            }
            if (any == null) return false;
            _maxFree = any.StepDistance + 0.1f;
            int stepUnits = Mathf.RoundToInt(any.StepDistance / _unit);

            // cozumun adimlarindaki dizilimler (hedefler); ayni dizilim birden cok adimda olusursa en ilerideki sayilir
            _goals = new Dictionary<Key, int>();
            int[] s = new int[_n];
            _goals[Pack(s)] = 0;
            for (int k = 0; k < plan.Steps.Length; k++)
            {
                PuzzleHints.Step st = plan.Steps[k];
                if (_gone[st.Car]) continue;
                s[st.Car] += st.Sign * stepUnits;
                _goals[Pack(s)] = k + 1;
            }
            // k. adimdan sonra kalan araba hamlesi sayisi
            _remaining = new int[plan.Steps.Length + 1];
            for (int k = plan.Steps.Length - 1; k >= 0; k--) _remaining[k] = _remaining[k + 1] + (_gone[plan.Steps[k].Car] ? 0 : 1);

            _wall = new float[_n * 2 * 256];
            for (int i = 0; i < _wall.Length; i++) _wall[i] = float.NaN;
            int nb = blockers != null ? blockers.Count : 0;
            _fixed = new Vector4[nb + 1];
            for (int i = 0; i < nb; i++) _fixed[i] = Box(blockers[i]);
            _fixed[nb] = Box(player);

            _a = new ulong[4096]; _b = new ulong[4096]; _from = new int[4096]; _move = new byte[4096]; _depth = new ushort[4096];
            _slots = new int[16384];
            _mask = _slots.Length - 1;
            Key c = Pack(cur);
            Add(c.A, c.B, -1, 0, 0);
            if (_goals.TryGetValue(c, out int here)) { _best = 0; _bestGoal = here; _bestTotal = 0; }   // zaten cozumun uzerinde
            return true;
        }

        private static Vector4 Box(Bounds b) => new Vector4(b.min.x, b.min.y, b.max.x, b.max.y);

        private static Key Pack(int[] s)
        {
            Key k = default;
            for (int i = 0; i < s.Length; i++)
            {
                ulong v = (ulong)(byte)(s[i] + 128);
                if (i < 8) k.A |= v << (i * 8); else k.B |= v << ((i - 8) * 8);
            }
            return k;
        }

        /// <summary>Yeni dizilimse ekler ve true doner.</summary>
        private bool Add(ulong a, ulong b, int from, byte move, int depth)
        {
            int h = (int)(Hash(a, b) & (uint)_mask);
            while (_slots[h] != 0)
            {
                int i = _slots[h] - 1;
                if (_a[i] == a && _b[i] == b) return false;
                h = (h + 1) & _mask;
            }
            if (_count == _a.Length)
            {
                int size = _count * 2;
                System.Array.Resize(ref _a, size); System.Array.Resize(ref _b, size); System.Array.Resize(ref _from, size);
                System.Array.Resize(ref _move, size); System.Array.Resize(ref _depth, size);
            }
            _a[_count] = a; _b[_count] = b; _from[_count] = from; _move[_count] = move; _depth[_count] = (ushort)depth;
            _slots[h] = ++_count;
            if (_count * 2 > _slots.Length)
            {
                _slots = new int[_slots.Length * 2];
                _mask = _slots.Length - 1;
                for (int i = 0; i < _count; i++)
                {
                    int g = (int)(Hash(_a[i], _b[i]) & (uint)_mask);
                    while (_slots[g] != 0) g = (g + 1) & _mask;
                    _slots[g] = i + 1;
                }
            }
            return true;
        }

        /// <summary>Verilen sure kadar arar; arama bittiyse true.</summary>
        public bool Run(float budgetMs)
        {
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            for (int it = 1; _head < _count && _count < _max; it++)
            {
                if ((it & 31) == 0 && sw.Elapsed.TotalMilliseconds > budgetMs) return false;
                // en yakin cozum adimi degil, bitise EN AZ toplam hamle ile goturen adim secilir
                // (yoksa oyuncuya hep geri almasi / basa donmesi gosterilir)
                if (_depth[_head] + 1 >= _bestTotal) return true;   // daha kisa toplam artik bulunamaz
                Expand(_head++);
            }
            return true;
        }

        private void Expand(int at)
        {
            ulong a = _a[at], b = _b[at];
            int n = _n, depth = _depth[at] + 1;
            for (int i = 0; i < n; i++)
            {
                int v = (int)((i < 8 ? a >> (i * 8) : b >> ((i - 8) * 8)) & 255UL) - 128;
                _st[i] = v;
                float m = v * _unit * _dir[i];
                float x = _c0[i].x + (_ax[i] == 0 ? m : 0f), y = _c0[i].y + (_ax[i] == 1 ? m : 0f);
                _x0[i] = x - _half[i].x; _x1[i] = x + _half[i].x; _y0[i] = y - _half[i].y; _y1[i] = y + _half[i].y;
            }
            for (int i = 0; i < n; i++)
            {
                if (_gone[i]) continue;
                bool horizontal = _ax[i] == 0;
                float l0 = horizontal ? _y0[i] : _x0[i], l1 = horizontal ? _y1[i] : _x1[i];
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    bool plus = _dir[i] * sg > 0;
                    int w = (i * 2 + (sg > 0 ? 1 : 0)) * 256 + _st[i] + 128;
                    float free = _wall[w];
                    if (float.IsNaN(free))
                    {
                        Vector2 dir = horizontal ? new Vector2(plus ? 1f : -1f, 0f) : new Vector2(0f, plus ? 1f : -1f);
                        Bounds bi = new Bounds(new Vector3((_x0[i] + _x1[i]) * 0.5f, (_y0[i] + _y1[i]) * 0.5f, 0f), _size[i]);
                        _wall[w] = free = _cars[i].WallFreeAt(bi, dir, _maxFree);
                    }
                    if (free < 0.1f) continue;
                    float front = horizontal ? (plus ? _x1[i] : -_x0[i]) : (plus ? _y1[i] : -_y0[i]);
                    int nb = _fixed.Length - 1;
                    for (int k = 0; k < nb && free >= 0.1f; k++) free = Mathf.Min(free, FixedGap(_fixed[k], horizontal, plus, front, l0, l1));
                    for (int j = 0; j < n && free >= 0.1f; j++)
                    {
                        if (j == i || _gone[j]) continue;
                        float gap = horizontal
                            ? PuzzleCarController.AxisGap(front, l0, l1, plus ? _x0[j] : -_x1[j], _y0[j], _y1[j])
                            : PuzzleCarController.AxisGap(front, l0, l1, plus ? _y0[j] : -_y1[j], _x0[j], _x1[j]);
                        if (gap < free) free = gap;
                    }
                    if (free < 0.1f) continue;
                    free = Mathf.Min(free, FixedGap(_fixed[nb], horizontal, plus, front, l0, l1));
                    int u = _cars[i].UnitsFor(free, _st[i] * sg);
                    if (u == 0) continue;
                    int nv = _st[i] + u * sg;
                    if (nv < -120 || nv > 120) continue;
                    ulong na = a, nbk = b;
                    if (i < 8) na = (a & ~(255UL << (i * 8))) | ((ulong)(nv + 128) << (i * 8));
                    else nbk = (b & ~(255UL << ((i - 8) * 8))) | ((ulong)(nv + 128) << ((i - 8) * 8));
                    if (!Add(na, nbk, at, (byte)(i * 2 + (sg > 0 ? 1 : 0)), depth)) continue;
                    if (_goals.TryGetValue(new Key { A = na, B = nbk }, out int goal))
                    {
                        int total = depth + _remaining[goal];
                        if (total < _bestTotal || (total == _bestTotal && goal > _bestGoal)) { _bestTotal = total; _bestGoal = goal; _best = _count - 1; }
                    }
                }
            }
        }

        private static float FixedGap(Vector4 o, bool horizontal, bool plus, float front, float l0, float l1)
        {
            return horizontal
                ? PuzzleCarController.AxisGap(front, l0, l1, plus ? o.x : -o.z, o.y, o.w)
                : PuzzleCarController.AxisGap(front, l0, l1, plus ? o.y : -o.w, o.x, o.z);
        }

        public Result Best()
        {
            if (_best < 0) return null;
            List<Move> path = new List<Move>();
            for (int at = _best; _from[at] >= 0; at = _from[at]) path.Add(new Move { Car = _move[at] >> 1, Sign = (_move[at] & 1) == 1 ? 1 : -1 });
            path.Reverse();
            return new Result { Moves = path, PlanIndex = _bestGoal };
        }
    }
}
