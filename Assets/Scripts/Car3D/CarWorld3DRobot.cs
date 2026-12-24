using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ROBOTIK PLATFORM temasi (levels.txt ortam: "robot spin"). Yol, bir robot fabrikasindaki buyuk disli tablanin
/// uzerindedir: metal plakalar, turuncu robot kollari, sari-siyah ikaz bandi. Tabla sabit bir yuvaya oturur, iki
/// ucunda sabit kopruler, asagida los fabrika zemini ve yavas donen disliler vardir. Bilerek sadedir: oyuncunun gozu
/// yolda ve arabalarda kalsin.
/// Donus (BoardSpin): kamera, isik ve arka plan birlikte tablanin cevresinde doner; ekranda tabla donuyormus gibi
/// gorunur ama oyun koordinatlari hic degismez.
/// </summary>
public sealed partial class CarWorld3D
{
    /// <summary>Donen platform: robot fabrikasi ya da uzay istasyonu (CarWorld3DSpace).</summary>
    public bool Robotic => _theme == Theme.Robot || _theme == Theme.Space;

    /// <summary>Tablanin merkezi (oyun birimi).</summary>
    public Vector2 Pivot { get; private set; }

    private const float BridgeHalf = 1.1f;      // kopru yolunun yari genisligi (birim)
    private float _discR = 5.9f;                // tabla yaricapi (birim)
    private float _spinYaw;
    private Transform _backdrop;
    private Material _alarmMat;
    private readonly List<Transform> _gears = new List<Transform>();

    private FlMat Steel = new FlMat(136, 141, 150, 0.5f, 0.3f), DarkSteel = new FlMat(66, 71, 81, 0.55f, 0.25f), Seam = new FlMat(46, 50, 58, 0.8f);
    private FlMat Table = new FlMat(94, 100, 111, 0.6f, 0.2f), Plate = new FlMat(58, 62, 71, 0.6f, 0.15f);
    private FlMat Paint = new FlMat(205, 208, 212, 0.6f), PaintDim = new FlMat(138, 143, 152, 0.6f);
    private FlMat Orange = new FlMat(224, 116, 34, 0.45f, 0.05f), Hazard = new FlMat(192, 138, 40, 0.6f), Black = new FlMat(34, 36, 42, 0.7f);

    private float Radius(float x, float y) => Mathf.Sqrt((x - Pivot.x) * (x - Pivot.x) + (y - Pivot.y) * (y - Pivot.y));

    /// <summary>Tabla merkezi ve yaricapi; yol iki uctan tablanin kenarina kadar uzar.</summary>
    private void RobotMask()
    {
        Pivot = new Vector2((_startX + _finishX) * 0.5f, (_startY - 0.4f + _finishY + 0.75f) * 0.5f);
        float far = _finishY + 0.75f - Pivot.y;
        for (int j = 0; j < _ny; j++)
            for (int i = 0; i < _nx; i++)
                if (_road[Idx(i, j)] && Cy(j) > _startY - 0.3f && Cy(j) < _finishY + 0.6f) far = Mathf.Max(far, Radius(Cx(i), Cy(j)) + 0.3f);
        _discR = far + 0.55f;
        for (int j = 0; j < _ny; j++)
            for (int i = 0; i < _nx; i++)
            {
                float x = Cx(i), y = Cy(j);
                bool mouth = (y < _startY - 0.35f || y > _finishY + 0.6f) && Mathf.Abs(x - Pivot.x) < BridgeHalf;
                if (y < _startY - 0.35f || y > _finishY + 0.6f) _road[Idx(i, j)] = mouth;
                if (Radius(x, y) > _discR - 0.05f) _road[Idx(i, j)] = false;
            }
    }

    private bool OnRim(float x, float y) => Radius(x, y) > _discR - 0.36f;

    // ------------------------------------------------------------------ tabla
    private void RobotGround(FlMeshBuilder b)
    {
        if (InSpace) { SpaceGround(b); return; }
        Background = new Color32(30, 33, 39, 255);
        Vector3 c = W(Pivot.x, Pivot.y);
        float r = _discR * K;
        b.Cylinder(c + Vector3.down * 2.4f, c + Vector3.down * 0.02f, r * 0.97f, r, 96, Table);
        Teeth(b, c, r - 0.05f, r + 0.62f, -0.75f, -0.12f, 60, Steel);
    }

    /// <summary>Bir cemberin disina esit aralikli disler.</summary>
    private void Teeth(FlMeshBuilder b, Vector3 c, float r0, float r1, float y0, float y1, int n, FlMat m)
    {
        for (int k = 0; k < n; k++)
        {
            float a = k * Mathf.PI * 2f / n, w0 = r0 * Mathf.PI * 0.5f / n, w1 = w0 * 0.68f;
            Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), s = new Vector3(d.z, 0f, -d.x), u = Vector3.up * y1, l = Vector3.up * y0;
            Vector3 A = c + d * r0 - s * w0, B = c + d * r1 - s * w1, C = c + d * r1 + s * w1, D = c + d * r0 + s * w0;
            b.QuadFacing(A + u, B + u, C + u, D + u, Vector3.up, m);
            b.QuadFacing(B + l, B + u, C + u, C + l, d, m);
            b.QuadFacing(A + l, A + u, B + u, B + l, -s, m);
            b.QuadFacing(D + l, D + u, C + u, C + l, s, m);
        }
    }

    /// <summary>Yol: tek renk koyu metal (plaka derzleri RobotDetail'de).</summary>
    private void RobotRoad(FlMeshBuilder b)
    {
        for (int j = 0; j < _ny; j++)
        {
            int i = 0;
            while (i < _nx)
            {
                if (!_road[Idx(i, j)]) { i++; continue; }
                int s = i;
                while (i < _nx && _road[Idx(i, j)]) i++;
                float x0 = X0 + s * Cell, x1 = X0 + i * Cell, y0 = Y0 + j * Cell, y1 = y0 + Cell;
                b.Quad(W(x0, y0), W(x0, y1), W(x1, y1), W(x1, y0), Plate);
            }
        }
    }

    /// <summary>Yol kenarindaki boya cizgisi: koselerde tasmadan ve bosluk kalmadan doner.</summary>
    private void PlateEdge(FlMeshBuilder b, int i, int j, float lift, FlMat m)
    {
        const float A = 0.05f, B = 0.08f;
        bool Off(int di, int dj) => !_road[Idx(i + di, j + dj)];
        if (OnRim(Cx(i), Cy(j) + (Cy(j) > Pivot.y ? 0.12f : -0.12f))) return;
        float x0 = X0 + i * Cell, y0 = Y0 + j * Cell, x1 = x0 + Cell, y1 = y0 + Cell;
        bool l = Off(-1, 0), r = Off(1, 0), d = Off(0, -1), u = Off(0, 1);
        if (l) Strip(b, x0 + A, d ? y0 + A : y0, x0 + B, u ? y1 - A : y1, lift, m);
        if (r) Strip(b, x1 - B, d ? y0 + A : y0, x1 - A, u ? y1 - A : y1, lift, m);
        if (d) Strip(b, l ? x0 + B : x0, y0 + A, r ? x1 - B : x1, y0 + B, lift, m);
        if (u) Strip(b, l ? x0 + B : x0, y1 - B, r ? x1 - B : x1, y1 - A, lift, m);
        // ic koseler: capraz komsu yol degilse iki cizgiyi birlestir
        for (int k = 0; k < 4; k++)
        {
            int sx = (k & 1) == 0 ? -1 : 1, sy = k < 2 ? -1 : 1;
            if (Off(sx, 0) || Off(0, sy) || !Off(sx, sy)) continue;
            float xa = sx < 0 ? x0 : x1 - B, ya = sy < 0 ? y0 : y1 - B;
            Strip(b, sx < 0 ? x0 + A : x1 - B, ya, sx < 0 ? x0 + B : x1 - A, ya + B, lift, m);
            Strip(b, sx < 0 ? xa : x1 - A, sy < 0 ? y0 + A : y1 - B, sx < 0 ? x0 + A : x1, sy < 0 ? y0 + B : y1 - A, lift, m);
        }
    }

    private void Ring(FlMeshBuilder b, float r0, float r1, float h, int seg, FlMat m, bool skipRoad, System.Func<int, bool> use = null)
    {
        for (int k = 0; k < seg; k++)
        {
            if (use != null && !use(k)) continue;
            float a0 = k * Mathf.PI * 2f / seg, a1 = (k + 1) * Mathf.PI * 2f / seg, am = (a0 + a1) * 0.5f, rm = (r0 + r1) * 0.5f;
            if (skipRoad && DistAt(Pivot.x + Mathf.Sin(am) * rm, Pivot.y + Mathf.Cos(am) * rm) < 1.6f) continue;
            Vector3 P(float a, float r) => W(Pivot.x + Mathf.Sin(a) * r, Pivot.y + Mathf.Cos(a) * r, h);
            b.QuadFacing(P(a0, r0), P(a0, r1), P(a1, r1), P(a1, r0), Vector3.up, m);
        }
    }

    /// <summary>Plaka derzleri, tablanin birlesim yerleri, kenardaki ikaz bandi ve lambalar.</summary>
    private void RobotDetail(FlMeshBuilder marks, FlMeshBuilder props)
    {
        for (int j = 0; j < _ny; j++)
            for (int i = 0; i < _nx; i++)
            {
                if (!_road[Idx(i, j)]) continue;
                float x0 = X0 + i * Cell, y0 = Y0 + j * Cell;
                if (i % 12 == 0) Strip(marks, x0 - 0.008f, y0, x0 + 0.008f, y0 + Cell, 0.002f, Seam);
                if (j % 12 == 0) Strip(marks, x0, y0 - 0.008f, x0 + Cell, y0 + 0.008f, 0.002f, Seam);
            }
        // tabla yuzeyi: tek halka + sekiz birlesim cizgisi
        float mid = _discR * 0.62f;
        if (!InSpace) Ring(marks, mid, mid + 0.03f, -0.012f, 120, Seam, true);
        for (int k = 0; k < 8 && !InSpace; k++)
        {
            float a = (k + 0.5f) * Mathf.PI / 4f;
            Vector2 d = new Vector2(Mathf.Sin(a), Mathf.Cos(a)), s = new Vector2(d.y, -d.x) * 0.015f;
            for (float r = 1f; r < _discR - 0.45f; r += 0.1f)
            {
                Vector2 p = Pivot + d * r, q = Pivot + d * (r + 0.1f);
                if (DistAt(p.x, p.y) < 1.6f || DistAt(q.x, q.y) < 1.6f) continue;
                marks.QuadFacing(W(p.x - s.x, p.y - s.y, -0.012f), W(q.x - s.x, q.y - s.y, -0.012f), W(q.x + s.x, q.y + s.y, -0.012f), W(p.x + s.x, p.y + s.y, -0.012f), Vector3.up, Seam);
            }
        }
        // kenar: celik cember ve sari-siyah ikaz bandi
        Ring(props, _discR - 0.36f, _discR, 0.02f, 96, Steel, false);
        Ring(marks, _discR - 0.27f, _discR - 0.12f, 0.026f, 120, Hazard, false, k => k % 4 < 2);
        Ring(marks, _discR - 0.27f, _discR - 0.12f, 0.026f, 120, Black, false, k => k % 4 >= 2);

        // ikaz lambalari: yalniz platform donerken yanar
        FlMeshBuilder alarm = new FlMeshBuilder();
        for (int k = 0; k < 8; k++)
        {
            float a = (k + 0.5f) * Mathf.PI / 4f, r = _discR - 0.62f;
            float x = Pivot.x + Mathf.Sin(a) * r, y = Pivot.y + Mathf.Cos(a) * r;
            if (DistAt(x, y) < 3f) continue;
            Vector3 p = W(x, y);
            props.Cylinder(p, p + Vector3.up * 0.4f, 0.42f, 0.34f, 12, DarkSteel);
            alarm.Sphere(p + Vector3.up * 0.4f, new Vector3(0.32f, 0.42f, 0.32f), 12, 6, new FlMat(255, 140, 20, 0.5f, 0f, 0f, FlMat.Emissive));
            _taken.Add(new Rect(x - 0.2f, y - 0.2f, 0.4f, 0.4f));
        }
        if (InSpace) { DeckSeams(marks); SpaceProps(props); SpaceFloaters(); } else RobotProps(props);

        _alarmMat = new Material(FlEnv.Overlay) { name = "RobotAlarm" };
        Spawn("AlarmLights", alarm, _alarmMat, false);
        Alarm(0f);
    }

    /// <summary>Yolun kenarindaki az sayida alcak makine. Tabla ters de durdugu icin hicbiri iki yonden de yolu kapatmaz.</summary>
    private void RobotProps(FlMeshBuilder b)
    {
        // once robot kollari (en genis bosluklara), sonra kapaklar ve kutular
        int arms = 0, small = 0;
        for (int k = 0; k < 1400 && small < 10; k++)
        {
            // ilk dordu yolun hemen yaninda, ekranda gorunen seritte dursun; kalanlar donus sirasinda gorunur
            bool arm = k < 1000, near = arm && arms < 4 && k < 700;
            if (arm && arms >= 7) { k = 999; continue; }
            float reach = near ? 2.25f : _discR;
            float x = Rr(Pivot.x - reach, Pivot.x + reach), y = Rr(Pivot.y - _discR, Pivot.y + _discR);
            float half = near ? 0.36f : arm ? 0.48f : 0.34f;
            if (Radius(x, y) > _discR - 0.45f - half) continue;
            float d = DistAt(x, y) * Cell;
            if (d < half + 0.3f) continue;
            Rect r = new Rect(x - half, y - half, half * 2f, half * 2f);
            if (Overlaps(r)) continue;
            float max = (d - half * 0.6f) * K / CarView3D.Shear;   // bundan yuksegi yolun ustune duser
            if (arm && max < (near ? 1.15f : 1.5f)) continue;
            _taken.Add(r);
            Vector3 p = W(x, y);
            if (arm) { RobotArm(b, p, Rr(0f, 360f), Mathf.Clamp(max / 2.1f, 0.55f, near ? 0.8f : 1f)); arms++; continue; }
            small++;
            if ((small & 1) == 0)
            {
                // zemin kapagi: dort civatali disk
                b.Cylinder(p, p + Vector3.up * 0.1f, 0.85f, 0.8f, 20, Steel);
                b.Disc(p + Vector3.up * 0.11f, Vector3.up, 0.55f, 20, DarkSteel);
                for (int q = 0; q < 4; q++)
                {
                    float a = (q + 0.5f) * Mathf.PI * 0.5f;
                    Vector3 c = p + new Vector3(Mathf.Sin(a) * 0.68f, 0.1f, Mathf.Cos(a) * 0.68f);
                    b.Cylinder(c, c + Vector3.up * 0.05f, 0.07f, 0.07f, 6, DarkSteel);
                }
            }
            else
            {
                // kumanda kutusu
                float h = Mathf.Min(max, 0.7f);
                b.Box(p, new Vector3(1.5f, h, 1f), Steel);
                b.Box(p + Vector3.up * h, new Vector3(1.1f, 0.05f, 0.6f), DarkSteel);
            }
        }
    }

    /// <summary>Yol ortasindaki adacik: alcak celik unite ile turuncu halkali baba, sirayla. Iki yonden de yolu kapatmaz.</summary>
    private void RobotIsland(FlMeshBuilder b, Vector3 p, int k, float s, float max)
    {
        float h = Mathf.Min(0.6f, max);
        if ((k & 1) == 0)
        {
            b.Cylinder(p, p + Vector3.up * h, s * 0.9f, s * 0.8f, 18, Steel);
            b.Cylinder(p + Vector3.up * h, p + Vector3.up * (h + 0.1f), s * 0.5f, s * 0.45f, 18, DarkSteel);
        }
        else
        {
            b.Cylinder(p, p + Vector3.up * h, s * 0.5f, s * 0.5f, 14, DarkSteel);
            b.Cylinder(p + Vector3.up * h * 0.5f, p + Vector3.up * h * 0.8f, s * 0.54f, s * 0.54f, 14, Orange);
        }
    }

    /// <summary>Endustriyel robot kolu: koyu taban, turuncu govde ve kollar, celik kiskac. s: olcek.</summary>
    private void RobotArm(FlMeshBuilder b, Vector3 p, float yaw, float s)
    {
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 P(float z, float y, float x = 0f) => p + q * new Vector3(x, y, z) * s;
        b.Cylinder(p, P(0f, 0.22f), 0.95f * s, 0.9f * s, 20, DarkSteel);
        b.Cylinder(P(0f, 0.22f), P(0f, 0.8f), 0.6f * s, 0.5f * s, 18, Orange);
        // omuz, ust kol, dirsek, on kol
        b.Cylinder(P(-0.1f, 1.05f, -0.42f), P(-0.1f, 1.05f, 0.42f), 0.36f * s, 0.36f * s, 16, DarkSteel, true, true);
        b.Cylinder(P(-0.1f, 1.05f), P(-0.95f, 1.75f), 0.3f * s, 0.24f * s, 12, Orange);
        b.Cylinder(P(-0.95f, 1.75f, -0.34f), P(-0.95f, 1.75f, 0.34f), 0.29f * s, 0.29f * s, 16, DarkSteel, true, true);
        b.Cylinder(P(-0.95f, 1.75f), P(0.75f, 1.9f), 0.24f * s, 0.17f * s, 12, Orange);
        // bilek ve iki parmakli kiskac
        b.Cylinder(P(0.75f, 1.9f), P(0.98f, 1.72f), 0.2f * s, 0.2f * s, 12, Steel, true, true);
        foreach (float x in new[] { -0.17f, 0.17f }) b.Cylinder(P(0.98f, 1.72f, x), P(1.2f, 1.36f, x * 0.8f), 0.075f * s, 0.05f * s, 8, Steel, true, true);
    }

    // ------------------------------------------------------------------ sabit cevre
    private void RobotBackdrop()
    {
        GameObject root = new GameObject("Backdrop");
        _backdrop = root.transform;
        _backdrop.SetParent(transform, false);
        _backdrop.position = W(Pivot.x, Pivot.y);
        FlMeshBuilder b = new FlMeshBuilder(), hall = new FlMeshBuilder();
        float R = _discR * K;

        // tablanin oturdugu yuva
        const int seg = 96;
        float in0 = R + 0.1f, out0 = R + 2.2f, hy = -0.8f;
        for (int k = 0; k < seg; k++)
        {
            float a0 = k * Mathf.PI * 2f / seg, a1 = (k + 1) * Mathf.PI * 2f / seg;
            Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)), d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1)), up = Vector3.up * hy, dn = Vector3.up * (hy - 3.2f);
            b.QuadFacing(d0 * in0 + up, d0 * out0 + up, d1 * out0 + up, d1 * in0 + up, Vector3.up, DarkSteel);
            b.QuadFacing(d0 * out0 + up, d0 * out0 + dn, d1 * out0 + dn, d1 * out0 + up, d0, Seam);
        }

        // iki sabit kopru (tabla 0 ve 180 derecede ikisine de tam oturur)
        float hw = BridgeHalf * K, end = 34f + R;
        foreach (int s in new[] { -1, 1 })
        {
            float Arc(float x) => Mathf.Sqrt((R + 0.12f) * (R + 0.12f) - x * x);
            Vector3 At(float x, float z, float h) => new Vector3(x, h, z * s);
            for (int k = 0; k < 10; k++)
            {
                float x0 = Mathf.Lerp(-hw, hw, k / 10f), x1 = Mathf.Lerp(-hw, hw, (k + 1) / 10f);
                b.QuadFacing(At(x0, Arc(x0), 0f), At(x0, end, 0f), At(x1, end, 0f), At(x1, Arc(x1), 0f), Vector3.up, Plate);
            }
            foreach (int e in new[] { -1, 1 })
            {
                float xc = e * (hw + 0.2f), z0 = Arc(hw) + 0.25f;
                b.Box(At(xc, (z0 + end) * 0.5f, -0.6f), new Vector3(0.4f, 0.75f, end - z0), Steel);
                float xn = e * (hw - 0.24f);
                b.QuadFacing(At(xn - 0.05f, z0, 0.02f), At(xn - 0.05f, end, 0.02f), At(xn + 0.05f, end, 0.02f), At(xn + 0.05f, z0, 0.02f), Vector3.up, Paint);
            }
            for (float z = R + 1.2f; z < end; z += 2.7f)
                b.QuadFacing(At(-0.065f, z, 0.02f), At(-0.065f, z + 1.5f, 0.02f), At(0.065f, z + 1.5f, 0.02f), At(0.065f, z, 0.02f), Vector3.up, Paint);
        }

        if (InSpace)
        {
            Attach(Spawn("Dock", b, FlEnv.Lit, false));
            SpaceBackdrop();
            RobotTick(0f);
            return;
        }

        // asagidaki fabrika zemini: buyuk plakalar
        const float floor = -20f, tile = 12f;
        hall.Quad(new Vector3(-150f, floor, -150f), new Vector3(-150f, floor, 150f), new Vector3(150f, floor, 150f), new Vector3(150f, floor, -150f), new FlMat(44, 48, 56, 0.9f));
        FlMat line = new FlMat(35, 38, 45, 0.9f);
        for (int k = -10; k <= 10; k++)
        {
            hall.Flat(new Vector3((k + 0.5f) * tile, floor + 0.05f, 0f), 0.35f, 260f, 0f, line);
            hall.Flat(new Vector3(0f, floor + 0.06f, (k + 0.5f) * tile), 260f, 0.35f, 0f, line);
        }
        Attach(Spawn("Dock", b, FlEnv.Lit, false));
        Attach(Spawn("Hall", hall, FlEnv.Lit, false));

        // kosede gorunen buyuk disliler: hep yavas, platform donerken hizli doner
        for (int k = 0; k < 4; k++)
        {
            FlMeshBuilder g = new FlMeshBuilder();
            float r = k % 2 == 0 ? 8.5f : 6.5f;
            FlMat body = new FlMat(62, 67, 77, 0.75f, 0.1f), hub = new FlMat(50, 54, 63, 0.75f, 0.1f);
            g.Cylinder(Vector3.down * 1.4f, Vector3.zero, r, r, 48, body);
            Teeth(g, Vector3.zero, r - 0.1f, r + 1.3f, -1.4f, 0f, k % 2 == 0 ? 22 : 17, body);
            g.Cylinder(Vector3.zero, Vector3.up * 0.5f, r * 0.3f, r * 0.28f, 24, hub);
            for (int q = 0; q < 5; q++)
            {
                float a = q * Mathf.PI * 0.4f;
                g.Disc(new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r * 0.64f + Vector3.up * 0.04f, Vector3.up, r * 0.17f, 20, hub);
            }
            MeshRenderer m = Spawn("Gear", g, FlEnv.Lit, false);
            Attach(m);
            m.transform.localPosition = new Vector3((k < 2 ? -1f : 1f) * R * 0.72f, floor + 5f, (k % 2 == 0 ? 1f : -1f) * R * 1.02f);
            _gears.Add(m.transform);
        }
        RobotTick(0f);
    }

    private void Attach(MeshRenderer r)
    {
        if (r != null) r.transform.SetParent(_backdrop, false);
    }

    private void RobotTick(float t)
    {
        SpaceTick(t);
        for (int i = 0; i < _gears.Count; i++)
            _gears[i].localRotation = Quaternion.Euler(0f, (i % 2 == 0 ? 1f : -1f) * (t * 5f + _spinYaw * 1.5f), 0f);
    }

    /// <summary>Kamera tablanin cevresinde dondukce arka plan da onunla doner (ekranda sabit kalir).</summary>
    public void SetSpin(float yaw)
    {
        _spinYaw = yaw;
        if (_backdrop != null) _backdrop.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    /// <summary>Ikaz isiklari: 0 sonuk, 1 tam parlak.</summary>
    public void Alarm(float level)
    {
        if (_alarmMat != null) _alarmMat.SetFloat("_Emission", 0.3f + 0.9f * Mathf.Clamp01(level));
    }

    private void RobotCleanup()
    {
        if (_alarmMat != null) Destroy(_alarmMat);
    }
}
