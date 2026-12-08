using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Patlama (ucus ve deniz modlari ortak): parlama + ates toplari + yukselen duman + sacilan parcalar + isik,
/// suda ek olarak su sutunu. Sesi de prosedurel: ilk catirti, govdeyi titreten alcak vurus, uzayan gurleme ve
/// dokulen parca citirtilari. Dosya gerektirmez.
/// </summary>
public sealed class SimBoom : MonoBehaviour
{
    private const int Flash = 0, Fire = 1, Smoke = 2, Debris = 3, Water = 4;
    private const float Total = 6f;

    private sealed class Part
    {
        public Transform T;
        public Vector3 Vel, Axis;
        public float Delay, Life, S0, S1, Grav, Drag, Spin;
        public int Kind;
    }

    private readonly List<Part> _parts = new List<Part>();
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private Light _light;
    private float _t, _size;

    /// <summary>size: 1 = kucuk tekne, 2 = yolcu ucagi. onWater: su sutunu ve sicrama ekler.</summary>
    public static void Explode(Transform parent, Vector3 at, float size = 1f, bool onWater = false)
    {
        GameObject go = new GameObject("SimBoom");
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        go.AddComponent<SimBoom>().Build(Mathf.Max(0.3f, size), onWater);
        PlayBoom(Mathf.Clamp01(0.7f + size * 0.15f), onWater ? 1.12f : 1f);
    }

    private Mesh Ball(FlMat mat)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        b.Sphere(Vector3.zero, Vector3.one, 12, 8, mat);
        Mesh m = b.ToMesh("BoomBall");
        _meshes.Add(m);
        return m;
    }

    private Mesh Chunk(FlMat mat)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        b.Box(new Vector3(0f, -0.5f, 0f), new Vector3(1f, 1f, 1.6f), mat);
        Mesh m = b.ToMesh("BoomChunk");
        _meshes.Add(m);
        return m;
    }

    private Part Add(Mesh mesh, int kind, Vector3 pos, Vector3 vel, float delay, float life, float s0, float s1)
    {
        MeshRenderer r = FlEnv.Spawn("Boom" + kind, transform, mesh, FlEnv.Lit, 5, false);
        if (r == null) return null;
        r.transform.localPosition = pos;
        r.transform.localScale = Vector3.zero;
        Part p = new Part { T = r.transform, Kind = kind, Vel = vel, Delay = delay, Life = life, S0 = s0, S1 = s1 };
        _parts.Add(p);
        return p;
    }

    private void Build(float size, bool onWater)
    {
        _size = size;
        Mesh flash = Ball(new FlMat(255, 246, 210, 0.5f, 0f, 0f, FlMat.Emissive));
        Mesh fireA = Ball(new FlMat(255, 170, 50, 0.5f, 0f, 0f, FlMat.Emissive));
        Mesh fireB = Ball(new FlMat(255, 96, 24, 0.5f, 0f, 0f, FlMat.Emissive));
        Mesh smokeA = Ball(new FlMat(46, 44, 42, 0.95f, 0f, 0f, FlMat.Cloud));
        Mesh smokeB = Ball(new FlMat(96, 92, 88, 0.95f, 0f, 0f, FlMat.Cloud));
        Mesh chunk = Chunk(new FlMat(38, 36, 34, 0.8f));
        Mesh ember = Chunk(new FlMat(255, 130, 30, 0.5f, 0f, 0f, FlMat.Emissive));

        // parlama
        Add(flash, Flash, Vector3.up * 2f * size, Vector3.zero, 0f, 0.28f, 0f, 26f * size);

        // ates toplari: ortadan disari ve yukari, kademeli
        for (int i = 0; i < 9; i++)
        {
            Vector3 dir = Random.insideUnitSphere; dir.y = Mathf.Abs(dir.y) * 0.8f + 0.2f;
            Part p = Add(i % 2 == 0 ? fireA : fireB, Fire, dir * Random.Range(1f, 5f) * size, dir * Random.Range(5f, 13f) * size + Vector3.up * Random.Range(3f, 8f) * size,
                Random.Range(0f, 0.22f), Random.Range(0.8f, 1.5f), 1.5f * size, Random.Range(6f, 11f) * size);
            if (p != null) p.Drag = 1.6f;
        }
        // ikinci patlama (yakit): biraz gecikmeli, daha buyuk
        for (int i = 0; i < 4; i++)
        {
            Vector3 dir = Random.insideUnitSphere; dir.y = Mathf.Abs(dir.y) + 0.3f;
            Part p = Add(i % 2 == 0 ? fireB : fireA, Fire, dir * Random.Range(2f, 6f) * size, dir * Random.Range(4f, 9f) * size + Vector3.up * 6f * size,
                Random.Range(0.32f, 0.55f), Random.Range(1f, 1.6f), 2f * size, Random.Range(8f, 13f) * size);
            if (p != null) p.Drag = 1.4f;
        }
        // duman: yavas yukselir, buyur, dagilir
        for (int i = 0; i < 12; i++)
        {
            Vector3 dir = Random.insideUnitSphere; dir.y = Mathf.Abs(dir.y);
            Part p = Add(i % 3 == 0 ? smokeB : smokeA, Smoke, dir * Random.Range(1f, 6f) * size, new Vector3(dir.x * 3f, Random.Range(5f, 10f), dir.z * 3f) * size,
                Random.Range(0.12f, 0.7f), Random.Range(3.2f, 5f), 3f * size, Random.Range(9f, 16f) * size);
            if (p != null) p.Drag = 0.5f;
        }
        // sacilan parcalar (bir kismi kor halinde)
        for (int i = 0; i < 14; i++)
        {
            Vector3 dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * 0.9f + 0.25f;
            float sc = Random.Range(0.5f, 1.5f) * size;
            Part p = Add(i % 3 == 0 ? ember : chunk, Debris, dir * 2f * size, dir.normalized * Random.Range(22f, 55f) * Mathf.Sqrt(size),
                Random.Range(0f, 0.08f), Random.Range(1.6f, 2.8f), sc, sc);
            if (p != null) { p.Grav = 22f; p.Spin = Random.Range(180f, 720f); p.Axis = Random.onUnitSphere; }
        }
        if (onWater)
        {
            Mesh spray = Ball(new FlMat(236, 244, 250, 0.4f, 0f, 0f, FlMat.Cloud));
            for (int i = 0; i < 10; i++)
            {
                Vector3 dir = Random.insideUnitSphere; dir.y = 0f;
                Part p = Add(spray, Water, dir * 4f * size, new Vector3(dir.x * 7f, Random.Range(18f, 40f), dir.z * 7f) * Mathf.Sqrt(size),
                    Random.Range(0f, 0.2f), Random.Range(1.3f, 2.1f), 1f * size, Random.Range(2.5f, 5f) * size);
                if (p != null) p.Grav = 26f;
            }
        }

        GameObject lg = new GameObject("BoomLight");
        lg.transform.SetParent(transform, false);
        lg.transform.localPosition = Vector3.up * 6f * size;
        _light = lg.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = new Color(1f, 0.62f, 0.25f);
        _light.range = 160f * size;
        _light.intensity = 0f;
        _light.shadows = LightShadows.None;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        _t += dt;
        for (int i = 0; i < _parts.Count; i++)
        {
            Part p = _parts[i];
            if (p.T == null) continue;
            float u = (_t - p.Delay) / p.Life;
            if (u <= 0f) continue;
            if (u >= 1f) { p.T.localScale = Vector3.zero; continue; }
            float k;
            switch (p.Kind)
            {
                case Flash: k = u < 0.3f ? Mathf.Lerp(0.15f, 1f, u / 0.3f) : 1f - (u - 0.3f) / 0.7f; break;
                case Fire: k = u < 0.22f ? Mathf.Lerp(p.S0 / p.S1, 1f, u / 0.22f) : Mathf.Pow(1f - (u - 0.22f) / 0.78f, 1.4f); break;
                case Smoke:
                {
                    float grow = 1f - (1f - u) * (1f - u);
                    float fade = u > 0.68f ? 1f - (u - 0.68f) / 0.32f : 1f;
                    k = Mathf.Lerp(p.S0 / p.S1, 1f, grow) * fade;
                    break;
                }
                case Water: k = Mathf.Sin(u * Mathf.PI); break;
                default: k = u > 0.8f ? 1f - (u - 0.8f) / 0.2f : 1f; break;
            }
            p.T.localScale = Vector3.one * (p.S1 * Mathf.Max(0f, k));
            p.Vel.y -= p.Grav * dt;
            if (p.Drag > 0f) p.Vel *= Mathf.Exp(-p.Drag * dt);
            p.T.localPosition += p.Vel * dt;
            if (p.Spin != 0f) p.T.Rotate(p.Axis, p.Spin * dt, Space.Self);
        }
        if (_light != null)
        {
            float f = _t < 0.06f ? _t / 0.06f : Mathf.Max(0f, 1f - (_t - 0.06f) / 0.9f);
            _light.intensity = 60f * f * f * _size;
        }
        if (_t >= Total) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _meshes.Count; i++) if (_meshes[i] != null) Destroy(_meshes[i]);
    }

    // ------------------------------------------------------------------ ses
    private static AudioClip _clip;

    private static AudioClip BoomClip()
    {
        if (_clip != null) return _clip;
        const int rate = 44100;
        int n = (int)(rate * 3.4f);
        float[] d = new float[n];
        uint rng = 987654321u;
        float lp1 = 0f, lp2 = 0f, lp3 = 0f, lp4 = 0f, click = 0f;
        double ph = 0.0, ph2 = 0.0;
        float a3 = 1f - Mathf.Exp(-6.2831853f * 65f / rate);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            float nz = (rng & 0xFFFFFF) / 8388608f - 1f;
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            float nz2 = (rng & 0xFFFFFF) / 8388608f - 1f;

            // ilk catirti (genis bant, cok kisa)
            float crack = nz * Mathf.Exp(-t * 34f) * 0.95f;
            // govde: kesim frekansi hizla dusen alcak geciren gurultu
            float cut = 110f + 1700f * Mathf.Exp(-t * 5.5f);
            float a = 1f - Mathf.Exp(-6.2831853f * cut / rate);
            lp1 += (nz - lp1) * a;
            lp2 += (lp1 - lp2) * a;
            float body = lp2 * 3.4f * Mathf.Exp(-t * 2.3f);
            // alcak vurus: 100 Hz'den 30 Hz'e inen ton
            ph += (30.0 + 70.0 * System.Math.Exp(-t * 7.5)) / rate;
            float thump = (float)System.Math.Sin(ph * 6.283185307) * Mathf.Exp(-t * 2.8f) * 0.95f;
            // ikinci (yakit) patlamasi 0.38 sn sonra, daha yumusak
            float t2 = t - 0.38f;
            float second = 0f;
            if (t2 > 0f)
            {
                ph2 += (34.0 + 46.0 * System.Math.Exp(-t2 * 6.0)) / rate;
                second = (float)System.Math.Sin(ph2 * 6.283185307) * Mathf.Exp(-t2 * 3.2f) * 0.55f + lp2 * 1.6f * Mathf.Exp(-t2 * 3f);
            }
            // uzayan gurleme
            lp3 += (nz2 - lp3) * a3;
            lp4 += (lp3 - lp4) * a3;
            float tail = lp4 * 16f * Mathf.Exp(-t * 1.05f) * Mathf.Min(1f, t * 9f);
            // dokulen parcalar: seyrek kisa citirtilar
            if (t > 0.18f && t < 2.2f && (rng & 0x7FF) == 3) click = 0.5f * (1f - t / 2.2f);
            click *= 0.994f;
            float debris = nz2 * click;

            float s = crack + body + thump + second + tail + debris;
            s = s / (1f + Mathf.Abs(s));
            float fadeOut = Mathf.Clamp01((3.4f - t) / 0.4f);
            d[i] = s * fadeOut;
        }
        _clip = AudioClip.Create("sim_boom", n, 1, rate, false);
        _clip.SetData(d, 0);
        return _clip;
    }

    /// <summary>Patlama sesi (gorsel olmadan da cagrilabilir).</summary>
    public static void PlayBoom(float volume = 1f, float pitch = 1f)
    {
        if (!GameSettings.Sound) return;
        AudioClip c = BoomClip();
        if (c == null) return;
        GameObject go = new GameObject("SimBoomAudio");
        AudioSource s = go.AddComponent<AudioSource>();
        s.spatialBlend = 0f;
        s.ignoreListenerPause = true;
        s.clip = c;
        s.volume = Mathf.Clamp01(volume);
        s.pitch = pitch;
        s.Play();
        Destroy(go, c.length / Mathf.Max(0.1f, pitch) + 0.3f);
    }
}
