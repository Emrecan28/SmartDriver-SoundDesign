using System.Collections.Generic;
using UnityEngine;

/// <summary>Kucuk gorsel efektler: inis lastik dumani, ters itki / toz bulutu (havuzlu, opak "bulut" puflari).</summary>
public sealed class FlFx : MonoBehaviour
{
    private sealed class Puff
    {
        public Transform T;
        public Vector3 Vel;
        public float Age, Life, Size;
    }

    private readonly List<Puff> _puffs = new List<Puff>();
    private Mesh _mesh;

    public static FlFx Create(Transform parent)
    {
        GameObject go = new GameObject("FlFx");
        go.transform.SetParent(parent, false);
        FlFx fx = go.AddComponent<FlFx>();
        FlMeshBuilder b = new FlMeshBuilder();
        b.Sphere(Vector3.zero, Vector3.one, 8, 5, new FlMat(232, 232, 228, 0.9f, 0f, 0f, FlMat.Cloud));
        fx._mesh = b.ToMesh("Puff");
        for (int i = 0; i < 24; i++)
        {
            MeshRenderer r = FlEnv.Spawn("Puff", go.transform, fx._mesh, FlEnv.Lit, 4, false);
            r.gameObject.SetActive(false);
            fx._puffs.Add(new Puff { T = r.transform });
        }
        return fx;
    }

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
    }

    public void Smoke(Vector3 at, Vector3 vel, float size, float life)
    {
        Puff p = null;
        for (int i = 0; i < _puffs.Count; i++) if (!_puffs[i].T.gameObject.activeSelf) { p = _puffs[i]; break; }
        if (p == null) return;
        p.T.position = at;
        p.Vel = vel;
        p.Age = 0f;
        p.Life = life;
        p.Size = size;
        p.T.localScale = Vector3.one * 0.1f;
        p.T.gameObject.SetActive(true);
    }

    /// <summary>Ana tekerleklerden inis dumani.</summary>
    public void TouchdownSmoke(FlAircraft a, float fpm)
    {
        float k = Mathf.Clamp(fpm / 300f, 0.6f, 1.6f);
        Vector3 v = a.Velocity * 0.25f + Vector3.up * 0.8f;
        foreach (Vector3 local in new[] { a.Frame.MainL, a.Frame.MainR })
        {
            Vector3 w = a.transform.TransformPoint(local);
            for (int i = 0; i < 3; i++)
                Smoke(w + Random.insideUnitSphere * 0.8f, v + Random.insideUnitSphere * 1.5f, Random.Range(1.6f, 2.6f) * k, Random.Range(1.2f, 2.0f));
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < _puffs.Count; i++)
        {
            Puff p = _puffs[i];
            if (!p.T.gameObject.activeSelf) continue;
            p.Age += dt;
            float u = p.Age / p.Life;
            if (u >= 1f) { p.T.gameObject.SetActive(false); continue; }
            p.Vel *= Mathf.Exp(-dt * 1.6f);
            p.T.position += p.Vel * dt;
            float s = p.Size * (u < 0.25f ? Mathf.Lerp(0.3f, 1f, u / 0.25f) : Mathf.Lerp(1f, 0f, (u - 0.25f) / 0.75f) * (1f + u));
            p.T.localScale = new Vector3(s, s * 0.7f, s);
        }
    }
}
