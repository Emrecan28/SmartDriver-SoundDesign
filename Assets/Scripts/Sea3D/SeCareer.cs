using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HARBOR MASTER kariyer gorevleri (SeGame'in ikinci yarisi): deniz kurtarma, super yat yanastirma + hazirlik,
/// konteyner vinci + bogazdan teslimat, feribot yukleme / denge + gecis, romorkor cekme, VIP tekne turu.
/// </summary>
public sealed partial class SeGame
{
    private bool CareerActive => _m.Kind >= Kind.Rescue;

    private sealed class RopeLink
    {
        public MissionRope Rope;
        public Transform A, B;
        public Vector3 LocalA, LocalB;   // B null ise LocalB dunya konumu
    }

    private MissionTaps _taps;
    private int _stage;
    private float _missionT;
    private Image _actionImg;
    private TextMeshProUGUI _actionText;
    private SeJetty _jetty;
    private float _berthHold, _berthErr = -1f, _berthAng;
    private readonly List<RopeLink> _ropes = new List<RopeLink>();
    private int _paxIn, _paxCount;

    // kurtarma
    private readonly List<Transform> _swimmers = new List<Transform>();
    private bool[] _saved, _tapOn;
    private int _rescued;
    private bool _pulling;

    // yat
    private Vector3 _yachtBerth;
    private MeshRenderer _quayMark;
    private int _prepDone;
    private float _quaySide = 1f;

    // konteyner
    private static readonly Vector2[] Slots = { new Vector2(1.2f, -8f), new Vector2(-2.4f, 3f), new Vector2(2.4f, 14f), new Vector2(-3.6f, 24.5f), new Vector2(3.6f, -13.5f), new Vector2(0f, 9f) };
    private const float SlotY = 8.8f, BoxScale = 0.78f;
    private Transform _crane, _trolley, _hang, _slotMark;
    private MissionRope _cable, _aimLine;
    private int _boxIdx, _boxScoreSum, _boxMisses;
    private int _craneState;            // 0 tasima, 1 salinim, 2 indirme, 3 bitti
    private float _craneT, _craneZ, _swingPhase, _dropX;
    private Mesh _boxMesh;

    // feribot
    private sealed class Car
    {
        public Transform T;
        public int Kind;
        public float Weight;
        public int Lane = -1;
    }
    private static readonly float[] LaneX = { -4.5f, -1.5f, 1.5f, 4.5f };
    private readonly List<Car> _cars = new List<Car>();
    private readonly float[] _laneFill = new float[4];
    private int _carIdx, _unloaded;
    private float _moment;
    private bool _carMoving;

    // cekme
    private SeTowed _towed;
    private Transform _hook;
    private MissionRope _towRope;
    private Vector3 _towDest;
    private int _snaps;
    private bool _towTap, _releaseTap;

    // ================================================================== kancalar
    private void CareerBoot()
    {
        _taps = MissionTaps.Create(transform, _cam.Cam);
    }

    private bool SetupCareer()
    {
        _stage = 0;
        _missionT = 0f;
        string opener = OpeningCall(out string station);
        if (opener != null) StartCoroutine(RadioLater(4.4f, station, opener, Color.white));
        switch (_m.Kind)
        {
            case Kind.Rescue: SetupRescue(); return true;
            case Kind.Yacht: SetupYacht(); return true;
            case Kind.Container: SetupContainer(); return true;
            case Kind.Ferry: SetupFerry(); return true;
            case Kind.Tow: SetupTow(); return true;
            case Kind.Charter: SetupCharter(); return true;
        }
        return false;
    }

    private void CareerTick(float dt)
    {
        _missionT += dt;
        switch (_m.Kind)
        {
            case Kind.Rescue: TickRescue(dt); break;
            case Kind.Yacht: TickYacht(dt); break;
            case Kind.Container: TickContainer(dt); break;
            case Kind.Ferry: TickFerry(dt); break;
            case Kind.Tow: TickTow(dt); break;
            case Kind.Charter: TickCharter(dt); break;
        }
        UpdateRopes();
    }

    private void CareerAfter(float dt) => UpdateRopes();

    private string OpeningCall(out string station)
    {
        station = "PORT CONTROL";
        switch (_m.Kind)
        {
            case Kind.Rescue: station = "COAST GUARD"; return "All stations: three people in the water off the west point. Nearest vessel, please assist.";
            case Kind.Yacht: return "Savarona, welcome home. Berth on the main quay, north of the ferry.";
            case Kind.Container: station = "CRANE OPERATOR"; return "Six boxes for Marmara Trader. Tap DROP when the box is over the green slot.";
            case Kind.Ferry: station = "DECKHAND"; return "Trucks go on the sides, captain. Keep her level.";
            case Kind.Tow: return "Harbor Tug, a sailboat lost her engine outside the breakwater. Can you bring her in?";
            case Kind.Charter: station = "MARINA"; return "Your guests are on their way down the pontoon.";
        }
        return null;
    }

    /// <summary>Tum samandira kapilari gecildi: gorev bir sonraki asamaya gecer. true = islendi.</summary>
    private bool CareerGatesDone()
    {
        switch (_m.Kind)
        {
            case Kind.Rescue:
                Finish(true, "RESCUE COMPLETE");
                return true;
            case Kind.Yacht:
                _stage = 1;
                if (_quayMark != null) _quayMark.gameObject.SetActive(true);
                _hud.Big("BERTH", "Come alongside the quay in the green box, use the bow thruster", FlUiKit.Green, 2.8f);
                return true;
            case Kind.Container:
            case Kind.Ferry:
            case Kind.Charter:
                _stage = 3;
                if (_jetty != null && _jetty.Mark != null) _jetty.Mark.gameObject.SetActive(true);
                _hud.Big("CROSS THE STRAIT", "Head for the Paşalimanı pier and stop in the green box", FlUiKit.Green, 2.8f);
                return true;
        }
        return false;
    }

    private void CareerEnded()
    {
        if (_taps != null) _taps.Clear();
        if (_actionImg != null) _actionImg.gameObject.SetActive(false);
        _cam.Fixed = false;
    }

    private void CareerScore(List<string> lines, ref float s, ref float max)
    {
        if (!CareerActive) return;
        switch (_m.Kind)
        {
            case Kind.Rescue:
                s += 15f; max += 15f;
                lines.Add("Survivors  " + _rescued + " / " + _swimmers.Count);
                break;
            case Kind.Yacht:
                s += 10f; max += 10f;
                lines.Add("Yacht prepared  " + _prepDone + " / 5   |   Guests " + _paxIn);
                break;
            case Kind.Container:
                if (!_m.Preloaded)
                {
                    float acc = Slots.Length > 0 ? _boxScoreSum / (float)(Slots.Length * 100) : 0f;
                    s += acc * 20f - Mathf.Min(8f, _boxMisses * 2f); max += 20f;
                    lines.Add("Crane accuracy  " + Mathf.RoundToInt(acc * 100f) + "%" + (_boxMisses > 0 ? "  (" + _boxMisses + " retries)" : ""));
                }
                lines.Add("Containers delivered  " + Slots.Length);
                break;
            case Kind.Ferry:
            {
                float heel = Mathf.Abs(Heel());
                float bal = heel < 0.8f ? 1f : heel < 2f ? 0.7f : heel < 3f ? 0.4f : 0.1f;
                s += bal * 20f; max += 20f;
                lines.Add("Vehicles  " + _cars.Count + "   |   List  " + heel.ToString("0.0") + "°");
                break;
            }
            case Kind.Tow:
                s += Mathf.Max(0f, 20f - _snaps * 7f); max += 20f;
                lines.Add(_snaps == 0 ? "Towline never snapped" : "Towline snapped  " + _snaps + "x");
                break;
            case Kind.Charter:
                lines.Add("VIP guests  " + _paxCount + " delivered");
                break;
        }
        if (_berthErr >= 0f)
        {
            float k = Mathf.Clamp01(1f - _berthAng / 20f) * 0.5f + Mathf.Clamp01(1f - _berthErr / 6f) * 0.5f;
            s += k * 15f; max += 15f;
            lines.Add("Berthing  " + _berthAng.ToString("0") + " deg,  " + _berthErr.ToString("0.0") + " m off");
        }
    }

    // ================================================================== ortak
    private static string Pick(params string[] options) => options[Random.Range(0, options.Length)];

    /// <summary>VHF telsiz cagrisi: mandal + parazit sesi, ustte istasyon, altta mesaj.</summary>
    private void Radio(string station, string msg, Color c)
    {
        if (_audio != null) _audio.Radio();
        _hud.Big(station, msg, c, 3.4f);
    }

    private IEnumerator RadioLater(float delay, string station, string msg, Color c)
    {
        float t = 0f;
        while (t < delay) { t += Time.deltaTime; yield return null; }
        if (!_over) Radio(station, msg, c);
    }

    private Image Action(string label, System.Action click)
    {
        if (_actionImg != null) Destroy(_actionImg.gameObject);
        _actionImg = _in.AddAction(label, new Vector2(-124f, 96f), new Vector2(80f, 62f), click, out _actionText);
        _actionImg.color = new Color(0.95f, 0.6f, 0.1f, 0.92f);
        return _actionImg;
    }

    private void HideAction()
    {
        if (_actionImg != null) _actionImg.gameObject.SetActive(false);
    }

    private static MaterialPropertyBlock _tintMpb;
    private static readonly int TintId = Shader.PropertyToID("_Tint"), EmissionId = Shader.PropertyToID("_Emission");

    /// <summary>Renk + parlama (her karede cagrilir: tek blok paylasilir, cop uretmez).</summary>
    private static void Tint(Renderer r, Color c, float emission)
    {
        if (r == null) return;
        if (_tintMpb == null) _tintMpb = new MaterialPropertyBlock();
        _tintMpb.SetColor(TintId, c);
        _tintMpb.SetFloat(EmissionId, emission);
        r.SetPropertyBlock(_tintMpb);
    }

    private float Kn => _boat.Velocity.magnitude * SeBoat.Kn;

    private RopeLink AddRope(Transform a, Vector3 localA, Transform b, Vector3 localB, Color col, float radius)
    {
        RopeLink l = new RopeLink { Rope = MissionRope.Create(transform, col, radius), A = a, B = b, LocalA = localA, LocalB = localB };
        _ropes.Add(l);
        return l;
    }

    private void UpdateRopes()
    {
        foreach (RopeLink l in _ropes)
        {
            if (l.Rope == null || !l.Rope.gameObject.activeSelf) continue;
            Vector3 a = l.A != null ? l.A.TransformPoint(l.LocalA) : l.LocalA;
            Vector3 b = l.B != null ? l.B.TransformPoint(l.LocalB) : l.LocalB;
            l.Rope.Set(a, b);
        }
    }

    private Transform Vis => _boat.Visual != null ? _boat.Visual : _boat.transform;

    /// <summary>Yanasma kutusu kontrolu (her iki yon kabul). true = 2 sn hareketsiz durdu.</summary>
    private bool Berth(Vector3 c, float yaw, float dt, MeshRenderer mark)
    {
        Vector3 rel = _boat.transform.position - c;
        rel.y = 0f;
        Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * rel;
        float ang = Mathf.Abs(Mathf.DeltaAngle(_boat.Yaw, yaw));
        ang = Mathf.Min(ang, Mathf.Abs(Mathf.DeltaAngle(_boat.Yaw, yaw + 180f)));
        float latTol = Mathf.Max(3.5f, _boat.Beam * 0.45f), lonTol = Mathf.Max(7f, _boat.Length * 0.15f);
        bool inside = Mathf.Abs(local.x) < latTol && Mathf.Abs(local.z) < lonTol && ang < 20f;
        float kn = Kn;
        float dist = rel.magnitude;
        _markerTarget = c + Vector3.up * 3f;
        _markerLabel = Mathf.RoundToInt(dist) + " m";
        Tint(mark, inside ? new Color(0.3f, 1f, 0.45f, 1f) : new Color(1f, 0.8f, 0.25f, 1f), inside ? 1.3f : 0.8f);
        if (inside && kn < 1.2f)
        {
            _berthHold += dt;
            _phaseText = "HOLD STILL ...  " + Mathf.Max(0f, 2f - _berthHold).ToString("0.0");
            if (_berthHold >= 2f)
            {
                _berthErr = Mathf.Abs(local.x) + Mathf.Abs(local.z) * 0.3f;
                _berthAng = ang;
                _berthHold = 0f;
                _boat.Throttle = 0f;
                _in.Throttle = 0f;
                return true;
            }
        }
        else
        {
            _berthHold = 0f;
            if (dist > 120f) _phaseText = "Head for the green box  •  " + Mathf.RoundToInt(dist) + " m";
            else if (ang >= 20f) _phaseText = "Line up with the box  (" + Mathf.RoundToInt(ang) + " deg), steer at low speed";
            else if (!inside) _phaseText = "Ease into the box, dead slow";
            else _phaseText = "Stop the ship  (" + kn.ToString("0.0") + " kn), pull the throttle back";
        }
        return false;
    }

    private MeshRenderer BoxMark(Vector3 c, float yaw, float len, float beam)
    {
        FlMeshBuilder b = new FlMeshBuilder();
        FlMat glow = new FlMat(255, 255, 255, 0.3f, 0f, 0f, FlMat.Emissive);
        float w = beam * 0.5f + 2.5f, l = len * 0.5f + 3f;
        b.Flat(new Vector3(-w, 0.15f, 0f), 0.4f, l * 2f, 0f, glow);
        b.Flat(new Vector3(w, 0.15f, 0f), 0.4f, l * 2f, 0f, glow);
        b.Flat(new Vector3(0f, 0.15f, -l), w * 2f, 0.4f, 0f, glow);
        b.Flat(new Vector3(0f, 0.15f, l), w * 2f, 0.4f, 0f, glow);
        Mesh mesh = b.ToMesh("BoxMark");
        _meshes.Add(mesh);
        MeshRenderer r = FlEnv.Spawn("BoxMark", transform, mesh, FlEnv.Lit, 2, false);
        r.transform.SetPositionAndRotation(c, Quaternion.Euler(0f, yaw, 0f));
        return r;
    }

    private void EnsureJetty()
    {
        if (_jetty != null) return;
        _jetty = SeJetty.Build(transform, _world);
        _jetty.BuildMark(transform, _boat.Length, _boat.Beam);
        _jetty.Mark.gameObject.SetActive(false);
        _par += Vector3.Distance(SeHarbor.Entrance, _jetty.Head) / (_boat.Spec.MaxKn / SeBoat.Kn * 0.55f) + 60f;
    }

    private bool JettyBerth(float dt) => _jetty != null && Berth(_jetty.Berth(_boat.Length), _jetty.BerthYaw, dt, _jetty.Mark);

    private Transform Walker(Vector3 start, float yaw, int seed)
    {
        MeshRenderer r = MissionKit.Person(transform, start, yaw, seed);
        return r.transform;
    }

    // ================================================================== S04 SEA RESCUE
    private void SetupRescue()
    {
        Vector3 side = Vector3.Cross(Vector3.up, SeHarbor.ChannelDir).normalized;
        Vector3 wreckPos = SafeRoute(_m.Start, new[] { E(1000f) + side * 300f })[0];
        FlModel dory = FlModel.Load("Sea/Models/n_dory", false);
        if (dory != null)
        {
            MeshRenderer w = FlEnv.Spawn("Wreck", transform, dory.Mesh, FlEnv.LitTwoSided, 2, true);
            w.transform.SetPositionAndRotation(new Vector3(wreckPos.x, 0.35f, wreckPos.z), Quaternion.Euler(180f, 30f, 8f));
        }
        Vector3[] offs = { new Vector3(9f, 0f, 4f), new Vector3(-7f, 0f, 14f), new Vector3(15f, 0f, -11f) };
        for (int i = 0; i < offs.Length; i++)
        {
            Vector3 p = wreckPos + offs[i];
            p.y = -1.25f;
            _swimmers.Add(Walker(p, i * 120f, i + 5));
        }
        _saved = new bool[_swimmers.Count];
        _tapOn = new bool[_swimmers.Count];
        _par = Vector3.Distance(_m.Start, wreckPos) / (_boat.Spec.MaxKn / SeBoat.Kn * 0.6f) * 2f + 90f;
        _phaseText = "Find the swimmers, follow the marker";
    }

    private void TickRescue(float dt)
    {
        for (int i = 0; i < _swimmers.Count; i++)
        {
            Transform t = _swimmers[i];
            if (t == null || _saved[i] || (_pulling && _tapOn[i])) continue;
            Vector3 p = t.position;
            p.y = -1.25f + Mathf.Sin(Time.time * 1.8f + i) * 0.12f;
            t.position = p;
        }
        if (_stage == 1) { Gates(); _phaseText = "All safe! " + _phaseText; return; }

        Transform near = null;
        float nd = float.MaxValue;
        bool anyInRange = false;
        for (int i = 0; i < _swimmers.Count; i++)
        {
            if (_saved[i]) continue;
            float d = Vector3.Distance(_boat.transform.position, _swimmers[i].position);
            if (d < nd) { nd = d; near = _swimmers[i]; }
            bool inRange = d < 12f + _boat.Length * 0.5f && Kn < 4f;
            if (inRange && !_tapOn[i] && !_pulling)
            {
                int idx = i;
                _tapOn[i] = true;
                _taps.Add("THROW RING", _swimmers[i], Vector3.up * 1.9f, () => StartCoroutine(RingRoutine(idx)), new Color(1f, 0.45f, 0.15f, 0.95f));
            }
            if (inRange) anyInRange = true;
        }
        if (!anyInRange && !_pulling && _taps.Active > 0)
        {
            _taps.Clear();
            for (int i = 0; i < _tapOn.Length; i++) _tapOn[i] = false;
        }
        if (near != null)
        {
            _markerTarget = near.position + Vector3.up * 2f;
            _markerLabel = Mathf.RoundToInt(nd) + " m";
        }
        if (_pulling) _phaseText = "Pulling the swimmer in, hold the boat steady";
        else if (anyInRange) _phaseText = "Tap THROW RING!";
        else if (nd < 70f && Kn >= 4f) _phaseText = "Slow down below 4 kn to throw the ring";
        else _phaseText = "Swimmers in the water: " + (_swimmers.Count - _rescued) + "  •  follow the marker";
        if (_missionT > 300f) Fail("TOO LATE", "The swimmers got too cold. Head straight to the marker and slow down near them.", () => _missionT -= 60f, "+60 SECONDS");
    }

    private IEnumerator RingRoutine(int i)
    {
        _pulling = true;
        Transform sw = _swimmers[i];
        MeshRenderer ring = FlEnv.Spawn("LifeRing", transform, SeMeshes.LifeRing(), FlEnv.Lit, 2, false);
        Vector3 from = _boat.HelmPoint;
        MissionRope rope = MissionRope.Create(transform, new Color(0.95f, 0.92f, 0.8f, 1f), 0.035f);
        if (_audio != null) _audio.Beep(700f, 0.08f);
        float t = 0f;
        while (t < 0.7f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.7f);
            Vector3 target = sw.position + Vector3.up * 1.2f;
            Vector3 p = Vector3.Lerp(from, target, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 4f;
            ring.transform.position = p;
            rope.Set(_boat.HelmPoint, p);
            yield return null;
        }
        _hud.Toast(Pick("GOT IT!", "HOLD ON!", "GRAB THE RING!"), FlUiKit.Green, 1f);
        t = 0f;
        Vector3 start = sw.position;
        while (t < 2.6f)
        {
            t += Time.deltaTime;
            float k = CareerKit.EaseInOut(Mathf.Clamp01(t / 2.6f));
            Vector3 side = _boat.transform.position + _boat.Right * (_boat.Beam * 0.5f + 0.6f);
            Vector3 p = Vector3.Lerp(start, new Vector3(side.x, -1.1f, side.z), k);
            sw.position = p;
            ring.transform.position = p + Vector3.up * 1.15f;
            rope.Set(_boat.HelmPoint, ring.transform.position);
            yield return null;
        }
        sw.gameObject.SetActive(false);
        ring.gameObject.SetActive(false);
        rope.gameObject.SetActive(false);
        _saved[i] = true;
        _rescued++;
        _pulling = false;
        _taps.Clear();
        for (int k = 0; k < _tapOn.Length; k++) _tapOn[k] = false;
        Sfx.Chirp();
        if (_rescued >= _swimmers.Count)
        {
            _stage = 1;
            Vector3 inside = P(-3520f, -1240f);
            AddGate(SeHarbor.Entrance, -SeHarbor.ChannelDir, 30f);
            AddGate(inside, (inside - SeHarbor.Entrance).normalized, 32f);
            _gateIdx = 0;
            RefreshGates();
            Radio("COAST GUARD", "Good work, all three accounted for. Bring them into the harbor, an ambulance is waiting.", FlUiKit.Green);
        }
        else _hud.Big("SURVIVOR ON BOARD", _rescued + " / " + _swimmers.Count, FlUiKit.Green, 1.8f);
    }

    // ================================================================== S05 SAVARONA
    private void SetupYacht()
    {
        AddRoute(_m.Start, new[] { SeHarbor.Entrance, P(-3350f, -900f) });
        _yachtBerth = new Vector3(SeHarbor.QuayX - 7.9f, 0f, -740f);
        _quayMark = BoxMark(_yachtBerth, 0f, _boat.Length, _boat.Beam);
        _quayMark.gameObject.SetActive(false);
        _par += 150f;
    }

    private void TickYacht(float dt)
    {
        switch (_stage)
        {
            case 0: Gates(); break;
            case 1:
                if (Berth(_yachtBerth, 0f, dt, _quayMark))
                {
                    _stage = 2;
                    _boat.Frozen = true;
                    _quayMark.gameObject.SetActive(false);
                    _quaySide = Vector3.Dot(_boat.Right, Vector3.right) > 0f ? 1f : -1f;
                    Radio("BOSUN", "Nicely done. Lines first, then fenders and the gangway. The guests are on their way.", FlUiKit.Green);
                    _cam.Fixed = true;
                    _cam.FixedPos = _yachtBerth + new Vector3(-42f, 16f, -30f);
                    _cam.FixedLook = _yachtBerth + Vector3.up * 3f;
                    _cam.FixedFov = 48f;
                    AddPrepTaps();
                }
                break;
            case 2:
                _phaseText = "Prepare the yacht  " + _prepDone + " / 5  •  tap the glowing points";
                _markerTarget = null;
                if (_prepDone >= 5) StartGuests();
                break;
            case 3:
                _phaseText = "Guests are boarding  " + _paxIn + " / " + _paxCount;
                _markerTarget = null;
                if (_paxIn >= _paxCount) Finish(true, "YACHT READY");
                break;
        }
    }

    private void AddPrepTaps()
    {
        float s = _quaySide;
        Transform v = Vis;
        Color c = new Color(0.25f, 0.85f, 1f, 0.95f);
        _taps.Add("BOW LINE", v, new Vector3(0f, 3.2f, 18.5f), () =>
        {
            Vector3 bow = v.TransformPoint(new Vector3(0f, 2.7f, 19.5f));
            AddRope(v, new Vector3(0f, 2.7f, 19.5f), null, new Vector3(SeHarbor.QuayX + 2.2f, SeHarbor.QuayTop + 0.6f, bow.z + Mathf.Sign(_boat.Forward.z) * 7f), new Color(0.95f, 0.9f, 0.75f, 1f), 0.05f);
            Prep("BOW LINE SECURED");
        }, c);
        _taps.Add("STERN LINE", v, new Vector3(0f, 3f, -18.5f), () =>
        {
            Vector3 st = v.TransformPoint(new Vector3(0f, 2.4f, -19.5f));
            AddRope(v, new Vector3(0f, 2.4f, -19.5f), null, new Vector3(SeHarbor.QuayX + 2.2f, SeHarbor.QuayTop + 0.6f, st.z - Mathf.Sign(_boat.Forward.z) * 7f), new Color(0.95f, 0.9f, 0.75f, 1f), 0.05f);
            Prep("STERN LINE SECURED");
        }, c);
        _taps.Add("FENDERS", v, new Vector3(s * 4.3f, 2.6f, 3f), () =>
        {
            Mesh fm = SeMeshes.Fender();
            _meshes.Add(fm);
            foreach (float z in new[] { -14f, -5f, 5f, 14f })
            {
                MeshRenderer f = FlEnv.Spawn("Fender", v, fm, FlEnv.Lit, 2, false);
                f.transform.localPosition = new Vector3(s * 4.6f, 1.1f, z);
                f.transform.localRotation = Quaternion.identity;
            }
            Prep("FENDERS OUT");
        }, c);
        _taps.Add("GANGWAY", v, new Vector3(s * 4.2f, 3f, -15f), () =>
        {
            StartCoroutine(GangwayRoutine(v, s));
            Prep("GANGWAY DOWN");
        }, c);
        _taps.Add("SUN DECK", v, new Vector3(0f, 3.4f, 14f), () =>
        {
            Mesh sm = SeMeshes.SunDeck();
            _meshes.Add(sm);
            MeshRenderer d = FlEnv.Spawn("SunDeck", v, sm, FlEnv.Lit, 2, true);
            d.transform.localPosition = new Vector3(0f, 2.65f, 14f);
            d.transform.localRotation = Quaternion.identity;
            StartCoroutine(PopIn(d.transform));
            Prep("SUN DECK READY");
        }, c);
    }

    private void Prep(string msg)
    {
        _prepDone++;
        _hud.Toast(msg + "  (" + _prepDone + "/5)", FlUiKit.Green, 1.6f);
        if (_audio != null) _audio.Beep(1100f, 0.06f);
    }

    private IEnumerator PopIn(Transform t)
    {
        float k = 0f;
        while (k < 1f && t != null)
        {
            k += Time.deltaTime * 2.5f;
            float s = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI * 0.5f) * (1f + 0.15f * Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI));
            t.localScale = Vector3.one * s;
            yield return null;
        }
        if (t != null) t.localScale = Vector3.one;
    }

    private Transform _gangway;
    private Vector3 _gangYacht, _gangQuay;

    private IEnumerator GangwayRoutine(Transform v, float s)
    {
        _gangYacht = v.TransformPoint(new Vector3(s * 4.3f, 2.4f, -15f));
        _gangQuay = new Vector3(SeHarbor.QuayX + 1.2f, SeHarbor.QuayTop + 0.05f, _gangYacht.z);
        Mesh gm = SeMeshes.Gangway();
        _meshes.Add(gm);
        MeshRenderer g = FlEnv.Spawn("Gangway", transform, gm, FlEnv.Lit, 2, true);
        _gangway = g.transform;
        Vector3 d = _gangQuay - _gangYacht;
        _gangway.SetPositionAndRotation(_gangYacht, Quaternion.LookRotation(d.normalized));
        float k = 0f;
        while (k < 1f)
        {
            k += Time.deltaTime / 1.2f;
            _gangway.localScale = new Vector3(1.1f, 1f, d.magnitude * Mathf.Clamp01(k));
            yield return null;
        }
    }

    private void StartGuests()
    {
        _stage = 3;
        _paxCount = 6;
        _paxIn = 0;
        Transform v = Vis;
        float s = _quaySide;
        for (int i = 0; i < _paxCount; i++)
        {
            Vector3 start = new Vector3(SeHarbor.QuayX + 22f + (i % 2) * 1.2f, SeHarbor.QuayTop, _gangQuay.z - 14f - i * 1.6f);
            Transform p = Walker(start, 270f, i + 11);
            Vector3 spot = v.TransformPoint(new Vector3(s * (1.8f - (i % 3) * 1.4f), 2.35f, -16.5f - (i / 3) * 1.6f));
            List<Vector3> path = new List<Vector3> { start, _gangQuay + Vector3.right * 1.5f, _gangQuay, _gangYacht, spot };
            Transform pp = p;
            MissionWalker.Walk(p, path, Random.Range(1.15f, 1.6f), 0.6f + i * 0.9f + Random.Range(0f, 0.4f), false, () =>
            {
                pp.SetParent(Vis, true);
                _paxIn++;
                if (_audio != null) _audio.Beep(1300f, 0.03f);
            });
        }
        Radio("BOSUN", "Everything's shipshape. Here come the guests!", FlUiKit.Green);
    }

    // ================================================================== S06 / S12 CONTAINER
    private void SetupContainer()
    {
        FlMeshBuilder cb = new FlMeshBuilder();
        MissionKit.Container(cb, Vector3.zero, new Color32(236, 236, 236, 255));
        _boxMesh = cb.ToMesh("Box");
        _meshes.Add(_boxMesh);
        EnsureJetty();
        if (_m.Preloaded)
        {
            for (int i = 0; i < Slots.Length; i++) PlaceBox(i, Slots[i].x, i);
            _boxIdx = Slots.Length;
            StartCastOff(false);
            _par += 30f;
            return;
        }
        _boat.Frozen = true;
        Mesh cm = SeMeshes.Crane();
        _meshes.Add(cm);
        MeshRenderer crane = FlEnv.Spawn("StsCrane", transform, cm, FlEnv.Lit, 0, true);
        _crane = crane.transform;
        _craneZ = SlotWorld(0).z;
        _crane.position = new Vector3(SeHarbor.QuayX + 4f, SeHarbor.QuayTop, _craneZ);
        if (_world.Harbor != null) _world.Harbor.HideCranesNear(_craneZ, 160f);      // kameranin onunu kapatmasin
        Mesh tm = SeMeshes.Trolley();
        _meshes.Add(tm);
        _trolley = FlEnv.Spawn("Trolley", _crane, tm, FlEnv.Lit, 2, true).transform;
        _trolley.localPosition = new Vector3(12f, 29f, 0f);
        Mesh sm = SeMeshes.Spreader();
        _meshes.Add(sm);
        _hang = new GameObject("Hang").transform;
        _hang.SetParent(transform, false);
        MeshRenderer spr = FlEnv.Spawn("Spreader", _hang, sm, FlEnv.Lit, 2, true);
        spr.transform.localPosition = new Vector3(0f, 2.6f * BoxScale + 0.05f, 0f);
        spr.transform.localScale = Vector3.one * BoxScale;
        _cable = MissionRope.Create(transform, new Color(0.15f, 0.15f, 0.17f, 1f), 0.06f);
        _aimLine = MissionRope.Create(transform, new Color(0.3f, 1f, 0.5f, 1f), 0.05f);
        FlMeshBuilder mb = new FlMeshBuilder();
        FlMat glow = new FlMat(255, 255, 255, 0.3f, 0f, 0f, FlMat.Emissive);
        mb.Flat(new Vector3(-1.05f, 0.05f, 0f), 0.18f, 9.8f, 0f, glow);
        mb.Flat(new Vector3(1.05f, 0.05f, 0f), 0.18f, 9.8f, 0f, glow);
        mb.Flat(new Vector3(0f, 0.05f, -4.9f), 2.3f, 0.18f, 0f, glow);
        mb.Flat(new Vector3(0f, 0.05f, 4.9f), 2.3f, 0.18f, 0f, glow);
        Mesh smk = mb.ToMesh("SlotMark");
        _meshes.Add(smk);
        _slotMark = FlEnv.Spawn("SlotMark", Vis, smk, FlEnv.Lit, 3, false).transform;
        Tint(_slotMark.GetComponent<MeshRenderer>(), new Color(0.3f, 1f, 0.45f, 1f), 1.4f);
        _boxIdx = 0;
        NewBox();
        _cam.Fixed = true;
        _cam.FixedFov = 50f;
        Action("DROP", DropBox);
        HideAction();
        _par += Slots.Length * 9f;
    }

    private Vector3 SlotWorld(int i) => Vis.TransformPoint(new Vector3(Slots[i].x, SlotY, Slots[i].y));

    private void NewBox()
    {
        foreach (Transform c in _hang) if (c.name == "Box") Destroy(c.gameObject);
        MeshRenderer box = FlEnv.Spawn("Box", _hang, _boxMesh, FlEnv.Lit, 2, true);
        box.transform.localScale = Vector3.one * BoxScale;
        box.transform.localPosition = Vector3.zero;
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        Color32 col = MissionKit.BoxColors[_boxIdx % MissionKit.BoxColors.Length];
        mpb.SetColor("_Tint", BoxTint(col, _boxIdx));
        box.SetPropertyBlock(mpb);
        _craneState = 0;
        _craneT = 0f;
        _slotMark.localPosition = new Vector3(Slots[_boxIdx].x, SlotY + 0.02f, Slots[_boxIdx].y);
        _slotMark.localRotation = Quaternion.identity;
        _slotMark.gameObject.SetActive(true);
    }

    /// <summary>Konteyner rengi: ayni renkler bile biraz farkli (eski / yeni boya, solma). Ayni kutu icin hep ayni sonuc.</summary>
    private static Color BoxTint(Color32 col, int idx)
    {
        float k = 0.84f + 0.2f * Mathf.Repeat(idx * 0.618034f + 0.21f, 1f);
        float warm = 0.03f * Mathf.Sin(idx * 2.3f);
        return new Color(Mathf.Clamp01(col.r / 255f * k + warm), Mathf.Clamp01(col.g / 255f * k), Mathf.Clamp01(col.b / 255f * k - warm), 1f);
    }

    private void PlaceBox(int slot, float x, int colorIdx)
    {
        MeshRenderer box = FlEnv.Spawn("Box", Vis, _boxMesh, FlEnv.Lit, 2, true);
        box.transform.localScale = Vector3.one * BoxScale;
        box.transform.localPosition = new Vector3(x, SlotY, Slots[slot].y);
        box.transform.localRotation = Quaternion.identity;
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        Color32 col = MissionKit.BoxColors[colorIdx % MissionKit.BoxColors.Length];
        mpb.SetColor("_Tint", BoxTint(col, colorIdx));
        box.SetPropertyBlock(mpb);
    }

    private void DropBox()
    {
        if (_craneState != 1 || _over) return;
        _craneState = 2;
        _craneT = 0f;
        _dropX = _trolley.localPosition.x;
        if (_actionImg != null) _actionImg.gameObject.SetActive(false);
        if (_audio != null) _audio.Beep(600f, 0.08f);
    }

    private void TickContainer(float dt)
    {
        if (_stage == 0) { TickCrane(dt); return; }
        if (_stage == 2) { Gates(); return; }
        if (_stage == 3 && JettyBerth(dt))
        {
            _stage = 4;
            _boat.Frozen = true;
            Finish(true, "CARGO DELIVERED");
        }
    }

    private void TickCrane(float dt)
    {
        _craneT += dt;
        Vector3 slot = SlotWorld(_boxIdx);
        _craneZ = Mathf.MoveTowards(_craneZ, slot.z, dt * 12f);
        _crane.position = new Vector3(SeHarbor.QuayX + 4f, SeHarbor.QuayTop, _craneZ);
        float shipLocal = slot.x - _crane.position.x;          // vincin yerel x'inde yuva
        float hangY = 17f;
        Vector3 tl = _trolley.localPosition;
        switch (_craneState)
        {
            case 0:     // rihtimdan kaldir, gemi uzerine tasi
            {
                float k = Mathf.Clamp01(_craneT / 2.2f);
                tl.x = Mathf.Lerp(12f, shipLocal + 6f, CareerKit.EaseInOut(k));
                if (k >= 1f && Mathf.Abs(_craneZ - slot.z) < 0.1f) { _craneState = 1; _craneT = 0f; _swingPhase = 0f; if (_actionImg != null) _actionImg.gameObject.SetActive(true); }
                break;
            }
            case 1:     // salinim: dokunma zamanlamasi
            {
                float w = 1.0f + _boxIdx * 0.16f;
                _swingPhase += dt * w;
                tl.x = shipLocal + Mathf.Cos(_swingPhase) * 6f;
                break;
            }
            case 2:     // indir
            {
                tl.x = _dropX;
                float k = Mathf.Clamp01(_craneT / 1.1f);
                Vector3 local = Vis.InverseTransformPoint(_crane.TransformPoint(new Vector3(_dropX, 0f, 0f)));
                float err = Mathf.Abs(local.x - Slots[_boxIdx].x);
                float bottom = SlotY + Vis.position.y;
                hangY = Mathf.Lerp(17f, err <= 2.2f ? bottom : bottom + 3f, CareerKit.EaseInOut(k));
                if (k >= 1f) LandBox(local.x, err);
                break;
            }
        }
        _trolley.localPosition = tl;
        Vector3 top = _trolley.position + Vector3.down * 1.4f;
        _hang.position = new Vector3(top.x, _craneState == 2 ? hangY : 17f, top.z);
        _hang.rotation = Quaternion.Euler(0f, Vis.eulerAngles.y, Mathf.Sin(Time.time * 1.3f) * (_craneState == 1 ? 1.5f : 0.4f));
        _cable.Set(top, _hang.position + Vector3.up * (2.6f * BoxScale + 0.4f));
        if (_aimLine != null)
        {
            _aimLine.gameObject.SetActive(_craneState == 1);
            _aimLine.Set(_hang.position, new Vector3(_hang.position.x, Vis.position.y + SlotY, _hang.position.z));
        }
        _cam.FixedPos = new Vector3(SeHarbor.QuayX + 38f, 34f, _craneZ - 42f);
        _cam.FixedLook = new Vector3(slot.x, 9f, _craneZ);
        _phaseText = _craneState == 1 ? "Tap DROP when the container is over the GREEN slot  (" + (_boxIdx + 1) + " / " + Slots.Length + ")"
            : "Crane moving...  container " + (_boxIdx + 1) + " / " + Slots.Length;
        _markerTarget = null;
    }

    private void LandBox(float localX, float err)
    {
        if (err > 2.2f)
        {
            _boxMisses++;
            _hud.Big("MISSED THE SLOT", Pick("Swing it back and try again", "Watch the green line this time"), FlUiKit.Amber, 1.6f);
            _craneState = 1;
            _craneT = 0f;
            if (_actionImg != null) _actionImg.gameObject.SetActive(true);
            return;
        }
        int pts = err <= 0.5f ? 100 : err <= 1.2f ? 75 : 50;
        _boxScoreSum += pts;
        PlaceBox(_boxIdx, Mathf.Lerp(Slots[_boxIdx].x, localX, 0.5f), _boxIdx);
        string grade = pts >= 100 ? Pick("SPOT ON!", "DEAD CENTER!") : pts >= 75 ? Pick("NICE STACK", "TIGHT FIT") : Pick("IT'LL HOLD", "A BIT OFF");
        _hud.Big(grade, Mathf.RoundToInt(err * 100f) / 100f + " m off", pts >= 75 ? FlUiKit.Green : Color.white, 1.4f);
        if (_audio != null) _audio.Thud(0.35f);
        _cam.Impulse(0.25f);
        _boxIdx++;
        if (_boxIdx >= Slots.Length)
        {
            _craneState = 3;
            foreach (Transform c in _hang) c.gameObject.SetActive(false);
            _cable.gameObject.SetActive(false);
            _aimLine.gameObject.SetActive(false);
            _slotMark.gameObject.SetActive(false);
            StartCastOff(true);
        }
        else NewBox();
    }

    /// <summary>Halatlari coz -> limandan cik -> bogazi gec.</summary>
    private void StartCastOff(bool showButton)
    {
        _stage = 1;
        _hud.Big(_m.Preloaded ? "STORM WARNING" : "ALL LOADED!", "Tap CAST OFF and take her out of the harbor", FlUiKit.Green, 2.8f);
        Action("CAST\nOFF", () =>
        {
            if (_stage != 1) return;
            HideAction();
            _boat.Frozen = false;
            _cam.Fixed = false;
            _stage = 2;
            Vector3 p = _boat.transform.position;
            AddRoute(p, new[] { P(-3420f, p.z < -1200f ? -1360f : -1100f), SeHarbor.Entrance });
            _gateIdx = 0;
            RefreshGates();
            if (_audio != null) _audio.Horn(1.4f);
            Radio("PORT CONTROL", "Marmara Trader, clear to leave. Slow in the basin, she takes a while to stop.", Color.white);
        });
        _phaseText = showButton ? "Tap CAST OFF to leave the quay" : "Storm coming, tap CAST OFF";
        _markerTarget = null;
    }

    // ================================================================== S07 / S11 FERRY
    private void SetupFerry()
    {
        EnsureJetty();
        _boat.Frozen = true;
        int[] kinds = _m.Cars >= 10 ? new[] { 2, 0, 1, 0, 2, 1, 0, 2, 0, 1 } : new[] { 0, 0, 1, 2, 0, 1, 0, 2 };
        float[] wt = { 1.4f, 2.6f, 7.5f };
        for (int i = 0; i < kinds.Length; i++)
        {
            // ayni renk bile birebir ayni olmasin: hafif ton / parlaklik farki
            Color32 baseCol = SeMeshes.CarColors[(i * 3 + 1) % SeMeshes.CarColors.Length];
            float k = Random.Range(0.86f, 1.04f);
            Color32 carCol = new Color32((byte)Mathf.Clamp(baseCol.r * k, 0f, 255f), (byte)Mathf.Clamp(baseCol.g * k, 0f, 255f), (byte)Mathf.Clamp(baseCol.b * k, 0f, 255f), 255);
            Mesh vm = SeMeshes.Vehicle(kinds[i], carCol);
            _meshes.Add(vm);
            MeshRenderer r = FlEnv.Spawn("Vehicle", transform, vm, FlEnv.LitTwoSided, 2, true);
            r.transform.SetPositionAndRotation(new Vector3(SeHarbor.QuayX + 9f + (i % 2) * 4f, SeHarbor.QuayTop, -938f + (i / 2) * 10f), Quaternion.Euler(0f, 180f, 0f));
            _cars.Add(new Car { T = r.transform, Kind = kinds[i], Weight = wt[kinds[i]] });
        }
        for (int l = 0; l < 4; l++) _laneFill[l] = 8f;
        // rihtimdan feribot kicina gecis koprusu
        FlMeshBuilder lb = new FlMeshBuilder();
        lb.Box(new Vector3(-7f, 2.55f, 0f), new Vector3(16f, 0.5f, 7f), new FlMat(120, 124, 130, 0.7f, 0.4f), 0f, new FlMat(90, 94, 100, 0.8f, 0.3f));
        lb.Flat(new Vector3(-7f, 3.06f, -3.2f), 16f, 0.25f, 0f, new FlMat(250, 200, 40, 0.6f));
        lb.Flat(new Vector3(-7f, 3.06f, 3.2f), 16f, 0.25f, 0f, new FlMat(250, 200, 40, 0.6f));
        Mesh lm = lb.ToMesh("LinkSpan");
        _meshes.Add(lm);
        MeshRenderer link = FlEnv.Spawn("LinkSpan", transform, lm, FlEnv.Lit, 1, true);
        link.transform.position = new Vector3(SeHarbor.QuayX, 0f, Vis.TransformPoint(new Vector3(0f, 0f, -31.5f)).z);
        _carIdx = 0;
        _cam.Fixed = true;
        _cam.FixedPos = new Vector3(SeHarbor.QuayX + 34f, 34f, -905f);
        _cam.FixedLook = _boat.transform.position + Vector3.up * 3f + Vector3.forward * 12f;
        _cam.FixedFov = 52f;
        _par += _cars.Count * 6f;
        OfferLanes();
    }

    private float Heel() => _moment * 0.085f;

    private void OfferLanes()
    {
        _taps.Clear();
        if (_carIdx >= _cars.Count) return;
        Car c = _cars[_carIdx];
        float len = SeMeshes.VehicleLength(c.Kind);
        int offered = 0;
        for (int l = 0; l < 4; l++)
        {
            if (_laneFill[l] - len < -25f) continue;
            float heel = (_moment + c.Weight * LaneX[l]) * 0.085f;
            Color col = Mathf.Abs(heel) < 1f ? new Color(0.3f, 1f, 0.45f, 0.95f) : Mathf.Abs(heel) < 2.5f ? new Color(1f, 0.8f, 0.2f, 0.95f) : new Color(1f, 0.35f, 0.3f, 0.95f);
            int lane = l;
            _taps.Add("LANE " + (l + 1), Vis, new Vector3(LaneX[l], 5.2f, _laneFill[l] - len * 0.5f), () => LoadCar(lane), col);
            offered++;
        }
        if (offered == 0) { _carIdx = _cars.Count; StartFerryCastOff(); }
    }

    private void LoadCar(int lane)
    {
        if (_carMoving || _carIdx >= _cars.Count) return;
        _taps.Clear();
        Car c = _cars[_carIdx];
        float len = SeMeshes.VehicleLength(c.Kind);
        float zc = _laneFill[lane] - len * 0.5f;
        _laneFill[lane] -= len + 1.2f;
        _moment += c.Weight * LaneX[lane];
        c.Lane = lane;
        Transform v = Vis;
        Vector3 linkZ = v.TransformPoint(new Vector3(0f, 0f, -31.5f));
        List<Vector3> path = new List<Vector3>
        {
            c.T.position,
            new Vector3(SeHarbor.QuayX + 5f, SeHarbor.QuayTop, linkZ.z),
            new Vector3(SeHarbor.QuayX - 8f, 3.05f, linkZ.z),
            v.TransformPoint(new Vector3(LaneX[lane] * 0.4f, 4.4f, -27f)),
            v.TransformPoint(new Vector3(LaneX[lane], 4.4f, -22f)),
            v.TransformPoint(new Vector3(LaneX[lane], 4.4f, zc))
        };
        _carMoving = true;
        Car cc = c;
        float lx = LaneX[lane];
        SeMover.Drive(c.T, path, 8f, 0f, transform, v, false, () =>
        {
            // insan park eder: hafif yamuk, tam cizgide degil
            cc.T.localPosition = new Vector3(lx + Random.Range(-0.14f, 0.14f), 4.4f, zc + Random.Range(-0.2f, 0.2f));
            cc.T.localRotation = Quaternion.Euler(0f, Random.Range(-1.6f, 1.6f), 0f);
            _carMoving = false;
            if (_audio != null) _audio.Thud(0.15f + cc.Weight * 0.04f);
            _carIdx++;
            if (_carIdx >= _cars.Count) StartFerryCastOff();
            else OfferLanes();
        });
        _cam.Impulse(0.05f);
    }

    private void StartFerryCastOff()
    {
        _taps.Clear();
        _stage = 1;
        float heel = Mathf.Abs(Heel());
        _hud.Big("ALL VEHICLES ON BOARD", heel < 1f ? "Perfectly balanced!" : "List " + heel.ToString("0.0") + "°, she will lean a little", heel < 1f ? FlUiKit.Green : FlUiKit.Amber, 2.8f);
        Action("RAMP UP\nCAST OFF", () =>
        {
            if (_stage != 1) return;
            HideAction();
            _boat.Frozen = false;
            _cam.Fixed = false;
            _stage = 2;
            AddRoute(_boat.transform.position, new[] { P(-3420f, -1100f), SeHarbor.Entrance });
            _gateIdx = 0;
            RefreshGates();
            if (_audio != null) _audio.Horn(1.6f);
            Radio("PORT CONTROL", "Sultanahmet, clear to depart. Paşalimanı pier is expecting you.", Color.white);
        });
    }

    private void TickFerry(float dt)
    {
        switch (_stage)
        {
            case 0:
            {
                Car c = _carIdx < _cars.Count ? _cars[_carIdx] : null;
                float h = Heel();
                string list = "LIST " + Mathf.Abs(h).ToString("0.0") + "° " + (h > 0.15f ? "STARBOARD" : h < -0.15f ? "PORT" : "LEVEL");
                string next = c == null ? "" : "   |   NEXT: " + (c.Kind == 0 ? "CAR" : c.Kind == 1 ? "VAN" : "TRUCK") + " " + c.Weight.ToString("0.0") + " t";
                _phaseText = (_carMoving ? "Driving on board...   " : "Tap a LANE, green keeps her level   ") + list + next;
                _markerTarget = null;
                break;
            }
            case 1:
                _phaseText = "Tap RAMP UP / CAST OFF";
                _markerTarget = null;
                break;
            case 2:
                Gates();
                break;
            case 3:
                if (JettyBerth(dt))
                {
                    _stage = 4;
                    _boat.Frozen = true;
                    _hud.Big("RAMP DOWN", "Vehicles are driving off", FlUiKit.Green, 2.4f);
                    UnloadCars();
                }
                break;
            case 4:
                _phaseText = "Unloading  " + _unloaded + " / " + _cars.Count;
                _markerTarget = null;
                if (_unloaded >= _cars.Count) Finish(true, "CROSSING COMPLETE");
                break;
        }
    }

    private void UnloadCars()
    {
        Transform v = Vis;
        float endZ = Vector3.Distance(v.TransformPoint(new Vector3(0f, 0f, 29f)), _jetty.Head) < Vector3.Distance(v.TransformPoint(new Vector3(0f, 0f, -29f)), _jetty.Head) ? 29f : -29f;
        _unloaded = 0;
        // kapiya en yakin araclar once iner (yalniz gemiye yuklenmis olanlar)
        List<Car> order = _cars.FindAll(x => x.Lane >= 0);
        _unloaded = _cars.Count - order.Count;
        order.Sort((a, b) => Mathf.Abs(endZ - b.T.localPosition.z).CompareTo(Mathf.Abs(endZ - a.T.localPosition.z)));
        order.Reverse();
        for (int i = 0; i < order.Count; i++)
        {
            Car c = order[i];
            float lx = c.T.localPosition.x;
            List<Vector3> path = new List<Vector3>
            {
                c.T.position,
                v.TransformPoint(new Vector3(lx, 4.4f, endZ * 0.85f)),
                v.TransformPoint(new Vector3(0f, 4.4f, endZ)),
                _jetty.DeckPoint(0f),
                _jetty.DeckPoint(0.9f, (i % 2 == 0 ? 1.8f : -1.8f))
            };
            SeMover.Drive(c.T, path, 7.5f, 0.4f + i * 1.1f, transform, null, true, () => _unloaded++);
        }
    }

    // ================================================================== S08 TUG TOW
    private void SetupTow()
    {
        Vector3 side = Vector3.Cross(Vector3.up, SeHarbor.ChannelDir).normalized;
        Vector3 pos = SafeRoute(_m.Start, new[] { E(800f) - side * 220f })[0];
        GameObject go = new GameObject("Sailboat");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(pos.x, 0f, pos.z);
        FlModel m = FlModel.Load("Sea/Models/n_sailyacht", false);
        float bow = 6f;
        if (m != null)
        {
            MeshRenderer r = FlEnv.Spawn("Hull", go.transform, m.Mesh, FlEnv.LitTwoSided, 2, true);
            r.transform.localPosition = new Vector3(0f, -Mathf.Clamp(m.Mesh.bounds.size.z * 0.03f, 0.25f, 1f), 0f);
            bow = m.Mesh.bounds.max.z * 0.92f;
        }
        _towed = go.AddComponent<SeTowed>();
        _towed.Bow = bow;
        _towed.Init(YawOf(SeHarbor.ChannelDir) + 70f);
        GameObject hook = new GameObject("TowHook");
        hook.transform.SetParent(Vis, false);
        hook.transform.localPosition = new Vector3(0f, 3f, -6.2f);
        _hook = hook.transform;
        _towed.Tug = _hook;
        _towRope = MissionRope.Create(transform, new Color(0.95f, 0.85f, 0.4f, 1f), 0.09f);
        _towRope.gameObject.SetActive(false);
        _towDest = P(SeHarbor.QuayX - 95f, -1200f);
        FlMeshBuilder b = new FlMeshBuilder();
        b.Torus(Vector3.zero, Quaternion.identity, 26f, 0.5f, 48, 6, new FlMat(255, 255, 255, 0.3f, 0f, 0f, FlMat.Emissive));
        Mesh rm = b.ToMesh("TowDest");
        _meshes.Add(rm);
        MeshRenderer ring = FlEnv.Spawn("TowDest", transform, rm, FlEnv.Lit, 2, false);
        ring.transform.position = _towDest + Vector3.up * 0.2f;
        Tint(ring, new Color(1f, 0.85f, 0.25f, 1f), 1.2f);
        _par = Vector3.Distance(_m.Start, pos) / (_boat.Spec.MaxKn / SeBoat.Kn * 0.7f) + Vector3.Distance(pos, _towDest) / (7f / SeBoat.Kn) + 60f;
        _phaseText = "Head out to the drifting sailboat";
    }

    private void TickTow(float dt)
    {
        if (_towRope.gameObject.activeSelf) _towRope.Set(_hook.position, _towed.BowPoint);
        float kn = Kn;
        float dHook = Vector3.Distance(_hook.position, _towed.BowPoint);
        if (!_towed.Attached)
        {
            _markerTarget = _towed.transform.position + Vector3.up * 4f;
            _markerLabel = Mathf.RoundToInt(Vector3.Distance(_boat.transform.position, _towed.transform.position)) + " m";
            bool inRange = dHook < 24f && kn < 3.5f;
            if (inRange && !_towTap)
            {
                _towTap = true;
                _taps.Add("PASS TOWLINE", _towed.transform, Vector3.up * 5f, AttachTow, new Color(1f, 0.75f, 0.15f, 0.95f));
            }
            else if (!inRange && _towTap) { _taps.Clear(); _towTap = false; }
            _phaseText = inRange ? "Tap PASS TOWLINE" : dHook < 70f ? "Back your stern up to its bow, slowly (under 3.5 kn)" : "Head out to the drifting sailboat";
            return;
        }
        float dDest = Vector3.Distance(_towed.transform.position, _towDest);
        _markerTarget = _towDest + Vector3.up * 3f;
        _markerLabel = Mathf.RoundToInt(dDest) + " m";
        if (kn > 8.5f)
        {
            _towed.Attached = false;
            _towRope.gameObject.SetActive(false);
            _boat.ExtraDrag = 0f;
            _snaps++;
            _towTap = false;
            _releaseTap = false;
            _taps.Clear();
            _cam.Impulse(0.6f);
            GameSettings.Vibrate();
            Radio("BOSUN", "Line's gone! Too fast, skipper. Ease off and pass a new one.", FlUiKit.Red);
            return;
        }
        bool there = dDest < 28f && kn < 2f;
        if (there && !_releaseTap)
        {
            _releaseTap = true;
            _taps.Add("RELEASE LINE", _towed.transform, Vector3.up * 5f, () =>
            {
                _towed.Attached = false;
                _towRope.gameObject.SetActive(false);
                _boat.ExtraDrag = 0f;
                Finish(true, "TOW COMPLETE");
            }, new Color(0.3f, 1f, 0.45f, 0.95f));
        }
        else if (!there && _releaseTap) { _taps.Clear(); _releaseTap = false; }
        _phaseText = there ? "Tap RELEASE LINE" : "Tow it to the yellow circle  •  " + kn.ToString("0.0") + " / 8 kn";
    }

    private void AttachTow()
    {
        _towed.Attached = true;
        _towed.RopeLen = Mathf.Clamp(Vector3.Distance(_hook.position, _towed.BowPoint), 14f, 28f);
        _towRope.gameObject.SetActive(true);
        _boat.ExtraDrag = 0.3f;
        _towTap = false;
        Radio("BOSUN", "Line's fast. Nice and easy now, eight knots max.", FlUiKit.Green);
        if (_audio != null) _audio.Horn(0.6f);
    }

    // ================================================================== S10 VIP CHARTER
    private readonly List<Transform> _guestsAboard = new List<Transform>();

    /// <summary>
    /// VIP kiralama: gorevin kendi yati (AURORA, 16 m; secili tekne ne olursa olsun) marinanin rihtimina, ilk iki
    /// iskelenin arasina yan yanasmis bekler (sigar, iskeleye degmez). Pasarel inik; dort misafir kordondan yuruyup
    /// pasarelden yata biner ve kic guvertede kalir. Hepsi binince pasarel kalkar, yat yola cikar.
    /// </summary>
    private void SetupCharter()
    {
        EnsureJetty();
        const float z = -325f;
        float half = _boat.Beam * 0.5f;
        _boat.Place(new Vector3(SeHarbor.QuayX - 2.55f - half, 0f, z), 0f);
        _boat.Frozen = true;
        _charterCorridor = z;
        Vector3 bp = _boat.transform.position, rt = _boat.Right, fw = _boat.Forward;
        float deckY = 1.33f - _boat.Draft;
        _gangYacht = bp + rt * (half - 0.2f) - fw * 5f + Vector3.up * deckY;
        _gangQuay = new Vector3(SeHarbor.QuayX + 0.4f, SeHarbor.QuayTop + 0.05f, _gangYacht.z);
        Mesh gm = SeMeshes.Gangway();
        _meshes.Add(gm);
        _gangway = FlEnv.Spawn("Gangway", transform, gm, FlEnv.Lit, 2, true).transform;
        Vector3 gd = _gangQuay - _gangYacht;
        _gangway.SetPositionAndRotation(_gangYacht, Quaternion.LookRotation(gd.normalized));
        _gangway.localScale = new Vector3(1f, 1f, gd.magnitude);

        // misafirler: kordondan rihtim kenarina, pasarelden yata, kic guvertedeki yerlerine
        Vector3[] spots = { new Vector3(0.3f, 0f, -5.05f), new Vector3(-0.3f, 0f, -5.05f), new Vector3(0.45f, 0f, -7.2f), new Vector3(-0.45f, 0f, -7.2f) };
        _paxCount = spots.Length;
        _paxIn = 0;
        _guestsAboard.Clear();
        for (int i = 0; i < _paxCount; i++)
        {
            Vector3 start = new Vector3(SeHarbor.QuayX + 9f + (i % 2) * 1.1f, SeHarbor.QuayTop, z - 9f - i * 1.6f);
            Transform p = Walker(start, 270f, i + 21);
            Vector3 spot = bp + rt * spots[i].x + fw * spots[i].z + Vector3.up * deckY;
            List<Vector3> path = new List<Vector3>
            {
                start, new Vector3(SeHarbor.QuayX + 2.4f, SeHarbor.QuayTop, _gangQuay.z - 1.4f), _gangQuay + Vector3.right * 0.7f,
                _gangQuay, _gangYacht, _gangYacht - rt * 0.6f, spot
            };
            Transform pp = p;
            MissionWalker.Walk(p, path, Random.Range(1.3f, 1.6f), 0.5f + i * 1.1f, false, () =>
            {
                pp.SetParent(Vis, true);
                pp.rotation = Quaternion.LookRotation(_boat.Forward);
                _guestsAboard.Add(pp);
                _paxIn++;
                if (_audio != null) _audio.Beep(1300f, 0.03f);
            });
        }
        _cam.Fixed = true;
        _cam.FixedPos = bp + new Vector3(-19f, 9f, -23f);
        _cam.FixedLook = new Vector3(SeHarbor.QuayX + 1f, 1.2f, z - 4f);
        _cam.FixedFov = 46f;
        _par += 60f;
        _phaseText = "Your VIP guests are walking down the pontoon...";
    }

    private IEnumerator LiftGangway()
    {
        Transform g = _gangway;
        _gangway = null;
        if (g == null) yield break;
        Vector3 s0 = g.localScale;
        float k = 0f;
        while (k < 1f && g != null)
        {
            k += Time.deltaTime / 0.8f;
            g.localScale = new Vector3(s0.x, s0.y, s0.z * (1f - Mathf.Clamp01(k)));
            yield return null;
        }
        if (g != null) Destroy(g.gameObject);
    }

    private float _charterCorridor;

    private void TickCharter(float dt)
    {
        switch (_stage)
        {
            case 0:
                _phaseText = "Guests boarding  " + _paxIn + " / " + _paxCount;
                _markerTarget = null;
                if (_paxIn >= _paxCount)
                {
                    _stage = 1;
                    StartCoroutine(LiftGangway());
                    _boat.Frozen = false;
                    _cam.Fixed = false;
                    AddRoute(_boat.transform.position, new[] { P(-3175f, _charterCorridor), P(-3600f, -1180f), SeHarbor.Entrance });
                    _gateIdx = 0;
                    RefreshGates();
                    Radio("MARINA", "All aboard. Reverse out gently, ten knots in the marina please.", FlUiKit.Green);
                }
                break;
            case 1:
            case 2:
                Gates();
                break;
            case 3:
                if (JettyBerth(dt))
                {
                    _stage = 4;
                    _boat.Frozen = true;
                    _paxIn = 0;
                    for (int i = 0; i < _paxCount; i++)
                    {
                        // gemideki misafirler inip iskelede yururler
                        Transform p = i < _guestsAboard.Count ? _guestsAboard[i] : null;
                        if (p != null) p.SetParent(transform, true);
                        else p = Walker(_boat.transform.position + Vector3.up * 0.8f, 0f, i + 21);
                        List<Vector3> path = new List<Vector3> { p.position, _jetty.DeckPoint(0f, (i - 1.5f) * 0.9f), _jetty.DeckPoint(0.85f, (i - 1.5f) * 0.9f) };
                        MissionWalker.Walk(p, path, Random.Range(1.2f, 1.7f), 0.3f + i * 0.7f + Random.Range(0f, 0.3f), true, () => _paxIn++);
                    }
                    _guestsAboard.Clear();
                    _hud.Big("WELCOME TO PAŞALİMANI", Pick("Your guests are going ashore", "Smooth trip. Your guests look happy."), FlUiKit.Green, 2.6f);
                }
                break;
            case 4:
                _phaseText = "Guests going ashore  " + _paxIn + " / " + _paxCount;
                _markerTarget = null;
                if (_paxIn >= _paxCount) Finish(true, "CHARTER COMPLETE");
                break;
        }
    }
}
