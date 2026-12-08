using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Savas ucagi gorevleri: top (izli mermi, balistik isabet), kizilotesi fuze (kilitlenme, takip),
/// dusman fuzesi + isik fisegi (flare), hedef drone'lari ve dusman jetleri (saldir / kac yapay zekasi),
/// hedef cerceveleri, nisangah, kilit sesi, fuze uyarisi. FlightGame3D (FlCareer) tarafindan kurulur.
/// </summary>
public sealed class FlCombat : MonoBehaviour
{
    public sealed class Target
    {
        public Transform T;
        public Vector3 Vel;
        public float Radius = 7f;
        public int Hp = 4;
        public bool Alive = true;
        public bool Bandit;
        public string Name = "DRONE";
        // drone yolu
        public Vector3 Center;
        public float R, W, Phase, Dir = 1f, Alt, Bob;
        // dusman jeti
        public float Speed = 235f, TurnRate = 12f, FireCd = 25f, StateT, Roll;
        public bool Attack;
        public Vector3 Fwd = Vector3.back;
        public Transform Flame;
    }

    private sealed class Bullet
    {
        public Vector3 Pos, Vel;
        public float Life;
        public Transform Tracer;
    }

    private sealed class Missile
    {
        public Transform T;
        public Vector3 Pos, Vel;
        public float Speed, Age, Life = 11f, Smoke;
        public Target Tgt;              // oyuncu fuzesi hedefi
        public bool Enemy;
        public float DecoyAt = -1f;     // bu yasta isik fisegine kanar
        public bool Decoyed;
        public Vector3 DecoyPos;
        public bool Dead;
    }

    private sealed class Puff
    {
        public Transform T;
        public Renderer R;
        public Vector3 Vel;
        public float Age, Life, Size;
    }

    public readonly List<Target> Targets = new List<Target>();
    public int Kills { get; private set; }
    public int Shots { get; private set; }
    public int Hits { get; private set; }
    public int MissilesLeft = 6, FlaresLeft = 16;
    public int MissilesDefeated { get; private set; }
    public bool Firing;
    public bool AllowEnemyFire;
    public Action<Target> OnKill;
    public Action<string> OnPlayerDown;
    public Action<string, Color> OnMessage;

    public Target Locked => _lockT >= LockTime ? _cand : null;
    public Target CandidateForHud => _cand;
    public float LockProgress => _cand == null ? 0f : Mathf.Clamp01(_lockT / LockTime);
    public bool Incoming { get { foreach (Missile m in _missiles) if (m.Enemy && !m.Dead && !m.Decoyed) return true; return false; } }
    public int Alive { get { int n = 0; foreach (Target t in Targets) if (t.Alive) n++; return n; } }

    private const float LockTime = 1.1f, LockCone = 16f, LockRange = 5200f;
    private const float BulletSpeed = 1050f, FireInterval = 0.055f;

    private FlAircraft _p;
    private FlCamera _cam;
    private Transform _root;
    private readonly List<Bullet> _bullets = new List<Bullet>();
    private readonly List<Transform> _tracerPool = new List<Transform>();
    private readonly List<Missile> _missiles = new List<Missile>();
    private readonly List<Puff> _puffs = new List<Puff>();
    private readonly List<Puff> _flares = new List<Puff>();
    private Mesh _tracerMesh, _missileMesh, _puffMesh, _flareMesh, _flameMesh, _droneMesh;
    private float _fireT, _flareCd, _time;
    private Target _cand;
    private float _lockT;
    private AudioSource _gunSrc, _toneSrc, _warnSrc;
    private static AudioClip _gunClip, _toneClip, _warnClip;
    private FlCombatHud _hudUi;
    private static MaterialPropertyBlock _smokeMpb;
    private static readonly int SmokeTintId = Shader.PropertyToID("_Tint");
    private float _warnBeep;

    public static FlCombat Create(Transform parent, FlAircraft plane, FlCamera cam)
    {
        GameObject go = new GameObject("FlCombat");
        go.transform.SetParent(parent, false);
        FlCombat c = go.AddComponent<FlCombat>();
        c._p = plane;
        c._cam = cam;
        c._root = parent;
        c.Build();
        c._hudUi = FlCombatHud.Create(go.transform, cam.Cam);
        return c;
    }

    private bool Easy => _p != null && _p.Assist == FlAssist.Easy;
    private float LockConeNow => Easy ? 24f : LockCone;      // Kolay: hedefi yakalamak icin daha genis kilit konisi
    private bool Pro => _p != null && _p.Assist == FlAssist.Pro;

    // ------------------------------------------------------------------ kurulum
    private void Build()
    {
        FlMat glow = new FlMat(255, 220, 120, 0.3f, 0f, 0f, FlMat.Emissive);
        FlMeshBuilder tb = new FlMeshBuilder();
        tb.Box(new Vector3(0f, -0.09f, -4.5f), new Vector3(0.18f, 0.18f, 9f), glow);
        _tracerMesh = tb.ToMesh("Tracer");
        for (int i = 0; i < 44; i++)
        {
            MeshRenderer r = FlEnv.Spawn("Tracer", transform, _tracerMesh, FlEnv.Lit, 4, false);
            r.gameObject.SetActive(false);
            _tracerPool.Add(r.transform);
        }

        FlMeshBuilder mb = new FlMeshBuilder();
        FlMat white = new FlMat(236, 238, 240, 0.4f, 0.3f, 0.4f);
        FlMat red = new FlMat(200, 40, 34, 0.5f, 0.1f);
        mb.Cylinder(new Vector3(0f, 0f, -1.5f), new Vector3(0f, 0f, 1.2f), 0.13f, 0.13f, 10, white, false, true);
        mb.Cylinder(new Vector3(0f, 0f, 1.2f), new Vector3(0f, 0f, 1.6f), 0.13f, 0.03f, 10, red, true);
        for (int k = 0; k < 4; k++)
        {
            Quaternion q = Quaternion.Euler(0f, 0f, k * 90f);
            mb.QuadFacing(q * new Vector3(0.12f, 0f, -1.45f), q * new Vector3(0.42f, 0f, -1.3f), q * new Vector3(0.42f, 0f, -1.05f), q * new Vector3(0.12f, 0f, -0.8f), q * Vector3.up, white);
            mb.QuadFacing(q * new Vector3(0.12f, 0f, -1.45f), q * new Vector3(0.42f, 0f, -1.3f), q * new Vector3(0.42f, 0f, -1.05f), q * new Vector3(0.12f, 0f, -0.8f), q * Vector3.down, white);
        }
        mb.Cylinder(new Vector3(0f, 0f, -1.5f), new Vector3(0f, 0f, -2.6f), 0.16f, 0.02f, 8, new FlMat(255, 190, 90, 0.3f, 0f, 0f, FlMat.Emissive), false, true);
        _missileMesh = mb.ToMesh("Missile");

        FlMeshBuilder pb = new FlMeshBuilder();
        pb.Sphere(Vector3.zero, Vector3.one, 8, 5, new FlMat(236, 236, 232, 0.9f, 0f, 0f, FlMat.Cloud));
        _puffMesh = pb.ToMesh("Trail");
        for (int i = 0; i < 110; i++)
        {
            MeshRenderer r = FlEnv.Spawn("Trail", transform, _puffMesh, FlEnv.Lit, 4, false);
            r.gameObject.SetActive(false);
            _puffs.Add(new Puff { T = r.transform, R = r });
        }
        FlMeshBuilder fb = new FlMeshBuilder();
        fb.Sphere(Vector3.zero, Vector3.one, 8, 5, new FlMat(255, 236, 170, 0.3f, 0f, 0f, FlMat.Emissive));
        _flareMesh = fb.ToMesh("Flare");
        for (int i = 0; i < 24; i++)
        {
            MeshRenderer r = FlEnv.Spawn("Flare", transform, _flareMesh, FlEnv.Lit, 4, false);
            r.gameObject.SetActive(false);
            _flares.Add(new Puff { T = r.transform });
        }
        FlMeshBuilder ab = new FlMeshBuilder();
        ab.Cylinder(Vector3.zero, new Vector3(0f, 0f, -1f), 0.5f, 0.06f, 10, new FlMat(255, 150, 60, 0.3f, 0f, 0f, FlMat.Emissive), false, true);
        _flameMesh = ab.ToMesh("EnemyFlame");
        _droneMesh = FlPropMeshes.Drone();

        _gunSrc = gameObject.AddComponent<AudioSource>();
        _gunSrc.spatialBlend = 0f; _gunSrc.playOnAwake = false;
        _toneSrc = gameObject.AddComponent<AudioSource>();
        _toneSrc.spatialBlend = 0f; _toneSrc.playOnAwake = false; _toneSrc.loop = true; _toneSrc.volume = 0f;
        _warnSrc = gameObject.AddComponent<AudioSource>();
        _warnSrc.spatialBlend = 0f; _warnSrc.playOnAwake = false;
        BuildClips();
        _toneSrc.clip = _toneClip;
        _toneSrc.Play();
    }

    private static void BuildClips()
    {
        const int rate = 44100;
        if (_gunClip == null)
        {
            int n = (int)(rate * 0.07f);
            float[] d = new float[n];
            uint rng = 99991u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                float nz = (rng & 0xFFFF) / 32768f - 1f;
                lp += (nz - lp) * 0.25f;
                d[i] = (lp * 1.6f + Mathf.Sin(t * 6.2831853f * 95f) * 0.5f) * Mathf.Exp(-t * 55f);
            }
            _gunClip = AudioClip.Create("gun", n, 1, rate, false);
            _gunClip.SetData(d, 0);
        }
        if (_toneClip == null)
        {
            int n = rate / 10;   // 0.1 sn: 900 Hz tam devir sayisi (90)
            float[] d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Mathf.Sin(i / (float)rate * 6.2831853f * 900f) * 0.35f;
            _toneClip = AudioClip.Create("lock_tone", n, 1, rate, false);
            _toneClip.SetData(d, 0);
        }
        if (_warnClip == null)
        {
            int n = (int)(rate * 0.22f);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float f = t < 0.11f ? 1250f : 950f;
                d[i] = Mathf.Sign(Mathf.Sin(t * 6.2831853f * f)) * 0.22f * Mathf.Clamp01((0.22f - t) / 0.02f);
            }
            _warnClip = AudioClip.Create("missile_warn", n, 1, rate, false);
            _warnClip.SetData(d, 0);
        }
    }

    private void OnDestroy()
    {
        foreach (Mesh m in new[] { _tracerMesh, _missileMesh, _puffMesh, _flareMesh, _flameMesh, _droneMesh })
            if (m != null) Destroy(m);
    }

    // ------------------------------------------------------------------ hedef ekleme
    /// <summary>Daire ciziyor hedef drone'u.</summary>
    public Target AddDrone(Vector3 center, float radius, float speed, float alt, float phaseDeg, float dir, float bob)
    {
        MeshRenderer r = FlEnv.Spawn("Drone", _root, _droneMesh, FlEnv.Lit, 3, true);
        Target t = new Target
        {
            T = r.transform, Center = center, R = radius, W = speed / radius, Phase = phaseDeg * Mathf.Deg2Rad, Dir = dir,
            Alt = alt, Bob = bob, Radius = 6.5f, Hp = 4, Name = "DRONE"
        };
        r.transform.localScale = Vector3.one * 1.6f;
        Targets.Add(t);
        MoveDrone(t, 0f);
        return t;
    }

    /// <summary>Dusman jeti (garajdaki FALCON modeli; yoksa drone).</summary>
    public Target AddBandit(Vector3 pos, Vector3 fwd, float speed)
    {
        GameObject go = new GameObject("Bandit");
        go.transform.SetParent(_root, false);
        FlModel body = FlModel.Load("Flight/Models/p_falcon_body", true);
        if (body != null)
        {
            GameObject vis = new GameObject("Model");
            vis.transform.SetParent(go.transform, false);
            vis.transform.localPosition = new Vector3(0f, -2.6f, 0f) * 0.55f;
            vis.transform.localScale = Vector3.one * 13f * 0.55f;
            FlEnv.Spawn("Body", vis.transform, body.Mesh, FlEnv.NewModelMaterial(body), 3);
        }
        else
        {
            MeshRenderer d = FlEnv.Spawn("Body", go.transform, _droneMesh, FlEnv.Lit, 3);
            d.transform.localScale = Vector3.one * 2.4f;
        }
        MeshRenderer fl = FlEnv.Spawn("Flame", go.transform, _flameMesh, FlEnv.Lit, 4, false);
        fl.transform.localPosition = new Vector3(0f, 0f, -9.5f);
        fl.transform.localScale = new Vector3(1.2f, 1.2f, 3.5f);
        go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd));
        Target t = new Target
        {
            T = go.transform, Bandit = true, Name = "BANDIT", Radius = 9f, Hp = 6, Speed = speed, Fwd = fwd.normalized,
            Vel = fwd.normalized * speed, Flame = fl.transform, TurnRate = Easy ? 9f : 12f,
            FireCd = 22f + Targets.Count * 6f, StateT = UnityEngine.Random.Range(0f, 4f)
        };
        Targets.Add(t);
        return t;
    }

    // ------------------------------------------------------------------ oyuncu eylemleri
    public void FireMissile()
    {
        if (_p == null || _p.Crashed) return;
        Target tg = Locked;
        if (tg == null) { OnMessage?.Invoke("NO LOCK - keep the target in the circle", FlUiKit.Amber); return; }
        if (MissilesLeft <= 0) { OnMessage?.Invoke("NO MISSILES LEFT - USE GUNS", FlUiKit.Amber); return; }
        MissilesLeft--;
        Missile m = NewMissile(_p.transform.TransformPoint(new Vector3(0f, -1.2f, 1f)), _p.Velocity + _p.transform.forward * 15f - _p.transform.up * 6f, false);
        m.Tgt = tg;
        float dist = Vector3.Distance(_p.transform.position, tg.T.position);
        float flareChance = Easy ? (dist > 3800f ? 0.2f : 0f) : Pro ? (dist > 2600f ? 0.45f : 0.1f) : (dist > 3200f ? 0.35f : 0.05f);
        if (tg.Bandit && UnityEngine.Random.value < flareChance) m.DecoyAt = UnityEngine.Random.Range(1.4f, 2.6f);
        OnMessage?.Invoke("FOX 2!", FlUiKit.Cyan);
    }

    public void DropFlares()
    {
        if (_p == null || _p.Crashed || _flareCd > 0f) return;
        if (FlaresLeft <= 0) { OnMessage?.Invoke("NO FLARES LEFT", FlUiKit.Amber); return; }
        FlaresLeft--;
        _flareCd = 1.2f;
        SpawnFlares(_p.transform.position, _p.Velocity, _p.transform);
        bool any = false;
        foreach (Missile m in _missiles)
        {
            if (!m.Enemy || m.Dead || m.Decoyed) continue;
            if (Vector3.Distance(m.Pos, _p.transform.position) > 7500f) continue;
            if (UnityEngine.Random.value <= (Easy ? 1f : Pro ? 0.75f : 0.9f))
            {
                m.Decoyed = true;
                m.DecoyPos = _p.transform.position - _p.Velocity.normalized * 60f + Vector3.down * 30f;
                m.Life = Mathf.Min(m.Life, m.Age + 1.6f);
                any = true;
            }
        }
        if (any) { MissilesDefeated++; OnMessage?.Invoke("MISSILE DEFEATED!", FlUiKit.Green); }
    }

    private void SpawnFlares(Vector3 at, Vector3 vel, Transform frame)
    {
        int made = 0;
        foreach (Puff f in _flares)
        {
            if (f.T.gameObject.activeSelf) continue;
            f.T.position = at - vel.normalized * 6f;
            Vector3 side = frame != null ? frame.right * ((made % 2 == 0) ? 1f : -1f) : Vector3.right;
            f.Vel = vel * 0.55f + side * UnityEngine.Random.Range(14f, 30f) + Vector3.down * UnityEngine.Random.Range(8f, 18f);
            f.Age = 0f; f.Life = 2.4f; f.Size = 1.6f;
            f.T.localScale = Vector3.one * f.Size;
            f.T.gameObject.SetActive(true);
            if (++made >= 6) break;
        }
    }

    // ------------------------------------------------------------------ her kare
    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        _time += dt;
        if (_flareCd > 0f) _flareCd -= dt;
        bool alive = _p != null && !_p.Crashed && _p.Visual != null && _p.Visual.gameObject.activeSelf;

        foreach (Target t in Targets)
        {
            if (!t.Alive) continue;
            if (t.Bandit) MoveBandit(t, dt, alive); else MoveDrone(t, dt);
        }
        if (alive) Guns(dt); else Firing = false;
        Bullets(dt);
        Missiles(dt);
        Puffs(dt);
        Lock(dt, alive);
        if (_hudUi != null) _hudUi.Draw(this, _p, alive);

        bool inc = Incoming && alive;
        if (inc)
        {
            _warnBeep -= dt;
            if (_warnBeep <= 0f) { _warnBeep = 0.45f; if (GameSettings.Sound) _warnSrc.PlayOneShot(_warnClip, 0.8f); }
        }
        else _warnBeep = 0f;
    }

    private void MoveDrone(Target t, float dt)
    {
        Vector3 prev = t.T.position;
        t.Phase += t.W * t.Dir * dt;
        Vector3 pos = t.Center + new Vector3(Mathf.Cos(t.Phase), 0f, Mathf.Sin(t.Phase)) * t.R;
        pos.y = t.Alt + Mathf.Sin(t.Phase * 2f) * t.Bob;
        Vector3 v = dt > 0f ? (pos - prev) / dt : Vector3.zero;
        if (dt > 0f) t.Vel = v;
        Vector3 fwd = new Vector3(-Mathf.Sin(t.Phase) * t.Dir, 0f, Mathf.Cos(t.Phase) * t.Dir);
        float bank = -t.Dir * 30f;
        t.T.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd) * Quaternion.Euler(0f, 0f, bank));
    }

    private void MoveBandit(Target t, float dt, bool playerAlive)
    {
        Vector3 pos = t.T.position;
        Vector3 toP = playerAlive ? _p.transform.position - pos : Vector3.forward * 1e4f;
        float dP = toP.magnitude;
        Vector3 want;
        t.StateT -= dt;
        bool engaged = playerAlive && dP < 6500f;
        if (engaged)
        {
            if (t.StateT <= 0f)
            {
                t.Attack = !t.Attack;
                t.StateT = t.Attack ? UnityEngine.Random.Range(7f, 10f) : UnityEngine.Random.Range(4.5f, 7f);
            }
            if (t.Attack)
            {
                float tgo = dP / Mathf.Max(80f, t.Speed);
                want = (_p.transform.position + _p.Velocity * Mathf.Min(tgo, 3f) * 0.6f) - pos;
            }
            else
            {
                // kacis: oyuncudan uzaklasan, yana kirilan donus
                Vector3 away = -toP.normalized;
                Vector3 side = Vector3.Cross(Vector3.up, away).normalized * (Mathf.Sin(_time * 0.7f + t.Phase) > 0f ? 1f : -1f);
                want = away + side * 1.4f + Vector3.up * (pos.y < 1500f ? 0.6f : -0.1f);
            }
        }
        else
        {
            // adaya yonel, sonra adanin uzerinde daire ciz
            Vector3 c = new Vector3(0f, 2500f, 0f);
            Vector3 toC = c - pos;
            want = toC.magnitude > 2600f ? toC : Vector3.Cross(Vector3.up, toC.normalized) + toC.normalized * 0.3f;
        }
        if (Mathf.Abs(pos.x) > 8200f || Mathf.Abs(pos.z) > 8200f) want = new Vector3(-pos.x, 0f, -pos.z);
        if (pos.y < 450f) want += Vector3.up * 2f;
        if (pos.y > 4500f) want += Vector3.down;
        want = want.sqrMagnitude > 1e-3f ? want.normalized : t.Fwd;
        Vector3 nf = Vector3.RotateTowards(t.Fwd, want, t.TurnRate * Mathf.Deg2Rad * dt, 0f).normalized;
        float turn = Vector3.SignedAngle(new Vector3(t.Fwd.x, 0f, t.Fwd.z), new Vector3(nf.x, 0f, nf.z), Vector3.up) / Mathf.Max(dt, 1e-4f);
        t.Roll = Mathf.Lerp(t.Roll, Mathf.Clamp(-turn * 5.5f, -78f, 78f), 1f - Mathf.Exp(-dt * 3f));
        t.Fwd = nf;
        float spd = t.Speed * (t.Attack && engaged ? 1.08f : 1f);
        t.Vel = nf * spd;
        pos += t.Vel * dt;
        t.T.SetPositionAndRotation(pos, Quaternion.LookRotation(nf) * Quaternion.Euler(0f, 0f, t.Roll));
        if (t.Flame != null) t.Flame.localScale = new Vector3(1.2f, 1.2f, 3f + Mathf.Sin(_time * 40f + t.Phase) * 0.4f);

        // dusman fuzesi
        t.FireCd -= dt;
        if (AllowEnemyFire && engaged && t.Attack && t.FireCd <= 0f && dP < 3400f && dP > 900f && !Incoming)
        {
            if (Vector3.Angle(nf, toP) < 28f)
            {
                t.FireCd = Easy ? 26f : 19f;
                Missile m = NewMissile(pos + nf * 6f - t.T.up * 1.5f, t.Vel + nf * 10f, true);
                m.Life = 9f;
                OnMessage?.Invoke("MISSILE LAUNCH!  PRESS FLARES", FlUiKit.Red);
            }
        }
    }

    // ------------------------------------------------------------------ top
    private void Guns(float dt)
    {
        _fireT -= dt;
        if (!Firing) return;
        while (_fireT <= 0f)
        {
            _fireT += FireInterval;
            Vector3 muzzle = _p.transform.TransformPoint(new Vector3(0.9f, 0.4f, 6.5f));
            Vector3 dir = AimAssist(muzzle);
            dir = Quaternion.Euler(UnityEngine.Random.Range(-0.25f, 0.25f), UnityEngine.Random.Range(-0.25f, 0.25f), 0f) * dir;
            Bullet b = new Bullet { Pos = muzzle, Vel = _p.Velocity + dir * BulletSpeed, Life = 1.6f };
            b.Tracer = TakeTracer();
            _bullets.Add(b);
            Shots++;
            if (GameSettings.Sound) _gunSrc.PlayOneShot(_gunClip, 0.55f);
            if (_cam != null) _cam.Impulse(0.05f);
        }
    }

    /// <summary>Kolay / normal yardimda, nisangah konisindeki hedefe dogru kursun yonu (on nisan dahil).</summary>
    private Vector3 AimAssist(Vector3 muzzle)
    {
        Vector3 fwd = _p.transform.forward;
        if (Pro) return fwd;
        float cone = Easy ? 4.5f : 2.2f;
        Target best = null;
        float bestA = cone;
        Vector3 bestDir = fwd;
        foreach (Target t in Targets)
        {
            if (!t.Alive) continue;
            Vector3 d = t.T.position - muzzle;
            float dist = d.magnitude;
            if (dist > 1700f) continue;
            float tof = dist / BulletSpeed;
            Vector3 lead = t.T.position + (t.Vel - _p.Velocity) * tof - muzzle;
            float a = Vector3.Angle(fwd, lead);
            if (a < bestA) { bestA = a; best = t; bestDir = lead.normalized; }
        }
        return best != null ? bestDir : fwd;
    }

    private Transform TakeTracer()
    {
        foreach (Transform t in _tracerPool) if (!t.gameObject.activeSelf) { t.gameObject.SetActive(true); return t; }
        return null;
    }

    private void Bullets(float dt)
    {
        for (int i = _bullets.Count - 1; i >= 0; i--)
        {
            Bullet b = _bullets[i];
            b.Life -= dt;
            Vector3 a = b.Pos;
            b.Vel += Vector3.down * 9.81f * dt;
            b.Pos += b.Vel * dt;
            bool hit = false;
            foreach (Target t in Targets)
            {
                if (!t.Alive) continue;
                float r = t.Radius * (Easy ? 1.6f : Pro ? 1f : 1.25f);
                if (SegSphere(a, b.Pos, t.T.position, r))
                {
                    hit = true;
                    Hits++;
                    t.Hp--;
                    Spark(t.T.position + UnityEngine.Random.insideUnitSphere * 2f, t.Vel);
                    if (t.Hp <= 0) Kill(t);
                    break;
                }
            }
            if (b.Tracer != null)
            {
                b.Tracer.SetPositionAndRotation(b.Pos, Quaternion.LookRotation(b.Vel));
            }
            if (hit || b.Life <= 0f || b.Pos.y < 0f)
            {
                if (b.Tracer != null) b.Tracer.gameObject.SetActive(false);
                _bullets.RemoveAt(i);
            }
        }
    }

    private static bool SegSphere(Vector3 a, Vector3 b, Vector3 c, float r)
    {
        Vector3 ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(c - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
        return (a + ab * t - c).sqrMagnitude <= r * r;
    }

    private void Kill(Target t)
    {
        if (!t.Alive) return;
        t.Alive = false;
        Kills++;
        SimBoom.Explode(_root, t.T.position, t.Bandit ? 1.8f : 1.2f, false);
        for (int i = 0; i < 8; i++) Smoke(t.T.position + UnityEngine.Random.insideUnitSphere * 6f, t.Vel * 0.3f + UnityEngine.Random.insideUnitSphere * 10f, UnityEngine.Random.Range(5f, 9f), UnityEngine.Random.Range(2f, 3.5f), true);
        t.T.gameObject.SetActive(false);
        if (_cand == t) { _cand = null; _lockT = 0f; }
        OnKill?.Invoke(t);
    }

    // ------------------------------------------------------------------ fuzeler
    private Missile NewMissile(Vector3 pos, Vector3 vel, bool enemy)
    {
        MeshRenderer r = FlEnv.Spawn(enemy ? "EnemyMissile" : "Missile", transform, _missileMesh, FlEnv.Lit, 3, false);
        Missile m = new Missile { T = r.transform, Pos = pos, Vel = vel, Speed = vel.magnitude, Enemy = enemy };
        r.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(vel.sqrMagnitude > 1f ? vel : Vector3.forward));
        _missiles.Add(m);
        return m;
    }

    private void Missiles(float dt)
    {
        for (int i = _missiles.Count - 1; i >= 0; i--)
        {
            Missile m = _missiles[i];
            m.Age += dt;
            float maxSpeed = m.Enemy ? (Easy ? 560f : 640f) : 780f;
            m.Speed = Mathf.MoveTowards(m.Speed, m.Age < 2.2f ? maxSpeed : maxSpeed * 0.9f, dt * 260f);
            Vector3 tgtPos, tgtVel;
            bool hasTgt = true;
            if (!m.Enemy && !m.Decoyed && m.DecoyAt > 0f && m.Age >= m.DecoyAt && m.Tgt != null && m.Tgt.Alive)
            {
                m.Decoyed = true;
                m.DecoyPos = m.Tgt.T.position - m.Tgt.Vel.normalized * 50f + Vector3.down * 20f;
                SpawnFlares(m.Tgt.T.position, m.Tgt.Vel, m.Tgt.T);
                m.Life = m.Age + 1.5f;
                OnMessage?.Invoke("BANDIT FLARED - MISSED", FlUiKit.Amber);
            }
            if (m.Decoyed) { tgtPos = m.DecoyPos; tgtVel = Vector3.zero; }
            else if (m.Enemy) { tgtPos = _p.transform.position; tgtVel = _p.Velocity; hasTgt = !_p.Crashed; }
            else if (m.Tgt != null && m.Tgt.Alive) { tgtPos = m.Tgt.T.position; tgtVel = m.Tgt.Vel; }
            else { tgtPos = m.Pos + m.Vel; tgtVel = Vector3.zero; hasTgt = false; }

            Vector3 dir = m.Vel.sqrMagnitude > 1f ? m.Vel.normalized : m.T.forward;
            if (hasTgt && m.Age > 0.25f)
            {
                Vector3 rel = tgtPos - m.Pos;
                float close = Mathf.Max(80f, m.Speed - Vector3.Dot(tgtVel, rel.normalized));
                float tgo = Mathf.Min(rel.magnitude / close, 4f);
                Vector3 aim = (tgtPos + tgtVel * tgo - m.Pos).normalized;
                float g = m.Enemy ? (Easy ? 13f : 18f) : 28f;
                float maxTurn = g * 9.81f / Mathf.Max(m.Speed, 50f);
                dir = Vector3.RotateTowards(dir, aim, maxTurn * dt, 0f).normalized;
            }
            Vector3 a = m.Pos;
            m.Vel = dir * m.Speed;
            m.Pos += m.Vel * dt;
            m.T.SetPositionAndRotation(m.Pos, Quaternion.LookRotation(dir));
            m.Smoke -= dt;
            if (m.Smoke <= 0f) { m.Smoke = 0.035f; Smoke(m.Pos - dir * 2.5f, -dir * 6f, 1.3f, 1.5f, false); }

            // isabet
            if (!m.Decoyed && hasTgt)
            {
                if (m.Enemy)
                {
                    if (SegSphere(a, m.Pos, _p.transform.position, Easy ? 11f : 14f))
                    {
                        m.Dead = true;
                        SimBoom.Explode(_root, _p.transform.position, 1.6f, false);
                        OnPlayerDown?.Invoke("SHOT DOWN BY A MISSILE");
                    }
                }
                else if (m.Tgt != null && m.Tgt.Alive && SegSphere(a, m.Pos, m.Tgt.T.position, 18f))
                {
                    m.Dead = true;
                    Kill(m.Tgt);
                }
            }
            if (m.Age >= m.Life || m.Pos.y < 0f)
            {
                if (!m.Dead) SimBoom.Explode(_root, m.Pos, 0.6f, m.Pos.y < 2f);
                m.Dead = true;
            }
            if (m.Dead)
            {
                if (m.T != null) Destroy(m.T.gameObject);
                _missiles.RemoveAt(i);
            }
        }
    }

    // ------------------------------------------------------------------ kilitlenme
    private void Lock(float dt, bool alive)
    {
        Target best = null;
        if (alive)
        {
            float bestA = LockConeNow;
            Vector3 fwd = _p.transform.forward;
            foreach (Target t in Targets)
            {
                if (!t.Alive) continue;
                Vector3 d = t.T.position - _p.transform.position;
                if (d.magnitude > LockRange || d.magnitude < 250f) continue;
                float a = Vector3.Angle(fwd, d);
                if (a < bestA) { bestA = a; best = t; }
            }
        }
        if (best != _cand)
        {
            if (best == null || _cand == null || !_cand.Alive || Vector3.Angle(_p.transform.forward, _cand.T.position - _p.transform.position) > LockConeNow)
            {
                _cand = best;
                _lockT = 0f;
            }
        }
        if (_cand != null) _lockT += dt; else _lockT = 0f;
        bool locked = Locked != null;
        float vol = !GameSettings.Sound || MissilesLeft <= 0 || _cand == null ? 0f : locked ? 0.32f : 0.14f;
        _toneSrc.volume = Mathf.MoveTowards(_toneSrc.volume, vol, dt * 3f);
        _toneSrc.pitch = locked ? 1.45f : 1f;
    }

    /// <summary>En yakin canli hedef (isaretci icin).</summary>
    public Target Nearest()
    {
        Target best = null;
        float bd = float.MaxValue;
        foreach (Target t in Targets)
        {
            if (!t.Alive) continue;
            float d = (t.T.position - _p.transform.position).sqrMagnitude;
            if (d < bd) { bd = d; best = t; }
        }
        return best;
    }

    /// <summary>Nisangah: hedef mesafesinde mermilerin bulunacagi nokta.</summary>
    public Vector3? Pipper()
    {
        Target t = Nearest();
        if (t == null || _p == null) return null;
        Vector3 muzzle = _p.transform.TransformPoint(new Vector3(0.9f, 0.4f, 6.5f));
        float dist = Mathf.Clamp(Vector3.Distance(muzzle, t.T.position), 300f, 1500f);
        float tof = dist / BulletSpeed;
        return muzzle + (_p.transform.forward * BulletSpeed) * tof + Vector3.down * 4.9f * tof * tof;
    }

    // ------------------------------------------------------------------ duman / kivilcim
    private void Spark(Vector3 at, Vector3 vel)
    {
        Smoke(at, vel * 0.4f, 2.2f, 0.6f, true);
    }

    private void Smoke(Vector3 at, Vector3 vel, float size, float life, bool dark)
    {
        foreach (Puff p in _puffs)
        {
            if (p.T.gameObject.activeSelf) continue;
            p.T.position = at;
            p.Vel = vel;
            p.Age = 0f; p.Life = life; p.Size = size;
            p.T.localScale = Vector3.one * size * 0.3f;
            if (_smokeMpb == null) _smokeMpb = new MaterialPropertyBlock();
            _smokeMpb.SetColor(SmokeTintId, dark ? new Color(0.24f, 0.23f, 0.22f, 1f) : Color.white);
            p.R.SetPropertyBlock(_smokeMpb);
            p.T.gameObject.SetActive(true);
            return;
        }
    }

    private void Puffs(float dt)
    {
        foreach (Puff p in _puffs)
        {
            if (!p.T.gameObject.activeSelf) continue;
            p.Age += dt;
            float u = p.Age / p.Life;
            if (u >= 1f) { p.T.gameObject.SetActive(false); continue; }
            p.Vel *= Mathf.Exp(-dt * 1.2f);
            p.T.position += p.Vel * dt;
            float s = p.Size * (u < 0.15f ? Mathf.Lerp(0.3f, 1f, u / 0.15f) : Mathf.Lerp(1f, 1.6f, u)) * (1f - u * u);
            p.T.localScale = Vector3.one * Mathf.Max(0.05f, s);
        }
        foreach (Puff f in _flares)
        {
            if (!f.T.gameObject.activeSelf) continue;
            f.Age += dt;
            if (f.Age >= f.Life) { f.T.gameObject.SetActive(false); continue; }
            f.Vel = f.Vel * Mathf.Exp(-dt * 0.9f) + Vector3.down * 9.81f * dt;
            f.T.position += f.Vel * dt;
            f.T.localScale = Vector3.one * f.Size * (1f + 0.25f * Mathf.Sin(f.Age * 50f)) * (1f - f.Age / f.Life * 0.6f);
            if (UnityEngine.Random.value < dt * 20f) Smoke(f.T.position, Vector3.up * 2f, 2.4f, 1.6f, false);
        }
    }

    public void SetVisible(bool v)
    {
        if (_hudUi != null) _hudUi.gameObject.SetActive(v);
        if (!v) { Firing = false; if (_toneSrc != null) _toneSrc.volume = 0f; }
    }
}

/// <summary>Hedef cerceveleri, kilit halkasi, top nisangahi ve fuze uyarisi.</summary>
public sealed class FlCombatHud : MonoBehaviour
{
    private sealed class Box
    {
        public RectTransform R;
        public Image[] Bars = new Image[4];
        public TextMeshProUGUI Label;
        public string Last;
    }

    private Camera _cam;
    private RectTransform _root;
    private readonly List<Box> _boxes = new List<Box>();
    private RectTransform _pipper;
    private TextMeshProUGUI _warn, _lockText;
    private string _warnLast, _lockLast;

    /// <summary>Metin yalniz degisince yazilir (her kare ceviri / yeniden cizim olmasin).</summary>
    private static void SetText(TextMeshProUGUI t, ref string last, string value)
    {
        if (value == last) return;
        last = value;
        t.text = value;
    }

    public static FlCombatHud Create(Transform parent, Camera cam)
    {
        GameObject go = new GameObject("FlCombatHud");
        go.transform.SetParent(parent, false);
        FlCombatHud h = go.AddComponent<FlCombatHud>();
        h._cam = cam;
        FlUiKit.MakeCanvas(go, 56);
        h._root = (RectTransform)go.transform;
        for (int i = 0; i < 6; i++) h._boxes.Add(h.NewBox());
        // nisangah: + isareti ve kucuk halka
        Image ring = FlUiKit.Box(h._root, "Pipper", new Color(0.4f, 1f, 0.6f, 0.35f), false, CareerKit.Disc);
        h._pipper = ring.rectTransform;
        UIKit.Place(h._pipper, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(18f, 18f), Vector2.zero);
        Image hb = FlUiKit.Box(h._pipper, "H", new Color(0.4f, 1f, 0.6f, 0.95f));
        UIKit.Place(hb.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(26f, 2f), Vector2.zero);
        Image vb = FlUiKit.Box(h._pipper, "V", new Color(0.4f, 1f, 0.6f, 0.95f));
        UIKit.Place(vb.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(2f, 26f), Vector2.zero);
        h._warn = FlUiKit.Text(h._root, "", 20f, FlUiKit.Red);
        UIKit.Place(h._warn.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(330f, 30f), new Vector2(0f, 120f));
        h._lockText = FlUiKit.Text(h._root, "", 13f, FlUiKit.Red);
        UIKit.Place(h._lockText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(240f, 20f), new Vector2(0f, -70f));
        return h;
    }

    private Box NewBox()
    {
        Box b = new Box();
        Image holder = FlUiKit.Box(_root, "TargetBox", new Color(0f, 0f, 0f, 0f));
        b.R = holder.rectTransform;
        UIKit.Place(b.R, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40f, 40f), Vector2.zero);
        for (int k = 0; k < 4; k++)
        {
            Image bar = FlUiKit.Box(b.R, "Bar", Color.white);
            b.Bars[k] = bar;
        }
        b.Label = FlUiKit.Text(b.R, "", 9f, Color.white);
        UIKit.Place(b.Label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(110f, 14f), new Vector2(0f, -3f));
        b.R.gameObject.SetActive(false);
        return b;
    }

    private static void Frame(Box b, float size, Color c)
    {
        b.R.sizeDelta = new Vector2(size, size);
        const float w = 2f;
        // ust, alt, sol, sag cubuklar
        UIKit.Place(b.Bars[0].rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(size, w), Vector2.zero);
        UIKit.Place(b.Bars[1].rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(size, w), Vector2.zero);
        UIKit.Place(b.Bars[2].rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(w, size), Vector2.zero);
        UIKit.Place(b.Bars[3].rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(w, size), Vector2.zero);
        foreach (Image i in b.Bars) i.color = c;
        b.Label.color = c;
    }

    private bool ToScreen(Vector3 world, out Vector2 p)
    {
        p = Vector2.zero;
        if (_cam == null) return false;
        Vector3 sp = _cam.WorldToScreenPoint(world);
        if (sp.z < 1f) return false;
        Vector2 size = _root.rect.size;
        p = new Vector2(sp.x / Mathf.Max(1, Screen.width) * size.x - size.x * 0.5f, sp.y / Mathf.Max(1, Screen.height) * size.y - size.y * 0.5f);
        return Mathf.Abs(p.x) < size.x * 0.5f && Mathf.Abs(p.y) < size.y * 0.5f;
    }

    public void Draw(FlCombat c, FlAircraft p, bool alive)
    {
        int bi = 0;
        FlCombat.Target locked = c.Locked;
        FlCombat.Target nearest = alive ? c.Nearest() : null;
        if (alive)
        {
            foreach (FlCombat.Target t in c.Targets)
            {
                if (!t.Alive || bi >= _boxes.Count) continue;
                if (!ToScreen(t.T.position, out Vector2 sp)) continue;
                Box b = _boxes[bi++];
                b.R.gameObject.SetActive(true);
                b.R.anchoredPosition = sp;
                float dist = Vector3.Distance(p.transform.position, t.T.position);
                float size = Mathf.Clamp(5200f / Mathf.Max(dist, 1f), 22f, 64f);
                bool isLock = t == locked;
                bool locking = !isLock && c.LockProgress > 0f && t == LockCandidate(c);
                Color col = isLock ? FlUiKit.Red : locking ? FlUiKit.Amber : (t == nearest ? Color.white : new Color(1f, 1f, 1f, 0.6f));
                if (locking) size *= Mathf.Lerp(1.8f, 1f, c.LockProgress);
                Frame(b, size, col);
                string lbl = (isLock ? "LOCK  " : "") + (dist >= 1000f ? (dist / 1000f).ToString("0.0") + " KM" : Mathf.RoundToInt(dist / 10f) * 10 + " M");
                if (lbl != b.Last) { b.Last = lbl; b.Label.text = lbl; }
            }
        }
        for (int i = bi; i < _boxes.Count; i++) if (_boxes[i].R.gameObject.activeSelf) _boxes[i].R.gameObject.SetActive(false);

        Vector3? pip = alive ? c.Pipper() : null;
        Vector2 pp = Vector2.zero;
        bool showPip = pip.HasValue && nearest != null && Vector3.Distance(p.transform.position, nearest.T.position) < 2200f && ToScreen(pip.Value, out pp);
        _pipper.gameObject.SetActive(showPip);
        if (showPip) _pipper.anchoredPosition = pp;

        bool inc = alive && c.Incoming;
        SetText(_warn, ref _warnLast, inc ? "MISSILE!  MISSILE!  -  FLARES" : "");
        _warn.alpha = inc ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 9f)) : 0f;
        SetText(_lockText, ref _lockLast, !alive ? "" : locked != null ? (c.MissilesLeft > 0 ? "LOCKED  -  FIRE MISSILE" : "LOCKED  -  NO MISSILES") : "");
    }

    private static FlCombat.Target LockCandidate(FlCombat c) => c.CandidateForHud;
}
