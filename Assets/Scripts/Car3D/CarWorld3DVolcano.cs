using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// VOLKAN temasi (levels.txt ortam: "volcano"). Yol, lav golunun ustunde yukselen bazalt bir settir. Yapilan her hamle
/// lavi biraz yukseltir: hamle hakki bittigi anda lav yola tasar. Yani lavin yuksekligi, kalan hamlenin kendisidir;
/// ayri bir gizli kural yoktur ve bolumun cozulebilirligi degismez.
/// </summary>
public sealed partial class CarWorld3D
{
    private const float LavaLow = -3.1f, LavaHigh = -0.3f, LavaFlood = 0.16f;   // m: bos, son hamle, tasti
    private const int LavaSteps = 5;

    private Transform _lava;
    private Material _lavaMat;
    private float _lavaY = LavaLow, _lavaGlow = 1f;
    private int _lavaStep;
    private bool _lavaWarned;

    private bool Volcanic => _theme == Theme.Volcano;

    private static readonly Color32 RockSide = new Color32(58, 54, 64, 255), RockTop = new Color32(118, 113, 126, 255), RockDark = new Color32(42, 39, 48, 255);
    private static readonly FlMat Basalt = new FlMat(RockSide, 0.95f, 0f, 0f, FlMat.Ground), BasaltDark = new FlMat(RockDark, 0.95f, 0f, 0f, FlMat.Ground);
    private static readonly FlMat Ember = new FlMat(255, 150, 44, 0.6f, 0f, 0f, FlMat.Emissive), EmberDeep = new FlMat(232, 66, 14, 0.7f, 0f, 0f, FlMat.Emissive);
    private static readonly Color32 HeatCol = new Color32(255, 96, 20, 255);

    private readonly FlMeshBuilder _heat = new FlMeshBuilder();     // isik lekeleri (krater, kor)
    private int _craters, _bones;

    private void LavaSurface()
    {
        _lavaMat = Art("Lava");
        if (_lavaMat == null) return;
        FlMeshBuilder b = new FlMeshBuilder();
        b.Quad(W(X0 - 6f, Y0 - 6f), W(X0 - 6f, Y1 + 6f), W(X1 + 6f, Y1 + 6f), W(X1 + 6f, Y0 - 6f), Basalt);
        _lava = Spawn("Lava", b, _lavaMat, false).transform;
        _lava.localPosition = new Vector3(0f, LavaLow, 0f);

        // setin duvarlarina asagidan vuran isik: lavla birlikte yukselir
        FlMeshBuilder g = new FlMeshBuilder();
        Color32 lo = HeatCol, hi = HeatCol;
        lo.a = 130; hi.a = 0;
        for (int j = 1; j < _ny - 1; j++)
            for (int i = 1; i < _nx - 1; i++)
            {
                if (_dist[Idx(i, j)] <= 2.5f) continue;
                float x0 = X0 + i * Cell, x1 = x0 + Cell, y0 = Y0 + j * Cell, y1 = y0 + Cell;
                if (_dist[Idx(i, j + 1)] <= 2.5f) Wall(W(x0, y1), W(x1, y1), Vector3.back);
                if (_dist[Idx(i + 1, j)] <= 2.5f) Wall(W(x1, y0), W(x1, y1), Vector3.left);
                if (_dist[Idx(i - 1, j)] <= 2.5f) Wall(W(x0, y0), W(x0, y1), Vector3.right);
            }
        void Wall(Vector3 p, Vector3 q, Vector3 o)
        {
            p += o * 0.03f; q += o * 0.03f;
            int s = g.V.Count;
            foreach (Vector3 v in new[] { p, p + Vector3.up * 1.5f, q + Vector3.up * 1.5f, q }) { g.V.Add(v); g.N.Add(o); g.U.Add(Vector4.zero); }
            g.C.Add(lo); g.C.Add(hi); g.C.Add(hi); g.C.Add(lo);
            g.Tri(s, s + 1, s + 2); g.Tri(s, s + 2, s + 3);
        }
        SpawnGlow("ShoreHeat", g, _lava);
        SpawnGlow("Heat", _heat);

        Vector3 min = W(-3.6f, _startY - 1.5f, -2.5f), size = new Vector3(7.2f * K, 9f, (_finishY - _startY + 4f) * K);
        Drift("Embers", 80, min, size, new Vector3(0.25f, 0.95f, 0.1f), 0.45f, new Vector4(0.075f, -0.4f, 0.5f, 2.2f), new Color(2.6f, 0.95f, 0.22f, 1f), true);
        Drift("Ash", 46, min, size, new Vector3(0.35f, -0.35f, 0.12f), 0.6f, new Vector4(0.06f, 0f, 0f, 3f), new Color(0.42f, 0.36f, 0.36f, 0.55f), false);
        Sfx.PrepareLava();
    }

    /// <summary>Yol kenarindaki tas orgu: bordur tek renk serit gibi durmasin.</summary>
    private FlMat VolcanoStone(int i, int j, bool curb)
    {
        int bi = (i + ((j / 3) & 1) * 2) / 4, bj = j / 3;
        float h = Hash2(bi, bj);
        Color32 c = curb ? FlMat.Mix(new Color32(98, 92, 100, 255), new Color32(142, 134, 138, 255), h) : FlMat.Mix(RockDark, new Color32(78, 72, 82, 255), h);
        return new FlMat(c, 0.92f);
    }

    /// <summary>Lav golunden cikan volkan bacalari, bazalt sutunlari, kayalar, yanik agaclar ve eski kemikler.</summary>
    private void VolcanoProp(FlMeshBuilder props, FlMeshBuilder plants, FlMeshBuilder flat, float x, float y)
    {
        float v = R01(), sink = -3.6f;
        if (v < 0.22f && Clear(x - 0.62f, x + 0.62f, y - 0.6f, y + 0.6f, 1.2f, 3f) && !Overlaps(new Rect(x - 0.75f, y - 0.75f, 1.5f, 1.5f)))
        {
            VolcanoCone(props, W(x, y, sink), Rr(2.3f, 2.8f), Rr(0.5f, 1.1f) - sink);
            _taken.Add(new Rect(x - 0.75f, y - 0.75f, 1.5f, 1.5f));
        }
        else if (v < 0.5f && Clear(x - 0.32f, x + 0.32f, y - 0.3f, y + 0.3f, 1f, 2.5f))
        {
            // altigen bazalt sutunlari: ortadan disa dogru basamak basamak alcalir
            float peak = Rr(0.35f, 0.95f);
            for (int k = 0; k < 7; k++)
            {
                float a = k * Mathf.PI / 3f + 0.3f, h = k == 0 ? peak : peak - Rr(0.25f, 1.5f);
                Vector3 p = W(x, y) + (k == 0 ? Vector3.zero : new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.66f);
                FlMat side = new FlMat(FlMat.Mix(RockDark, RockSide, R01()), 0.9f), cap = new FlMat(FlMat.Mix(RockSide, RockTop, Rr(0.55f, 1f)), 0.85f);
                Vector3 t = p + Vector3.up * h;
                props.Cylinder(p + Vector3.up * sink, t - Vector3.up * 0.06f, 0.37f, 0.37f, 6, side, false);
                props.Cylinder(t - Vector3.up * 0.06f, t, 0.37f, 0.31f, 6, cap);
            }
            _taken.Add(new Rect(x - 0.35f, y - 0.35f, 0.7f, 0.7f));
        }
        else if (v < 0.86f && Clear(x - 0.35f, x + 0.35f, y - 0.25f, y + 0.25f, 0.8f, 2.5f))
        {
            int n = 1 + _rng.Next(3);
            for (int k = 0; k < n; k++)
            {
                float s = k == 0 ? Rr(0.95f, 1.45f) : Rr(0.4f, 0.75f), a = R01() * 6.28f, q = k == 0 ? 0f : Rr(1f, 1.4f);
                Rock(props, W(x, y, k == 0 ? -1.4f : -2.2f) + new Vector3(Mathf.Cos(a) * q, 0f, Mathf.Sin(a) * q), new Vector3(s, s * 1.7f, s * 0.9f), RockSide, RockTop, 0.75f);
            }
            _taken.Add(new Rect(x - 0.35f, y - 0.3f, 0.7f, 0.6f));
        }
        else if (Clear(x - 0.25f, x + 0.25f, y - 0.2f, y + 0.2f, 2.4f, 2.5f))
        {
            // kucuk kaya adasi: ustunde yanik agac ya da eski bir dev kertenkelenin kafatasi
            Rock(props, W(x, y, -1.7f), new Vector3(1.25f, 1.75f, 1.05f), RockSide, RockTop, 0.75f, 9, 4);
            Vector3 p = W(x, y, -0.15f);
            if (_bones < 2 && R01() < 0.5f) { _bones++; Skull(props, p + Vector3.up * 0.1f, Rr(150f, 210f), 0.95f); }
            else
            {
                FlMat coal = new FlMat(40, 31, 32, 0.95f);
                props.Cylinder(p, p + new Vector3(0.12f, 1.5f, 0f), 0.15f, 0.08f, 7, coal);
                for (int k = 0; k < 5; k++)
                {
                    float a = k * 1.7f + R01();
                    Vector3 q = p + new Vector3(0.03f * k, 0.7f + k * 0.2f, 0f), e = q + new Vector3(Mathf.Cos(a) * 0.62f, 0.42f, Mathf.Sin(a) * 0.62f);
                    props.Cylinder(q, e, 0.06f, 0.025f, 5, coal);
                    props.Sphere(e, Vector3.one * 0.05f, 5, 4, Ember);
                    Glow(_heat, e, new Vector3(0.22f, 0f, 0f), new Vector3(0f, 0.12f, 0.18f), HeatCol, 0.5f);
                }
            }
            _taken.Add(new Rect(x - 0.35f, y - 0.3f, 0.7f, 0.6f));
        }
    }

    /// <summary>Koseli volkan konisi: krater golu, yamactan akan lav, isik ve duman.</summary>
    private void VolcanoCone(FlMeshBuilder b, Vector3 p, float r, float h)
    {
        const int seg = 12, lv = 5;
        Vector3[,] q = new Vector3[lv + 1, seg + 1];
        for (int j = 0; j <= lv; j++)
        {
            float u = j / (float)lv, rr = Mathf.Lerp(r, r * 0.34f, Mathf.Pow(u, 0.72f));
            for (int i = 0; i < seg; i++)
            {
                float a = (i + (j & 1) * 0.5f) * Mathf.PI * 2f / seg, k = Rr(0.92f, 1.09f);
                q[j, i] = p + new Vector3(Mathf.Cos(a) * rr * k, h * u + (j == lv ? Rr(-0.14f, 0.14f) : 0f), Mathf.Sin(a) * rr * k);
            }
            q[j, seg] = q[j, 0];
        }
        for (int j = 0; j < lv; j++)
            for (int i = 0; i < seg; i++)
            {
                Vector3 a = q[j, i], a1 = q[j, i + 1], d = q[j + 1, i], d1 = q[j + 1, i + 1], o = (a + d1) * 0.5f - p;
                o.y = 0.3f;
                Color32 c = FlMat.Mix(FlMat.Mix(RockSide, RockTop, Rr(0.1f, 0.6f)), new Color32(120, 48, 34, 255), j / (float)lv * 0.6f);
                if (j < 2) c = FlMat.Mix(c, new Color32(214, 78, 24, 255), 0.35f - j * 0.15f);
                FlMat m = new FlMat(c, 0.92f);
                if ((j & 1) == 0) { Facet(b, a, d, a1, o, m); Facet(b, a1, d, d1, o, m); } else { Facet(b, a, d, d1, o, m); Facet(b, a, d1, a1, o, m); }
            }
        Vector3 top = p + Vector3.up * h;
        for (int i = 0; i < seg; i++) Facet(b, q[lv, i], q[lv, i + 1], top + Vector3.down * 0.5f, top + Vector3.up - q[lv, i], EmberDeep);
        b.Disc(top + Vector3.down * 0.2f, Vector3.up, r * 0.24f, 14, Ember);
        // lav akintilari: kraterin agzindan golun kiyisina, asagi dogru genisler
        int runs = 2 + _rng.Next(2);
        float a0 = Rr(3.6f, 5.4f);                      // ilki oyuncuya bakan yamactan iner
        for (int k = 0; k < runs; k++)
        {
            float ang = a0 + k * 2.1f, wob = R01() * 6f;
            Vector3 L = Vector3.zero, R = Vector3.zero;
            for (int s = 0; s <= 8; s++)
            {
                float u = 1f - s / 9f, rr = Mathf.Lerp(r, r * 0.34f, Mathf.Pow(u, 0.72f)) * 1.1f + 0.03f, a = ang + Mathf.Sin(s * 0.9f + wob) * 0.1f, w = 0.1f + 0.03f * s;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), t = new Vector3(-d.z, 0f, d.x) * w, c = p + d * rr + Vector3.up * (h * u + 0.05f);
                if (s > 0) b.QuadFacing(L, c - t, c + t, R, d + Vector3.up * 0.5f, s < 4 ? Ember : EmberDeep);
                L = c - t; R = c + t;
            }
        }
        Glow(_heat, top + Vector3.up * 0.1f, Vector3.right * r * 0.95f, new Vector3(0f, 0.45f, 0.75f) * r, HeatCol, 0.55f);
        if (_craters++ < 5)
            Drift("Smoke", 7, top + new Vector3(-0.25f, 0f, -0.25f), new Vector3(0.5f, 4.2f, 0.5f), new Vector3(0.05f, 0.55f, 0.04f), 0.18f, new Vector4(0.42f, 2.2f, 0f, 1.1f), new Color(0.16f, 0.12f, 0.13f, 0.5f), false);
    }

    /// <summary>Boynuzlu dev kertenkele kafatasi (kucuk surpriz).</summary>
    private static void Skull(FlMeshBuilder b, Vector3 p, float yaw, float s)
    {
        FlMeshBuilder m = new FlMeshBuilder();
        FlMat bone = new FlMat(222, 206, 178, 0.8f), dark = new FlMat(46, 32, 32, 0.9f);
        m.Sphere(new Vector3(0f, 0.36f, -0.25f), new Vector3(0.44f, 0.36f, 0.46f), 12, 8, bone);
        m.Cylinder(new Vector3(0f, 0.32f, 0f), new Vector3(0f, 0.2f, 0.86f), 0.34f, 0.2f, 10, bone, true, false);
        m.Sphere(new Vector3(0f, 0.2f, 0.86f), new Vector3(0.21f, 0.17f, 0.2f), 10, 6, bone);
        foreach (float x in new[] { -1f, 1f })
        {
            m.Sphere(new Vector3(x * 0.25f, 0.5f, 0.02f), new Vector3(0.14f, 0.12f, 0.15f), 8, 6, dark);
            m.Sphere(new Vector3(x * 0.08f, 0.33f, 0.92f), new Vector3(0.04f, 0.05f, 0.06f), 6, 4, dark);
            m.Cylinder(new Vector3(x * 0.3f, 0.56f, -0.3f), new Vector3(x * 0.56f, 0.86f, -0.5f), 0.1f, 0.075f, 7, bone);
            m.Cylinder(new Vector3(x * 0.56f, 0.86f, -0.5f), new Vector3(x * 0.6f, 1.22f, -0.36f), 0.075f, 0.01f, 7, bone);
            for (int k = 0; k < 4; k++) m.Cylinder(new Vector3(x * (0.27f - k * 0.025f), 0.12f, 0.2f + k * 0.19f), new Vector3(x * (0.28f - k * 0.025f), -0.05f, 0.2f + k * 0.19f), 0.04f, 0.008f, 5, bone);
        }
        b.Append(m, p, Quaternion.Euler(0f, yaw, 0f), s);
    }

    /// <summary>Yol kenarindaki kaya setin ustunde ve disinda duran koseli taslar (kenar duz bir kutu gibi gorunmesin).</summary>
    private void VolcanoRim(FlMeshBuilder props)
    {
        for (int k = 0; k < 1500; k++)
        {
            float x = Rr(-4f, 4f), y = Rr(Y0, Y1), d = DistAt(x, y);
            if (d < 2f || d > 4f) continue;
            bool outside = d > 2.6f;
            float s = outside ? Rr(0.4f, 0.75f) : Rr(0.16f, 0.32f);
            if (!Clear(x - 0.05f, x + 0.05f, y - 0.05f, y + 0.05f, outside ? 0.3f : s, 1.6f)) continue;
            if (outside) Rock(props, W(x, y, -1.6f), new Vector3(s, Rr(1.3f, 1.8f), s), RockSide, RockTop, 0.8f);
            else Rock(props, W(x, y, 0.14f), new Vector3(s, s * 0.8f, s), RockSide, RockTop, 0f, 6, 3);
        }
    }

    private void VolcanoTick()
    {
        if (_lava == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        GameplayTimerAndLevelUI ui = GameplayTimerAndLevelUI.Instance;
        float used = GameStats.HasMoveLimit ? Mathf.Clamp01(GameStats.Moves / (float)Mathf.Max(1, GameStats.MoveLimit)) : 0f;
        bool won = ui != null && ui.IsEnded && !GameStats.OutOfMoves;
        bool flood = GameStats.OutOfMoves && ui != null && !won && !FinishLine.Reached;
        float want = flood ? LavaFlood : Mathf.Lerp(LavaLow, LavaHigh, used);
        _lavaY = Mathf.MoveTowards(_lavaY, want, dt * (flood ? 1.4f : 0.12f + Mathf.Abs(want - _lavaY) * 1.6f));
        _lava.localPosition = new Vector3(0f, _lavaY + 0.03f * Mathf.Sin(Time.unscaledTime * 0.9f), 0f);

        int step = Mathf.FloorToInt(used * LavaSteps + 0.001f);
        if (step > _lavaStep && !won)
        {
            // her beste birlik dilimde lav kabarir: ses, hafif sarsinti, parlama
            _lavaGlow = 1.55f;
            Sfx.LavaSurge();
            Fx.Shake(0.035f, 0.45f);
        }
        _lavaStep = step;                 // odullu +hamle ile geri cekilebilir
        _lavaGlow = Mathf.MoveTowards(_lavaGlow, flood ? 1.6f : 1f + 0.2f * used, dt * 0.5f);
        _lavaMat.SetFloat("_Glow", _lavaGlow);

        if (!_lavaWarned && !won && GameStats.HasMoveLimit && GameStats.MovesLeft <= 8 && GameStats.MovesLeft > 0 && TopDownStepMove2D.Instance != null)
        {
            _lavaWarned = true;
            Guide.Say(GuideTarget.World(TopDownStepMove2D.Instance.transform), "THE LAVA IS\nALMOST HERE!", 2.4f);
        }
    }
}
