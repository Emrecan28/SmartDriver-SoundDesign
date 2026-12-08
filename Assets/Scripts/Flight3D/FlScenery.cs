using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dunya dekoru: Resources/World/Models altindaki ayrintili modeller (agaclar, palmiyeler, calilar, kayalar, evler,
/// apartmanlar, havalimani ve liman binalari). Modeller oyun disinda tasarlanip kucuk "SDM2" dosyalari olarak
/// gelir (hepsi ~0.35 MB). Yakindan ayrintili model, uzaktan az koseli surumu (LOD) cizilir; ayni turden ornekler
/// bolmelerde birlestirilir (az cizim cagrisi, ekran disindaki bolmeler kirpilir).
/// Model dosyasi yoksa cagiran taraf eski (kodla cizilen) gorunume doner.
/// </summary>
public static class FlScenery
{
    public const string Path = "World/Models/";
    private static readonly Dictionary<string, FlMeshBuilder> Protos = new Dictionary<string, FlMeshBuilder>();

    /// <summary>Modeli birlestirilebilir (FlMeshBuilder) kopya olarak verir; yoksa null.</summary>
    public static FlMeshBuilder Proto(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (Protos.TryGetValue(name, out FlMeshBuilder p)) return p;
        FlModel m = Exists(name) ? FlModel.Load(Path + name, false) : null;
        p = m != null && m.Mesh != null ? FromMesh(m.Mesh) : null;
        Protos[name] = p;
        return p;
    }

    private static readonly Dictionary<string, bool> Known = new Dictionary<string, bool>();

    /// <summary>Model dosyasi var mi (uyari yazdirmadan).</summary>
    public static bool Exists(string name)
    {
        if (Known.TryGetValue(name, out bool k)) return k;
        TextAsset ta = Resources.Load<TextAsset>(Path + name);
        k = ta != null;
        if (ta != null) Resources.UnloadAsset(ta);
        Known[name] = k;
        return k;
    }

    public static FlMeshBuilder FromMesh(Mesh mesh)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        mesh.GetVertices(b.V);
        mesh.GetNormals(b.N);
        mesh.GetColors(b.C);
        mesh.GetUVs(0, b.U);
        b.T.AddRange(mesh.triangles);
        return b;
    }

    /// <summary>Tek bir buyuk yapiyi (terminal, kule, hangar...) sahneye koyar. Model yoksa null (eski cizim kullanilir).</summary>
    public static MeshRenderer Place(Transform parent, string name, Vector3 pos, float yaw, Material mat = null)
    {
        if (!Exists(name)) return null;
        FlModel m = FlModel.Load(Path + name, false);
        if (m == null || m.Mesh == null) return null;
        MeshRenderer r = FlEnv.Spawn(name, parent, m.Mesh, mat != null ? mat : FlEnv.Lit);
        r.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        r.gameObject.isStatic = true;
        return r;
    }

    /// <summary>
    /// Ornekleri kare bolmelerde toplar: her bolmede yakin (ayrintili) ve uzak (az koseli) birlesik mesh + LODGroup.
    /// </summary>
    public sealed class Bins
    {
        private readonly float _cell;
        private readonly Dictionary<long, FlMeshBuilder[]> _b = new Dictionary<long, FlMeshBuilder[]>();

        public Bins(float cell) { _cell = cell; }

        public int Count => _b.Count;

        public void Add(FlMeshBuilder hi, FlMeshBuilder lo, Vector3 pos, Quaternion rot, float scale)
        {
            if (hi == null && lo == null) return;
            long key = ((long)Mathf.FloorToInt(pos.x / _cell) << 32) ^ (uint)Mathf.FloorToInt(pos.z / _cell);
            if (!_b.TryGetValue(key, out FlMeshBuilder[] arr))
            {
                arr = new[] { new FlMeshBuilder(), new FlMeshBuilder() };
                _b[key] = arr;
            }
            if (hi != null) arr[0].Append(hi, pos, rot, scale);
            if (lo != null) arr[1].Append(lo, pos, rot, scale);
        }

        /// <param name="lod0">ayrintilidan uzak surume gecis (ekran yuksekligi orani)</param>
        /// <param name="cull">bu oranin altinda hic cizilmez</param>
        public void Build(Transform parent, string name, Material mat, float lod0, float cull, List<Mesh> keep, bool castShadows = true)
        {
            foreach (KeyValuePair<long, FlMeshBuilder[]> kv in _b)
            {
                FlMeshBuilder hi = kv.Value[0], lo = kv.Value[1];
                if (hi.Count == 0 && lo.Count == 0) continue;
                GameObject g = new GameObject(name);
                g.transform.SetParent(parent, false);
                g.isStatic = true;
                List<LOD> lods = new List<LOD>(2);
                if (hi.Count > 0)
                {
                    Mesh m0 = hi.ToMesh(name);
                    keep.Add(m0);
                    MeshRenderer r0 = FlEnv.Spawn(name + "0", g.transform, m0, mat, 0, castShadows);
                    lods.Add(new LOD(lo.Count > 0 ? lod0 : cull, new Renderer[] { r0 }));
                }
                if (lo.Count > 0)
                {
                    Mesh m1 = lo.ToMesh(name + "Lo");
                    keep.Add(m1);
                    MeshRenderer r1 = FlEnv.Spawn(name + "1", g.transform, m1, mat, 0, castShadows);
                    lods.Add(new LOD(cull, new Renderer[] { r1 }));
                }
                LODGroup lg = g.AddComponent<LODGroup>();
                lg.SetLODs(lods.ToArray());
                lg.RecalculateBounds();
                hi.Clear();
                lo.Clear();
            }
            _b.Clear();
        }
    }
}
