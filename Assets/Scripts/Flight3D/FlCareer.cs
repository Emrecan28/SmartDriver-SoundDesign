using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// SKY CAREER gorevleri (FlightGame3D'nin ikinci yarisi): pushback + taksi, apron otobusu, ses hizi,
/// kargo atma, it dalasi egitimi, motor arizasiyla inis, onleme (fuze / flare). Ortak donguye
/// CareerBoot / SetupCareer / CareerControls / CareerTick / CareerPhase / CareerScore kancalariyla baglanir.
/// </summary>
public sealed partial class FlightGame3D
{
    private string _failTitle, _failText;
    private FlSonic _sonic;
    private MissionTaps _taps;
    private float _missionT;
    private Image _actionImg;
    private TextMeshProUGUI _actionText;

    // ---- taksi
    private readonly List<Vector3> _route = new List<Vector3>();
    private readonly List<MeshRenderer> _arrows = new List<MeshRenderer>();
    private int _routeIdx, _holdIdx, _taxiStage;
    private Transform _tug;
    private float _pushS, _overspeedT, _offPaveT, _holdWait, _holdErr = -1f, _taxiStartT, _taxiTime, _tugAway = -1f;
    private bool _incursion;
    private const float PushStraight = 15f, PushR = 40f;
    private static readonly Vector3 GateCg = new Vector3(410f, 0f, -120f);

    // ---- otobus
    private FlBus _bus;
    private int _busStage, _paxIn, _busBumps, _busPlaneHits;
    private Vector3 _busZone, _stairsBottom, _planeDoor, _bridgeRot, _cabBack;
    private readonly List<Bounds> _bridgeSolids = new List<Bounds>();
    private float _parkT, _driveStart, _driveTime, _parkErr;
    private MeshRenderer _zoneMark;
    private const int PaxCount = 10;

    // ---- kargo atma
    private sealed class DropZone
    {
        public Vector3 P;
        public MeshRenderer R;
        public int Score = -1;
        public float Dist = -1f;
        public float SmokeT;
    }
    private readonly List<DropZone> _zones = new List<DropZone>();
    private readonly List<FlPallet> _pallets = new List<FlPallet>();
    private int _palletsLeft;
    private MeshRenderer _ccip;
    private Mesh _palletMesh, _chuteMesh;
    private FlFx _smokeFx;
    private float _endT = -1f;

    // ---- ses hizi
    private readonly HashSet<int> _superGates = new HashSet<int>();
    private int _slowGate = -1, _superOk, _superMiss, _lastGateIdx, _lastHits;
    private bool _slowOk;

    // ---- savas
    private FlCombat _combat;
    private TextMeshProUGUI _misText, _flrText;
    private Image _fireImg;
    private float _timeLimit;

    // ---- motor arizasi
    private bool _enginesOut;
    private FlEngineFire _engineFire;

    // ================================================================== kancalar
    private void CareerBoot()
    {
        _taps = MissionTaps.Create(transform, _cam.Cam);
        if (_plane.Frame.Fighter)
        {
            _sonic = FlSonic.Attach(_plane, _cam, _hud);
            _hud.ShowMach = true;
        }
    }

    private void CareerStarted()
    {
        _missionT = 0f;
        switch (_m.Kind)
        {
            case Kind.Taxi: StartCoroutine(RadioLater(4.4f, "GROUND", "Sky One, ground. Call me when you're ready to push.", Color.white)); break;
            case Kind.Bus: StartCoroutine(RadioLater(4.4f, "APRON", "Bus four, your passengers are coming out now.", Color.white)); break;
            case Kind.Supersonic: StartCoroutine(RadioLater(4.4f, "CONTROL", "Viper One, the sector is clear. Cleared supersonic.", Color.white)); break;
            case Kind.Airdrop: StartCoroutine(RadioLater(4.4f, "LOADMASTER", "Ramp's open, pallets are ready. Your call, captain.", Color.white)); break;
            case Kind.Dogfight: StartCoroutine(RadioLater(4.4f, "RANGE", "Viper One, five drones are up. Hot range, cleared to fire.", Color.white)); break;
            case Kind.Intercept: StartCoroutine(RadioLater(4.4f, "CONTROL", "Viper One, three bandits, north, high. Weapons free.", FlUiKit.Amber)); break;
        }
    }

    private bool SetupCareer()
    {
        switch (_m.Kind)
        {
            case Kind.Taxi: SetupTaxi(); return true;
            case Kind.Bus: SetupBus(); return true;
            case Kind.Supersonic: SetupSupersonic(); return true;
            case Kind.Airdrop: SetupAirdrop(); return true;
            case Kind.Dogfight:
            case Kind.Intercept: SetupCombat(); return true;
            case Kind.Deadstick: SetupDeadstick(); return true;
        }
        return false;
    }

    private void CareerControls(ref FlControls c)
    {
        if (_m.Kind == Kind.Deadstick && _enginesOut) { c.Throttle = 0f; c.Reverse = false; }
        if (_m.Kind == Kind.Bus) { c.Throttle = 0f; c.Brake = true; }
        if (_m.Kind == Kind.Taxi && _taxiStage <= 1) { c.Throttle = 0f; }
    }

    private void CareerTick()
    {
        float dt = Time.deltaTime;
        if (!_over) _missionT += dt;
        switch (_m.Kind)
        {
            case Kind.Taxi: TickTaxi(dt); break;
            case Kind.Bus: TickBus(dt); break;
            case Kind.Supersonic: TickSupersonic(); break;
            case Kind.Airdrop: TickAirdrop(dt); break;
            case Kind.Dogfight:
            case Kind.Intercept: TickCombat(); break;
            case Kind.Deadstick: TickDeadstick(); break;
        }
    }

    /// <summary>Ozel gorev turlerinde hedef yazisi + isaretci. true = islendi.</summary>
    private bool CareerPhase()
    {
        switch (_m.Kind)
        {
            case Kind.Taxi: PhaseTaxi(); return true;
            case Kind.Bus: PhaseBus(); return true;
            case Kind.Supersonic: PhaseSupersonic(); return true;
            case Kind.Airdrop: PhaseAirdrop(); return true;
            case Kind.Dogfight:
            case Kind.Intercept: PhaseCombat(); return true;
        }
        return false;
    }

    private string CareerStatus()
    {
        switch (_m.Kind)
        {
            case Kind.Taxi:
                if (_taxiStage >= 2 && _taxiStage <= 4) return "TAXI  |  GS " + Mathf.RoundToInt(GroundKt()) + " KT  (MAX 30)";
                return null;
            case Kind.Bus:
                return "APRON BUS  |  " + Clock(_busStage >= 1 ? (_busStage == 1 ? _missionT - _driveStart : _driveTime) : 0f) + "  |  BUMPS " + _busBumps;
            case Kind.Airdrop:
                return "PALLETS " + _palletsLeft + "  |  ON TARGET " + ZonesDone() + " / " + _zones.Count + "  |  AGL " + Mathf.RoundToInt(_plane.RadioAlt * FlAircraft.Ft) + " FT";
            case Kind.Supersonic:
                return "MACH " + _plane.Mach.ToString("0.00") + "  |  MAX " + (_sonic != null ? _sonic.MaxMach : _plane.Mach).ToString("0.00") + "  |  ALT " + Mathf.RoundToInt(_plane.transform.position.y * FlAircraft.Ft / 100f) * 100 + " FT";
            case Kind.Dogfight:
            case Kind.Intercept:
                if (_combat == null) return null;
                string s = "KILLS " + _combat.Kills + " / " + _combat.Targets.Count + "  |  TIME " + Clock(Mathf.Max(0f, _timeLimit - _missionT));
                if (_m.Kind == Kind.Intercept) s += "  |  MSL " + _combat.MissilesLeft + "  FLR " + _combat.FlaresLeft;
                return s;
            case Kind.Deadstick:
                if (!_enginesOut) return null;
                return "ENGINES OUT  |  FLAPS " + _plane.Frame.FlapNames[_plane.Flaps] + "  |  GEAR " + (_plane.GearPos > 0.98f ? "DN" : _plane.GearPos < 0.02f ? "UP" : "--");
        }
        return null;
    }

    private void CareerEnded()
    {
        if (_combat != null) _combat.SetVisible(false);
        if (_actionImg != null) _actionImg.gameObject.SetActive(false);
        if (_taps != null) _taps.Clear();
        if (_bus != null) _bus.Frozen = true;
        if (_ccip != null) _ccip.gameObject.SetActive(false);
    }

    private void CareerScore(List<string> lines, ref float s, ref float max)
    {
        switch (_m.Kind)
        {
            case Kind.Taxi:
            {
                float q = 50f;
                q -= Mathf.Min(20f, _overspeedT * 4f);
                q -= Mathf.Min(20f, _offPaveT * 3f);
                if (_incursion) q -= 15f;
                q -= _holdErr < 0f ? 10f : _holdErr <= 4f ? 0f : _holdErr <= 9f ? 4f : 8f;
                if (_taxiTime > 0f && _taxiTime < 150f) q += 0f; else q -= 5f;
                s += Mathf.Max(0f, q); max += 50f;
                lines.Add("Taxi time  " + Clock(_taxiTime));
                lines.Add("Over 30 kt  " + _overspeedT.ToString("0.0") + " s   |   Off taxiway  " + _offPaveT.ToString("0.0") + " s");
                lines.Add(_incursion ? "Runway incursion!" : "Hold short  " + (_holdErr < 0f ? "-" : _holdErr.ToString("0.0") + " m"));
                break;
            }
            case Kind.Bus:
            {
                float t = Mathf.Clamp01(1f - (_driveTime - 45f) / 110f) * 40f;
                float b = Mathf.Max(0f, 30f - _busBumps * 8f - _busPlaneHits * 12f);
                float p = Mathf.Clamp01(1f - _parkErr / 3f) * 30f;
                s += t + b + p; max += 100f;
                lines.Add("Passengers  " + PaxCount + " / " + PaxCount);
                lines.Add("Drive time  " + Clock(_driveTime));
                lines.Add("Bumps  " + _busBumps + (_busPlaneHits > 0 ? "  (aircraft " + _busPlaneHits + ")" : ""));
                lines.Add("Parking  " + _parkErr.ToString("0.0") + " m from the mark");
                break;
            }
            case Kind.Supersonic:
            {
                float mm = _sonic != null ? _sonic.MaxMach : 0f;
                s += _superOk * 15f + (_slowOk ? 10f : 0f) + Mathf.Clamp01((mm - 1f) / 0.3f) * 20f;
                max += 60f;
                lines.Add("Supersonic gates  " + _superOk + " / " + _superGates.Count);
                lines.Add("Top speed  MACH " + mm.ToString("0.00") + (_sonic != null && _sonic.Booms > 0 ? "   |   SONIC BOOM!" : ""));
                lines.Add(_slowOk ? "Slowed down for the last gate" : "Too fast at the last gate");
                break;
            }
            case Kind.Airdrop:
            {
                int sum = 0;
                for (int i = 0; i < _zones.Count; i++)
                {
                    DropZone z = _zones[i];
                    sum += Mathf.Max(0, z.Score);
                    lines.Add("Zone " + (i + 1) + "  " + (z.Score < 0 ? "-" : DropGrade(z.Score) + "  " + Mathf.RoundToInt(z.Dist) + " m"));
                }
                s += sum; max += _zones.Count * 100f;
                break;
            }
            case Kind.Dogfight:
            case Kind.Intercept:
            {
                if (_combat == null) break;
                float k = _combat.Targets.Count > 0 ? _combat.Kills / (float)_combat.Targets.Count : 0f;
                float acc = _combat.Shots > 0 ? _combat.Hits / (float)_combat.Shots : 0f;
                float timeLeft = Mathf.Clamp01((_timeLimit - _missionT) / (_timeLimit * 0.5f));
                s += k * 60f + Mathf.Clamp01(acc / 0.2f) * (_m.Kind == Kind.Dogfight ? 20f : 10f) + timeLeft * 20f;
                if (_m.Kind == Kind.Intercept) s += Mathf.Min(10f, _combat.MissilesDefeated * 5f);
                max += 100f;
                lines.Add("Kills  " + _combat.Kills + " / " + _combat.Targets.Count);
                lines.Add("Gun hits  " + _combat.Hits + " / " + _combat.Shots + "  (" + Mathf.RoundToInt(acc * 100f) + "%)");
                if (_m.Kind == Kind.Intercept) lines.Add("Missiles defeated  " + _combat.MissilesDefeated);
                lines.Add("Time  " + Clock(_missionT));
                break;
            }
            case Kind.Deadstick:
                lines.Add("Glided in with no engines!");
                break;
        }
    }

    // ================================================================== ortak yardimcilar
    private static string Clock(float t)
    {
        int sec = Mathf.Max(0, Mathf.FloorToInt(t));
        return (sec / 60) + ":" + (sec % 60).ToString("00");
    }

    private float GroundKt() => new Vector2(_plane.Velocity.x, _plane.Velocity.z).magnitude * FlAircraft.Kt;

    /// <param name="fix">Kaldigi yerden devam edilirse yapilacak is (or. ek sure). null: devam teklif edilmez.</param>
    private void Fail(string title, string text, System.Action fix = null, string gain = null)
    {
        if (_over) return;
        _over = true;
        _failTitle = title;
        _failText = text;
        StartCoroutine(FailRoutine(title, fix, gain));
    }

    private IEnumerator FailRoutine(string title, System.Action fix, string gain)
    {
        _hud.Big(title, "", FlUiKit.Red, 2f);
        GameSettings.Vibrate();
        float t = 0f;
        while (t < 1.6f) { t += Time.unscaledDeltaTime; yield return null; }
        OfferContinue(false, title + "!", gain, "CARRY ON RIGHT WHERE YOU ARE", fix, title);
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

    private static string Pick(params string[] options) => options[Random.Range(0, options.Length)];

    /// <summary>Telsiz cagrisi: mandal + parazit sesi, ustte istasyon adi, altta mesaj.</summary>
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

    private Image ActionButton(string label, Vector2 pos, Vector2 size, System.Action click)
    {
        _actionImg = _in.AddAction(label, pos, size, click, out _actionText);
        _actionImg.color = new Color(0.95f, 0.62f, 0.1f, 0.9f);
        return _actionImg;
    }

    // ================================================================== P02 PUSHBACK & TAXI
    private void SetupTaxi()
    {
        _plane.Flaps = 1; _plane.FlapPos = 0.25f;
        _plane.GearDown = true;
        _plane.Place(new Vector3(GateCg.x, FlAirport.Elev + _plane.RestHeight, GateCg.z), 90f, 0f, true);
        _plane.Heading = 90f;
        _plane.Ctl.Throttle = 0f;
        _in.Throttle = 0f;
        _plane.Frozen = true;
        _taxiStage = 0;

        _tug = FlEnv.Spawn("Tug", transform, FlPropMeshes.Tug(), FlEnv.Lit, 3, true).transform;
        PlaceTug();

        _route.Clear();
        _route.Add(new Vector3(350f, 0f, -240f));
        _route.Add(new Vector3(300f, 0f, -342f));
        _route.Add(new Vector3(206f, 0f, -358f));
        _route.Add(new Vector3(180f, 0f, -470f));
        _route.Add(new Vector3(180f, 0f, -900f));
        _route.Add(new Vector3(180f, 0f, -1170f));
        _route.Add(new Vector3(148f, 0f, -1238f));
        _route.Add(new Vector3(104f, 0f, -1238f));         // bekleme noktasi (burun hold line'in onunde)
        _holdIdx = _route.Count - 1;
        _route.Add(new Vector3(42f, 0f, -1236f));
        _route.Add(new Vector3(8f, 0f, -1206f));
        _route.Add(new Vector3(0f, 0f, -1150f));             // pist ekseni, kuzey
        Mesh chev = FlPropMeshes.Chevron();
        for (int i = 0; i < _route.Count; i++)
        {
            Vector3 a = _route[i];
            Vector3 dir = i + 1 < _route.Count ? _route[i + 1] - a : Vector3.forward;
            if (i == _holdIdx) dir = Vector3.left;
            MeshRenderer r = FlEnv.Spawn("TaxiArrow", transform, chev, FlEnv.Lit, 4, false);
            r.transform.SetPositionAndRotation(new Vector3(a.x, FlAirport.Elev + 0.06f, a.z), Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z)));
            r.transform.localScale = Vector3.one * 1.6f;
            r.gameObject.SetActive(false);
            _arrows.Add(r);
        }
        _routeIdx = 0;
        _in.SetFlightButtons(false, false, true);
        ActionButton("PUSH\nBACK", new Vector2(-111f, 104f), new Vector2(72f, 58f), StartPushback);
        _phaseText = "Tap PUSH BACK, the tug pushes you out of the gate";
    }

    private void PlaceTug()
    {
        if (_tug == null) return;
        Vector3 p = _plane.transform.TransformPoint(new Vector3(0f, 0f, 20.6f));
        p.y = FlAirport.Elev;
        float yaw = _plane.transform.eulerAngles.y + 180f;
        _tug.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
    }

    private void StartPushback()
    {
        if (_taxiStage != 0 || _over) return;
        _taxiStage = 1;
        _pushS = 0f;
        if (_actionImg != null) _actionImg.gameObject.SetActive(false);
        Radio("GROUND", "Sky One, pushback approved, face south.", FlUiKit.Green);
        _cam.Fixed = true;
        _cam.FixedPos = new Vector3(452f, FlAirport.Elev + 24f, -30f);
        _cam.FixedLook = _plane.transform.position;
        _cam.FixedFov = 52f;
    }

    private void PushPose(float s, out Vector3 pos, out float hdg)
    {
        Vector3 start = new Vector3(GateCg.x, FlAirport.Elev + _plane.RestHeight, GateCg.z);
        if (s <= PushStraight)
        {
            pos = start + Vector3.left * s;
            hdg = 90f;
            return;
        }
        float phi = Mathf.Min((s - PushStraight) / PushR, Mathf.PI * 0.5f);
        Vector3 a = start + Vector3.left * PushStraight;
        pos = a + new Vector3(-Mathf.Sin(phi), 0f, 1f - Mathf.Cos(phi)) * PushR;
        hdg = 90f + phi * Mathf.Rad2Deg;
    }

    private void TickTaxi(float dt)
    {
        if (_taxiStage == 1)
        {
            float total = PushStraight + PushR * Mathf.PI * 0.5f;
            float spd = Mathf.Lerp(1.2f, 3.6f, Mathf.Clamp01(_pushS / 6f)) * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01((total - _pushS) / 8f));
            _pushS = Mathf.Min(total, _pushS + spd * dt);
            PushPose(_pushS, out Vector3 pos, out float hdg);
            _plane.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, hdg, 0f));
            _plane.Heading = hdg;
            PlaceTug();
            _cam.FixedLook = Vector3.Lerp(_cam.FixedLook, pos, 1f - Mathf.Exp(-dt * 3f));
            if (_pushS >= total - 0.01f)
            {
                _plane.Frozen = false;
                _plane.Place(pos, 180f, 0f, true);
                _plane.Heading = 180f;
                _cam.Fixed = false;
                _taxiStage = 2;
                _taxiStartT = _missionT;
                _tugAway = 0f;
                _in.SetFlightButtons(false, true, true);
                Radio("GROUND", "Tug is clear. Taxi on the yellow arrows, hold short of three six.", FlUiKit.Green);
            }
        }
        if (_tugAway >= 0f && _tug != null)
        {
            _tugAway += dt;
            _tug.position += _tug.forward * -4f * dt;
            _tug.rotation = Quaternion.RotateTowards(_tug.rotation, Quaternion.Euler(0f, 270f, 0f), dt * 25f);
            if (_tugAway > 9f) { _tug.gameObject.SetActive(false); _tugAway = -1f; }
        }
        if (_over || _taxiStage < 2) { UpdateArrows(); return; }

        Vector3 p = _plane.transform.position;
        float gs = GroundKt();
        if (_taxiStage <= 4 && _plane.OnGround)
        {
            if (gs > 30.5f) { _overspeedT += dt; _hud.Callout("SLOW DOWN, MAX 30 KT", FlUiKit.Amber, 0.4f); }
            if (_world.Airport != null && !_world.Airport.Paved(p.x, p.z, out _)) { _offPaveT += dt; _hud.Callout("BACK ON THE TAXIWAY!", FlUiKit.Red, 0.4f); }
        }
        if (_taxiStage == 2 || _taxiStage == 4)
        {
            if (_routeIdx < _route.Count)
            {
                Vector3 w = _route[_routeIdx];
                float d = new Vector2(p.x - w.x, p.z - w.z).magnitude;
                if (_taxiStage == 2 && _routeIdx == _holdIdx)
                {
                    if (d < 12f && gs < 1.5f)
                    {
                        _taxiStage = 3;
                        _holdWait = 0f;
                        _holdErr = d;
                        Radio("TOWER", "Sky One, hold short runway three six. Stand by.", Color.white);
                    }
                    else if (p.x < 84.5f + 2f)
                    {
                        _incursion = true;
                        _taxiStage = 3;
                        _holdWait = 0f;
                        _holdErr = d;
                        Radio("TOWER", "Sky One, STOP! You crossed the hold line without a clearance.", FlUiKit.Red);
                        GameSettings.Vibrate();
                    }
                }
                else if (d < 15f || (d < 45f && _routeIdx + 1 < _route.Count && Vector3.Dot(p - w, _route[_routeIdx + 1] - w) > 0f))
                {
                    _routeIdx++;
                    _audio.Beep(1100f, 0.04f);
                }
            }
            if (_taxiStage == 4 && (_routeIdx >= _route.Count || (Mathf.Abs(p.x) < 8f && p.z > -1180f && Mathf.Abs(Mathf.DeltaAngle(_plane.Heading, 0f)) < 14f)))
            {
                _taxiStage = 5;
                _taxiTime = _missionT - _taxiStartT;
                foreach (MeshRenderer r in _arrows) if (r != null) r.gameObject.SetActive(false);
                _in.SetFlightButtons(true, true, true);
                AddGate(new Vector3(0f, 380f, 2800f), Vector3.forward, 90f);
                AddGate(new Vector3(-300f, 610f, 4900f), new Vector3(-0.15f, 0f, 1f), 90f);
                _gateIdx = 0;
                RefreshGates();
                _hud.Big("LINED UP RWY 36", "Full throttle, take off!", FlUiKit.Green, 2.6f);
            }
        }
        else if (_taxiStage == 3)
        {
            _holdWait += dt;
            if (_holdWait > 3f)
            {
                _taxiStage = 4;
                _routeIdx = _holdIdx + 1;
                Radio("TOWER", "Sky One, wind calm, runway three six, cleared for takeoff.", FlUiKit.Green);
            }
        }
        UpdateArrows();
    }

    private void UpdateArrows()
    {
        bool show = _taxiStage >= 1 && _taxiStage <= 4;
        float pulse = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 4f));
        for (int i = 0; i < _arrows.Count; i++)
        {
            MeshRenderer r = _arrows[i];
            if (r == null) continue;
            bool on = show && i >= _routeIdx && i <= _routeIdx + 3 && (_taxiStage >= 3 || i <= _holdIdx);
            if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on);
            if (!on) continue;
            bool hold = i == _holdIdx;
            Color c = hold ? new Color(1f, 0.3f, 0.25f, 1f) : i == _routeIdx ? new Color(1f, 0.8f, 0.15f, 1f) : new Color(1f, 0.85f, 0.35f, 0.7f);
            Tint(r, c, i == _routeIdx ? pulse : 0.45f);
        }
    }

    private void PhaseTaxi()
    {
        FlAircraft p = _plane;
        switch (_taxiStage)
        {
            case 0: _phaseText = "Tap PUSH BACK, the tug pushes you out of the gate"; break;
            case 1: _phaseText = "Pushing back... keep the brakes off"; break;
            case 2:
                if (_routeIdx == _holdIdx) _phaseText = "Stop before the RED hold arrow, hold BRAKE";
                else _phaseText = GroundKt() < 3f ? "Throttle up a little (20%) to start rolling, steer with the stick" : "Follow the yellow arrows, max 30 kt";
                break;
            case 3: _phaseText = "Holding short of runway 36, wait for the tower"; break;
            case 4: _phaseText = "Turn onto the runway and line up on the centerline"; break;
            default:
                if (p.OnGround && p.Ctl.Throttle < 0.95f && p.Ias < 30f) _phaseText = "Push the THROTTLE all the way up (TOGA)";
                else if (p.OnGround && p.Ias < p.Frame.Vr) _phaseText = "Keep it straight... rotate at " + Mathf.RoundToInt(p.Frame.Vr) + " kt";
                else if (p.OnGround) _phaseText = "ROTATE, pull the stick back gently";
                else if (p.GearDown) _phaseText = "Positive climb, GEAR UP";
                else _phaseText = "Fly through the rings";
                if (_gateIdx >= _gates.Count && _gates.Count > 0 && !p.OnGround) Finish(true, "TAXI & TAKEOFF COMPLETE");
                break;
        }
        if (_taxiStage >= 2 && _taxiStage <= 4 && _routeIdx < _route.Count)
        {
            Vector3 w = _route[_routeIdx];
            _markerTarget = new Vector3(w.x, FlAirport.Elev + 2f, w.z);
            _markerLabel = _routeIdx == _holdIdx ? "HOLD" : Mathf.RoundToInt(new Vector2(p.transform.position.x - w.x, p.transform.position.z - w.z).magnitude) + " M";
        }
    }

    // ================================================================== P03 PASSENGER BUS
    private void SetupBus()
    {
        _plane.Flaps = 1; _plane.FlapPos = 0.25f;
        _plane.GearDown = true;
        _plane.Place(new Vector3(300f, FlAirport.Elev + _plane.RestHeight, 290f), 0f, 0f, true);
        _plane.Heading = 0f;
        _plane.Ctl.Throttle = 0f;
        _in.Throttle = 0f;
        _plane.Frozen = true;

        // yolcu koprusu (koruk): kabin ucagin sol on kapisina dayali; yolcular otobusten kapali merdiven kulesine,
        // oradan rotunda ve tunel ile ucaga yurur
        _planeDoor = _plane.transform.TransformPoint(new Vector3(-2.15f, -0.96f, 11f));
        Vector3 cabFront = _planeDoor + new Vector3(-0.25f, 0f, 0f);
        _cabBack = cabFront + new Vector3(-3f, 0f, 0f);
        _bridgeRot = _cabBack + new Vector3(-13.5f, 0.55f, -2.5f);
        _stairsBottom = new Vector3(_bridgeRot.x - 2.2f - 9f, FlAirport.Elev, _bridgeRot.z);
        _bridgeSolids.Clear();
        MeshRenderer jb = FlEnv.Spawn("JetBridge", transform, FlPropMeshes.JetBridge(_stairsBottom, _bridgeRot, _cabBack, cabFront, FlAirport.Elev, _bridgeSolids), FlEnv.Lit, 3, true);
        jb.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        _busZone = _stairsBottom + new Vector3(-2.55f, 0f, -3.4f);

        // park kutusu (yerde parlayan cerceve)
        FlMeshBuilder zb = new FlMeshBuilder();
        FlMat glow = new FlMat(255, 255, 255, 0.3f, 0f, 0f, FlMat.Emissive);
        zb.Flat(new Vector3(-1.9f, 0.05f, 0f), 0.3f, 14f, 0f, glow);
        zb.Flat(new Vector3(1.9f, 0.05f, 0f), 0.3f, 14f, 0f, glow);
        zb.Flat(new Vector3(0f, 0.05f, 7f), 4.1f, 0.3f, 0f, glow);
        zb.Flat(new Vector3(0f, 0.05f, -7f), 4.1f, 0.3f, 0f, glow);
        _zoneMark = FlEnv.Spawn("BusZone", transform, zb.ToMesh("BusZone"), FlEnv.Lit, 4, false);
        _zoneMark.transform.position = _busZone;
        Tint(_zoneMark, new Color(0.4f, 1f, 0.5f, 1f), 0.7f);

        _bus = FlBus.Create(transform, new Vector3(455f, FlAirport.Elev, -30f), 0f);
        _bus.Avoid = _plane;
        _bus.ExtraSolids = _bridgeSolids;
        _in.ForceStick = true;                  // otobus her kontrol ayarinda kolla surulur
        _bus.Frozen = true;
        _bus.OnBump = BusBump;

        _paxIn = 0;
        Vector3 door = _bus.DoorPoint;
        for (int i = 0; i < PaxCount; i++)
        {
            Vector3 start = new Vector3(473f, FlAirport.Elev, -18f - (i % 5) * 1.3f + (i / 5) * 0.7f);
            MeshRenderer person = MissionKit.Person(transform, start, 270f, i);
            List<Vector3> path = new List<Vector3> { start, new Vector3(door.x + 2.5f, FlAirport.Elev, door.z + (i % 3 - 1) * 0.6f), door };
            MissionWalker.Walk(person.transform, path, Random.Range(1.45f, 2.05f), 1.2f + i * 0.5f + Random.Range(0f, 0.35f), true, () => { _paxIn++; _audio.Beep(1300f, 0.03f); });
        }
        _busStage = 0;
        _in.SetFlightButtons(false, false, true);
        _hud.SetInstruments(true, false, false);
        _cam.Follow = _bus.transform;
        _cam.FollowDist = 17f;
        _cam.FollowHeight = 7f;
        _phaseText = "Passengers are boarding the bus...";
    }

    private void BusBump(float hit, string what)
    {
        if (_over) return;
        _cam.Impulse(Mathf.Clamp01(hit / 6f) * 0.8f + 0.2f);
        GameSettings.Vibrate();
        if (what == "AIRCRAFT" || what == "ENGINE")
        {
            _busPlaneHits++;
            Radio("APRON", Pick("Bus four, you just touched the aircraft. Slow down!", "Easy! That jet costs more than the whole bus fleet."), FlUiKit.Red);
            if (_busPlaneHits >= 3) Fail("AIRCRAFT DAMAGED", "The jet can't fly after three hits.\n<size=80%>Tip: slow down near the aircraft and keep away from the engines.</size>", () => _busPlaneHits = 1, "+2 HITS ALLOWED");
        }
        else
        {
            _busBumps++;
            _hud.Toast(Pick("BUMP!", "OOPS", "CAREFUL"), FlUiKit.Amber, 1.2f);
        }
    }

    private void TickBus(float dt)
    {
        if (_bus == null) return;
        _bus.Drive = Mathf.Clamp(_in.Forward, -1f, 1f);
        _bus.Steer = Mathf.Clamp(_in.Roll, -1f, 1f);
        _bus.Brake = _in.Brake;
        _hud.SetGroundSpeed(_bus.Kmh);
        if (_over) return;
        switch (_busStage)
        {
            case 0:
                if (_paxIn >= PaxCount)
                {
                    _busStage = 1;
                    _bus.Frozen = false;
                    _driveStart = _missionT;
                    Radio("APRON", "Doors closed? Off you go. The aircraft is north of the terminal.", FlUiKit.Green);
                }
                break;
            case 1:
            {
                Vector3 d = _bus.transform.position - _busZone;
                d.y = 0f;
                bool inBox = d.magnitude < 2.8f && Mathf.Abs(Mathf.DeltaAngle(_bus.Yaw, 0f)) < 18f;
                Tint(_zoneMark, inBox ? new Color(0.3f, 1f, 0.4f, 1f) : new Color(1f, 0.85f, 0.3f, 1f), inBox ? 1f : 0.6f);
                if (inBox && Mathf.Abs(_bus.Speed) < 0.4f) _parkT += dt; else _parkT = 0f;
                if (_parkT > 0.8f)
                {
                    _busStage = 2;
                    _bus.Frozen = true;
                    _driveTime = _missionT - _driveStart;
                    _parkErr = d.magnitude;
                    _hud.Big(Pick("NICELY PARKED", "RIGHT AT THE BRIDGE"), "Passengers are boarding through the jet bridge", FlUiKit.Green, 2.4f);
                    Sfx.Chirp();
                    _paxIn = 0;
                    Vector3 door = _bus.DoorPoint;
                    for (int i = 0; i < PaxCount; i++)
                    {
                        MeshRenderer person = MissionKit.Person(transform, door, 90f, i + 3);
                        float lane = i % 2 == 0 ? 0.3f : -0.3f;
                        Vector3 top = new Vector3(_bridgeRot.x - 2.2f, _bridgeRot.y, _bridgeRot.z + lane);
                        Vector3 cabIn = new Vector3(_cabBack.x, _planeDoor.y, _cabBack.z + lane * 0.5f);
                        List<Vector3> path = new List<Vector3>
                        {
                            door, _stairsBottom + new Vector3(-0.3f, 0f, lane), top, _bridgeRot,
                            cabIn, new Vector3(_planeDoor.x - 0.4f, _planeDoor.y, _planeDoor.z), new Vector3(_planeDoor.x + 1.2f, _planeDoor.y, _planeDoor.z)
                        };
                        MissionWalker.Walk(person.transform, path, Random.Range(1.75f, 2.15f), 0.3f + i * 0.6f + Random.Range(0f, 0.25f), true, () => { _paxIn++; _audio.Beep(1300f, 0.03f); });
                    }
                    _cam.Follow = null;
                    _cam.Fixed = true;
                    _cam.FixedPos = _stairsBottom + new Vector3(-9f, 10f, -24f);
                    _cam.FixedLook = Vector3.Lerp(_stairsBottom, _planeDoor, 0.5f) + Vector3.up * 1.5f;
                    _cam.FixedFov = 50f;
                }
                if (_missionT - _driveStart > 240f) Fail("TOO SLOW", "The flight left without its passengers.\n<size=80%>Tip: follow the marker, the aircraft is north of the terminal.</size>", () => _driveStart = _missionT - 180f, "+60 SECONDS");
                break;
            }
            case 2:
                if (_paxIn >= PaxCount) Finish(true, "ALL ABOARD!");
                break;
        }
    }

    private void PhaseBus()
    {
        switch (_busStage)
        {
            case 0: _phaseText = "Passengers are boarding the bus... " + _paxIn + " / " + PaxCount; break;
            case 1:
                _phaseText = Mathf.Abs(_bus.Speed) < 0.3f && _missionT - _driveStart < 4f ? "Stick UP = drive, DOWN = reverse, LEFT/RIGHT = steer" : "Drive to the aircraft, park in the box next to the jet bridge";
                _markerTarget = _busZone + Vector3.up * 2f;
                _markerLabel = Mathf.RoundToInt(Vector3.Distance(_bus.transform.position, _busZone)) + " M";
                break;
            default: _phaseText = "Boarding the aircraft... " + _paxIn + " / " + PaxCount; break;
        }
    }

    // ================================================================== P06 SOUND BARRIER
    private void SetupSupersonic()
    {
        Vector3 start = new Vector3(-7000f, 3200f, -7000f);
        Vector3 dir = new Vector3(0.70710678f, 0f, 0.70710678f);
        _plane.Flaps = 0; _plane.FlapPos = 0f;
        _plane.GearDown = false;
        _plane.Place(start, 45f, 460f / FlAircraft.Kt, false);
        _plane.Heading = 45f;
        _plane.Ctl.Throttle = 0.85f;
        _plane.N1 = 0.85f;
        _in.Throttle = 0.85f;
        float[] d = { 4200f, 8800f, 12600f, 17000f };
        float[] alt = { 3000f, 2850f, 2700f, 2300f };
        for (int i = 0; i < d.Length; i++)
            AddGate(new Vector3(start.x + dir.x * d[i], alt[i], start.z + dir.z * d[i]), dir, 170f);
        _superGates.Clear();
        _superGates.Add(1);
        _superGates.Add(2);
        _slowGate = 3;
        _lastGateIdx = 0;
        _lastHits = 0;
        _in.SetFlightButtons(false, true, false);
        _phaseText = "Throttle FULL, afterburner!";
    }

    private void TickSupersonic()
    {
        if (_gateIdx == _lastGateIdx) return;
        bool hit = _gatesHit > _lastHits;
        int g = _lastGateIdx;
        float m = _plane.Mach;
        if (_superGates.Contains(g))
        {
            if (hit && m >= 1f) { _superOk++; _hud.Big(Pick("SUPERSONIC GATE!", "THROUGH AT MACH " + m.ToString("0.00")), "MACH " + m.ToString("0.00"), FlUiKit.Amber, 1.8f); }
            else { _superMiss++; _hud.Big(hit ? "TOO SLOW" : "GATE MISSED", hit ? "You must be above MACH 1.00" : "", FlUiKit.Red, 1.8f); }
        }
        else if (g == _slowGate)
        {
            _slowOk = hit && m < 0.95f;
            _hud.Big(_slowOk ? "NICE SLOWDOWN" : "TOO FAST", "MACH " + m.ToString("0.00"), _slowOk ? FlUiKit.Green : FlUiKit.Amber, 1.8f);
        }
        _lastGateIdx = _gateIdx;
        _lastHits = _gatesHit;
    }

    private void PhaseSupersonic()
    {
        float m = _plane.Mach;
        if (_gateIdx <= 2)
        {
            if (m < 0.92f) _phaseText = "Throttle FULL (afterburner), nose slightly down to build speed";
            else if (m < 1f) _phaseText = "Almost there... push through the transonic drag!";
            else _phaseText = "SUPERSONIC! Hold it through the gold gates";
        }
        else _phaseText = m > 0.95f ? "Throttle IDLE, slow below MACH 0.95 for the last gate" : "Fly through the last gate";
        if (Mathf.Abs(_plane.transform.position.x) > 8800f || Mathf.Abs(_plane.transform.position.z) > 8800f) _phaseText = "Leaving the area, turn back!";
        if (_gateIdx >= _gates.Count && _gates.Count > 0) Finish(true, _superOk > 0 ? "SUPERSONIC!" : "COURSE COMPLETE");
    }

    // ================================================================== P07 CARGO AIRDROP
    private void SetupAirdrop()
    {
        _plane.Flaps = 2; _plane.FlapPos = 0.5f;
        _plane.GearDown = false;
        _plane.Place(new Vector3(-260f, FlAirport.Elev + 330f, -5600f), 0f, 165f / FlAircraft.Kt, false);
        _plane.Heading = 0f;
        _plane.Ctl.Throttle = 0.55f;
        _plane.N1 = 0.6f;
        _in.Throttle = 0.55f;
        _palletMesh = FlPropMeshes.Pallet();
        _chuteMesh = FlPropMeshes.Chute();
        Mesh rings = FlPropMeshes.TargetRings();
        foreach (float z in new[] { -1900f, -500f, 900f })
        {
            float x = -260f;
            float gh = _world.GroundHeight(x, z);
            MeshRenderer r = FlEnv.Spawn("DropZone", transform, rings, FlEnv.Lit, 4, false);
            r.transform.position = new Vector3(x, gh + 0.3f, z);
            r.transform.localScale = Vector3.one * 55f;
            Tint(r, new Color(1f, 0.55f, 0.15f, 1f), 0.8f);
            _zones.Add(new DropZone { P = new Vector3(x, gh, z), R = r });
        }
        _ccip = FlEnv.Spawn("Ccip", transform, rings, FlEnv.Lit, 4, false);
        _ccip.transform.localScale = Vector3.one * 9f;
        Tint(_ccip, new Color(1f, 0.85f, 0.2f, 1f), 1f);
        _ccip.gameObject.SetActive(false);
        _smokeFx = FlFx.Create(transform);
        _palletsLeft = 5;
        ActionButton("DROP\nx" + _palletsLeft, new Vector2(-111f, 222f), new Vector2(68f, 54f), DropPallet);
        _phaseText = "Descend to 400-600 ft and slow to about 150 kt";
    }

    private void DropPallet()
    {
        if (_over || _palletsLeft <= 0 || _plane.OnGround) return;
        _palletsLeft--;
        Vector3 ramp = _plane.transform.TransformPoint(new Vector3(0f, -1.5f, -15f));
        FlPallet p = FlPallet.Drop(transform, ramp, _plane.Velocity - _plane.transform.forward * 3f, _palletMesh, _chuteMesh);
        p.OnLand = PalletLanded;
        _pallets.Add(p);
        if (_actionText != null) _actionText.text = "DROP\nx" + _palletsLeft;
        _hud.Callout(Pick("CARGO AWAY!", "PALLET OUT!"), FlUiKit.Cyan, 1f);
        _audio.Beep(520f, 0.12f);
    }

    private void PalletLanded(Vector3 at)
    {
        if (_over) return;
        DropZone best = null;
        float bd = float.MaxValue;
        foreach (DropZone z in _zones)
        {
            if (z.Score >= 0) continue;
            float d = new Vector2(at.x - z.P.x, at.z - z.P.z).magnitude;
            if (d < bd) { bd = d; best = z; }
        }
        int pts = bd <= 15f ? 100 : bd <= 35f ? 75 : bd <= 60f ? 50 : bd <= 110f ? 25 : 0;
        if (best != null && pts > 0)
        {
            best.Score = pts;
            best.Dist = bd;
            Tint(best.R, new Color(0.35f, 1f, 0.45f, 1f), 0.9f);
            _hud.Big(DropGrade(pts), Mathf.RoundToInt(bd) + " m from the center", pts >= 75 ? FlUiKit.Green : Color.white, 2f);
            Sfx.Chirp();
        }
        else _hud.Big("MISSED", best != null ? Mathf.RoundToInt(bd) + " m away" : "", FlUiKit.Amber, 1.8f);
    }

    private static string DropGrade(int pts) => pts >= 100 ? "RIGHT ON THE X!" : pts >= 75 ? "GREAT DROP" : pts >= 50 ? "GOOD DROP" : pts > 0 ? "CLOSE ENOUGH" : "MISSED";

    private int ZonesDone()
    {
        int n = 0;
        foreach (DropZone z in _zones) if (z.Score > 0) n++;
        return n;
    }

    private void TickAirdrop(float dt)
    {
        foreach (DropZone z in _zones)
        {
            if (z.Score >= 0 || _smokeFx == null) continue;
            z.SmokeT -= dt;
            if (z.SmokeT <= 0f)
            {
                z.SmokeT = 0.6f;
                _smokeFx.Smoke(z.P + Vector3.up * 3f, Vector3.up * 7f + _m.Wind, 7f, 3.4f);
            }
        }
        if (_ccip != null)
        {
            bool show = !_over && !_plane.OnGround && _palletsLeft > 0 && _plane.RadioAlt < 900f;
            if (show)
            {
                Vector3 ramp = _plane.transform.TransformPoint(new Vector3(0f, -1.5f, -15f));
                float gy = _world.GroundHeight(ramp.x, ramp.z);
                Vector3 hitP = FlPallet.Predict(ramp, _plane.Velocity, gy);
                gy = _world.GroundHeight(hitP.x, hitP.z);
                hitP = FlPallet.Predict(ramp, _plane.Velocity, gy);
                _ccip.transform.position = hitP + Vector3.up * 0.4f;
            }
            if (_ccip.gameObject.activeSelf != show) _ccip.gameObject.SetActive(show);
        }
        if (_over) return;
        bool allLanded = true;
        foreach (FlPallet p in _pallets) if (p != null && !p.Landed) allLanded = false;
        if (_endT < 0f && allLanded && (ZonesDone() >= _zones.Count || _palletsLeft <= 0) && _pallets.Count > 0) _endT = 2.2f;
        if (_endT > 0f)
        {
            _endT -= dt;
            if (_endT <= 0f)
            {
                if (ZonesDone() > 0) Finish(true, ZonesDone() >= _zones.Count ? "CARGO DELIVERED" : "PARTIAL DELIVERY");
                else Fail("NO CARGO ON TARGET", "All pallets missed the drop zones.\n<size=80%>Tip: drop when the yellow circle crosses the orange target.</size>");
            }
        }
    }

    private void PhaseAirdrop()
    {
        DropZone next = null;
        foreach (DropZone z in _zones) if (z.Score < 0) { next = z; break; }
        float agl = _plane.RadioAlt * FlAircraft.Ft;
        if (_palletsLeft <= 0) _phaseText = "Watching the last pallet...";
        else if (agl > 750f) _phaseText = "Descend to 400-600 ft above the ground";
        else if (_plane.Ias > 175f) _phaseText = "Slow down to about 150 kt";
        else if (agl < 200f) _phaseText = "Too low, climb a little!";
        else _phaseText = "Press DROP when the YELLOW circle crosses the orange target";
        if (next != null)
        {
            // sari halka hedefin ustune gelince acikca soylenir
            Vector3 off = _ccip != null && _ccip.gameObject.activeSelf ? _ccip.transform.position - next.P : Vector3.one * 999f;
            off.y = 0f;
            if (_palletsLeft > 0 && off.magnitude < 30f) _phaseText = "DROP NOW!";
            _markerTarget = next.P + Vector3.up * 20f;
            _markerLabel = "DZ " + (_zones.IndexOf(next) + 1) + "  " + Far(Vector3.Distance(_plane.transform.position, next.P));
        }
    }

    // ================================================================== P09 / P12 SAVAS
    private void SetupCombat()
    {
        bool intercept = _m.Kind == Kind.Intercept;
        _plane.Flaps = 0; _plane.FlapPos = 0f;
        _plane.GearDown = false;
        Vector3 start = intercept ? new Vector3(0f, 2600f, -2500f) : new Vector3(0f, 1900f, -7000f);
        _plane.Place(start, 0f, (intercept ? 430f : 400f) / FlAircraft.Kt, false);
        _plane.Heading = 0f;
        _plane.Ctl.Throttle = 0.8f;
        _plane.N1 = 0.8f;
        _in.Throttle = 0.8f;
        _combat = FlCombat.Create(transform, _plane, _cam);
        if (intercept)
        {
            _combat.MissilesLeft = 6;
            _combat.FlaresLeft = 16;
            _combat.AllowEnemyFire = true;
            _combat.AddBandit(new Vector3(-900f, 2700f, 7800f), Vector3.back, 230f);
            _combat.AddBandit(new Vector3(800f, 2500f, 8300f), Vector3.back, 235f);
            _combat.AddBandit(new Vector3(100f, 3100f, 8800f), Vector3.back, 240f);
            _timeLimit = 330f;
        }
        else
        {
            _combat.MissilesLeft = 0;
            _combat.FlaresLeft = 0;
            // Kolay: daha genis daire, daha yavas drone, daha az inis cikis (tek parmakla kuyruga girilebilsin)
            bool ez = _plane.Assist == FlAssist.Easy;
            float kr = ez ? 1.7f : 1f, ks = ez ? 0.7f : 1f, kb = ez ? 0.5f : 1f;
            _combat.AddDrone(new Vector3(-600f, 0f, -2600f), 700f * kr, 95f * ks, 1800f, 0f, 1f, 50f * kb);
            _combat.AddDrone(new Vector3(800f, 0f, -1800f), 900f * kr, 105f * ks, 2100f, 120f, -1f, 80f * kb);
            _combat.AddDrone(new Vector3(-300f, 0f, -600f), 1000f * kr, 110f * ks, 1600f, 240f, 1f, 60f * kb);
            _combat.AddDrone(new Vector3(1200f, 0f, 600f), 800f * kr, 120f * ks, 2300f, 60f, -1f, 100f * kb);
            _combat.AddDrone(new Vector3(-1200f, 0f, 1200f), 1100f * kr, 125f * ks, 1900f, 180f, 1f, 120f * kb);
            _timeLimit = 240f;
        }
        _timeLimit *= 1f + 0.3f * _help;      // bu gorevde takildiysa biraz daha sure
        _combat.OnKill = t =>
        {
            int left = _combat.Alive;
            if (left > 0) Praise.Moment(t.Bandit ? Pick("DIRECT HIT!", "GOT ONE!") : Pick("DRONE DOWN!", "DIRECT HIT!"), left + " LEFT", _combat.Kills);
            Sfx.Chirp();
            if (left == 0) Finish(true, t.Bandit ? "AIRSPACE CLEAR" : "TRAINING COMPLETE");
        };
        _combat.OnPlayerDown = reason => { if (Time.time > _shieldUntil) _plane.ForceCrash(reason); };
        _combat.OnMessage = (s, c) => _hud.Toast(s, c, 1.8f);

        _in.SetFlightButtons(false, true, false);
        _fireImg = _in.AddHold("FIRE", new Vector2(-111f, 68f), new Vector2(78f, 78f), held => { if (_combat != null) _combat.Firing = held && !_over; }, out TextMeshProUGUI fireText);
        _fireImg.color = new Color(0.85f, 0.18f, 0.15f, 0.85f);
        fireText.fontSizeMax = 15f;
        if (intercept)
        {
            Image mis = _in.AddAction("MISSILE\n6", new Vector2(-111f, 150f), new Vector2(74f, 58f), () => { if (_combat != null && !_over) { _combat.FireMissile(); UpdateAmmo(); } }, out _misText);
            mis.color = new Color(0.9f, 0.45f, 0.1f, 0.88f);
            Image flr = _in.AddAction("FLARE\n16", new Vector2(-111f, 222f), new Vector2(68f, 52f), () => { if (_combat != null && !_over) { _combat.DropFlares(); UpdateAmmo(); } }, out _flrText);
            flr.color = new Color(0.95f, 0.75f, 0.2f, 0.88f);
        }
        _phaseText = intercept ? "Bandits inbound from the north, turn and meet them" : "Find the drones and get on their tail";
    }

    private void UpdateAmmo()
    {
        if (_combat == null) return;
        if (_misText != null) _misText.text = "MISSILE\n" + _combat.MissilesLeft;
        if (_flrText != null) _flrText.text = "FLARE\n" + _combat.FlaresLeft;
    }

    private void TickCombat()
    {
        if (_combat == null || _over) return;
        if (_missionT >= _timeLimit)
        {
            int need = _m.Kind == Kind.Dogfight ? 3 : 2;
            if (_combat.Kills >= need) Finish(true, _m.Kind == Kind.Dogfight ? "TRAINING PASSED" : "BANDITS REPELLED");
            else Fail("TIME UP", "Only " + _combat.Kills + " of " + _combat.Targets.Count + " targets down.\n<size=80%>Tip: get close (under 1 km) behind the target before firing.</size>", () => _timeLimit = _missionT + 60f, "+60 SECONDS");
        }
        if (_flrText != null && _combat.Incoming)
        {
            float k = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.time * 10f));
            _flrText.color = new Color(1f, k * 0.3f, k * 0.2f, 1f);
        }
        else if (_flrText != null) _flrText.color = Color.white;
    }

    private void PhaseCombat()
    {
        if (_combat == null) return;
        FlCombat.Target n = _combat.Nearest();
        if (n != null)
        {
            float d = Vector3.Distance(_plane.transform.position, n.T.position);
            _markerTarget = n.T.position;
            _markerLabel = d >= 1000f ? (d / 1000f).ToString("0.0") + " KM" : Mathf.RoundToInt(d) + " M";
            if (_m.Kind == Kind.Intercept)
            {
                if (_combat.Incoming) _phaseText = "MISSILE INCOMING, press FLARE and turn hard!";
                else if (_combat.Locked != null && _combat.MissilesLeft > 0) _phaseText = "LOCKED, press MISSILE!";
                else if (d < 1200f) _phaseText = "Close range, use the gun (hold FIRE)";
                else _phaseText = "Put a bandit in the box to lock on";
            }
            else _phaseText = d > 1500f ? "Chase the drone, full throttle, turn toward the marker" : "Put the drone on the green cross and hold FIRE";
        }
    }

    // ================================================================== P11 DEADSTICK
    private void SetupDeadstick()
    {
        Vector3 aim = FlAirport.AimPoint(0);
        Vector3 start = aim + Vector3.back * 8000f + Vector3.up * 760f;
        _plane.Flaps = 1; _plane.FlapPos = 0.25f;
        _plane.GearDown = false;
        _plane.Place(start, 0f, 200f / FlAircraft.Kt, false);
        _plane.Heading = 0f;
        _plane.Ctl.Throttle = 0.4f;
        _plane.N1 = 0.5f;
        _in.Throttle = 0.4f;
        float tan = Mathf.Tan(4f * Mathf.Deg2Rad);
        foreach (float gd in new[] { 5200f, 3400f, 1800f })
            AddGate(aim + Vector3.back * gd + Vector3.up * (gd * tan + 12f), Vector3.forward, 95f);
        _enginesOut = false;
        _phaseText = "Cruise descent to runway 36...";
    }

    private void TickDeadstick()
    {
        if (_enginesOut || _over || _missionT < 4f) return;
        _enginesOut = true;
        _plane.ThrustScale = 0f;
        _in.SetFlightButtons(true, false, true);
        _hud.Big("DUAL ENGINE FAILURE", "No thrust! Glide to runway 36", FlUiKit.Red, 3.2f);
        // kus carpmasi / kompresor patlamasi: iki motordan alev ve kalin duman, yangin zili; ekip yangini ~30 sn'de sondurur
        _engineFire = FlEngineFire.Attach(_plane);
        _engineFire.OnExtinguished = () =>
        {
            if (_over) return;
            _hud.Toast("FIRE EXTINGUISHED", FlUiKit.Green, 2.2f);
            _audio.Beep(880f, 0.12f);
        };
        StartCoroutine(FireBell());
        StartCoroutine(RadioLater(3.6f, "TOWER", "Sky One, we see fire and smoke from both engines! Runway three six is yours, fire trucks are rolling.", Color.white));
        _cam.Impulse(0.9f);
        GameSettings.Vibrate();
        _audio.Beep(420f, 0.5f);
    }

    /// <summary>Kokpit yangin zili: iki tonlu, ust uste kisa calislar.</summary>
    private IEnumerator FireBell()
    {
        for (int i = 0; i < 6 && !_over; i++)
        {
            float t = 0f;
            while (t < 0.32f) { t += Time.unscaledDeltaTime; yield return null; }
            if (_audio != null) _audio.Beep(i % 2 == 0 ? 740f : 620f, 0.22f);
        }
        if (!_over) _hud.Toast("ENGINE FIRE", FlUiKit.Red, 2f);
    }

    /// <summary>Motor arizasi inisi hedef yazisi (temastan once). true = yazi ayarlandi.</summary>
    private bool DeadstickText()
    {
        FlAircraft p = _plane;
        float vref = p.Frame.VrefFor(p.Flaps);
        if (!_enginesOut) _phaseText = "Cruise descent to runway 36...";
        else if (p.RadioAlt > 420f) _phaseText = "No engines! Keep about " + Mathf.RoundToInt(vref + 25f) + " kt, nose down to keep speed";
        else if (!p.GearDown) _phaseText = "GEAR DOWN now";
        else if (p.Flaps < 3 && p.Ias > vref + 5f) _phaseText = "Extra speed, add FLAPS to slow down";
        else if (p.RadioAlt > 15f) _phaseText = "Aim for the runway, you only get one try";
        else _phaseText = "Flare gently...";
        if (_gateIdx >= _gates.Count) { _markerTarget = FlAirport.AimPoint(0); _markerLabel = "RWY 36"; }
        return true;
    }
}
