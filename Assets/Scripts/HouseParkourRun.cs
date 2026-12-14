using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Parkour nad lávou: kameny, pohyblivé plošiny, rotující tyč, mizející dlaždice,
/// výtah, úzký trám a zlatá sušenka v cíli. Pád do lávy = návrat na checkpoint.
/// Každý dům (seed) generuje výrazně jinou trať – 8 stylů, vždy zdolatelných + vizuální efekty
/// (láva, jiskry, checkpoint flash, confetti, goal beacon).
/// </summary>
public class HouseParkourRun : MonoBehaviour
{
    public const float HallWidth = 18f, HallDepth = 44f, HallHeight = 14f;
    const float LavaFrom = 4.5f;
    const float Thick = 0.35f;

    enum Type { Solid, Checkpoint, Moving, Vanishing, Lift }

    class Plat
    {
        public Type type;
        public Transform t;
        public Vector3 basePos;
        public Vector2 size;
        public float amp, phase;
        public float stood = -1f;
        public bool wasOn;           // pro checkpoint flash
        public Renderer rend;        // cache pro pulse
        public ParticleSystem vanishFx;
    }

    public Transform GoalTrigger { get; private set; }
    public float Elapsed => time;
    public int Falls => falls;

    readonly List<Plat> plats = new List<Plat>();
    readonly List<Transform> confetti = new List<Transform>();
    Transform sweeper, trophy, lava;
    System.Random rnd;
    float side = 1f;
    float speed = 1f, sweepSpeed = 80f, phaseOffset;
    bool started;
    Vector3 sweeperCenter;
    Vector3 checkpoint;
    Transform player;
    CharacterController cc;
    float time, clock, confettiTime;
    int falls;
    bool finished;

    // --- VFX ---
    ParticleSystem lavaEmbers;
    ParticleSystem finishBurst;
    ParticleSystem respawnFlash;
    Transform goalBeacon;
    Light goalLight;
    Material lavaMat;
    float lavaPulse;
    Vector3 goalPos;

    static readonly Dictionary<Color, Material> glowCache = new Dictionary<Color, Material>();
    static readonly Dictionary<Color, Material> solidCache = new Dictionary<Color, Material>();

    static readonly Color Stone = new Color(0.30f, 0.32f, 0.42f);
    static readonly Color Green = new Color(0.15f, 0.9f, 0.4f);
    static readonly Color Cyan = new Color(0.1f, 0.8f, 1f);
    static readonly Color Purple = new Color(0.75f, 0.25f, 1f);
    static readonly Color Orange = new Color(1f, 0.35f, 0.05f);
    static readonly Color Red = new Color(1f, 0.1f, 0.15f);
    static readonly Color Gold = new Color(1f, 0.75f, 0.1f);

    public static HouseParkourRun Build(Transform room, Vector3 entry, int seed, GameObject trophyPrefab)
    {
        var go = new GameObject("Parkour");
        go.transform.SetParent(room, false);
        go.transform.localPosition = entry;
        var run = go.AddComponent<HouseParkourRun>();
        run.rnd = new System.Random(seed * 31 + 7);
        run.BuildCourse(trophyPrefab);
        return run;
    }

    float Between(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
    int Choice(int n) => rnd.Next(n);
    bool Coin() => rnd.Next(2) == 0;

    void BuildCourse(GameObject trophyPrefab)
    {
        side = Coin() ? 1f : -1f;
        speed = Between(0.75f, 1.25f);
        sweepSpeed = Between(55f, 90f) * (Coin() ? 1f : -1f);
        phaseOffset = Between(0f, 6.28f);

        Style style = Styles[Choice(Styles.Length)];
        checkpoint = new Vector3(0f, 0f, 2f);

        // láva + embers
        float lavaLen = HallDepth - LavaFrom;
        lava = Cube("Lava", new Vector3(0f, 0.02f, LavaFrom + lavaLen * 0.5f),
            new Vector3(HallWidth - 0.2f, 0.03f, lavaLen - 0.1f), Orange, false, true);
        lavaMat = lava.GetComponent<Renderer>().material; // instance pro pulse
        BuildLavaEmbers(new Vector3(0f, 0.1f, LavaFrom + lavaLen * 0.5f),
            new Vector3(HallWidth - 1f, 0.1f, lavaLen - 1f));

        BuildPath(style);

        // cíl je poslední plošina trati
        Plat last = plats[plats.Count - 1];
        float goalX = last.basePos.x, goalY = last.basePos.y, goalZ = last.basePos.z;
        goalPos = last.basePos;
        Cube("GoalGlow", new Vector3(goalX, goalY + 0.01f, goalZ), new Vector3(3.6f, 0.02f, 3.6f), Gold, false, true);

        BuildTrophy(trophyPrefab, new Vector3(goalX, goalY + 3f, goalZ));
        BuildGoalBeacon(new Vector3(goalX, goalY + 0.05f, goalZ));

        GoalTrigger = Cube("GoalTrigger", new Vector3(goalX, goalY + 0.6f, goalZ), new Vector3(3f, 1f, 3f), Gold, true, false);
        GoalTrigger.GetComponent<Collider>().isTrigger = true;
        GoalTrigger.GetComponent<Renderer>().enabled = false;

        // finish / respawn particle holders
        finishBurst = MakeBurst("FinishBurst", new Vector3(goalX, goalY + 1.5f, goalZ), Gold);
        respawnFlash = MakeBurst("RespawnFlash", checkpoint + Vector3.up, Green);

        Lamp(new Vector3(0f, 2.5f, 10f), Orange);
        Lamp(new Vector3(0f, 5f, 24f), Cyan);
        Lamp(new Vector3(3f * side, 7f, 37f), Purple);
        Lamp(new Vector3(-4f * side, 10f, 27f), Cyan);
        Lamp(new Vector3(goalX, goalY + 4f, goalZ), Gold);
    }

    // ========== GENEROVÁNÍ TRATI ==========
    // Trať vede ve třech drahách vedle sebe (tam, zpátky, tam) a každá další
    // plošina se klade od hrany té předchozí, takže mezera ani převýšení
    // nikdy nepřekročí limity níže.
    // Skok z FirstPersonController: jumpSpeed 4, gravity 9.81 => výška 0.81 m,
    // dolet při chůzi (5 m/s) cca 3.4 m i na plošinu o 0.45 m výš.

    const float MaxGap = 1.8f;    // mezera mezi hranami ve směru dráhy
    const float MaxRise = 0.45f;  // převýšení na jeden skok
    const float MaxY = 9.5f;      // ať se nenarazí hlavou do stropu
    const float LaneX = 5.5f;     // vzdálenost krajních drah od středu

    struct Style
    {
        public float moving, vanishing, beam, lift, zigzag;
        public Style(float m, float v, float b, float l, float z)
        { moving = m; vanishing = v; beam = b; lift = l; zigzag = z; }
    }

    static readonly Style[] Styles =
    {
        //         pohyblivé, mizející, trám, výtah, klikatost
        new Style(0.20f, 0.20f, 0.10f, 0.05f, 0.8f),  // klasika
        new Style(0.05f, 0.15f, 0.00f, 0.05f, 1.2f),  // cikcak
        new Style(0.10f, 0.10f, 0.05f, 0.25f, 0.6f),  // výtahy
        new Style(0.10f, 0.05f, 0.45f, 0.05f, 0.9f),  // úzké trámy
        new Style(0.55f, 0.05f, 0.00f, 0.05f, 0.5f),  // pohyblivé peklo
        new Style(0.00f, 0.10f, 0.00f, 0.10f, 1.2f),  // sloupy
        new Style(0.05f, 0.65f, 0.00f, 0.05f, 0.8f),  // mizející cesta
        new Style(0.20f, 0.20f, 0.20f, 0.10f, 1.2f),  // mix
    };

    float pathY, pathEdge;   // výška a přední hrana poslední plošiny
    int sinceCheckpoint;

    void BuildPath(Style st)
    {
        pathY = 0f;
        pathEdge = LavaFrom;
        sinceCheckpoint = 0;
        int sweeperLane = Choice(3);

        BuildLane(st, -LaneX, 1f, 39f, 3f, sweeperLane == 0);
        BuildTurn(-LaneX, 0f, 39f);
        pathEdge = -(39f - 1.5f);   // směr -z: hrana se počítá se záporným znaménkem
        BuildLane(st, 0f, -1f, 8f, 3f, sweeperLane == 1);
        BuildTurn(0f, LaneX, 8f);
        pathEdge = 8f + 1.5f;
        BuildLane(st, LaneX, 1f, 39f, 4f, sweeperLane == 2);
    }

    // Jedna dráha: od pathEdge ve směru dir až k odpočívadlu (poslední k cíli) v endZ.
    void BuildLane(Style st, float x, float dir, float endZ, float endSize, bool withSweeper)
    {
        float endNear = endZ * dir - endSize * 0.5f;
        float startEdge = pathEdge;

        while (endNear - pathEdge > MaxGap)
        {
            float space = endNear - pathEdge;
            float gap = Mathf.Min(Between(0.7f, MaxGap), space - 1.5f);
            float room = space - gap - 0.3f;
            float rise = Mathf.Min(Between(0.05f, MaxRise), MaxY - pathY);
            float roll = Between(0f, 1f);

            bool halfway = pathEdge - startEdge > (endNear - startEdge) * 0.4f;
            if (withSweeper && halfway && room >= 5f)
            {
                pathY += rise;
                PlaceSweeper(x, dir, Advance(gap, 5f));
                withSweeper = false;
            }
            else if (sinceCheckpoint >= 4 && room >= 2.5f)
            {
                pathY += rise;
                Add(Type.Checkpoint, x, pathY, Advance(gap, 2.5f) * dir, 3f, 2.5f);
                sinceCheckpoint = 0;
            }
            else if (roll < st.lift && room >= 4.8f && pathY + 2.2f <= MaxY)
            {
                // výtah a hned za ním nahoře pevná plošina
                float amp = Between(1.5f, 2.2f);
                pathY += rise;
                Add(Type.Lift, x, pathY, Advance(0.6f, 2.2f) * dir, 2.2f, 2.2f, amp);
                pathY += amp;
                Add(Type.Solid, x, pathY, Advance(0.5f, 2f) * dir, 2.4f, 2f);
                sinceCheckpoint += 2;
            }
            else
            {
                pathY += rise;
                float pick = roll - st.lift;
                float off = Between(-st.zigzag, st.zigzag);
                if (pick >= 0f && pick < st.moving)
                {
                    float d = Mathf.Min(2f, room);
                    Add(Type.Moving, x, pathY, Advance(gap, d) * dir, 2f, d, Between(0.8f, 1.2f), Between(0f, 6.28f));
                }
                else if ((pick -= st.moving) >= 0f && pick < st.vanishing)
                {
                    float d = Mathf.Min(Between(1.5f, 1.9f), room);
                    Add(Type.Vanishing, x + off, pathY, Advance(gap, d) * dir, 1.7f, d);
                }
                else if ((pick -= st.vanishing) >= 0f && pick < st.beam)
                {
                    float d = Mathf.Min(Between(3f, 5f), room);
                    Add(Type.Solid, x, pathY, Advance(gap, d) * dir, 0.8f, d);
                }
                else
                {
                    float d = Mathf.Min(Between(1.3f, 2f), room);
                    Add(Type.Solid, x + off, pathY, Advance(gap, d) * dir, Between(1.3f, 2f), d);
                }
                sinceCheckpoint++;
            }
        }

        pathY += Mathf.Min(0.3f, MaxY - pathY);
        Add(endSize > 3.5f ? Type.Solid : Type.Checkpoint, x, pathY, endZ, endSize, endSize);
        sinceCheckpoint = 0;
    }

    // Posune hranu trati o mezeru + hloubku plošiny a vrátí její střed (ve směru dráhy).
    float Advance(float gap, float depth)
    {
        float center = pathEdge + gap + depth * 0.5f;
        pathEdge = center + depth * 0.5f;
        return center;
    }

    // Přechod do vedlejší dráhy: kámen uprostřed a odpočívadlo v nové dráze.
    void BuildTurn(float fromX, float toX, float z)
    {
        Add(Type.Solid, (fromX + toX) * 0.5f, pathY, z, 1.6f, 1.6f);
        Add(Type.Checkpoint, toX, pathY, z, 3f, 3f);
    }

    void PlaceSweeper(float x, float dir, float along)
    {
        Add(Type.Solid, x, pathY, along * dir, 5f, 5f);
        sweeperCenter = new Vector3(x * side, pathY + 0.3f, along * dir);
        sweeper = Cube("Sweeper", sweeperCenter, new Vector3(4.6f, 0.18f, 0.22f), Red, false, true);
        Cube("SweeperPost", sweeperCenter + Vector3.down * 0.1f, new Vector3(0.28f, 0.4f, 0.28f), Stone, false, false);
    }

    // ========== VFX BUILDERS ==========

    void BuildLavaEmbers(Vector3 center, Vector3 box)
    {
        var go = new GameObject("LavaEmbers");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = center;
        lavaEmbers = go.AddComponent<ParticleSystem>();
        var main = lavaEmbers.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.4f, 0.05f, 0.9f),
            new Color(1f, 0.15f, 0.02f, 0.5f));
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
        main.maxParticles = 120;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.gravityModifier = -0.15f;

        var em = lavaEmbers.emission;
        em.rateOverTime = 28f;

        var sh = lavaEmbers.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = box;

        var col = lavaEmbers.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.6f, 0.1f), 0f), new GradientColorKey(new Color(1f, 0.1f, 0f), 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var size = lavaEmbers.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

        SetParticleMaterial(lavaEmbers, new Color(1f, 0.45f, 0.05f));
    }

    void BuildGoalBeacon(Vector3 pos)
    {
        goalBeacon = new GameObject("GoalBeacon").transform;
        goalBeacon.SetParent(transform, false);
        goalBeacon.localPosition = pos;

        // sloupec světla (tenký vysoký kvádr)
        var beam = Cube("Beam", Vector3.up * 3f, new Vector3(0.25f, 6f, 0.25f), Gold, false, true);
        beam.SetParent(goalBeacon, false);
        beam.localPosition = new Vector3(0f, 3f, 0f);

        // prstenec u země
        var ring = Cube("Ring", Vector3.zero, new Vector3(3.2f, 0.06f, 3.2f), Gold, false, true);
        ring.SetParent(goalBeacon, false);
        ring.localPosition = new Vector3(0f, 0.04f, 0f);

        var lightGo = new GameObject("GoalLight");
        lightGo.transform.SetParent(goalBeacon, false);
        lightGo.transform.localPosition = new Vector3(0f, 2.5f, 0f);
        goalLight = lightGo.AddComponent<Light>();
        goalLight.type = LightType.Point;
        goalLight.color = Gold;
        goalLight.range = 14f;
        goalLight.intensity = 3.5f;
    }

    ParticleSystem MakeBurst(string name, Vector3 localPos, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
        main.startColor = color;
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
        main.maxParticles = 60;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.gravityModifier = 0.6f;

        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 35) });

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.35f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        SetParticleMaterial(ps, color);
        return ps;
    }

    ParticleSystem MakePlatformSparkle(Transform parent, Color color)
    {
        var go = new GameObject("VanishSparkle");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 0.45f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
        main.startColor = color;
        main.startSpeed = 0.8f;
        main.maxParticles = 24;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        var em = ps.emission;
        em.rateOverTime = 18f;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(0.9f, 0.1f, 0.9f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        SetParticleMaterial(ps, color);
        return ps;
    }

    static void SetParticleMaterial(ParticleSystem ps, Color color)
    {
        var r = ps.GetComponent<ParticleSystemRenderer>();
        var sh = Shader.Find("Particles/Standard Unlit")
              ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
              ?? Shader.Find("Sprites/Default")
              ?? Shader.Find("Standard");
        var mat = new Material(sh);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        r.material = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
    }

    // ========== TROPHY / ADD / UPDATE ==========

    void BuildTrophy(GameObject prefab, Vector3 pos)
    {
        trophy = new GameObject("Trophy").transform;
        trophy.SetParent(transform, false);
        trophy.localPosition = pos;

        GameObject model;
        if (prefab != null)
        {
            var holder = new GameObject("Holder");
            holder.SetActive(false);
            model = Instantiate(prefab, holder.transform);
            foreach (var c in model.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(c);
            foreach (var c in model.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(c);
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            model.transform.SetParent(trophy, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localScale = prefab.transform.localScale * 4f;
            model.SetActive(true);
            Destroy(holder);
        }
        else
        {
            model = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(model.GetComponent<Collider>());
            model.transform.SetParent(trophy, false);
            model.transform.localScale = new Vector3(1.6f, 0.18f, 1.6f);
            model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        var gold = Glow(Gold, true);
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = gold;
            r.sharedMaterials = mats;
        }
    }

    void Add(Type type, float x, float y, float z, float w, float d, float amp = 0f, float phase = 0f)
    {
        Color edge = type == Type.Checkpoint ? Green : type == Type.Moving ? Cyan
            : type == Type.Vanishing ? Purple : type == Type.Lift ? Gold : Orange;

        x *= side;
        var p = new Plat
        {
            type = type,
            basePos = new Vector3(x, y, z),
            size = new Vector2(w, d),
            amp = amp,
            phase = phase
        };
        p.t = Cube(type.ToString(), new Vector3(x, y - Thick * 0.5f, z), new Vector3(w, Thick, d), Stone, true, false);
        p.rend = p.t.GetComponent<Renderer>();

        float ex = 0.08f / w, ez = 0.08f / d;
        Edge(p.t, new Vector3(0f, 0.5f, 0.5f - ez * 0.5f), new Vector3(1f, 0.08f, ez), edge);
        Edge(p.t, new Vector3(0f, 0.5f, -0.5f + ez * 0.5f), new Vector3(1f, 0.08f, ez), edge);
        Edge(p.t, new Vector3(0.5f - ex * 0.5f, 0.5f, 0f), new Vector3(ex, 0.08f, 1f), edge);
        Edge(p.t, new Vector3(-0.5f + ex * 0.5f, 0.5f, 0f), new Vector3(ex, 0.08f, 1f), edge);

        // sparkle pro mizející dlaždice
        if (type == Type.Vanishing)
            p.vanishFx = MakePlatformSparkle(p.t, Purple);

        // checkpoint – lehce svítící horní plocha
        if (type == Type.Checkpoint)
        {
            var top = Cube("CheckTop", Vector3.zero, Vector3.one, Green, false, true);
            top.SetParent(p.t, false);
            top.localPosition = new Vector3(0f, 0.52f, 0f);
            top.localScale = new Vector3(0.92f, 0.04f, 0.92f);
        }

        plats.Add(p);
    }

    void Update()
    {
        AnimateConfetti();
        AnimateVfx();

        if (trophy != null)
            trophy.localRotation = Quaternion.Euler(15f * Mathf.Sin(Time.time * 1.5f), Time.time * 90f, 0f);

        if (!FindPlayer()) return;

        clock += Time.deltaTime;
        Vector3 local = transform.InverseTransformPoint(player.position);
        float feet = transform.InverseTransformPoint(new Vector3(cc.bounds.center.x, cc.bounds.min.y, cc.bounds.center.z)).y;

        if (local.z > LavaFrom) started = true;
        if (started && !finished) time += Time.deltaTime;

        foreach (var p in plats) UpdatePlat(p, local, feet);
        UpdateSweeper(local, feet);

        if (finished) return;

        if (RestartPressed())
        {
            checkpoint = new Vector3(0f, 0f, 2f);
            time = 0f; falls = 0; started = false;
            Respawn();
            return;
        }
        bool inHall = Mathf.Abs(local.x) < HallWidth * 0.5f && local.z > LavaFrom && local.z < HallDepth;
        if (inHall && feet < 0.2f) { falls++; Respawn(); }
    }

    void AnimateVfx()
    {
        // pulsující láva
        if (lavaMat != null && !finished)
        {
            lavaPulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f);
            Color c = Color.Lerp(new Color(1f, 0.25f, 0.02f), new Color(1f, 0.55f, 0.08f), lavaPulse);
            lavaMat.color = c;
            if (lavaMat.HasProperty("_EmissionColor"))
                lavaMat.SetColor("_EmissionColor", c * (1.4f + lavaPulse * 1.2f));
        }

        // goal beacon – rotace + puls světla
        if (goalBeacon != null)
        {
            goalBeacon.Rotate(0f, 40f * Time.deltaTime, 0f, Space.Self);
            if (goalLight != null)
                goalLight.intensity = 2.8f + Mathf.Sin(Time.time * 3f) * 1.2f;
        }

        // checkpoint / vanishing edge pulse přes alpha okrajů – řešeno v UpdatePlat
    }

    void UpdatePlat(Plat p, Vector3 local, float feet)
    {
        bool on = p.t.gameObject.activeSelf
            && Mathf.Abs(local.x - p.t.localPosition.x) <= p.size.x * 0.5f + 0.2f
            && Mathf.Abs(local.z - p.t.localPosition.z) <= p.size.y * 0.5f + 0.2f
            && Mathf.Abs(feet - (p.t.localPosition.y + Thick * 0.5f)) <= 0.25f;

        // checkpoint flash při prvním došlápnutí
        if (on && p.type == Type.Checkpoint)
        {
            if (!p.wasOn)
            {
                checkpoint = p.basePos;
                PlayCheckpointFlash(p);
            }
            checkpoint = p.basePos;
        }
        p.wasOn = on;

        if (p.type == Type.Moving || p.type == Type.Lift)
        {
            Vector3 old = p.t.localPosition;
            Vector3 next = old;
            if (p.type == Type.Moving)
                next.x = p.basePos.x + Mathf.Sin(clock * speed + phaseOffset + p.phase) * p.amp;
            else
                next.y = p.basePos.y - Thick * 0.5f + p.amp * Mathf.Clamp01((Mathf.PingPong(clock, 5f) - 1f) / 3f);

            p.t.localPosition = next;
            if (on) player.position += transform.TransformVector(next - old);
            Physics.SyncTransforms();
        }

        if (p.type == Type.Vanishing && !finished)
        {
            if (p.stood < 0f)
            {
                if (on)
                {
                    p.stood = 0f;
                    if (p.vanishFx != null && !p.vanishFx.isPlaying) p.vanishFx.Play();
                }
                return;
            }
            p.stood += Time.deltaTime;
            bool blink = p.stood < 1.2f && Mathf.Repeat(p.stood, 0.3f) < 0.15f;
            if (p.rend != null) p.rend.enabled = !blink;
            // při mizení vypnout sparkle
            if (p.stood >= 1.2f && p.vanishFx != null && p.vanishFx.isPlaying) p.vanishFx.Stop();
            p.t.gameObject.SetActive(p.stood < 1.2f || p.stood > 3.7f);
            if (p.stood > 3.7f) Restore(p);
        }
    }

    void PlayCheckpointFlash(Plat p)
    {
        // krátký zelený záblesk – zvětší top edge emission přes scale pulse
        if (p.t == null) return;
        var flash = Cube("CpFlash", p.t.localPosition + Vector3.up * 0.2f,
            new Vector3(p.size.x * 0.9f, 0.05f, p.size.y * 0.9f), Green, false, true);
        // auto-destroy
        var killer = flash.gameObject.AddComponent<ParkourFlashFade>();
        killer.life = 0.45f;
    }

    void Restore(Plat p)
    {
        p.stood = -1f;
        p.t.gameObject.SetActive(true);
        if (p.rend != null) p.rend.enabled = true;
        if (p.vanishFx != null) p.vanishFx.Stop();
    }

    void UpdateSweeper(Vector3 local, float feet)
    {
        if (sweeper == null) return;
        sweeper.localRotation = Quaternion.Euler(0f, clock * sweepSpeed, 0f);
        if (finished) return;

        Vector3 rel = local - sweeperCenter;
        rel.y = 0f;
        Vector3 dir = sweeper.localRotation * Vector3.right;

        float along = Vector3.Dot(rel, dir);
        float away = (rel - dir * along).magnitude;
        bool low = feet < sweeperCenter.y + 0.1f && feet > sweeperCenter.y - 0.8f;
        if (low && Mathf.Abs(along) < 2.7f && away < 0.45f) { falls++; Respawn(); }
    }

    void Respawn()
    {
        foreach (var p in plats) if (p.type == Type.Vanishing) Restore(p);

        float pivot = player.position.y - cc.bounds.min.y;
        bool had = cc.enabled;
        cc.enabled = false;
        player.position = transform.TransformPoint(checkpoint) + Vector3.up * (pivot + 0.1f);
        Physics.SyncTransforms();
        cc.enabled = had;

        // zelený flash na checkpointu
        if (respawnFlash != null)
        {
            respawnFlash.transform.localPosition = checkpoint + Vector3.up * 0.5f;
            respawnFlash.Play();
        }
    }

    public void Finish()
    {
        if (finished) return;
        finished = true;

        if (lavaMat != null)
        {
            lavaMat.color = Green;
            if (lavaMat.HasProperty("_EmissionColor"))
                lavaMat.SetColor("_EmissionColor", Green * 1.6f);
        }
        if (lavaEmbers != null)
        {
            var main = lavaEmbers.main;
            main.startColor = Green;
            lavaEmbers.Stop();
        }

        foreach (var p in plats) if (p.type == Type.Vanishing) Restore(p);

        // klasické confetti kostky
        Color[] cols = { Gold, Red, Cyan, Green, Purple };
        for (int i = 0; i < 80; i++)
        {
            var pos = goalPos + new Vector3(Random.Range(-3f, 3f), Random.Range(2f, 5.5f), Random.Range(-3f, 3f));
            confetti.Add(Cube("Confetti", pos, new Vector3(0.12f, 0.02f, 0.18f), cols[i % cols.Length], false, true));
        }
        confettiTime = 4f;

        // particle burst
        if (finishBurst != null)
        {
            finishBurst.transform.localPosition = goalPos + Vector3.up * 1.5f;
            finishBurst.Play();
        }

        // goal light silnější
        if (goalLight != null) goalLight.intensity = 6f;
    }

    void AnimateConfetti()
    {
        if (confetti.Count == 0) return;
        confettiTime -= Time.deltaTime;
        foreach (var c in confetti)
        {
            if (c == null) continue;
            c.localPosition += Vector3.down * 1.5f * Time.deltaTime;
            c.Rotate(200f * Time.deltaTime, 130f * Time.deltaTime, 0f);
        }
        if (confettiTime > 0f) return;
        foreach (var c in confetti) if (c != null) Destroy(c.gameObject);
        confetti.Clear();
    }

    bool FindPlayer()
    {
        if (player != null) return true;
        var fpc = FindAnyObjectByType<EasyPeasyFirstPersonController.FirstPersonController>();
        if (fpc == null) return false;
        player = fpc.transform;
        cc = fpc.GetComponent<CharacterController>();
        return cc != null;
    }

    static bool RestartPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.backspaceKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Backspace);
#endif
    }

    // ---------- helpers ----------

    Transform Cube(string name, Vector3 pos, Vector3 scale, Color c, bool solid, bool glow)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = Glow(c, glow);
        if (!solid) Destroy(go.GetComponent<Collider>());
        return go.transform;
    }

    void Edge(Transform parent, Vector3 pos, Vector3 scale, Color c)
    {
        var e = Cube("Edge", Vector3.zero, Vector3.one, c, false, true);
        e.SetParent(parent, false);
        e.localPosition = pos;
        e.localScale = scale;
    }

    void Lamp(Vector3 pos, Color c)
    {
        var go = new GameObject("Lamp");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = Color.Lerp(c, Color.white, 0.35f);
        l.range = 18f;
        l.intensity = 2.5f;
    }

    static Material Glow(Color c, bool glow)
    {
        Color key = glow ? c : c * 0.999f;
        var cache = glow ? glowCache : solidCache;
        if (cache.TryGetValue(key, out var m) && m != null) return m;
        var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        m = new Material(sh) { color = c };
        if (glow)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 1.8f);
        }
        cache[key] = m;
        return m;
    }
}

/// <summary>Krátký flash na checkpointu – zmizí sám.</summary>
public class ParkourFlashFade : MonoBehaviour
{
    public float life = 0.4f;
    float t;
    Renderer rend;
    Vector3 startScale;

    void Awake()
    {
        rend = GetComponent<Renderer>();
        startScale = transform.localScale;
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / life);
        transform.localScale = startScale * (1f + k * 0.6f);
        if (rend != null)
        {
            var c = rend.material.color;
            c.a = 1f - k;
            // emission fade
            if (rend.material.HasProperty("_EmissionColor"))
                rend.material.SetColor("_EmissionColor", c * (1.8f * (1f - k)));
            rend.material.color = c;
        }
        if (t >= life) Destroy(gameObject);
    }
}