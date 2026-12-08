using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Haritanin ustunde canli, eglenceli ortam: kus surusu, ucak, helikopter, sicak hava balonu,
/// bulut golgeleri, ruzgar cizgileri; temaya gore yaprak (sonbahar) ve kar (karli harita).
/// Hepsi sadece gorsel; carpisma yok, oyunu etkilemez.
/// Bos bir yere dokununca: kuslar civildayip hizla kacar, balon patlar, helikopter gaza basar.
/// MobileBootstrap gameplay sahnelerinde otomatik kurar.
/// </summary>
[DisallowMultipleComponent]
public sealed class Ambience : MonoBehaviour
{
    public static Ambience Instance { get; private set; }

    // level -> harita temasi (make_level.THEME ile ayni)
    private static readonly string[] Themes =
    {
        "park", "autumn", "city", "park", "city", "desert", "autumn", "snow", "desert", "city",
        "snow", "park", "desert", "autumn", "city", "snow", "park", "desert", "autumn", "night",
        "water", "parking", "beach", "park", "city", "desert", "autumn", "snow", "night", "water",
        "parking", "beach", "park", "city", "desert", "autumn", "snow", "night", "water", "parking",
        "beach", "park", "city", "desert", "autumn", "snow", "night", "water", "parking", "beach"
    };

    private const int OrderCloud = 870;
    private const int OrderWind = 880;
    private const int OrderShadow = 890;
    private const int OrderFlyer = 900;
    private const int OrderTop = 910;

    private sealed class Tappable
    {
        public Transform T;
        public float Radius;
        public System.Action OnTap;
    }

    private readonly List<Tappable> _tappables = new List<Tappable>();
    private readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
    private Camera _cam;
    private Material _mat;
    private int _layerId;
    private string _theme = "park";
    private Vector2 _wind = Vector2.right;

    public static void Ensure()
    {
        if (Board3D.Active) return;      // 3D bulmacada ust-bakis 2D kus/balon cizimleri kullanilmaz
        if (FindFirstObjectByType<Ambience>() != null) return;
        new GameObject("Ambience").AddComponent<Ambience>();
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        _cam = Camera.main;
        if (_cam == null) { enabled = false; return; }

        // en ustteki sorting layer: her seyin (arabalar dahil) ustunde gorunsun
        // sahnedeki sprite'larla ayni malzeme (URP 2D isiklandirmasi ayni olsun)
        PuzzleCarController anyCar = FindFirstObjectByType<PuzzleCarController>();
        SpriteRenderer refSr = anyCar != null ? anyCar.GetComponent<SpriteRenderer>() : null;
        if (refSr != null) _mat = refSr.sharedMaterial;

        SortingLayer[] layers = SortingLayer.layers;
        _layerId = layers.Length > 0 ? layers[layers.Length - 1].id : 0;

        int level = GeneratedLevels.MapOf(LevelProgression.GetCurrentLevel()); // 51+: haritanin temasi
        _theme = Themes[Mathf.Clamp(level - 1, 0, Themes.Length - 1)];

        // her levelde sabit bir ruzgar yonu (soldan saga veya sagdan sola, hafif egik)
        float ang = Random.Range(-20f, 20f) + (Random.value < 0.5f ? 0f : 180f);
        _wind = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));

        StartCoroutine(BirdLoop());
        StartCoroutine(BigLoop());
        StartCoroutine(WindLoop());
        if (_theme != "night") StartCoroutine(CloudLoop());
        if (_theme == "snow") StartCoroutine(SnowLoop());
    }

    // ---------------- dokunma ----------------

    /// <summary>Dunya noktasinda bir ucan sey varsa tepki verir. Bir sey yakalandiysa true.</summary>
    public bool TryTap(Vector2 world)
    {
        for (int i = _tappables.Count - 1; i >= 0; i--)
        {
            Tappable t = _tappables[i];
            if (t.T == null) { _tappables.RemoveAt(i); continue; }
            if (((Vector2)t.T.position - world).sqrMagnitude <= t.Radius * t.Radius)
            {
                t.OnTap?.Invoke();
                return true;
            }
        }
        return false;
    }

    private Tappable AddTappable(Transform t, float r, System.Action onTap)
    {
        Tappable tp = new Tappable { T = t, Radius = r, OnTap = onTap };
        _tappables.Add(tp);
        return tp;
    }

    // ---------------- yardimcilar ----------------

    private Sprite S(string name)
    {
        if (_sprites.TryGetValue(name, out Sprite s)) return s;
        s = Resources.Load<Sprite>("Ambience/" + name);
        _sprites[name] = s;
        return s;
    }

    private Rect View()
    {
        float h = _cam.orthographicSize;
        float w = h * _cam.aspect;
        Vector3 p = _cam.transform.position;
        return new Rect(p.x - w, p.y - h, 2f * w, 2f * h);
    }

    /// <summary>Sprite olusturur; en uzun kenari worldSize olacak sekilde olceklenir.</summary>
    private SpriteRenderer MakeSprite(string name, string sprite, float worldSize, int order, Color color, Transform parent = null)
    {
        Sprite sp = S(sprite);
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        else go.transform.SetParent(transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        if (_mat != null) sr.sharedMaterial = _mat;
        sr.color = color;
        sr.sortingLayerID = _layerId;
        sr.sortingOrder = order;
        if (sp != null)
        {
            Vector2 size = sp.bounds.size;
            float m = Mathf.Max(size.x, size.y);
            float k = m > 0.0001f ? worldSize / m : 1f;
            if (parent != null)
            {
                float ps = Mathf.Abs(parent.lossyScale.x);
                if (ps > 0.0001f) k /= ps;
            }
            go.transform.localScale = new Vector3(k, k, 1f);
        }
        return sr;
    }

    private static float AngleOf(Vector2 dir) => Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f; // sprite burnu yukari

    /// <summary>Ekranin bir ucundan digerine giden yol (gorunur alanin disindan baslar, disinda biter).</summary>
    private void Across(Vector2 dir, float margin, out Vector2 from, out Vector2 to)
    {
        Rect v = View();
        Vector2 c = v.center;
        float half = 0.5f * Mathf.Sqrt(v.width * v.width + v.height * v.height) + margin;
        Vector2 perp = new Vector2(-dir.y, dir.x);
        float side = Random.Range(-0.35f, 0.35f) * Mathf.Min(v.width, v.height);
        from = c - dir * half + perp * side;
        to = c + dir * half + perp * side;
    }

    private static Vector2 RandomDir()
    {
        float a = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    private static Color Shadow(float a) => new Color(0f, 0f, 0f, a);

    // ---------------- kuslar ----------------

    private IEnumerator BirdLoop()
    {
        yield return new WaitForSeconds(Random.Range(1.5f, 4f));
        while (true)
        {
            yield return Flock();
            float gap = _theme == "night" ? Random.Range(14f, 22f) : Random.Range(6f, 12f);
            yield return new WaitForSeconds(gap);
        }
    }

    private IEnumerator Flock()
    {
        bool gull = _theme == "water" || _theme == "beach";
        string a = gull ? "gull_a" : "bird_a";
        string b = gull ? "gull_b" : "bird_b";
        int count = Random.Range(3, 6);
        Vector2 dir = RandomDir();
        Across(dir, 1.2f, out Vector2 from, out Vector2 to);
        Vector2 perp = new Vector2(-dir.y, dir.x);
        float total = Vector2.Distance(from, to);

        var bodies = new SpriteRenderer[count];
        var shadows = new SpriteRenderer[count];
        var offsets = new Vector2[count];
        var phase = new float[count];
        float size = Random.Range(0.44f, 0.54f);
        for (int i = 0; i < count; i++)
        {
            int row = (i + 1) / 2;
            float s = i == 0 ? 0f : (i % 2 == 1 ? 1f : -1f);
            offsets[i] = -dir * (row * 0.42f) + perp * (s * row * 0.36f) + Random.insideUnitCircle * 0.05f;
            bodies[i] = MakeSprite("Bird", a, size, OrderFlyer, Color.white);
            shadows[i] = MakeSprite("BirdShadow", a, size * 0.85f, OrderShadow, Shadow(0.2f));
            phase[i] = Random.value;
            bodies[i].transform.rotation = shadows[i].transform.rotation = Quaternion.Euler(0f, 0f, AngleOf(dir));
        }

        bool startled = false;
        Tappable tap = AddTappable(bodies[0].transform, 0.45f + count * 0.12f, () =>
        {
            if (startled) return;
            startled = true;
            Sfx.Chirp();
        });
        // dokunma alani tum surunun ortasinda olsun
        GameObject hit = new GameObject("FlockHit");
        hit.transform.SetParent(transform, false);
        tap.T = hit.transform;

        float dist = 0f;
        float speed = Random.Range(1.2f, 1.6f);
        Vector2 shadowOff = new Vector2(0.35f, -0.45f);
        while (dist < total + 1.5f)
        {
            float dt = Time.deltaTime;
            float sp = startled ? speed * 2.8f : speed;
            dist += sp * dt;
            Vector2 lead = from + dir * dist;
            Vector2 avg = Vector2.zero;
            float now = Time.time;
            for (int i = 0; i < count; i++)
            {
                float wob = Mathf.Sin((now + phase[i] * 3f) * 2.2f) * 0.05f;
                Vector2 p = lead + offsets[i] + perp * wob;
                bodies[i].transform.position = new Vector3(p.x, p.y, 0f);
                shadows[i].transform.position = new Vector3(p.x + shadowOff.x, p.y + shadowOff.y, 0f);
                // kanat cirpma: 1.2 sn cirp, 0.8 sn suzul (urkunce hep cirpar)
                float cyc = (now + phase[i] * 2f) % 2f;
                bool flapping = startled || cyc < 1.2f;
                float rate = startled ? 16f : 9f;
                bool open = !flapping || Mathf.Sin((now + phase[i]) * rate * Mathf.PI) > 0f;
                Sprite sp1 = S(open ? a : b);
                bodies[i].sprite = sp1;
                shadows[i].sprite = sp1;
                avg += p;
            }
            hit.transform.position = avg / count;
            yield return null;
        }

        _tappables.Remove(tap);
        Destroy(hit);
        for (int i = 0; i < count; i++)
        {
            Destroy(bodies[i].gameObject);
            Destroy(shadows[i].gameObject);
        }
    }

    // ---------------- buyuk ucanlar ----------------

    private IEnumerator BigLoop()
    {
        yield return new WaitForSeconds(Random.Range(4f, 8f));
        while (true)
        {
            float r = Random.value;
            switch (_theme)
            {
                case "city":
                case "parking":
                    yield return r < 0.45f ? Heli() : r < 0.8f ? Plane() : Balloon();
                    break;
                case "night":
                    yield return r < 0.7f ? Plane() : Heli();
                    break;
                default:
                    yield return r < 0.4f ? Balloon() : r < 0.75f ? Plane() : Heli();
                    break;
            }
            yield return new WaitForSeconds(Random.Range(10f, 18f));
        }
    }

    private IEnumerator Plane()
    {
        Vector2 dir = RandomDir();
        Across(dir, 2f, out Vector2 from, out Vector2 to);
        float rot = AngleOf(dir);
        SpriteRenderer body = MakeSprite("Plane", "plane", 1.8f, OrderFlyer, Color.white);
        SpriteRenderer shadow = MakeSprite("PlaneShadow", "plane", 1.5f, OrderShadow, Shadow(0.14f));
        body.transform.rotation = shadow.transform.rotation = Quaternion.Euler(0f, 0f, rot);

        // gece: kanat uclarinda yanip sonen isiklar
        SpriteRenderer red = null, green = null;
        if (_theme == "night")
        {
            red = MakeSprite("LightL", "blob", 0.32f, OrderTop, new Color(1f, 0.2f, 0.2f, 0.9f), body.transform);
            green = MakeSprite("LightR", "blob", 0.32f, OrderTop, new Color(0.3f, 1f, 0.4f, 0.9f), body.transform);
            red.transform.localPosition = new Vector3(-0.9f, -0.15f, 0f);
            green.transform.localPosition = new Vector3(0.9f, -0.15f, 0f);
        }

        float total = Vector2.Distance(from, to);
        float dist = 0f;
        const float speed = 2.3f;
        Vector2 off = new Vector2(1.0f, -1.2f);
        while (dist < total)
        {
            dist += speed * Time.deltaTime;
            Vector2 p = from + dir * dist;
            body.transform.position = p;
            shadow.transform.position = p + off;
            if (red != null)
            {
                bool on = (Time.time % 1f) < 0.15f;
                red.enabled = green.enabled = on;
            }
            yield return null;
        }
        Destroy(body.gameObject);
        Destroy(shadow.gameObject);
    }

    private IEnumerator Heli()
    {
        Vector2 dir = RandomDir();
        Across(dir, 1.5f, out Vector2 from, out Vector2 to);
        Vector2 perp = new Vector2(-dir.y, dir.x);
        Vector2 ctrl = (from + to) * 0.5f + perp * Random.Range(-1.6f, 1.6f);

        SpriteRenderer body = MakeSprite("Heli", "heli", 1.3f, OrderFlyer, Color.white);
        SpriteRenderer shadow = MakeSprite("HeliShadow", "heli", 1.15f, OrderShadow, Shadow(0.18f));
        SpriteRenderer rotor = MakeSprite("Rotor", "rotor", 1.5f, OrderTop, Color.white, body.transform);
        rotor.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        SpriteRenderer rotorShadow = MakeSprite("RotorShadow", "blob", 1.4f, OrderShadow, Shadow(0.12f));

        bool boost = false;
        Tappable tap = AddTappable(body.transform, 0.75f, () =>
        {
            if (boost) return;
            boost = true;
            Sfx.Whoosh();
        });

        float u = 0f;
        float len = Vector2.Distance(from, to) * 1.1f;
        float speed = 1.3f;
        float spin = 0f;
        Vector2 off = new Vector2(0.55f, -0.7f);
        Vector2 prev = from;
        while (u < 1f)
        {
            float dt = Time.deltaTime;
            u += (boost ? speed * 3f : speed) * dt / len;
            float k = Mathf.Clamp01(u);
            Vector2 p = (1 - k) * (1 - k) * from + 2 * (1 - k) * k * ctrl + k * k * to; // egri yol
            Vector2 d = p - prev;
            if (d.sqrMagnitude > 0.000001f)
            {
                Quaternion q = Quaternion.Euler(0f, 0f, AngleOf(d.normalized));
                body.transform.rotation = q;
                shadow.transform.rotation = q;
            }
            prev = p;
            body.transform.position = p;
            shadow.transform.position = p + off;
            rotorShadow.transform.position = (Vector2)rotor.transform.position + off;
            spin += (boost ? 2200f : 1300f) * dt;
            rotor.transform.localRotation = Quaternion.Euler(0f, 0f, spin);
            yield return null;
        }
        _tappables.Remove(tap);
        Destroy(body.gameObject);
        Destroy(shadow.gameObject);
        Destroy(rotorShadow.gameObject);
    }

    private IEnumerator Balloon()
    {
        string sprite = Random.value < 0.5f ? "balloon_a" : "balloon_b";
        Color[] bits = sprite == "balloon_a"
            ? new[] { new Color(0.92f, 0.27f, 0.24f), new Color(0.98f, 0.8f, 0.24f) }
            : new[] { new Color(0.24f, 0.55f, 0.9f), Color.white, new Color(0.98f, 0.55f, 0.16f) };

        // balonlar yavas, genelde ruzgarla ayni yone
        Vector2 dir = (_wind + Random.insideUnitCircle * 0.5f).normalized;
        Across(dir, 1.2f, out Vector2 from, out Vector2 to);
        Vector2 perp = new Vector2(-dir.y, dir.x);
        SpriteRenderer body = MakeSprite("Balloon", sprite, 1.15f, OrderFlyer, Color.white);
        SpriteRenderer shadow = MakeSprite("BalloonShadow", "blob", 1.2f, OrderShadow, Shadow(0.2f));
        Vector3 baseScale = body.transform.localScale;

        bool popped = false;
        Tappable tap = AddTappable(body.transform, 0.62f, () =>
        {
            if (popped) return;
            popped = true;
        });

        float total = Vector2.Distance(from, to);
        float dist = 0f;
        float speed = Random.Range(0.4f, 0.55f);
        Vector2 off = new Vector2(0.7f, -0.9f);
        float t0 = Random.value * 10f;
        while (dist < total && !popped)
        {
            dist += speed * Time.deltaTime;
            float t = Time.time + t0;
            Vector2 p = from + dir * dist + perp * Mathf.Sin(t * 0.7f) * 0.15f;
            body.transform.position = p;
            body.transform.localScale = baseScale * (1f + Mathf.Sin(t * 1.6f) * 0.03f);
            body.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.5f) * 12f);
            shadow.transform.position = p + off;
            yield return null;
        }
        _tappables.Remove(tap);

        if (popped)
        {
            Vector2 at = body.transform.position;
            Destroy(body.gameObject);
            Destroy(shadow.gameObject);
            Sfx.BalloonPop();
            GameSettings.Vibrate();
            yield return Burst(at, bits);
            yield break;
        }
        Destroy(body.gameObject);
        Destroy(shadow.gameObject);
    }

    /// <summary>Balon patlayinca etrafa saclan renkli parcalar.</summary>
    private IEnumerator Burst(Vector2 at, Color[] cols)
    {
        const int n = 14;
        var parts = new SpriteRenderer[n];
        var vel = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Color c = cols[i % cols.Length];
            parts[i] = MakeSprite("Bit", "blob", Random.Range(0.14f, 0.24f), OrderTop, c);
            parts[i].transform.position = at;
            float a = (i / (float)n) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
            vel[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(1.6f, 3.2f);
        }
        float t = 0f;
        const float dur = 0.55f;
        while (t < dur)
        {
            float dt = Time.deltaTime;
            t += dt;
            float k = 1f - t / dur;
            for (int i = 0; i < n; i++)
            {
                vel[i] *= 1f - 4f * dt;
                parts[i].transform.position += (Vector3)(vel[i] * dt);
                Color c = parts[i].color;
                c.a = k;
                parts[i].color = c;
            }
            yield return null;
        }
        for (int i = 0; i < n; i++) Destroy(parts[i].gameObject);
    }

    // ---------------- ruzgar / bulut / yaprak / kar ----------------

    private IEnumerator WindLoop()
    {
        yield return new WaitForSeconds(Random.Range(1f, 3f));
        while (true)
        {
            int streaks = Random.Range(2, 4);
            for (int i = 0; i < streaks; i++)
            {
                StartCoroutine(WindStreak());
                yield return new WaitForSeconds(Random.Range(0.12f, 0.3f));
            }
            if (_theme == "autumn") StartCoroutine(Leaves());
            yield return new WaitForSeconds(Random.Range(3.5f, 7f));
        }
    }

    private IEnumerator WindStreak()
    {
        Rect v = View();
        Vector2 p = new Vector2(Random.Range(v.xMin, v.xMax), Random.Range(v.yMin + 1f, v.yMax - 1f));
        SpriteRenderer sr = MakeSprite("Wind", "wind", Random.Range(1.4f, 2.3f), OrderWind, new Color(1f, 1f, 1f, 0f));
        sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(_wind.y, _wind.x) * Mathf.Rad2Deg);
        float t = 0f;
        const float dur = 1.2f;
        float maxA = _theme == "snow" ? 0.4f : 0.55f;
        while (t < dur)
        {
            float dt = Time.deltaTime;
            t += dt;
            p += _wind * 2.4f * dt;
            sr.transform.position = p;
            float k = t / dur;
            sr.color = new Color(1f, 1f, 1f, maxA * Mathf.Sin(k * Mathf.PI));
            yield return null;
        }
        Destroy(sr.gameObject);
    }

    private IEnumerator Leaves()
    {
        Rect v = View();
        int n = Random.Range(3, 6);
        var leaves = new SpriteRenderer[n];
        var pos = new Vector2[n];
        var spin = new float[n];
        var ph = new float[n];
        string[] kinds = { "leaf_a", "leaf_b", "leaf_c" };
        Vector2 start = _wind.x > 0 ? new Vector2(v.xMin - 0.5f, 0f) : new Vector2(v.xMax + 0.5f, 0f);
        for (int i = 0; i < n; i++)
        {
            leaves[i] = MakeSprite("Leaf", kinds[Random.Range(0, kinds.Length)], Random.Range(0.2f, 0.3f), OrderFlyer, Color.white);
            pos[i] = new Vector2(start.x - _wind.x * Random.Range(0f, 1.5f), Random.Range(v.yMin + 1f, v.yMax - 1f));
            spin[i] = Random.Range(-320f, 320f);
            ph[i] = Random.value * 6f;
        }
        float t = 0f;
        float life = (v.width + 3f) / 2.2f;
        while (t < life)
        {
            float dt = Time.deltaTime;
            t += dt;
            for (int i = 0; i < n; i++)
            {
                pos[i] += (_wind * 2.2f + new Vector2(0f, Mathf.Sin((t + ph[i]) * 3f) * 0.6f)) * dt;
                leaves[i].transform.position = pos[i];
                leaves[i].transform.rotation = Quaternion.Euler(0f, 0f, spin[i] * t);
                // havada donerken ince-kalin gorunsun
                float f = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin((t + ph[i]) * 4f));
                Vector3 s = leaves[i].transform.localScale;
                leaves[i].transform.localScale = new Vector3(Mathf.Abs(s.y) * f, s.y, 1f);
            }
            yield return null;
        }
        for (int i = 0; i < n; i++) Destroy(leaves[i].gameObject);
    }

    private IEnumerator CloudLoop()
    {
        yield return new WaitForSeconds(Random.Range(2f, 6f));
        while (true)
        {
            StartCoroutine(CloudShadow());
            yield return new WaitForSeconds(Random.Range(9f, 16f));
        }
    }

    private IEnumerator CloudShadow()
    {
        Vector2 dir = _wind;
        float size = Random.Range(4f, 6f);
        Across(dir, size * 0.6f, out Vector2 from, out Vector2 to);
        SpriteRenderer sr = MakeSprite("CloudShadow", "cloud", size, OrderCloud, Shadow(0.11f));
        float total = Vector2.Distance(from, to);
        float dist = 0f;
        float speed = Random.Range(0.35f, 0.5f);
        while (dist < total)
        {
            dist += speed * Time.deltaTime;
            sr.transform.position = from + dir * dist;
            yield return null;
        }
        Destroy(sr.gameObject);
    }

    private IEnumerator SnowLoop()
    {
        const int n = 28;
        var flakes = new SpriteRenderer[n];
        var pos = new Vector2[n];
        var spd = new float[n];
        var ph = new float[n];
        Rect v = View();
        for (int i = 0; i < n; i++)
        {
            flakes[i] = MakeSprite("Flake", "flake", Random.Range(0.08f, 0.16f), OrderTop, new Color(1f, 1f, 1f, Random.Range(0.6f, 0.95f)));
            pos[i] = new Vector2(Random.Range(v.xMin, v.xMax), Random.Range(v.yMin, v.yMax));
            spd[i] = Random.Range(0.35f, 0.7f);
            ph[i] = Random.value * 6f;
        }
        while (true)
        {
            float dt = Time.deltaTime;
            float t = Time.time;
            v = View();
            for (int i = 0; i < n; i++)
            {
                pos[i] += (new Vector2(_wind.x * 0.35f + Mathf.Sin(t * 1.3f + ph[i]) * 0.15f, -spd[i])) * dt;
                // ekrandan cikan tanecik karsi kenardan geri gelir
                if (pos[i].y < v.yMin - 0.2f) { pos[i].y = v.yMax + 0.2f; pos[i].x = Random.Range(v.xMin, v.xMax); }
                if (pos[i].x < v.xMin - 0.2f) pos[i].x = v.xMax + 0.2f;
                else if (pos[i].x > v.xMax + 0.2f) pos[i].x = v.xMin - 0.2f;
                flakes[i].transform.position = pos[i];
                flakes[i].transform.rotation = Quaternion.Euler(0f, 0f, t * 40f + ph[i] * 60f);
            }
            yield return null;
        }
    }
}
