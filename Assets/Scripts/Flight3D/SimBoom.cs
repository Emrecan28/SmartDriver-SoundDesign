using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Patlama (ucus ve deniz modlari ortak): parlama + ates toplari + yukselen duman + sacilan parcalar + isik,
/// suda ek olarak su sutunu. Sesi de prosedurel: ilk catirti, govdeyi titreten alcak vurus, uzayan gurleme ve
/// dokulen parca citirtilari. Dosya gerektirmez.
/// </summary>
public sealed class SimBoom : MonoBehaviour
{
    private const int Debris = 3, Water = 4;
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
    private float _t, _size, _next;
    private bool _wet;
    private Vector3 _at;
    private FlParticles _fire, _smoke;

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
        _wet = onWater;
        _at = transform.position;
        _smoke = FlParticles.Create(transform, "BoomSmoke", 90, false);
        _fire = FlParticles.Create(transform, "BoomFire", 90, true);
        Mesh chunk = Chunk(new FlMat(38, 36, 34, 0.8f));
        Mesh ember = Chunk(new FlMat(255, 130, 30, 0.5f, 0f, 0f, FlMat.Emissive));

        // parlama ve ates: yumusak kenarli parcaciklar (sert toplar kameranin onunu kapatiyordu)
        _fire.Emit(_at + Vector3.up * 2f * size, Vector3.zero, 0.3f, 8f * size, 24f * size, new Color(1f, 0.95f, 0.8f, 0.95f), new Color(1f, 0.7f, 0.4f, 0f), 0f, 0f, 0f);
        Burst(20, 1f);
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

    /// <summary>Bir ates patlamasi ve ardindan yukselen duman.</summary>
    private void Burst(int n, float k)
    {
        for (int i = 0; i < n; i++)
        {
            Vector3 dir = Random.insideUnitSphere; dir.y = Mathf.Abs(dir.y) * 0.8f + 0.15f;
            _fire.Emit(_at + dir * Random.Range(0.5f, 3f) * _size, (dir * Random.Range(6f, 16f) + Vector3.up * 4f) * _size, Random.Range(0.5f, 1.1f) * k, 2.5f * _size, Random.Range(5f, 9f) * _size * k,
                new Color(1f, 0.72f, 0.3f, 0.9f), new Color(0.9f, 0.2f, 0.04f, 0f), 1.8f, 3f, 0.8f);
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float was = _t;
        _t += dt;
        if (_fire != null && was < 0.36f && _t >= 0.36f) Burst(12, 1.25f);                 // yakit
        if (_smoke != null && _t > 0.1f && _t < 1.7f && _t >= _next)
        {
            _next = _t + 0.055f;
            float g = _wet ? 0.72f : Random.Range(0.2f, 0.42f);
            Vector3 dir = Random.insideUnitSphere; dir.y = Mathf.Abs(dir.y);
            _smoke.Emit(_at + dir * 2.5f * _size, new Vector3(dir.x * 3f, Random.Range(4f, 8f), dir.z * 3f) * _size, Random.Range(2.4f, 3.8f), 3f * _size, Random.Range(8f, 12f) * _size,
                new Color(g, g * 0.97f, g * 0.94f, 0.62f), new Color(g + 0.2f, g + 0.2f, g + 0.2f, 0f), 0.5f, 1.2f, 0.25f);
        }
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
    /// <summary>Patlama sesi (gorsel olmadan da cagrilabilir).</summary>
    public static void PlayBoom(float volume = 1f, float pitch = 1f)
    {
        if (!GameSettings.Sound) return;
        AudioClip c = Sfx.BoomClip;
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
