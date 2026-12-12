using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Parkour nad lávou: kameny, pohyblivé plošiny, rotující tyč, mizející dlaždice,
/// výtah, úzký trám a zlatá sušenka v cíli. Pád do lávy = návrat na checkpoint.
/// Všechny souřadnice jsou od vchodu do haly (x = do stran, y = výška horní hrany, z = dopředu).
/// </summary>
public class HouseParkourRun : MonoBehaviour
{
    public const float HallWidth = 18f, HallDepth = 44f, HallHeight = 14f;
    const float LavaFrom = 4.5f;   // před touhle hranicí je bezpečná podlaha
    const float Thick = 0.35f;     // tloušťka plošin

    enum Type { Solid, Checkpoint, Moving, Vanishing, Lift }

    class Plat
    {
        public Type type;
        public Transform t;
        public Vector3 basePos;    // střed horní hrany
        public Vector2 size;
        public float amp, phase;   // Moving: rozkmit a posun, Lift: amp = o kolik vyjede
        public float stood = -1f;  // Vanishing: jak dlouho už mizí
    }

    public Transform GoalTrigger { get; private set; }
    public float Elapsed => time;
    public int Falls => falls;

    readonly List<Plat> plats = new List<Plat>();
    readonly List<Transform> confetti = new List<Transform>();
    Transform sweeper, trophy, lava;
    System.Random rnd;
    float side = 1f;               // zrcadlení trati vlevo / vpravo
    float speed = 1f, sweepSpeed = 80f, phaseOffset;
    bool started;
    Vector3 sweeperCenter;
    Vector3 checkpoint;
    Transform player;
    CharacterController cc;
    float time, clock, confettiTime;
    int falls;
    bool finished;

    static readonly Dictionary<Color, Material> glowCache = new Dictionary<Color, Material>();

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

    void BuildCourse(GameObject trophyPrefab)
    {
        // každý dům má svoji kombinaci (pro stejný dům vždy stejnou)
        side = rnd.Next(2) == 0 ? 1f : -1f;
        speed = Between(0.85f, 1.15f);
        sweepSpeed = Between(65f, 95f) * (rnd.Next(2) == 0 ? 1f : -1f);
        phaseOffset = Between(0f, 6.28f);
        bool stonesInsteadOfMoving = rnd.Next(2) == 0;
        bool pillarsInsteadOfTiles = rnd.Next(2) == 0;
        bool bridgeInsteadOfBeam = rnd.Next(2) == 0;

        checkpoint = new Vector3(0f, 0f, 2f);

        // láva
        float lavaLen = HallDepth - LavaFrom;
        lava = Cube("Lava", new Vector3(0f, 0.02f, LavaFrom + lavaLen * 0.5f),
            new Vector3(HallWidth - 0.2f, 0.03f, lavaLen - 0.1f), Orange, false, true);

        // 1) kameny nahoru
        Add(Type.Solid, 0f, 0.45f, 6f, 2f, 2f);
        Add(Type.Solid, -1.5f, 0.8f, 9f, 2f, 2f);
        Add(Type.Solid, 1f, 1.15f, 12f, 2f, 2f);
        Add(Type.Checkpoint, 0f, 1.5f, 15.25f, 4f, 2.5f);

        // 2) plošiny jezdící do stran, nebo kličkování po malých kamenech
        if (stonesInsteadOfMoving)
        {
            Add(Type.Solid, -1.5f, 1.6f, 18.3f, 1.6f, 1.6f);
            Add(Type.Solid, 0.5f, 1.75f, 20.7f, 1.6f, 1.6f);
            Add(Type.Solid, -0.8f, 1.9f, 23f, 1.6f, 1.6f);
        }
        else
        {
            Add(Type.Moving, 0f, 1.5f, 18.6f, 2.2f, 2.2f, 2.5f, 0f);
            Add(Type.Moving, 0f, 1.8f, 21.9f, 2.2f, 2.2f, 2.5f, Mathf.PI * 0.5f);
        }

        // 3) aréna s rotující tyčí (přeskoč ji)
        Add(Type.Checkpoint, 0f, 2.1f, 27f, 6f, 6f);
        plats[plats.Count - 1].basePos = new Vector3(0f, 2.1f, 24.2f);   // oživení u kraje, mimo dosah tyče
        sweeperCenter = new Vector3(0f, 2.4f, 27f);
        sweeper = Cube("Sweeper", sweeperCenter, new Vector3(5.4f, 0.2f, 0.25f), Red, false, true);
        Cube("SweeperPost", new Vector3(0f, 2.35f, 27f), new Vector3(0.3f, 0.5f, 0.3f), Stone, false, false);
        Add(Type.Checkpoint, 0f, 2.4f, 32.25f, 4f, 2.5f);

        // 4) mizející dlaždice, nebo úzké sloupky
        if (pillarsInsteadOfTiles)
        {
            Add(Type.Solid, 2.2f, 2.75f, 35f, 1.2f, 1.2f);
            Add(Type.Solid, 3.4f, 3.1f, 37.3f, 1.2f, 1.2f);
        }
        else
        {
            Add(Type.Vanishing, 2.5f, 2.7f, 34.8f, 1.8f, 1.8f);
            Add(Type.Vanishing, 4.2f, 3.1f, 37.2f, 1.8f, 1.8f);
        }
        Add(Type.Checkpoint, 0f, 3.5f, 40.5f, 5f, 3f);

        // 5) výtah
        Add(Type.Lift, -4.5f, 3.5f, 40.5f, 2.6f, 2.6f, 3.5f);
        Add(Type.Checkpoint, -4.5f, 7f, 36.5f, 3f, 3f);

        // 6) úzký trám, nebo most z mizejících dlaždic
        if (bridgeInsteadOfBeam)
            for (int i = 0; i < 4; i++)
                Add(Type.Vanishing, -4.5f, 7f, 33.5f - i * 2.7f, 1.8f, 1.8f);
        else
            Add(Type.Solid, -4.5f, 7f, 29.5f, 0.8f, 10f);

        // 7) finále: jezdící plošiny, mizející dlaždice, cíl
        Add(Type.Moving, -4.5f, 7.3f, 22.4f, 2f, 2f, 2.2f, 0f);
        Add(Type.Moving, -4.5f, 7.6f, 19.4f, 2f, 2f, 2.2f, Mathf.PI * 0.5f);
        Add(Type.Vanishing, -2.5f, 7.9f, 16.5f, 1.8f, 1.8f);
        Add(Type.Solid, 0f, 8.2f, 13f, 4f, 4f);
        Cube("GoalGlow", new Vector3(0f, 8.21f, 13f), new Vector3(3.6f, 0.02f, 3.6f), Gold, false, true);

        // zlatá sušenka nad cílem
        BuildTrophy(trophyPrefab, new Vector3(0f, 11.2f, 13f));

        // neviditelný cíl (odsazený od okrajů, ať nejde sebrat zespodu)
        GoalTrigger = Cube("GoalTrigger", new Vector3(0f, 8.8f, 13f), new Vector3(3f, 1f, 3f), Gold, true, false);
        GoalTrigger.GetComponent<Collider>().isTrigger = true;
        GoalTrigger.GetComponent<Renderer>().enabled = false;

        Lamp(new Vector3(0f, 2.5f, 10f), Orange);
        Lamp(new Vector3(0f, 5f, 24f), Cyan);
        Lamp(new Vector3(3f * side, 7f, 37f), Purple);
        Lamp(new Vector3(-4f * side, 10f, 27f), Cyan);
        Lamp(new Vector3(0f, 12f, 13f), Gold);
    }

    void BuildTrophy(GameObject prefab, Vector3 pos)
    {
        trophy = new GameObject("Trophy").transform;
        trophy.SetParent(transform, false);
        trophy.localPosition = pos;

        GameObject model;
        if (prefab != null)
        {
            // vytvořit pod vypnutým rodičem, aby se nespustily skripty z prefabu
            var holder = new GameObject("Holder");
            holder.SetActive(false);
            model = Instantiate(prefab, holder.transform);
            foreach (var c in model.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(c);
            foreach (var c in model.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(c);
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            model.transform.SetParent(trophy, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localScale = prefab.transform.localScale * 4f;   // 4x větší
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

        // celé zlaté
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
        var p = new Plat { type = type, basePos = new Vector3(x, y, z), size = new Vector2(w, d), amp = amp, phase = phase };
        p.t = Cube(type.ToString(), new Vector3(x, y - Thick * 0.5f, z), new Vector3(w, Thick, d), Stone, true, false);

        // svítící okraje (děti plošiny, jezdí s ní)
        float ex = 0.08f / w, ez = 0.08f / d;
        Edge(p.t, new Vector3(0f, 0.5f, 0.5f - ez * 0.5f), new Vector3(1f, 0.08f, ez), edge);
        Edge(p.t, new Vector3(0f, 0.5f, -0.5f + ez * 0.5f), new Vector3(1f, 0.08f, ez), edge);
        Edge(p.t, new Vector3(0.5f - ex * 0.5f, 0.5f, 0f), new Vector3(ex, 0.08f, 1f), edge);
        Edge(p.t, new Vector3(-0.5f + ex * 0.5f, 0.5f, 0f), new Vector3(ex, 0.08f, 1f), edge);
        plats.Add(p);
    }

    void Update()
    {
        AnimateConfetti();
        if (trophy != null) trophy.localRotation = Quaternion.Euler(0f, Time.time * 90f, 0f);

        if (!FindPlayer()) return;

        clock += Time.deltaTime;
        Vector3 local = transform.InverseTransformPoint(player.position);
        float feet = transform.InverseTransformPoint(new Vector3(cc.bounds.center.x, cc.bounds.min.y, cc.bounds.center.z)).y;

        // stopky se spustí až na startu trati, ne při vstupu do domu
        if (local.z > LavaFrom) started = true;
        if (started && !finished) time += Time.deltaTime;

        foreach (var p in plats) UpdatePlat(p, local, feet);
        UpdateSweeper(local, feet);

        if (finished) return;

        if (RestartPressed())
        {
            checkpoint = new Vector3(0f, 0f, 2f);
            time = 0f; falls = 0; started = false;   // nový pokus o rekord
            Respawn();
            return;
        }
        bool inHall = Mathf.Abs(local.x) < HallWidth * 0.5f && local.z > LavaFrom && local.z < HallDepth;
        if (inHall && feet < 0.2f) { falls++; Respawn(); }
    }

    void UpdatePlat(Plat p, Vector3 local, float feet)
    {
        bool on = p.t.gameObject.activeSelf
            && Mathf.Abs(local.x - (p.t.localPosition.x)) <= p.size.x * 0.5f + 0.2f
            && Mathf.Abs(local.z - p.t.localPosition.z) <= p.size.y * 0.5f + 0.2f
            && Mathf.Abs(feet - (p.t.localPosition.y + Thick * 0.5f)) <= 0.25f;

        if (on && p.type == Type.Checkpoint) checkpoint = p.basePos;

        if (p.type == Type.Moving || p.type == Type.Lift)
        {
            Vector3 old = p.t.localPosition;
            Vector3 next = old;
            if (p.type == Type.Moving)
                next.x = p.basePos.x + Mathf.Sin(clock * speed + phaseOffset + p.phase) * p.amp;
            else // výtah: 2 s dole, 3 s nahoru, 2 s nahoře, 3 s dolů
                next.y = p.basePos.y - Thick * 0.5f + p.amp * Mathf.Clamp01((Mathf.PingPong(clock, 5f) - 1f) / 3f);

            p.t.localPosition = next;
            // hráč se veze s plošinou
            if (on) player.position += transform.TransformVector(next - old);
            Physics.SyncTransforms();
        }

        if (p.type == Type.Vanishing && !finished)
        {
            if (p.stood < 0f) { if (on) p.stood = 0f; return; }
            p.stood += Time.deltaTime;
            // 1,2 s problikává, pak na 2,5 s zmizí
            bool blink = p.stood < 1.2f && Mathf.Repeat(p.stood, 0.3f) < 0.15f;
            p.t.GetComponent<Renderer>().enabled = !blink;
            p.t.gameObject.SetActive(p.stood < 1.2f || p.stood > 3.7f);
            if (p.stood > 3.7f) Restore(p);
        }
    }

    static void Restore(Plat p)
    {
        p.stood = -1f;
        p.t.gameObject.SetActive(true);
        p.t.GetComponent<Renderer>().enabled = true;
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
    }

    /// <summary>Cíl: láva vychladne a spadnou konfety.</summary>
    public void Finish()
    {
        if (finished) return;
        finished = true;
        lava.GetComponent<Renderer>().sharedMaterial = Glow(Green, true);
        foreach (var p in plats) if (p.type == Type.Vanishing) Restore(p);

        Color[] cols = { Gold, Red, Cyan, Green, Purple };
        for (int i = 0; i < 80; i++)
        {
            var pos = new Vector3(Random.Range(-3f, 3f), Random.Range(10f, 13.5f), 13f + Random.Range(-3f, 3f));
            confetti.Add(Cube("Confetti", pos, new Vector3(0.12f, 0.02f, 0.18f), cols[i % cols.Length], false, true));
        }
        confettiTime = 4f;
    }

    void AnimateConfetti()
    {
        if (confetti.Count == 0) return;
        confettiTime -= Time.deltaTime;
        foreach (var c in confetti)
        {
            c.localPosition += Vector3.down * 1.5f * Time.deltaTime;
            c.Rotate(200f * Time.deltaTime, 130f * Time.deltaTime, 0f);
        }
        if (confettiTime > 0f) return;
        foreach (var c in confetti) Destroy(c.gameObject);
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
        // svítící a obyčejné materiály se nesmí v cache smíchat
        Color key = glow ? c : c * 0.999f;
        if (glowCache.TryGetValue(key, out var m) && m != null) return m;
        var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        m = new Material(sh) { color = c };
        if (glow)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 1.8f);
        }
        glowCache[key] = m;
        return m;
    }
}