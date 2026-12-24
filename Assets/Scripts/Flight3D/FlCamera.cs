using UnityEngine;

/// <summary>
/// Ucus kamerasi: TAKIP (arkadan, ufuk hep duz), YAKIN TAKIP, KOKPIT (burun), KULE (havalimani kulesinden
/// zoom) ve YANDAN GECIS (sinematik). Parmakla surukleyince takip kamerasi ucagin etrafinda doner, birakinca
/// yavasca geri gelir. Hiza gore FOV, yerde tekerlek titresimi, inis darbesi, stall titremesi.
/// </summary>
public sealed class FlCamera : MonoBehaviour
{
    public enum Mode { Chase, Close, Cockpit, Tower, Flyby }

    public Camera Cam { get; private set; }
    public Mode Current { get; private set; } = Mode.Chase;
    public FlAircraft Target;
    public FlInput In;

    /// <summary>Yer araci (otobus) takibi: doluysa ucak yerine bu izlenir.</summary>
    public Transform Follow;
    public float FollowDist = 20f, FollowHeight = 7f;
    /// <summary>Sabit kamera (ara sahne): Fixed acikken konum / bakis noktasi kullanilir.</summary>
    public bool Fixed;
    public Vector3 FixedPos, FixedLook;
    public float FixedFov = 50f;
    private float _fYaw;

    private float _yaw, _pitch = -8f;
    private float _orbitYaw, _orbitPitch;
    private float _orbitIdle;
    private float _shake, _impulse;
    private Vector3 _flybyPos;
    private float _flybyT;
    private Renderer[] _bodyRenderers;

    public static FlCamera Create(Transform parent)
    {
        GameObject go = new GameObject("FlightCamera");
        go.transform.SetParent(parent, false);
        go.tag = "MainCamera";
        Camera c = go.AddComponent<Camera>();
        c.orthographic = false;
        c.fieldOfView = 70f;
        c.nearClipPlane = 2f;
        c.farClipPlane = 32000f;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.55f, 0.72f, 0.92f);
        c.allowHDR = false;
        // tek ses dinleyicisi: onceki sahne (menu) kapanana kadar onun dinleyicisi de acik kaliyordu ("2 audio listeners" uyarisi)
        foreach (AudioListener al in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) al.enabled = false;
        go.AddComponent<AudioListener>();
        FlCamera fc = go.AddComponent<FlCamera>();
        fc.Cam = c;
        return fc;
    }

    public void SetMode(Mode m)
    {
        Current = m;
        _orbitYaw = _orbitPitch = 0f;
        if (Target != null)
        {
            if (_bodyRenderers == null && Target.Visual != null) _bodyRenderers = Target.Visual.GetComponentsInChildren<Renderer>(true);
            if (_bodyRenderers != null)
                foreach (Renderer r in _bodyRenderers) if (r != null) r.enabled = m != Mode.Cockpit;
            if (m == Mode.Flyby) StartFlyby();
            _yaw = Target.Heading;
        }
        Cam.nearClipPlane = m == Mode.Cockpit ? 0.35f : (m == Mode.Tower || m == Mode.Flyby ? 3f : (m == Mode.Close ? 1.2f : 2f));
    }

    public Mode Next()
    {
        Mode m = (Mode)(((int)Current + 1) % 5);
        SetMode(m);
        return m;
    }

    public static string Name(Mode m)
    {
        switch (m)
        {
            case Mode.Close: return "CLOSE CHASE";
            case Mode.Cockpit: return "COCKPIT";
            case Mode.Tower: return "TOWER";
            case Mode.Flyby: return "FLYBY";
            default: return "CHASE";
        }
    }

    public void Impulse(float k) => _impulse = Mathf.Max(_impulse, k);

    /// <summary>Yer araci takip kamerasi (arkadan, hafif yukaridan; parmakla dondurulebilir).</summary>
    private void FollowCam()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (In != null)
        {
            Vector2 d = In.ConsumeCamDrag();
            if (d.sqrMagnitude > 0f) { _orbitYaw += d.x * 70f; _orbitPitch = Mathf.Clamp(_orbitPitch - d.y * 50f, -20f, 60f); _orbitIdle = 0f; }
            else if (!In.CamTouching)
            {
                _orbitIdle += dt;
                if (_orbitIdle > 2.5f) { _orbitYaw = Mathf.LerpAngle(_orbitYaw, 0f, dt * 1.5f); _orbitPitch = Mathf.Lerp(_orbitPitch, 0f, dt * 1.5f); }
            }
        }
        Vector3 fwd = Follow.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
        float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        _fYaw = Mathf.LerpAngle(_fYaw, yaw, 1f - Mathf.Exp(-dt * 3.5f));
        float pitch = Mathf.Atan2(FollowHeight, FollowDist) * Mathf.Rad2Deg + _orbitPitch;
        Quaternion rot = Quaternion.Euler(pitch, _fYaw + _orbitYaw, 0f);
        Vector3 pivot = Follow.position + Vector3.up * 2.2f;
        Vector3 want = pivot - rot * Vector3.forward * Mathf.Sqrt(FollowDist * FollowDist + FollowHeight * FollowHeight);
        if (FlWorld.Instance != null)
        {
            float g = FlWorld.Instance.GroundHeight(want.x, want.z) + 1.5f;
            if (want.y < g) want.y = g;
        }
        transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-dt * 8f));
        Vector3 look = pivot + Quaternion.Euler(0f, _fYaw + _orbitYaw, 0f) * Vector3.forward * (FollowDist * 0.5f);
        transform.rotation = Quaternion.LookRotation(look - transform.position);
        float fov = Cam.aspect < 1f ? 72f : 58f;
        Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, fov, 1f - Mathf.Exp(-dt * 4f));
    }

    public void Snap()
    {
        if (Target == null) return;
        _yaw = Target.Heading;
        _pitch = -8f;
        LateUpdate();
    }

    private void StartFlyby()
    {
        Vector3 p = Target.transform.position;
        Vector3 v = Target.Velocity.sqrMagnitude > 4f ? Target.Velocity.normalized : Target.transform.forward;
        Vector3 side = Vector3.Cross(Vector3.up, v).normalized;
        _flybyPos = p + v * Mathf.Clamp(Target.Velocity.magnitude * 4f, 150f, 600f) + side * 40f + Vector3.up * 8f;
        if (FlWorld.Instance != null)
            _flybyPos.y = Mathf.Max(_flybyPos.y, FlWorld.Instance.GroundHeight(_flybyPos.x, _flybyPos.z) + 3f);
        _flybyT = 0f;
    }

    private void LateUpdate()
    {
        if (Fixed)
        {
            float fdt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            // elde tutulan kamera hissi: cok hafif, yavas salinim (sabit sehpa gibi olu durmasin)
            float tt = Time.unscaledTime;
            Vector3 sway = new Vector3(Mathf.PerlinNoise(tt * 0.23f, 1.7f) - 0.5f, Mathf.PerlinNoise(4.1f, tt * 0.19f) - 0.5f, Mathf.PerlinNoise(tt * 0.17f, 8.3f) - 0.5f) * 0.7f;
            transform.position = Vector3.Lerp(transform.position, FixedPos + sway, 1f - Mathf.Exp(-fdt * 3f));
            Quaternion want = Quaternion.LookRotation(FixedLook - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-fdt * 4f));
            float ff = Cam.aspect < 1f ? Mathf.Min(FixedFov * 1.3f, 84f) : FixedFov;
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, ff, 1f - Mathf.Exp(-fdt * 3f));
            return;
        }
        if (Follow != null)
        {
            FollowCam();
            return;
        }
        if (Target == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        Transform a = Target.transform;
        Vector3 tp = a.position;

        // kullanici surukleme -> yorunge
        if (In != null)
        {
            Vector2 d = In.ConsumeCamDrag();
            if (d.sqrMagnitude > 0f)
            {
                _orbitYaw += d.x * 70f;
                _orbitPitch = Mathf.Clamp(_orbitPitch - d.y * 50f, -60f, 70f);
                _orbitIdle = 0f;
            }
            else if (!In.CamTouching)
            {
                _orbitIdle += dt;
                if (_orbitIdle > 2.5f)
                {
                    _orbitYaw = Mathf.LerpAngle(_orbitYaw, 0f, dt * 1.5f);
                    _orbitPitch = Mathf.Lerp(_orbitPitch, 0f, dt * 1.5f);
                }
            }
        }

        // titresim
        float speed = Target.Velocity.magnitude;
        // hafif titresim: yerde tekerlek tingirtisi ve tutunma kaybinda (buffet) cok az; carpma / inis darbesi ayri
        float rumble = Target.OnGround ? Mathf.Clamp01(speed / 70f) * 0.02f : 0f;
        float shakeAmt = rumble + Target.Buffet * 0.08f + _impulse;
        _impulse = Mathf.MoveTowards(_impulse, 0f, dt * 1.2f);
        _shake += dt * 31f;
        Vector3 jitter = new Vector3(Mathf.PerlinNoise(_shake, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, _shake) - 0.5f, 0f) * shakeAmt;

        float fov = 55f;
        switch (Current)
        {
            case Mode.Cockpit:
            {
                transform.position = Target.EyePoint;
                Quaternion look = a.rotation * Quaternion.Euler(_orbitPitch * -1f + 6f, _orbitYaw, 0f);
                transform.rotation = look * Quaternion.Euler(jitter.y * 4f, jitter.x * 4f, 0f);
                fov = 62f;
                break;
            }
            case Mode.Tower:
            {
                Vector3 tower = new Vector3(FlAirport.TaxiX + 120f, FlAirport.Elev + 50f, -560f);
                if (Vector3.Distance(tower, tp) > 9000f) tower = tp + Vector3.back * 600f + Vector3.up * 150f + Vector3.right * 300f;
                transform.position = tower;
                transform.rotation = Quaternion.LookRotation(tp - tower);
                float dist = Vector3.Distance(tower, tp);
                fov = Mathf.Clamp(2f * Mathf.Atan(60f / dist) * Mathf.Rad2Deg, 2.5f, 60f);
                break;
            }
            case Mode.Flyby:
            {
                _flybyT += dt;
                if (Vector3.Dot(tp - _flybyPos, Target.Velocity) > 0f && Vector3.Distance(tp, _flybyPos) > 400f || _flybyT > 14f) StartFlyby();
                transform.position = _flybyPos;
                transform.rotation = Quaternion.LookRotation(tp - _flybyPos);
                fov = Mathf.Clamp(2f * Mathf.Atan(45f / Vector3.Distance(tp, _flybyPos)) * Mathf.Rad2Deg, 8f, 60f);
                break;
            }
            default:
            {
                bool close = Current == Mode.Close;
                // yon: ucak burnu (yerde) / hiz vektoru (havada) karisimi, ufuk duz
                Vector3 fwd = a.forward;
                if (!Target.OnGround && speed > 30f) fwd = Vector3.Slerp(fwd, Target.Velocity.normalized, 0.35f);
                // hedef modunda kamera nisan halkasini izler: oyuncu nereye bakarsa ucak oraya doner
                bool aim = In != null && In.AimActive;
                if (aim) fwd = Vector3.Slerp(fwd, In.AimDir, 0.7f).normalized;
                float targetYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                float targetPitch = -Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg * (aim ? 0.8f : 0.55f) + (close ? -6f : -9f);
                _yaw = Mathf.LerpAngle(_yaw, targetYaw, 1f - Mathf.Exp(-dt * (Target.OnGround ? 6f : 3.2f)));
                _pitch = Mathf.Lerp(_pitch, targetPitch, 1f - Mathf.Exp(-dt * 2.5f));
                Quaternion rot = Quaternion.Euler(_pitch + _orbitPitch, _yaw + _orbitYaw, 0f);
                float size = Mathf.Clamp(Target.Frame.ViewSize / 36f, 0.42f, 1.4f);
                float dist = (close ? 34f : 60f) * size * (Cam.aspect < 1f ? 1.05f : 1f);
                dist += Mathf.Clamp(speed - 60f, 0f, 120f) * 0.05f;
                Vector3 pivot = tp + Vector3.up * ((close ? 4f : 6f) * size);
                Vector3 want = pivot - rot * Vector3.forward * dist;
                // arazinin altina girme
                if (FlWorld.Instance != null)
                {
                    float g = FlWorld.Instance.GroundHeight(want.x, want.z) + 2.5f;
                    if (want.y < g) want.y = g;
                }
                transform.position = want;
                // dikey ekranda ucak ekranin alt kismina otursun, onu (ufuk ve pist) gorunsun
                Vector3 lookAt = pivot + a.forward * 6f + Vector3.up * (Cam.aspect < 1f ? dist * 0.06f : 0f);
                transform.rotation = Quaternion.LookRotation(lookAt - want) * Quaternion.Euler(jitter.y * 2f, jitter.x * 2f, 0f);
                fov = (close ? 58f : 55f) + Mathf.Clamp((speed - 80f) * 0.05f, 0f, 9f);
                break;
            }
        }
        // dikey ekran: yatay gorus acisi daralmasin diye dikey FOV buyutulur
        if (Cam.aspect < 1f) fov = Mathf.Min(fov * 1.3f, 84f);
        Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, fov, 1f - Mathf.Exp(-dt * 5f));
    }
}
