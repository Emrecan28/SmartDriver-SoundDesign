using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dunyayi canlandiran hafif hayat (yeni dosya / model yok, boyutu buyutmez):
///  * Deniz trafigi: adalarin cevresinde dolasan yelkenliler, balikci tekneleri, yatlar, feribot ve yolcu gemisi.
///    Derin suda, gercekci hizlarda (5-18 knot) kendi rotalarinda gider; oyuncunun teknesine yaklasinca yavaslayip
///    uzaklasir. Mevcut tekne modelleri kullanilir.
///  * Kus surusu: kameraya yakin kiyi / kasaba / tepe ustlerinde daire cizen martilar; kanat cirpar, suzulur.
///  * Kelebekler: kamera kiyiya / karaya cok yakinken (rihtim, kumsal) cevrede ucusan birkac kelebek.
/// Ucus ve deniz modlarinda (FlWorld) calisir.
/// </summary>
public sealed class FlLife : MonoBehaviour
{
    private sealed class Ship
    {
        public Transform T;
        public Vector3[] Route;
        public int Next, Dir;
        public float Speed, Yaw, Draft, Turn, Slow = 1f;
    }

    private sealed class Bird
    {
        public Transform T, WingL, WingR;
        public float Ang, Rad, H, Spd, Ph, Glide;
    }

    private sealed class Flock
    {
        public Vector3 C;
        public float Ground, Retarget;
        public readonly List<Bird> Birds = new List<Bird>();
    }

    private sealed class Fly
    {
        public Transform T, WingL, WingR;
        public Vector3 Home, Pos, Vel;
        public float Ph;
    }

    private FlWorld _w;
    private Camera _cam;
    private readonly List<Ship> _ships = new List<Ship>();
    private readonly List<Flock> _flocks = new List<Flock>();
    private readonly List<Fly> _flies = new List<Fly>();
    private readonly List<Mesh> _own = new List<Mesh>();
    private SeBoat _player;
    private float _playerT, _flyT;

    public static FlLife Create(Transform parent, FlWorld world, Camera cam)
    {
        GameObject go = new GameObject("WorldLife");
        go.transform.SetParent(parent, false);
        FlLife l = go.AddComponent<FlLife>();
        l._w = world;
        l._cam = cam;
        Random.State old = Random.state;
        Random.InitState(9127);
        l.BuildShips();
        l.BuildBirds();
        l.BuildFlies();
        Random.state = old;
        return l;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _own.Count; i++) if (_own[i] != null) Destroy(_own[i]);
    }

    // ------------------------------------------------------------------ deniz trafigi
    // adacik merkezleri / yaricaplari (FlWorld.RawHeight ile ayni)
    private static readonly Vector4[] Islets =
    {
        new Vector4(-6200f, -2600f, 1900f, 0f), new Vector4(5600f, -6100f, 1300f, 0f),
        new Vector4(-3600f, 7900f, 950f, 0f), new Vector4(6900f, 5200f, 800f, 0f)
    };

    private void BuildShips()
    {
        List<Vector3[]> routes = new List<Vector3[]>();
        for (int i = 0; i < Islets.Length; i++)
        {
            Vector3[] r = null;
            for (float d = 1.45f; d <= 2.3f && r == null; d += 0.25f) r = Ellipse(Islets[i].x, Islets[i].y, Islets[i].z, Islets[i].z * 0.8f, 30f, d, 36);
            if (r != null) routes.Add(r);
        }
        // ana adanin cevresi (uzun rota: feribot / yolcu gemisi)
        for (float d = 1.25f; d <= 1.7f; d += 0.15f)
        {
            Vector3[] r = Ellipse(600f, 700f, 3500f, 6300f, 14f, d, 64);
            if (r != null) { routes.Add(r); break; }
        }
        if (routes.Count == 0) return;

        string[] ids = { "n_sailyacht", "n_trawler", "s_mistral", "n_dory", "n_rib", "s_titan", "n_sailyacht", "n_trawler", "n_cruise", "n_carferry", "s_aurora" };
        float[] kn = { 6.5f, 8f, 6f, 5f, 17f, 13f, 7f, 8.5f, 15f, 14f, 12f };
        for (int i = 0; i < ids.Length; i++)
        {
            FlModel m = FlModel.Load("Sea/Models/" + ids[i], false);
            if (m == null || m.Mesh == null) continue;
            bool big = ids[i] == "n_cruise" || ids[i] == "n_carferry";
            Vector3[] route = big ? routes[routes.Count - 1] : routes[i % Mathf.Max(1, routes.Count - (routes.Count > 1 ? 1 : 0))];
            Transform t = new GameObject("Traffic_" + ids[i]).transform;
            t.SetParent(transform, false);
            FlEnv.Spawn("Hull", t, m.Mesh, FlEnv.LitTwoSided, 3, true);
            float len = m.Mesh.bounds.size.z;
            int start = Random.Range(0, route.Length);
            Ship s = new Ship
            {
                T = t, Route = route, Dir = Random.value < 0.5f ? 1 : -1, Speed = kn[i] / SeBoat.Kn,
                Draft = Mathf.Clamp(len * 0.035f, 0.25f, 0.6f), Turn = Mathf.Clamp(260f / Mathf.Max(6f, len), 1.5f, 14f)
            };
            s.Next = (start + s.Dir + route.Length) % route.Length;
            Vector3 p = route[start];
            Vector3 f = route[s.Next] - p;
            s.Yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            t.position = p;
            _ships.Add(s);
        }
    }

    /// <summary>Elips rota; tum noktalar derin suda ve liman disinda degilse null.</summary>
    private Vector3[] Ellipse(float cx, float cz, float rx, float rz, float rotDeg, float d, int n)
    {
        float r = rotDeg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        Vector3[] pts = new Vector3[n];
        float lim = FlWorld.Half * 0.92f;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            float u = d * Mathf.Cos(a) * rx, v = d * Mathf.Sin(a) * rz;
            float x = cx + u * c + v * s, z = cz - u * s + v * c;
            if (Mathf.Abs(x) > lim || Mathf.Abs(z) > lim) return null;
            if (_w.TerrainHeight(x, z) > -9f) return null;
            if (SeHarbor.Near(x, z, 500f)) return null;
            pts[i] = new Vector3(x, 0f, z);
        }
        // ardisik noktalar arasi da derin olmali
        for (int i = 0; i < n; i++)
        {
            Vector3 a = pts[i], b = pts[(i + 1) % n];
            for (float k = 0.25f; k < 1f; k += 0.25f)
            {
                Vector3 q = Vector3.Lerp(a, b, k);
                if (_w.TerrainHeight(q.x, q.z) > -7f) return null;
            }
        }
        return pts;
    }

    private void Ships(float dt)
    {
        if (_ships.Count == 0) return;
        _playerT -= dt;
        if (_playerT <= 0f) { _playerT = 2f; _player = FindFirstObjectByType<SeBoat>(); }
        Vector3 cam = _cam != null ? _cam.transform.position : Vector3.zero;
        for (int i = 0; i < _ships.Count; i++)
        {
            Ship s = _ships[i];
            Vector3 p = s.T.position;
            Vector3 tgt = s.Route[s.Next];
            Vector3 to = tgt - p;
            to.y = 0f;
            if (to.sqrMagnitude < 70f * 70f) { s.Next = (s.Next + s.Dir + s.Route.Length) % s.Route.Length; continue; }
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            // oyuncunun teknesine yaklasirsa yavaslar ve yol verir
            float slow = 1f;
            if (_player != null)
            {
                Vector3 d = _player.transform.position - p;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist < 140f)
                {
                    Vector3 fwd = Quaternion.Euler(0f, s.Yaw, 0f) * Vector3.forward;
                    if (Vector3.Dot(fwd, d) > 0f)
                    {
                        slow = Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(40f, 140f, dist));
                        float side = Vector3.Dot(Vector3.Cross(Vector3.up, fwd), d) > 0f ? -1f : 1f;
                        want += side * 35f * (1f - dist / 140f);
                    }
                }
            }
            s.Slow = Mathf.MoveTowards(s.Slow, slow, dt * 0.3f);
            s.Yaw = Mathf.MoveTowardsAngle(s.Yaw, want, s.Turn * dt);
            Vector3 f = Quaternion.Euler(0f, s.Yaw, 0f) * Vector3.forward;
            p += f * (s.Speed * s.Slow * dt);
            bool far = (p - cam).sqrMagnitude > 7000f * 7000f;
            if (s.T.gameObject.activeSelf == far) s.T.gameObject.SetActive(!far);
            if (far) { s.T.position = p; continue; }
            float sea = FlSea.Height(_w, p.x, p.z);
            float ph = Time.time * 0.9f + i;
            p.y = sea - s.Draft + Mathf.Sin(ph * 1.3f) * 0.05f;
            s.T.SetPositionAndRotation(p, Quaternion.Euler(Mathf.Sin(ph) * 1.4f, s.Yaw, Mathf.Sin(ph * 0.8f + 1f) * 2f));
        }
    }

    // ------------------------------------------------------------------ kuslar
    private void BuildBirds()
    {
        Mesh body = Keep(BirdBody()), wing = Keep(BirdWing());
        for (int f = 0; f < 4; f++)
        {
            Flock fl = new Flock { Retarget = 0f };
            int n = Random.Range(5, 9);
            for (int i = 0; i < n; i++)
            {
                Transform t = new GameObject("Bird").transform;
                t.SetParent(transform, false);
                FlEnv.Spawn("Body", t, body, FlEnv.LitTwoSided, 0, false);
                Transform wl = new GameObject("WL").transform, wr = new GameObject("WR").transform;
                wl.SetParent(t, false); wr.SetParent(t, false);
                FlEnv.Spawn("W", wl, wing, FlEnv.LitTwoSided, 0, false);
                FlEnv.Spawn("W", wr, wing, FlEnv.LitTwoSided, 0, false).transform.localScale = new Vector3(-1f, 1f, 1f);
                t.gameObject.SetActive(false);
                fl.Birds.Add(new Bird
                {
                    T = t, WingL = wl, WingR = wr, Ang = Random.value * 6.28f, Rad = Random.Range(18f, 45f), H = Random.Range(0f, 14f),
                    Spd = Random.Range(0.22f, 0.34f) * (f % 2 == 0 ? 1f : -1f), Ph = Random.value * 5f
                });
            }
            _flocks.Add(fl);
        }
    }

    private void Birds(float dt)
    {
        if (_cam == null) return;
        Vector3 cam = _cam.transform.position;
        float camGround = _w.TerrainHeight(cam.x, cam.z);
        bool high = cam.y - Mathf.Max(0f, camGround) > 900f;
        for (int f = 0; f < _flocks.Count; f++)
        {
            Flock fl = _flocks[f];
            fl.Retarget -= dt;
            bool tooFar = (fl.C - cam).sqrMagnitude > 1300f * 1300f;
            if ((fl.Retarget <= 0f || tooFar) && !high)
            {
                fl.Retarget = Random.Range(40f, 80f);
                // kameradan 250-800 m uzakta, kiyi / kara ustunde bir nokta (kus daha cok kiyida)
                bool ok = false;
                for (int k = 0; k < 14 && !ok; k++)
                {
                    float a = Random.value * 6.283f, r = Random.Range(250f, 800f);
                    float x = cam.x + Mathf.Cos(a) * r, z = cam.z + Mathf.Sin(a) * r;
                    float h = _w.TerrainHeight(x, z);
                    if (h < -12f && k < 10) continue;
                    fl.C = new Vector3(x, 0f, z);
                    fl.Ground = Mathf.Max(0f, h);
                    ok = true;
                }
                if (!ok) { fl.C = cam + new Vector3(400f, 0f, 0f); fl.Ground = 0f; }
            }
            for (int i = 0; i < fl.Birds.Count; i++)
            {
                Bird b = fl.Birds[i];
                bool on = !high;
                if (b.T.gameObject.activeSelf != on) b.T.gameObject.SetActive(on);
                if (!on) continue;
                b.Ang += b.Spd * dt;
                float x = fl.C.x + Mathf.Cos(b.Ang) * b.Rad, z = fl.C.z + Mathf.Sin(b.Ang) * b.Rad;
                float y = fl.Ground + 28f + b.H + Mathf.Sin(Time.time * 0.4f + b.Ph) * 4f;
                Vector3 tan = new Vector3(-Mathf.Sin(b.Ang), 0f, Mathf.Cos(b.Ang)) * Mathf.Sign(b.Spd);
                b.T.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.LookRotation(tan) * Quaternion.Euler(0f, 0f, -18f * Mathf.Sign(b.Spd)));
                // cirpar - suzulur
                b.Glide -= dt;
                if (b.Glide < -2.2f) b.Glide = Random.Range(1.2f, 3f);
                float flap = b.Glide > 0f ? 6f : 32f * Mathf.Sin(Time.time * 9f + b.Ph);
                b.WingL.localRotation = Quaternion.Euler(0f, 0f, flap);
                b.WingR.localRotation = Quaternion.Euler(0f, 0f, -flap);
            }
        }
    }

    private static Mesh BirdBody()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat white = new FlMat(240, 240, 236, 0.7f), grey = new FlMat(120, 124, 130, 0.7f), beak = new FlMat(240, 180, 40, 0.6f);
        b.Sphere(Vector3.zero, new Vector3(0.12f, 0.11f, 0.38f), 8, 5, white);
        b.Sphere(new Vector3(0f, 0.04f, 0.36f), new Vector3(0.09f, 0.09f, 0.1f), 7, 4, white);
        b.Box(new Vector3(0f, 0.02f, 0.47f), new Vector3(0.03f, 0.03f, 0.08f), beak);
        b.Box(new Vector3(0f, -0.02f, -0.42f), new Vector3(0.16f, 0.02f, 0.14f), grey);
        return b.ToMesh("bird_body");
    }

    private static Mesh BirdWing()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat grey = new FlMat(170, 174, 180, 0.7f), tip = new FlMat(40, 42, 46, 0.7f);
        b.Quad(new Vector3(0.05f, 0f, 0.16f), new Vector3(0.55f, 0.02f, 0.1f), new Vector3(0.55f, 0.02f, -0.12f), new Vector3(0.05f, 0f, -0.12f), grey);
        b.Quad(new Vector3(0.55f, 0.02f, 0.1f), new Vector3(0.95f, -0.02f, -0.02f), new Vector3(0.95f, -0.02f, -0.1f), new Vector3(0.55f, 0.02f, -0.12f), tip);
        return b.ToMesh("bird_wing");
    }

    // ------------------------------------------------------------------ kelebekler
    private void BuildFlies()
    {
        Mesh wing = Keep(FlyWing());
        Color32[] cols = { new Color32(255, 170, 40, 255), new Color32(250, 250, 250, 255), new Color32(90, 160, 255, 255), new Color32(255, 220, 60, 255) };
        for (int i = 0; i < 8; i++)
        {
            Transform t = new GameObject("Butterfly").transform;
            t.SetParent(transform, false);
            Transform wl = new GameObject("WL").transform, wr = new GameObject("WR").transform;
            wl.SetParent(t, false); wr.SetParent(t, false);
            MeshRenderer a = FlEnv.Spawn("W", wl, wing, FlEnv.LitTwoSided, 0, false);
            MeshRenderer b = FlEnv.Spawn("W", wr, wing, FlEnv.LitTwoSided, 0, false);
            b.transform.localScale = new Vector3(-1f, 1f, 1f);
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            mpb.SetColor("_Tint", cols[i % cols.Length]);
            a.SetPropertyBlock(mpb);
            b.SetPropertyBlock(mpb);
            t.gameObject.SetActive(false);
            _flies.Add(new Fly { T = t, WingL = wl, WingR = wr, Ph = Random.value * 10f });
        }
    }

    private void Flies(float dt)
    {
        if (_cam == null || _flies.Count == 0) return;
        Vector3 cam = _cam.transform.position;
        _flyT -= dt;
        if (_flyT <= 0f)
        {
            _flyT = 1.5f;
            // kamera alcakta ve karaya yakinsa: yakindaki kara noktalarinda kelebekler
            bool near = cam.y < 45f;
            for (int i = 0; i < _flies.Count; i++)
            {
                Fly f = _flies[i];
                bool keep = f.T.gameObject.activeSelf && (f.Home - cam).sqrMagnitude < 140f * 140f && near;
                if (keep) continue;
                bool found = false;
                if (near)
                    for (int k = 0; k < 8 && !found; k++)
                    {
                        float a = Random.value * 6.283f, r = Random.Range(12f, 70f);
                        float x = cam.x + Mathf.Cos(a) * r, z = cam.z + Mathf.Sin(a) * r;
                        float h = _w.TerrainHeight(x, z);
                        if (h < 1f || h > 60f) continue;
                        f.Home = new Vector3(x, h + 1.2f, z);
                        f.Pos = f.Home;
                        found = true;
                    }
                if (f.T.gameObject.activeSelf != found) f.T.gameObject.SetActive(found);
            }
        }
        for (int i = 0; i < _flies.Count; i++)
        {
            Fly f = _flies[i];
            if (!f.T.gameObject.activeSelf) continue;
            float t = Time.time + f.Ph;
            Vector3 wander = new Vector3(Mathf.Sin(t * 0.7f) * 2.5f + Mathf.Sin(t * 2.3f) * 0.6f, Mathf.Sin(t * 1.9f) * 0.5f + 0.4f, Mathf.Cos(t * 0.6f) * 2.5f);
            Vector3 p = f.Home + wander;
            Vector3 v = p - f.Pos;
            f.Pos = p;
            if (v.sqrMagnitude > 1e-6f) f.T.SetPositionAndRotation(p, Quaternion.LookRotation(new Vector3(v.x, 0f, v.z).sqrMagnitude > 1e-6f ? new Vector3(v.x, 0f, v.z) : Vector3.forward));
            float flap = 70f * Mathf.Abs(Mathf.Sin(t * 14f));
            f.WingL.localRotation = Quaternion.Euler(0f, 0f, flap);
            f.WingR.localRotation = Quaternion.Euler(0f, 0f, -flap);
        }
    }

    private static Mesh FlyWing()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat m = new FlMat(255, 255, 255, 0.8f);
        b.Quad(new Vector3(0f, 0f, 0.05f), new Vector3(0.12f, 0f, 0.09f), new Vector3(0.13f, 0f, -0.02f), new Vector3(0f, 0f, -0.01f), m);
        b.Quad(new Vector3(0f, 0f, -0.01f), new Vector3(0.1f, 0f, -0.03f), new Vector3(0.08f, 0f, -0.1f), new Vector3(0f, 0f, -0.06f), m);
        return b.ToMesh("fly_wing");
    }

    // ------------------------------------------------------------------
    private Mesh Keep(Mesh m) { _own.Add(m); return m; }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || _w == null) return;
        Ships(dt);
        Birds(dt);
        Flies(dt);
    }
}
