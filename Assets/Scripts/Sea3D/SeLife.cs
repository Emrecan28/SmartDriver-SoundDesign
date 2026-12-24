using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Denizdeki canli hayat (az, gercekci, dikkat cekici):
///  - Yunus surusu: belli araliklarla (70-130 sn) sadece derin acik denizde, tekneden uzakta (50-85 m) 2-4 yunus
///    belirir; tekneyi takip etmez, kendi rotasinda kendi hizinda (4.5-6 m/sn) yuzer. Cogu zaman nefes icin sirtini
///    gosterir, arada bir sicrar. Tekne 25 m'den fazla yaklasirsa uzaga doner. Liman ve kiyi yakininda cikmaz.
///  - Martilar: kiyiya / limana yakinken teknenin ustunde daireler cizer, kanat cirpar, suzulur, donuste yatar.
///  - Balik sicramasi: tekne yavas / dururken cevrede arada bir gumus bir balik sudan sicrar.
/// Toplam birkac nesne; performansa yuk degil.
/// </summary>
public sealed class SeLife : MonoBehaviour
{
    private sealed class Dolphin
    {
        public Transform T;
        public MeshRenderer R;
        public float Side, Lat, Ahead, Phase, Period, Jump;
        public Vector3 Pos;
        public bool Active, Above, Placed;
    }

    private sealed class Gull
    {
        public Transform T, WingL, WingR;
        public float Ang, Rad, H, W, Spd, Ph;
    }

    public SeAudio Audio;
    private SeBoat _b;
    private FlWorld _w;
    private FlParticles _fx;
    private Mesh _dolphinMesh;
    private readonly List<Mesh> _own = new List<Mesh>();
    private readonly List<Dolphin> _pod = new List<Dolphin>();
    private readonly List<Gull> _gulls = new List<Gull>();
    private Transform _fish;
    private Vector3 _fishA, _fishB;
    private float _fishT0, _fishDur, _fishH, _fishWait = 6f;
    private bool _fishOn;
    private float _podT, _nextPod = 40f, _envT;
    private bool _deep, _coast;
    private float _podSpeed = 5.5f;
    private Vector3 _podPos, _podDir, _gullC;

    public static SeLife Create(Transform parent, SeBoat boat, FlWorld world)
    {
        GameObject go = new GameObject("SeaLife");
        go.transform.SetParent(parent, false);
        SeLife l = go.AddComponent<SeLife>();
        l._b = boat;
        l._w = world;
        l.Build();
        return l;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _own.Count; i++) if (_own[i] != null) Destroy(_own[i]);
    }

    private Mesh Keep(Mesh m) { _own.Add(m); return m; }

    private void Build()
    {
        _fx = FlParticles.Create(transform, "LifeFx", 320, false);
        FlModel dm = FlModel.Load("Sea/Fx/dolphin", false);
        _dolphinMesh = dm != null ? dm.Mesh : null;
        if (_dolphinMesh != null)
            for (int i = 0; i < 4; i++)
            {
                Transform t = new GameObject("Dolphin").transform;
                t.SetParent(transform, false);
                MeshRenderer r = FlEnv.Spawn("Body", t, _dolphinMesh, FlEnv.LitTwoSided, 0, true);
                r.transform.localPosition = new Vector3(0f, 0f, -1.12f);       // model kuyruktan baslar: orta noktadan don
                r.enabled = false;
                _pod.Add(new Dolphin { T = t, R = r });
            }

        Mesh body = Keep(GullBody()), wing = Keep(GullWing());
        for (int i = 0; i < 5; i++)
        {
            Transform t = new GameObject("Gull").transform;
            t.SetParent(transform, false);
            FlEnv.Spawn("Body", t, body, FlEnv.LitTwoSided, 0, false);
            Transform wl = new GameObject("WingL").transform, wr = new GameObject("WingR").transform;
            wl.SetParent(t, false); wr.SetParent(t, false);
            wl.localPosition = new Vector3(-0.06f, 0.04f, 0.03f);
            wr.localPosition = new Vector3(0.06f, 0.04f, 0.03f);
            wl.localScale = new Vector3(-1f, 1f, 1f);
            FlEnv.Spawn("W", wl, wing, FlEnv.LitTwoSided, 0, false);
            FlEnv.Spawn("W", wr, wing, FlEnv.LitTwoSided, 0, false);
            t.gameObject.SetActive(false);
            _gulls.Add(new Gull
            {
                T = t, WingL = wl, WingR = wr, Ang = Random.value * 6.28f, Rad = Random.Range(10f, 26f), H = Random.Range(7f, 16f),
                Spd = Random.Range(0.28f, 0.42f) * (i % 2 == 0 ? 1f : -1f), Ph = Random.value * 5f
            });
        }

        _fish = new GameObject("Fish").transform;
        _fish.SetParent(transform, false);
        FlEnv.Spawn("Body", _fish, Keep(FishMesh()), FlEnv.LitTwoSided, 0, false);
        _fish.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (_b == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 bp = _b.transform.position;
        _envT -= dt;
        if (_envT <= 0f) { _envT = 0.7f; Survey(bp); }
        Dolphins(dt, bp);
        Gulls(dt, bp);
        Fish(dt, bp);
    }

    /// <summary>Cevre: derin acik deniz mi (yunus), kiyi / liman yakini mi (marti).</summary>
    private void Survey(Vector3 bp)
    {
        int land = 0;
        float minDepth = 999f;
        bool coast = SeHarbor.Near(bp.x, bp.z, 300f);
        for (int k = 0; k < 8; k++)
        {
            float a = k * 0.7854f, cx = Mathf.Cos(a), cz = Mathf.Sin(a);
            float h = _w != null ? _w.TerrainHeight(bp.x + cx * 60f, bp.z + cz * 60f) : -50f;
            if (h > -1f) land++;
            minDepth = Mathf.Min(minDepth, -h);
            if (!coast && _w != null && _w.TerrainHeight(bp.x + cx * 650f, bp.z + cz * 650f) > 0f) coast = true;
        }
        _deep = !SeHarbor.Near(bp.x, bp.z, 450f) && land == 0 && minDepth > 8f;
        _coast = coast;
    }

    // ------------------------------------------------------------------ yunuslar
    private void Dolphins(float dt, Vector3 bp)
    {
        if (_pod.Count == 0) return;
        if (_podT <= 0f && !AnyActive())
        {
            // belli araliklarla, sadece derin acik denizde, tekneden uzakta bir suru belirir
            _nextPod -= dt;
            if (_nextPod > 0f || !_deep || _b.Frozen) return;
            _nextPod = Random.Range(70f, 130f);
            _podT = Random.Range(16f, 26f);
            Vector3 f0 = _b.Forward, r0 = _b.Right;
            float side0 = Random.value < 0.5f ? -1f : 1f;
            _podPos = bp + f0 * Random.Range(50f, 85f) + r0 * (side0 * Random.Range(35f, 60f));
            // kendi rotasinda yuzer: ya teknenin onunden capraz gecer ya da ayni yone uzaktan eslik eder
            Vector3 dir = Random.value < 0.65f ? -r0 * side0 : f0;
            dir = Quaternion.Euler(0f, Random.Range(-30f, 30f), 0f) * dir;
            dir.y = 0f;
            _podDir = dir.sqrMagnitude > 0.01f ? dir.normalized : f0;
            _podSpeed = Random.Range(4.5f, 6.2f);   // yunusun rahat seyir hizi (~9-12 knot)
            int n = Random.Range(2, 5);
            for (int i = 0; i < _pod.Count; i++)
            {
                Dolphin d = _pod[i];
                d.Active = i < n;
                d.Placed = false;
                d.Above = false;
                d.R.enabled = false;
                d.Phase = Random.value;
                d.Period = Random.Range(2.6f, 3.6f);
                d.Jump = NextJump();
                d.Side = i % 2 == 0 ? 1f : -1f;
                d.Lat = Random.Range(1.4f, 2.8f) + (i / 2) * 2.4f;
                d.Ahead = Random.Range(-3f, 3f);
            }
            return;
        }
        _podT -= dt;
        if (!_deep) _podT = Mathf.Min(_podT, 0f);                                 // kiyiya yaklasti: dalip gider
        // tekneye fazla yaklasmaz: 25 m icine girerse yavasca uzaga doner; cok uzaklasinca dalar
        Vector3 away = _podPos - bp;
        away.y = 0f;
        float dist = away.magnitude;
        if (dist < 25f && dist > 0.1f) _podDir = Vector3.Slerp(_podDir, away / dist, Mathf.Clamp01(dt * 1.1f)).normalized;
        if (dist > 170f) _podT = Mathf.Min(_podT, 0f);
        _podPos += _podDir * (_podSpeed * dt);
        float spd = _podSpeed;
        const float jf = 0.36f;                                                   // dongunun sudan disarida gecen kismi
        for (int i = 0; i < _pod.Count; i++)
        {
            Dolphin d = _pod[i];
            if (!d.Active) { d.R.enabled = false; continue; }
            Vector3 f = _podDir;
            Vector3 anchor = _podPos + Vector3.Cross(Vector3.up, f) * (d.Side * d.Lat * 1.4f) + f * d.Ahead;
            if (!d.Placed) { d.Pos = anchor; d.Placed = true; }
            d.Pos = Vector3.Lerp(d.Pos, anchor, Mathf.Clamp01(dt * 2.5f));
            d.Phase += dt / d.Period;
            if (d.Phase >= 1f)
            {
                d.Phase -= 1f;
                d.Jump = NextJump();
                if (_podT <= 0f) { d.Active = false; d.R.enabled = false; continue; }
            }
            float sea = FlSea.Height(_w, d.Pos.x, d.Pos.z);
            float y, pitch;
            if (d.Phase < jf)
            {
                float s = d.Phase / jf, amp = d.Jump + 0.4f;
                y = sea - 0.4f + amp * Mathf.Sin(s * Mathf.PI);
                float dy = amp * Mathf.PI * Mathf.Cos(s * Mathf.PI) / (jf * d.Period);
                pitch = -Mathf.Atan2(dy, spd) * Mathf.Rad2Deg;
                if (!d.Above) { d.Above = true; Splash(d.Pos + f * 0.8f, d.Jump > 0.5f ? 0.6f : 0.25f); }
            }
            else
            {
                y = sea - 1.6f;
                pitch = 0f;
                if (d.Above) { d.Above = false; Splash(d.Pos, d.Jump > 0.5f ? 1f : 0.35f); }
            }
            d.R.enabled = d.Phase < jf + 0.03f;
            d.T.SetPositionAndRotation(new Vector3(d.Pos.x, y, d.Pos.z), Quaternion.LookRotation(f) * Quaternion.Euler(pitch, 0f, Mathf.Sin(d.Phase * 6.283f) * 5f));
        }
    }

    /// <summary>Cogu nefes icin sirtini gosterip dalar; arada bir (her 4 kezden ~1) sudan tam sicrar.</summary>
    private static float NextJump() => Random.value < 0.25f ? Random.Range(0.7f, 1.1f) : Random.Range(0.12f, 0.3f);

    private bool AnyActive()
    {
        for (int i = 0; i < _pod.Count; i++) if (_pod[i].Active) return true;
        return false;
    }

    private void Splash(Vector3 p, float k)
    {
        if (_fx == null) return;
        float y = FlSea.Height(_w, p.x, p.z) + 0.05f;
        int n = Mathf.RoundToInt(6f + 8f * k);
        for (int i = 0; i < n; i++)
        {
            Vector2 c = Random.insideUnitCircle;
            _fx.Emit(new Vector3(p.x + c.x * 0.4f * k, y, p.z + c.y * 0.4f * k), new Vector3(c.x * 1.7f, Random.Range(1.6f, 3.4f) * (0.5f + 0.5f * k), c.y * 1.7f),
                Random.Range(0.55f, 0.95f), 0.12f + 0.08f * k, 0.4f + 0.3f * k, new Color(1f, 1f, 1f, 0.75f), new Color(0.9f, 0.95f, 1f, 0f), 0.4f, -7f, 0.5f);
        }
        _fx.Emit(new Vector3(p.x, y, p.z), Vector3.up * 0.25f, 1.5f, 0.5f * k, 1.7f * k, new Color(1f, 1f, 1f, 0.45f), new Color(1f, 1f, 1f, 0f), 1f, 0f, 0.1f);
        if (Audio != null && _b != null)
        {
            float dist = Vector3.Distance(p, _b.transform.position);
            if (dist < 70f) Audio.Splash(k * Mathf.Clamp01(1f - dist / 70f));
        }
    }

    // ------------------------------------------------------------------ martilar
    private void Gulls(float dt, Vector3 bp)
    {
        _gullC = Vector3.Lerp(_gullC == Vector3.zero ? bp : _gullC, bp + _b.Forward * 8f, Mathf.Clamp01(dt * 0.5f));
        float t = Time.time;
        for (int i = 0; i < _gulls.Count; i++)
        {
            Gull g = _gulls[i];
            g.W = Mathf.MoveTowards(g.W, _coast && i < 4 ? 1f : 0f, dt * 0.12f);
            bool on = g.W > 0.001f;
            if (g.T.gameObject.activeSelf != on) g.T.gameObject.SetActive(on);
            if (!on) continue;
            g.Ang += g.Spd * dt;
            float far = (1f - g.W) * 140f;                       // gelirken / giderken uzaktan suzulur
            float r = g.Rad + far;
            Vector3 radial = new Vector3(Mathf.Cos(g.Ang), 0f, Mathf.Sin(g.Ang));
            Vector3 pos = _gullC + radial * r + Vector3.up * (g.H + Mathf.Sin(t * 0.37f + g.Ph) * 1.6f + far * 0.25f);
            Vector3 tangent = new Vector3(-Mathf.Sin(g.Ang), 0f, Mathf.Cos(g.Ang)) * Mathf.Sign(g.Spd);
            float bank = -Mathf.Sign(g.Spd) * 22f;
            g.T.SetPositionAndRotation(pos, Quaternion.LookRotation(tangent) * Quaternion.Euler(Mathf.Sin(t * 0.9f + g.Ph) * 4f, 0f, bank));
            // 2 sn kanat cirpar, ~3 sn suzulur
            float cyc = Mathf.Repeat(t + g.Ph, 5f);
            float flap = cyc < 2f ? Mathf.Sin(cyc * 6.2832f * 2.3f) * 34f : 7f + Mathf.Sin(t * 1.3f + g.Ph) * 3f;
            g.WingL.localRotation = Quaternion.Euler(0f, 0f, -flap);
            g.WingR.localRotation = Quaternion.Euler(0f, 0f, flap);
        }
    }

    // ------------------------------------------------------------------ balik
    private void Fish(float dt, Vector3 bp)
    {
        if (_fishOn)
        {
            float k = (Time.time - _fishT0) / _fishDur;
            if (k >= 1f)
            {
                _fishOn = false;
                _fish.gameObject.SetActive(false);
                Splash(_fishB, 0.3f);
                return;
            }
            Vector3 p = Vector3.Lerp(_fishA, _fishB, k);
            p.y = FlSea.Height(_w, p.x, p.z) - 0.08f + _fishH * Mathf.Sin(k * Mathf.PI);
            Vector3 d = _fishB - _fishA;
            float dy = _fishH * Mathf.PI * Mathf.Cos(k * Mathf.PI);
            _fish.SetPositionAndRotation(p, Quaternion.LookRotation(d.normalized) * Quaternion.Euler(-Mathf.Atan2(dy, d.magnitude) * Mathf.Rad2Deg, 0f, Mathf.Sin(k * 30f) * 25f));
            return;
        }
        _fishWait -= dt;
        if (_fishWait > 0f) return;
        _fishWait = Random.Range(5f, 12f);
        if (Mathf.Abs(_b.U) > 3f || _b.Frozen) return;
        Vector2 c = Random.insideUnitCircle.normalized * Random.Range(9f, 28f);
        Vector3 a = bp + new Vector3(c.x, 0f, c.y);
        if (_w != null && _w.TerrainHeight(a.x, a.z) > -1.5f && !(_w.Harbor != null && _w.Harbor.InBasinOrQuay(a))) return;
        if (_w != null && _w.Harbor != null && _w.Harbor.Collide(new Vector2(a.x, a.z), 2f, out _, out _, out _)) return;
        Vector2 dd = Random.insideUnitCircle.normalized * Random.Range(1f, 1.7f);
        _fishA = a;
        _fishB = a + new Vector3(dd.x, 0f, dd.y);
        _fishT0 = Time.time;
        _fishDur = Random.Range(0.45f, 0.65f);
        _fishH = Random.Range(0.35f, 0.65f);
        _fishOn = true;
        _fish.gameObject.SetActive(true);
        Splash(a, 0.3f);
    }

    // ------------------------------------------------------------------ modeller (kodla, kucuk)
    private static Mesh GullBody()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat white = new FlMat(244, 244, 242, 0.7f), grey = new FlMat(150, 158, 168, 0.7f), yellow = new FlMat(236, 190, 40, 0.5f), dark = new FlMat(20, 20, 22, 0.4f);
        b.Sphere(new Vector3(0f, 0f, 0f), new Vector3(0.095f, 0.09f, 0.24f), 10, 7, white);
        b.Sphere(new Vector3(0f, 0.06f, 0.2f), new Vector3(0.07f, 0.068f, 0.075f), 8, 6, white);
        b.Cylinder(new Vector3(0f, 0.055f, 0.265f), new Vector3(0f, 0.045f, 0.33f), 0.018f, 0.006f, 6, yellow, false, true);
        b.Sphere(new Vector3(0.05f, 0.08f, 0.235f), Vector3.one * 0.011f, 5, 4, dark);
        b.Sphere(new Vector3(-0.05f, 0.08f, 0.235f), Vector3.one * 0.011f, 5, 4, dark);
        b.Quad(new Vector3(-0.07f, 0.01f, -0.2f), new Vector3(0.07f, 0.01f, -0.2f), new Vector3(0.05f, 0.0f, -0.34f), new Vector3(-0.05f, 0.0f, -0.34f), grey);
        return b.ToMesh("Gull");
    }

    /// <summary>Sag kanat (x+): ic kisim gri, uc kisim siyah benekli.</summary>
    private static Mesh GullWing()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat grey = new FlMat(160, 168, 178, 0.7f), black = new FlMat(26, 26, 30, 0.6f), white = new FlMat(240, 240, 238, 0.7f);
        b.Quad(new Vector3(0f, 0f, 0.11f), new Vector3(0.36f, 0.02f, 0.08f), new Vector3(0.36f, 0.02f, -0.08f), new Vector3(0f, 0f, -0.1f), grey);
        b.Quad(new Vector3(0.36f, 0.02f, 0.08f), new Vector3(0.56f, 0.0f, 0.05f), new Vector3(0.56f, 0.0f, -0.07f), new Vector3(0.36f, 0.02f, -0.08f), grey);
        b.Quad(new Vector3(0.56f, 0.0f, 0.05f), new Vector3(0.7f, -0.03f, 0.0f), new Vector3(0.68f, -0.03f, -0.06f), new Vector3(0.56f, 0.0f, -0.07f), black);
        b.Quad(new Vector3(0f, -0.004f, -0.1f), new Vector3(0.36f, 0.016f, -0.08f), new Vector3(0.36f, 0.016f, -0.1f), new Vector3(0f, -0.004f, -0.12f), white);
        return b.ToMesh("GullWing");
    }

    private static Mesh FishMesh()
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat silver = new FlMat(196, 206, 214, 0.15f, 0.8f, 0.6f), back = new FlMat(70, 96, 110, 0.3f, 0.4f, 0.5f);
        b.Sphere(new Vector3(0f, 0f, 0f), new Vector3(0.045f, 0.07f, 0.2f), 8, 6, silver);
        b.Sphere(new Vector3(0f, 0.025f, 0f), new Vector3(0.035f, 0.05f, 0.17f), 8, 5, back);
        b.Quad(new Vector3(0f, 0f, -0.17f), new Vector3(0f, 0.08f, -0.27f), new Vector3(0f, 0f, -0.23f), new Vector3(0f, -0.08f, -0.27f), back);
        return b.ToMesh("Fish");
    }
}
