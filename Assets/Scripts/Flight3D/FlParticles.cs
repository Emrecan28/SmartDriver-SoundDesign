using UnityEngine;

/// <summary>
/// Hafif parcacik sistemi: tek mesh / tek cizim, kameraya donen yumusak kartlar (FlightParticle golgelendiricisi).
/// Saydam: duman, buhar, yogusma. Toplamali: alev, art yakici, parlama.
/// Space verilirse konum / hiz o nesneye gore YEREL tutulur (ucaga bagli alev hizla geride kalmasin diye).
/// </summary>
public sealed class FlParticles : MonoBehaviour
{
    private struct P
    {
        public Vector3 Pos, Vel;
        public float Age, Life, Size0, Size1, Rot, Spin, Drag, Rise, Var;
        public Color C0, C1;
    }

    public Transform Space;
    public int Alive => _n;

    private P[] _p;
    private int _n, _drawn;
    private Mesh _mesh;
    private Vector3[] _v;
    private Vector4[] _uv;
    private Color[] _c;
    private Material _mat;
    private static readonly Bounds Huge = new Bounds(Vector3.zero, Vector3.one * 400000f);

    public static FlParticles Create(Transform parent, string name, int max, bool additive, Transform space = null)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        FlParticles s = go.AddComponent<FlParticles>();
        s.Space = space;
        s.Init(Mathf.Clamp(max, 8, 4000), additive);
        return s;
    }

    private void Init(int max, bool additive)
    {
        _p = new P[max];
        _v = new Vector3[max * 4];
        _uv = new Vector4[max * 4];
        _c = new Color[max * 4];
        int[] tri = new int[max * 6];
        for (int i = 0; i < max; i++)
        {
            int v = i * 4, t = i * 6;
            tri[t] = v; tri[t + 1] = v + 1; tri[t + 2] = v + 2;
            tri[t + 3] = v; tri[t + 4] = v + 2; tri[t + 5] = v + 3;
            _uv[v] = new Vector4(-1f, -1f, 0f, 0f);
            _uv[v + 1] = new Vector4(1f, -1f, 0f, 0f);
            _uv[v + 2] = new Vector4(1f, 1f, 0f, 0f);
            _uv[v + 3] = new Vector4(-1f, 1f, 0f, 0f);
        }
        _mesh = new Mesh { name = "FlParticles" };
        if (max * 4 > 65000) _mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        _mesh.vertices = _v;
        _mesh.SetUVs(0, _uv);
        _mesh.colors = _c;
        _mesh.triangles = tri;
        _mesh.bounds = Huge;
        _mesh.MarkDynamic();
        _mat = FlEnv.NewParticle(additive);
        gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
        MeshRenderer r = gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial = _mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        r.sortingOrder = additive ? 7 : 6;
    }

    /// <summary>
    /// Tek parcacik. size0 -> size1 buyur / kuculur, c0 -> c1 renk ve saydamlik (a). drag: hava direnci (1/sn),
    /// rise: yukari kaldirma (m/sn^2, sicak duman), spin: donus hizi (rad/sn, yonu rastgele).
    /// </summary>
    public void Emit(Vector3 pos, Vector3 vel, float life, float size0, float size1, Color c0, Color c1,
        float drag = 0.6f, float rise = 0f, float spin = 0.4f)
    {
        if (_p == null || life <= 0f) return;
        int k = _n < _p.Length ? _n++ : Random.Range(0, _p.Length);
        _p[k] = new P
        {
            Pos = pos, Vel = vel, Age = 0f, Life = life, Size0 = size0, Size1 = size1, C0 = c0, C1 = c1,
            Drag = drag, Rise = rise, Rot = Random.value * 6.2831853f, Spin = spin * (Random.value < 0.5f ? -1f : 1f),
            Var = Random.Range(0, 4)
        };
    }

    /// <summary>Iki nokta arasina esit aralikla dizer (hizli ucakta kesintisiz iz). En fazla 'cap' adet.</summary>
    public int EmitAlong(Vector3 from, Vector3 to, float spacing, int cap, Vector3 vel, float life, float size0, float size1,
        Color c0, Color c1, float drag = 0.6f, float rise = 0f, float jitter = 0f)
    {
        float d = Vector3.Distance(from, to);
        int n = Mathf.Clamp(Mathf.FloorToInt(d / Mathf.Max(0.05f, spacing)), 1, Mathf.Max(1, cap));
        for (int i = 0; i < n; i++)
        {
            float u = (i + 1f) / n;
            Vector3 p = Vector3.Lerp(from, to, u) + (jitter > 0f ? Random.insideUnitSphere * jitter : Vector3.zero);
            // ayni karede dogan parcaciklar yaslandirilir: iz duzgun incelir
            Emit(p, vel, life * (0.85f + 0.3f * Random.value) - (1f - u) * Time.deltaTime, size0, size1, c0, c1, drag, rise);
        }
        return n;
    }

    public void Clear() => _n = 0;

    private void LateUpdate()
    {
        if (_p == null) return;
        float dt = Time.deltaTime;
        bool local = Space != null;
        Matrix4x4 m = local ? Space.localToWorldMatrix : Matrix4x4.identity;
        for (int i = 0; i < _n; i++)
        {
            P p = _p[i];
            p.Age += dt;
            if (p.Age >= p.Life)
            {
                _n--;
                _p[i] = _p[_n];
                i--;
                continue;
            }
            if (p.Drag > 0f) p.Vel *= Mathf.Exp(-p.Drag * dt);
            p.Vel.y += p.Rise * dt;
            p.Pos += p.Vel * dt;
            p.Rot += p.Spin * dt;
            _p[i] = p;
        }

        for (int i = 0; i < _n; i++)
        {
            P p = _p[i];
            float u = p.Age / p.Life;
            float grow = 1f - (1f - u) * (1f - u);
            float size = Mathf.Lerp(p.Size0, p.Size1, grow);
            Color c = Color.LerpUnclamped(p.C0, p.C1, u);
            c.a *= Mathf.Clamp01(u * 14f) * (1f - Mathf.SmoothStep(0.65f, 1f, u));
            Vector3 w = local ? m.MultiplyPoint3x4(p.Pos) : p.Pos;
            float rot = Mathf.Repeat(p.Rot, 6.2831853f);
            float pack = p.Var * 10f + rot;
            int v = i * 4;
            for (int k = 0; k < 4; k++)
            {
                _v[v + k] = w;
                Vector4 uv = _uv[v + k];
                uv.z = size;
                uv.w = pack;
                _uv[v + k] = uv;
                _c[v + k] = c;
            }
        }
        // onceki karede cizilip artik olmayanlar: boyut 0
        for (int i = _n; i < _drawn; i++)
        {
            int v = i * 4;
            for (int k = 0; k < 4; k++)
            {
                Vector4 uv = _uv[v + k];
                uv.z = 0f;
                _uv[v + k] = uv;
                _c[v + k] = Color.clear;
            }
        }
        if (_n == 0 && _drawn == 0) return;
        _drawn = _n;
        _mesh.vertices = _v;
        _mesh.SetUVs(0, _uv);
        _mesh.colors = _c;
        _mesh.bounds = Huge;
    }

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
        if (_mat != null) Destroy(_mat);
    }
}
