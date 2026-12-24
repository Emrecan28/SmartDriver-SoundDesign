using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Taksi modunun trafigi: serit takip eder, kirmizida durur, onundeki aracla arasini korur, kavsakta doner.
/// Uzakta kalan arac oyuncunun ilerisine, gorunmeyen bir sokaga tasinir (az arac, kalabalik his).
/// </summary>
public sealed class TaxiTraffic
{
    public sealed class Car
    {
        public Transform T;
        public int Node, Dir, Turn;
        public float S, U, Speed, Off, Cruise, Len, Stuck, Kick;
        public bool InJunction, Passed;
        public Vector3 Pos, Fwd;
    }

    private const int Count = 32;
    private const float Near = 62f, Far = 135f;      // yeniden dogma halkasi (m)

    public readonly List<Car> Cars = new List<Car>();
    private readonly TaxiCity _city;
    private readonly System.Random _rng;

    private static readonly string[] Models = { "t_sedan_blue", "t_hatch_red", "t_sedan_grey", "t_van", "t_hatch_green", "t_sport_black", "t_pickup", "t_boxtruck", "t_sedan_grey", "t_police", "t_hatch_red" };

    public TaxiTraffic(Transform parent, TaxiCity city, int seed)
    {
        _city = city;
        _rng = new System.Random(seed);
        for (int i = 0; i < Count; i++)
        {
            string id = Models[i % Models.Length];
            FlModel m = FlModel.Load("Car3D/Models/" + id, false);
            if (m == null) continue;
            Car c = new Car { T = new GameObject("Npc").transform, Len = id == "t_boxtruck" ? 6.4f : id == "t_van" ? 5.2f : 4.5f, Cruise = 7f + (float)_rng.NextDouble() * 3.2f };
            c.T.SetParent(parent, false);
            Fit(c.T, m.Mesh, c.Len);
            Cars.Add(c);
        }
    }

    public static MeshRenderer Fit(Transform parent, Mesh mesh, float lengthM)
    {
        Bounds b = mesh.bounds;
        float s = lengthM / Mathf.Max(0.1f, b.size.z);
        MeshRenderer r = FlEnv.Spawn("Body", parent, mesh, FlEnv.LitTwoSided, 0, true);
        r.transform.localScale = Vector3.one * s;
        r.transform.localPosition = new Vector3(-b.center.x * s, -b.min.y * s, -b.center.z * s);
        return r;
    }

    public void Scatter(Vector3 player, Vector3 fwd)
    {
        foreach (Car c in Cars) Place(c, player, fwd, 32f);
    }

    /// <summary>Oyuncudan en az min metre uzakta, baska aracin ustune binmeyen bir yere koyar.</summary>
    private void Place(Car c, Vector3 player, Vector3 fwd, float min)
    {
        for (int k = 0; k < 60; k++)
        {
            int n = _rng.Next(TaxiCity.N * TaxiCity.N), d = _rng.Next(4);
            if (TaxiCity.Next(n, d) < 0) continue;
            float s = TaxiCity.B + 3f + (float)_rng.NextDouble() * (TaxiCity.S - TaxiCity.B * 2f - 8f), off = _rng.Next(2) == 0 ? TaxiCity.Inner : TaxiCity.Outer;
            Vector3 p = TaxiCity.OnEdge(n, d, s, off);
            Vector3 to = p - player;
            float dist = to.magnitude;
            if (dist < min || dist > Far || (min >= Near && Vector3.Dot(to / dist, fwd) < -0.2f && k < 40)) continue;
            bool clear = true;
            foreach (Car o in Cars) if (o != c && (o.Pos - p).sqrMagnitude < 110f) { clear = false; break; }
            if (!clear) continue;
            c.Node = n; c.Dir = d; c.S = s; c.Off = off; c.InJunction = false; c.U = 0f; c.Speed = c.Cruise * 0.7f; c.Stuck = 0f; c.Kick = 0f; c.Passed = false;
            Pose(c);
            return;
        }
    }

    private void Pose(Car c)
    {
        if (c.InJunction)
        {
            TaxiCity.Junction(c.Node, c.Dir, c.Turn, c.Off, c.U, out c.Pos, out Vector3 v);
            c.Fwd = v.normalized;
        }
        else
        {
            c.Pos = TaxiCity.OnEdge(c.Node, c.Dir, c.S, c.Off);
            c.Fwd = TaxiCity.Dir(c.Dir);
        }
        c.T.SetPositionAndRotation(c.Pos, Quaternion.LookRotation(c.Fwd));
    }

    /// <param name="holdNode">Oyuncunun sola donmek uzere oldugu / icinde oldugu kavsak (-1 yok): karsidan gelen bekler.</param>
    public void Tick(float dt, Vector3 player, Vector3 playerFwd, int holdNode)
    {
        for (int i = 0; i < Cars.Count; i++)
        {
            Car c = Cars[i];
            float want = c.Cruise;
            if (c.InJunction && c.Turn != c.Dir) want = Mathf.Min(want, 5.5f);

            // onundeki arac (oyuncu dahil)
            float gap = Gap(c, player, 4.5f);
            for (int k = 0; k < Cars.Count; k++) if (k != i) gap = Mathf.Min(gap, Gap(c, Cars[k].Pos, Cars[k].Len));
            if (gap < 16f) want = Mathf.Min(want, Mathf.Max(0f, (gap - 2.2f) * 1.1f));

            if (!c.InJunction)
            {
                float left = TaxiCity.StopLine - c.S;
                int next = TaxiCity.Next(c.Node, c.Dir);
                TaxiCity.Lamp l = _city.LampFor(next, c.Dir);
                bool stop = l == TaxiCity.Lamp.Red || (l == TaxiCity.Lamp.Amber && left > 6f) || (next == holdNode && left < 26f);
                if (stop && left > -0.6f && left < 30f) want = Mathf.Min(want, Mathf.Sqrt(Mathf.Max(0f, 2f * 4.5f * (left - 0.4f))));
            }
            if (c.Kick > 0f) { c.Kick -= dt; want = c.Cruise + 5f; }

            c.Speed = Mathf.MoveTowards(c.Speed, want, (want < c.Speed ? 11f : 4.5f) * dt);
            Advance(c, c.Speed * dt);
            Pose(c);

            c.Stuck = c.Speed < 0.3f ? c.Stuck + dt : 0f;
            float dist = (c.Pos - player).magnitude;
            if (dist > Far + 20f || (c.Stuck > 16f && dist > 45f)) Place(c, player, playerFwd, Near);
            if (c.Passed && dist > 30f) c.Passed = false;
        }
    }

    /// <summary>c'nin serit koridorunda onundeki nesneye tampon mesafesi (yoksa cok buyuk).</summary>
    private static float Gap(Car c, Vector3 other, float otherLen)
    {
        Vector3 d = other - c.Pos;
        float ahead = Vector3.Dot(d, c.Fwd);
        if (ahead < 0.5f || ahead > 26f) return 999f;
        float side = Mathf.Abs(d.x * c.Fwd.z - d.z * c.Fwd.x);
        return side > 1.7f ? 999f : ahead - (c.Len + otherLen) * 0.5f;
    }

    private void Advance(Car c, float dist)
    {
        if (c.InJunction)
        {
            TaxiCity.Junction(c.Node, c.Dir, c.Turn, c.Off, c.U, out _, out Vector3 v);
            c.U += dist / Mathf.Max(1f, v.magnitude);
            if (c.U < 1f) return;
            c.InJunction = false;
            c.Dir = c.Turn;
            c.S = TaxiCity.B;
            return;
        }
        c.S += dist;
        if (c.S < TaxiCity.S - TaxiCity.B) return;
        c.Node = TaxiCity.Next(c.Node, c.Dir);
        c.InJunction = true;
        c.U = 0f;
        // dis serit saga, ic serit sola donebilir; cogu duz gider
        int straight = TaxiCity.Next(c.Node, c.Dir) >= 0 ? c.Dir : -1;
        int right = (c.Dir + 1) & 3, left = (c.Dir + 3) & 3, side = c.Off > 3f ? right : left;
        if (TaxiCity.Next(c.Node, side) < 0) side = -1;
        c.Turn = straight >= 0 && (side < 0 || _rng.NextDouble() < 0.7) ? straight : side >= 0 ? side : TaxiCity.Next(c.Node, right) >= 0 ? right : left;
    }

    /// <summary>Oyuncu bu araca carpti: arac one firlar, bir sure hizli gider.</summary>
    public static void Bump(Car c)
    {
        c.Kick = 0.9f;
        c.Speed = Mathf.Max(c.Speed, 9f);
        c.Passed = true;
    }
}

/// <summary>Kaldirimda yuruyen insanlar: yola inmezler, blogun kenarinda gidip gelirler. Uzakta kalan yakina tasinir.</summary>
public sealed class TaxiWalkers
{
    private sealed class Person { public HumanFigure Fig; public int Node, Dir, Way; public float S, Dist, Pace; }

    private const int Count = 9;
    private const float Offset = TaxiCity.RoadHalf + 3.1f, From = 13f, To = TaxiCity.S - 13f, Range = 95f;

    private readonly List<Person> _people = new List<Person>();
    private readonly System.Random _rng;

    public TaxiWalkers(Transform parent, int seed)
    {
        _rng = new System.Random(seed);
        for (int i = 0; i < Count; i++)
        {
            HumanFigure.Look look = (HumanFigure.Look)(i % HumanFigure.LookCount);
            if (look == HumanFigure.Look.Child) look = HumanFigure.Look.Woman;
            Person p = new Person { Fig = HumanFigure.Create(parent, look, i * 5 + 3), Node = -1, Pace = 1.1f + (float)_rng.NextDouble() * 0.5f };
            _people.Add(p);
        }
    }

    public void Tick(float dt, Vector3 player)
    {
        foreach (Person p in _people)
        {
            if (p.Node < 0 || (p.Fig.Root.position - player).sqrMagnitude > Range * Range) Place(p, player);
            if (p.Node < 0) continue;
            p.Dist += p.Pace * dt;
            p.S += p.Way * p.Pace * dt;
            if (p.S > To) p.Way = -1; else if (p.S < From) p.Way = 1;
            Vector3 pos = TaxiCity.OnEdge(p.Node, p.Dir, p.S, Offset) + Vector3.up * 0.16f;
            p.Fig.Root.SetPositionAndRotation(pos, Quaternion.LookRotation(TaxiCity.Dir(p.Dir) * p.Way));
            p.Fig.Walk(p.Dist);
        }
    }

    private void Place(Person p, Vector3 player)
    {
        bool first = p.Node < 0;
        for (int k = 0; k < 40; k++)
        {
            int n = _rng.Next(TaxiCity.N * TaxiCity.N), d = _rng.Next(4);
            if (TaxiCity.Next(n, d) < 0) continue;
            float s = From + (float)_rng.NextDouble() * (To - From), dist = (TaxiCity.OnEdge(n, d, s, Offset) - player).magnitude;
            if (dist > Range - 8f || (!first && dist < 45f)) continue;
            p.Node = n; p.Dir = d; p.S = s; p.Way = _rng.Next(2) == 0 ? 1 : -1;
            return;
        }
    }
}
