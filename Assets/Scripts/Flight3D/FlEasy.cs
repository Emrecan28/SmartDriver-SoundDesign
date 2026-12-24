using UnityEngine;

/// <summary>
/// Tek parmakla ucus (KOLAY). Oyuncu yalnizca yon verir; kalkis, hiz, inis takimi, flap ve fren kendiliginden yapilir.
/// Iki buton kalir: FAST (basili tut = hizlan) ve SLOW (basili tut = yavasla / yerde fren).
/// NORMAL ve PRO ayarlarinda gaz kolu, takim ve flap yine oyuncudadir.
/// </summary>
public sealed partial class FlightGame3D
{
    private bool _easyGo, _easyRoll, _easyFinal;
    private float _easyThr = -1f, _easyIas, _easyAcc, _easyGearT;

    private bool Simple => _plane != null && _plane.Assist == FlAssist.Easy && _m.Kind != Kind.Bus;

    /// <summary>Hedefe uzaklik yazisi: kolayda km / m, digerlerinde deniz mili.</summary>
    private string Far(float m) => Simple ? (m >= 950f ? (m / 1000f).ToString("0.0") + " KM" : Mathf.RoundToInt(m / 10f) * 10 + " M")
        : (m / 1852f).ToString("0.0") + " NM";

    private void EasyControls(ref FlControls c)
    {
        bool on = Simple;
        _in.SetSimple(on);
        _hud.Simple = on;
        if (!on) { _in.ShowGo(false); _easyThr = -1f; return; }

        FlAircraft p = _plane;
        float dt = Mathf.Max(1e-4f, Time.deltaTime), kt = p.Ias;
        if (_easyThr < 0f) { _easyThr = _in.Throttle; _easyIas = kt; _easyAcc = 0f; }
        _easyAcc = Mathf.Lerp(_easyAcc, (kt - _easyIas) / dt, 1f - Mathf.Exp(-dt * 3f));
        _easyIas = kt;
        bool fast = _in.FastHeld, slow = _in.SlowHeld;
        c.Reverse = false;
        c.Brake = false;

        if (p.OnGround) EasyGround(p, ref c, kt, fast, slow);
        else EasyAir(p, ref c, kt, fast, slow, dt);

        _easyThr = Mathf.Clamp01(_easyThr);
        c.Throttle = _easyThr;
        _in.Throttle = _easyThr;
        _in.ShowGo(!_over && p.OnGround && !p.Frozen && !_easyGo && !_easyRoll && !EasyTaxi);
        _in.SetSpeedLabels(p.OnGround);
    }

    private bool EasyTaxi => _m.Kind == Kind.Taxi && _taxiStage < 5;

    private void EasyGo()
    {
        if (_over || _easyGo) return;
        _easyGo = true;
        _easyRoll = false;
        _easyFinal = false;
        _hud.Toast("Drag anywhere to steer", Color.white, 3f);
    }

    private void EasyGround(FlAircraft p, ref FlControls c, float kt, bool fast, bool slow)
    {
        if (EasyTaxi)
        {
            // taksi: kendi yuvarlanir; kirmizi bekleme okunun onunde kendi durur
            float gs = GroundKt(), want = _taxiStage == 2 || _taxiStage == 4 ? (fast ? 24f : 15f) : 0f;
            if (_taxiStage == 2 && _routeIdx == _holdIdx)
            {
                Vector3 w = _route[_holdIdx], q = p.transform.position;
                float d = new Vector2(q.x - w.x, q.z - w.z).magnitude;
                want = Mathf.Min(want, d < 14f ? 0f : 4f + d * 0.14f);
            }
            if (slow) want = 0f;
            _easyThr = want <= 0f ? 0f : Mathf.Clamp(0.16f + (want - gs) * 0.03f, 0f, 0.5f);
            c.Brake = want <= 0f || gs > want + 5f;
            return;
        }
        if (_easyGo && !_easyRoll)
        {
            // kisa ve heyecanli kalkis kosusu (~12 sn); havada itki normale doner
            p.N1 = Mathf.MoveTowards(p.N1, slow ? 0.2f : 1f, Time.deltaTime * 0.45f);
            p.Push = slow || p.Frame.Fighter ? 0f : 4.6f * Mathf.InverseLerp(0.3f, 1f, p.N1);
            _easyThr = slow ? 0f : 1f;
            c.Brake = slow;
            if (kt >= p.Frame.Vr) c.Pitch = Mathf.Max(c.Pitch, 0.6f);        // burun kendiliginden kalkar
            return;
        }
        _easyThr = 0f;
        p.Push = 0f;
        c.Brake = true;
        if (_easyRoll && kt < 6f && _m.Kind == Kind.Free) { _easyRoll = false; _easyGo = false; }
    }

    private void EasyAir(FlAircraft p, ref FlControls c, float kt, bool fast, bool slow, float dt)
    {
        float ra = p.RadioAlt, vs = p.VerticalSpeed;
        // agir ucak da parmaga cabuk cevap versin: yatis yonunde ek donus (savasta EasyAim kendi ayarlar)
        if (_combat == null)
        {
            float turn = Mathf.Abs(p.Bank) > 6f && Mathf.Abs(c.Roll) > 0.12f && Mathf.Sign(p.Bank) == Mathf.Sign(c.Roll)
                ? c.Roll * (_m.Kind == Kind.Airdrop ? 8f : _easyFinal ? 1.5f : 4f) : 0f;
            p.TurnBoost = Mathf.MoveTowards(p.TurnBoost, turn, dt * 8f);
        }
        bool engines = !(_m.Kind == Kind.Deadstick && _enginesOut);

        p.Push = Mathf.MoveTowards(p.Push, 0f, dt * 1.2f);

        // inise mi gidiyor?
        switch (_m.Kind)
        {
            case Kind.Landing:
            case Kind.Deadstick: _easyFinal = true; break;
            case Kind.Circuit: _easyFinal = _gateIdx >= Mathf.Min(5, _gates.Count); break;
            case Kind.Free: _easyFinal = !fast && FreeFinal(p, ra, vs, _easyFinal); break;
            default: _easyFinal = false; break;
        }
        if (_easyFinal) _easyRoll = true;                                  // teker degince frenle
        else if (ra > 30f) { _easyRoll = false; _easyGo = false; }

        // hiz
        if (_easyGo && ra < 60f)
        {
            _easyThr = 1f;
            c.Pitch = Mathf.Max(c.Pitch, 0.3f);
        }
        else if (engines)
        {
            float want = EasySpeed(p, ra);
            if (fast) want = p.Frame.Vmo - 15f;
            else if (slow) want = Mathf.Max(p.Frame.VrefFor(p.Flaps) + 4f, want * 0.72f);
            float acc = Mathf.Clamp((want - kt) * 0.22f, -7f, 7f);
            _easyThr += Mathf.Clamp((acc - _easyAcc) * 0.09f, -0.4f, 0.4f) * dt;
            if (want - kt > 70f) _easyThr = Mathf.MoveTowards(_easyThr, 1f, dt * 0.7f);
            else if (kt - want > 45f) _easyThr = Mathf.MoveTowards(_easyThr, 0f, dt * 0.7f);
            if (_easyFinal && ra < 7f && vs < 0f) _easyThr = Mathf.MoveTowards(_easyThr, 0f, dt * 0.8f);
            if (_combat != null && !fast && kt - want > 12f) p.Push = -Mathf.Min(9f, (kt - want) * 0.14f);      // govde freni: tasimayi bozmadan yavaslatir
        }

        // takim ve flap
        _easyGearT += dt;
        bool gear = _easyFinal ? (_m.Kind != Kind.Deadstick || ra < 420f) : _easyGo && ra < 45f;
        if (gear != p.GearDown && _easyGearT > 1f && !(p.OnGround)) { p.GearDown = gear; _easyGearT = 0f; _audio.Beep(700f, 0.06f); }
        int flaps = p.Flaps;
        if (_easyFinal)
        {
            bool dead = _m.Kind == Kind.Deadstick;
            int want = dead ? (ra < 160f ? 4 : ra < 300f ? 2 : 1) : ra < 330f ? 4 : 2;
            if (want > flaps && kt < p.Frame.FlapMaxKt[flaps + 1] - 4f) flaps++;
        }
        else if (_m.Kind != Kind.Airdrop && flaps > 0 && ra > 60f && kt > 172f) flaps--;
        if (flaps != p.Flaps && Mathf.Abs(p.FlapPos - p.Flaps * 0.25f) < 0.03f) p.Flaps = flaps;

        bool guided = _easyFinal && EasyGuide(p, ref c, ra);
        if (_combat != null && (_m.Kind == Kind.Dogfight || _m.Kind == Kind.Intercept)) EasyAim(p, ref c);

        // yumusak taban: inis disinda yere / tepeye dalmaz
        if (!guided && !(_easyGo && ra < 60f) && !(_easyFinal && ra < 25f))
        {
            Vector3 q = p.transform.position, v = p.Velocity;
            float need = 0f;
            for (int i = 1; i <= 3; i++)
            {
                float t = i * 2.2f, gh = _world.GroundHeight(q.x + v.x * t, q.z + v.z * t);
                need = Mathf.Max(need, Mathf.Max(gh, 0f) + 45f - (q.y + v.y * t));
            }
            if (need > 0f)
            {
                c.Pitch = Mathf.Max(c.Pitch, Mathf.Clamp(0.25f + need * 0.012f, 0f, 1f));
                c.Roll *= Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(need / 120f));       // yan yatarken burun kalkmaz: once kanatlar duzelir
            }
        }
    }

    /// <summary>
    /// Son yaklasma yardimi: pistin onunde ucak suzulus hattina ve orta cizgiye kendiliginden cekilir;
    /// oyuncunun parmagi hala etkilidir ama kucuk hatalar inisi bozmaz.
    /// </summary>
    private bool EasyGuide(FlAircraft p, ref FlControls c, float ra)
    {
        int r = _m.Kind == Kind.Free ? (Vector3.Dot(p.transform.forward, FlAirport.RunwayDir(0)) > 0f ? 0 : 1) : _m.Runway;
        Vector3 dir = FlAirport.RunwayDir(r), aim = FlAirport.AimPoint(r), d = aim - p.transform.position;
        float along = Vector3.Dot(d, dir), side = d.x * dir.z - d.z * dir.x;
        if (along > 2600f || along < -1500f || Mathf.Abs(side) > 260f || Vector3.Dot(p.transform.forward, dir) < 0.8f) return false;
        float k = Mathf.Clamp01((2600f - along) / 1100f) * 0.8f;                 // yaklastikca guclenir
        Vector3 v = p.Velocity;
        float fpa = Mathf.Atan2(v.y, Mathf.Max(20f, new Vector2(v.x, v.z).magnitude)) * Mathf.Rad2Deg;
        float want = ra < 13f ? -0.55f - ra * 0.13f : Mathf.Clamp(-Mathf.Atan2(ra, Mathf.Max(150f, along)) * Mathf.Rad2Deg, -5f, -1.5f);
        c.Pitch = Mathf.Lerp(c.Pitch, Mathf.Clamp((want - fpa) * 0.28f, -0.7f, 0.9f), k);
        // yanal: orta cizgiye yumusak donus, alcakta kanatlar duz
        float vSide = v.x * dir.z - v.z * dir.x;
        float bank = Mathf.Clamp(side * 0.16f - vSide * 1.5f, -16f, 16f) * (ra < 8f ? 0.3f : 1f);
        c.Roll = Mathf.Lerp(c.Roll, bank / Mathf.Max(10f, p.Frame.BankLimitEasy), k);
        if (ra < 8f) c.Yaw = Mathf.Clamp(Mathf.DeltaAngle(p.Heading, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg) * 0.08f, -0.6f, 0.6f);
        return true;
    }

    /// <summary>Nisan yardimi: hedef burnun yakinindayken ucak yesil artiyi hedefe dogru hafifce ceker. Sert cekiste karismaz.</summary>
    private void EasyAim(FlAircraft p, ref FlControls c)
    {
        FlCombat.Target t = _combat.Nearest();
        float boost = 0f;
        if (t != null && Mathf.Abs(p.Bank) > 25f && Mathf.Abs(c.Roll) > 0.15f)
        {
            Vector3 td = t.T.position - p.transform.position;
            float yaw = Vector3.SignedAngle(new Vector3(p.transform.forward.x, 0f, p.transform.forward.z), new Vector3(td.x, 0f, td.z), Vector3.up);
            if (td.sqrMagnitude < 25e6f && Mathf.Sign(yaw) == Mathf.Sign(p.Bank) && Mathf.Sign(yaw) == Mathf.Sign(c.Roll))
                boost = Mathf.Sign(yaw) * 9f * Mathf.Clamp01((Mathf.Abs(yaw) - 6f) / 25f);
        }
        p.TurnBoost = Mathf.MoveTowards(p.TurnBoost, boost, Time.deltaTime * 8f);
        if (t == null) return;
        Vector3 d = t.T.position - p.transform.position;
        float dist = d.magnitude;
        if (dist > 3200f || dist < 60f) return;
        Vector3 l = p.transform.InverseTransformDirection(d + (t.Vel - p.Velocity) * (dist / 1000f)).normalized;
        float off = Mathf.Acos(Mathf.Clamp(l.z, -1f, 1f)) * Mathf.Rad2Deg;
        if (off > 40f)
        {
            // hedef yanda / arkada: oyuncu o yone cekiyorsa jet irtifasini koruyarak sıkı doner
            if (dist > 5000f || Mathf.Abs(c.Roll) < 0.15f || Mathf.Sign(c.Roll) != Mathf.Sign(l.x)) return;
            float el = Mathf.Asin(Mathf.Clamp(d.y / dist, -1f, 1f)) * Mathf.Rad2Deg, vm = Mathf.Max(20f, p.Velocity.magnitude);
            float fpa = Mathf.Asin(Mathf.Clamp(p.Velocity.y / vm, -1f, 1f)) * Mathf.Rad2Deg;
            c.Roll = Mathf.Sign(l.x) * Mathf.Min(1f, 64f / Mathf.Max(10f, p.Frame.BankLimitEasy));
            c.Pitch = Mathf.Clamp((Mathf.Clamp(el, -8f, 15f) - fpa) * 0.12f, -0.3f, 1f);
            return;
        }
        // oyuncu ters yone tam basiyorsa birakir, ayni yone cekiyorsa guclu yardim eder
        bool against = Mathf.Abs(c.Roll) > 0.6f && Mathf.Sign(c.Roll) != Mathf.Sign(l.x) && off > 6f;
        float k = Mathf.Clamp01((40f - off) / 16f) * (against ? 0.15f : 0.85f);
        float want = Mathf.Clamp(Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg * 7f, -66f, 66f);
        c.Pitch = Mathf.Lerp(c.Pitch, Mathf.Clamp(Mathf.Atan2(l.y, l.z) * Mathf.Rad2Deg * 0.16f, -0.6f, 1f), k);
        c.Roll = Mathf.Lerp(c.Roll, Mathf.Clamp(want / Mathf.Max(10f, p.Frame.BankLimitEasy), -1f, 1f), k);
    }

    /// <summary>Serbest ucus: piste dogru alcalan ucak inis ayarina kendiliginden gecer.</summary>
    private bool FreeFinal(FlAircraft p, float ra, float vs, bool was)
    {
        Vector3 q = p.transform.position;
        for (int r = 0; r < 2; r++)
        {
            Vector3 dir = FlAirport.RunwayDir(r), d = FlAirport.AimPoint(r) - q;
            float along = Vector3.Dot(d, dir), side = Mathf.Abs(d.x * dir.z - d.z * dir.x);
            if (Vector3.Dot(p.transform.forward, dir) < 0.8f || side > 500f || along < -900f || along > 6500f) continue;
            if (was ? ra < 520f : ra < 420f && vs < -0.8f && along > 300f) return true;
        }
        return false;
    }

    private float EasySpeed(FlAircraft p, float ra)
    {
        float vref = p.Frame.VrefFor(4);
        if (_easyFinal) return ra > 330f ? vref + 26f : vref + 6f;
        switch (_m.Kind)
        {
            case Kind.Supersonic: return _gateIdx <= 2 ? p.Frame.Vmo : 470f;
            case Kind.Airdrop: return 152f;
            case Kind.Dogfight:
            case Kind.Intercept:
                // yakinda hizini hedefe uydurur: onune gecip kacirmaz
                FlCombat.Target n = _combat != null ? _combat.Nearest() : null;
                if (n == null) return 400f;
                Vector3 to = n.T.position - p.transform.position;
                float dn = to.magnitude, side = Vector3.Angle(p.transform.forward, to);
                // hedef yanda / arkada kaldiysa yavaslayip dar doner; yoksa cevresinde genis daire cizip kalir
                if (side > 35f && dn < 5000f) return 240f;
                return Mathf.Clamp(n.Vel.magnitude * FlAircraft.Kt + (dn - 380f) * 0.16f, 235f, 400f);
            case Kind.Free: return Mathf.Min(p.Frame.Fighter ? 380f : 235f, p.Frame.Vmo * 0.8f);
            default: return 198f;
        }
    }

    /// <summary>Hedef yazisi: gaz / takim / flap anlatan satirlar yerine tek parmaklik sade cumleler.</summary>
    private void EasyText()
    {
        if (!Simple) return;
        FlAircraft p = _plane;
        if (EasyTaxi)
        {
            if (_taxiStage == 2) _phaseText = _routeIdx == _holdIdx ? "Stopping at the red arrow" : "Drag to steer, follow the yellow arrows";
            return;
        }
        if (p.OnGround)
        {
            _phaseText = _easyRoll ? "Braking to a stop..." : !_easyGo ? "Tap TAKE OFF" : p.Ias < p.Frame.Vr ? "Speeding up, keep it straight" : "Lifting off!";
            return;
        }
        switch (_m.Kind)
        {
            case Kind.Landing:
            case Kind.Circuit:
            case Kind.Deadstick:
            case Kind.Takeoff:
            case Kind.Taxi:
                if (_m.Kind == Kind.Deadstick && !_enginesOut) return;
                _phaseText = !_easyFinal ? "Drag to steer, fly through the rings"
                    : p.RadioAlt < 15f ? "Hold it steady, touching down" : _gateIdx < _gates.Count ? "Follow the rings to the runway" : "Aim for the white blocks";
                break;
            case Kind.Supersonic:
                if (_gateIdx <= 2) _phaseText = p.Mach < 1f ? "Fly to the gold gates, speed is building" : "SUPERSONIC! Hold it through the gold gates";
                else _phaseText = p.Mach > 0.95f ? "Hold SLOW for the last gate" : "Fly through the last gate";
                break;
            case Kind.Airdrop:
                if (_phaseText.StartsWith("Descend")) _phaseText = "Drag down, fly lower to the smoke";
                else if (_phaseText.StartsWith("Slow")) _phaseText = "Slowing down for the drop...";
                break;
            case Kind.Dogfight:
                if (_phaseText.StartsWith("Chase")) _phaseText = "Chase the drone, turn toward the marker";
                break;
            case Kind.Free:
                _phaseText = _easyFinal ? "Landing, keep the runway in the middle" : "Drag anywhere to fly";
                break;
        }
    }
}
