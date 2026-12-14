using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Vysavač na sušenky. Model se vytvoří kódem a přilepí ke kameře.
/// V = vzít/schovat, držet LMB = vysávat.
/// Při vysávání se ruší kolize hráč ↔ sušenka (nelze lítat / stát na sušenkách).
/// </summary>
public class CookieVacuum : MonoBehaviour
{
    public static CookieVacuum Instance;

    public Key toggleKey = Key.V;
    public float range = 6f;
    public float coneAngle = 30f;
    public float pullSpeed = 10f;
    public float collectDistance = 0.6f;
    public float collectInterval = 0.12f;

    [Header("Model v ruce (pravá strana)")]
    public Vector3 modelLocalPos = new Vector3(0.33f, -0.32f, 0.65f);
    public Vector3 modelLocalEuler = new Vector3(0f, -8f, 0f);

    [Header("Textury (volitelné – dej do Resources/)")]
    [Tooltip("Resources/VacuumBody – textura těla vysavače")]
    public string bodyTextureName = "VacuumBody";
    [Tooltip("Resources/VacuumTank – textura nádrže")]
    public string tankTextureName = "VacuumTank";
    [Tooltip("Resources/VacuumDark – textura rukojeti / hubice")]
    public string darkTextureName = "VacuumDark";

    private Transform model, nozzle;
    private bool equipped, rainedThisHold;
    private float nextCollect;
    private Camera cachedCam;
    private float cosCone;

    // sušenky, kterým vysavač vypnul fyziku – po puštění LMB se jim vrátí
    private readonly List<Rigidbody> frozen = new List<Rigidbody>();
    // collidery sušenek, u kterých jsme vypnuli kolizi s hráčem
    private readonly List<Collider> ignoredCookieCols = new List<Collider>();
    private Collider[] playerColliders;
    private static readonly RaycastHit[] losBuf = new RaycastHit[16];

    public bool IsEquipped => equipped;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(this); return; }
        cosCone = Mathf.Cos(coneAngle * Mathf.Deg2Rad);
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Update()
    {
        var um = UpgradeManager.Instance;
        if (um == null || !um.HasVacuum) { if (equipped) SetEquipped(false); ReleaseFrozen(); return; }
        if (Keyboard.current == null) return;

        bool playing = Cursor.lockState == CursorLockMode.Locked && Time.timeScale > 0f;

        if (playing && Keyboard.current[toggleKey].wasPressedThisFrame) SetEquipped(!equipped);
        if (!equipped || model == null) return;

        bool sucking = playing && Mouse.current != null && Mouse.current.leftButton.isPressed;
        if (!sucking)
        {
            rainedThisHold = false;
            model.localPosition = modelLocalPos;
            ReleaseFrozen();
            return;
        }

        model.localPosition = modelLocalPos + Random.insideUnitSphere * 0.004f; // vibrace
        Suck();
    }

    private void SetEquipped(bool value)
    {
        equipped = value;
        if (!equipped) ReleaseFrozen();
        if (equipped && model == null) BuildModel();
        if (model != null) model.gameObject.SetActive(equipped);
    }

    private void Suck()
    {
        var inv = InventoryManager.Instance;
        if (cachedCam == null) cachedCam = Camera.main;
        if (inv == null || cachedCam == null || nozzle == null) return;
        if (inv.items.Count >= inv.capacity) return;

        Vector3 origin = nozzle.position;
        Vector3 fwd = cachedCam.transform.forward;
        float rangeSq = range * range;
        float collectSq = collectDistance * collectDistance;
        float dt = Time.deltaTime;
        var list = ItemPickup.All;

        for (int i = list.Count - 1; i >= 0; i--)
        {
            var p = list[i];
            if (p == null) continue;

            Vector3 to = p.transform.position - origin;
            float distSq = to.sqrMagnitude;
            if (distSq > rangeSq) continue;

            float dist = Mathf.Sqrt(distSq);
            if (dist > 0.8f && Vector3.Dot(fwd, to) < cosCone * dist) continue;

            // nevysávat přes zdi / ze země pod domy / z jiných místností
            if (!HasLineOfSight(origin, p, dist)) continue;

            // zruš kolizi hráč ↔ sušenka (nelze na ní stát / odrazit se / lítat)
            IgnoreCookieCollision(p, true);

            var rb = p.CachedRb;
            if (rb != null && !rb.isKinematic) { rb.isKinematic = true; frozen.Add(rb); }

            float speed = pullSpeed * Mathf.Lerp(1.6f, 0.6f, dist / range);
            p.transform.position = Vector3.MoveTowards(p.transform.position, origin, speed * dt);

            if (distSq <= collectSq && Time.time >= nextCollect)
            {
                if (p.TryCollect(!rainedThisHold)) rainedThisHold = true;
                nextCollect = Time.time + collectInterval;
            }
        }
    }

    /// <summary>Vrátí fyziku sušenkám a obnoví kolize s hráčem.</summary>
    private void ReleaseFrozen()
    {
        if (frozen.Count > 0)
        {
            for (int i = 0; i < frozen.Count; i++)
            {
                var rb = frozen[i];
                if (rb == null) continue;
                rb.isKinematic = false;
                rb.WakeUp();
            }
            frozen.Clear();
        }

        // obnov kolize
        if (ignoredCookieCols.Count > 0)
        {
            CachePlayerColliders();
            if (playerColliders != null)
            {
                for (int i = 0; i < ignoredCookieCols.Count; i++)
                {
                    var c = ignoredCookieCols[i];
                    if (c == null) continue;
                    for (int j = 0; j < playerColliders.Length; j++)
                    {
                        var pc = playerColliders[j];
                        if (pc == null) continue;
                        Physics.IgnoreCollision(pc, c, false);
                    }
                }
            }
            ignoredCookieCols.Clear();
        }
    }

    private void CachePlayerColliders()
    {
        if (playerColliders != null && playerColliders.Length > 0) return;
        var root = transform.root;
        playerColliders = root.GetComponentsInChildren<Collider>(true);
    }

    private void IgnoreCookieCollision(ItemPickup p, bool ignore)
    {
        if (p == null) return;
        CachePlayerColliders();
        if (playerColliders == null || playerColliders.Length == 0) return;

        var cols = p.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            var c = cols[i];
            if (c == null || c.isTrigger) continue;
            for (int j = 0; j < playerColliders.Length; j++)
            {
                var pc = playerColliders[j];
                if (pc == null || pc.isTrigger) continue;
                Physics.IgnoreCollision(pc, c, ignore);
            }
            if (ignore && !ignoredCookieCols.Contains(c))
                ignoredCookieCols.Add(c);
        }
    }

    private void OnDisable() { ReleaseFrozen(); }

    /// <summary>True, když mezi tryskou a sušenkou není pevná překážka (zeď, dům, terén).</summary>
    private bool HasLineOfSight(Vector3 origin, ItemPickup target, float dist)
    {
        Vector3 to = target.transform.position - origin;
        if (dist < 0.3f) return true;
        Vector3 dir = to / dist;

        int n = Physics.RaycastNonAlloc(origin, dir, losBuf, dist - 0.15f, ~0, QueryTriggerInteraction.Ignore);
        Transform playerRoot = transform.root;
        for (int i = 0; i < n; i++)
        {
            var c = losBuf[i].collider;
            if (c == null || c.isTrigger) continue;
            if (c.GetComponentInParent<ItemPickup>() != null) continue;      // jiná sušenka nevadí
            if (c.transform.root == playerRoot) continue;                    // hráč sám
            if (c.GetComponentInParent<CharacterController>() != null) continue;
            return false;
        }
        return true;
    }

    private void BuildModel()
    {
        var cam = Camera.main;
        if (cam == null) return;

        var root = new GameObject("VacuumModel").transform;
        root.SetParent(cam.transform, false);
        root.localPosition = modelLocalPos;
        root.localEulerAngles = modelLocalEuler;
        model = root;

        var red = new Color(0.85f, 0.15f, 0.15f);
        var grey = new Color(0.55f, 0.58f, 0.62f);
        var dark = new Color(0.12f, 0.12f, 0.14f);

        // textury z Resources (pokud existují) – jinak jen barva
        Texture2D bodyTex = string.IsNullOrEmpty(bodyTextureName) ? null : Resources.Load<Texture2D>(bodyTextureName);
        Texture2D tankTex = string.IsNullOrEmpty(tankTextureName) ? null : Resources.Load<Texture2D>(tankTextureName);
        Texture2D darkTex = string.IsNullOrEmpty(darkTextureName) ? null : Resources.Load<Texture2D>(darkTextureName);

        MakePart(PrimitiveType.Cylinder, root, "Body", new Vector3(0, 0, 0), new Vector3(90, 0, 0), new Vector3(0.16f, 0.22f, 0.16f), red, bodyTex);
        MakePart(PrimitiveType.Cube, root, "Tank", new Vector3(0, -0.04f, -0.22f), Vector3.zero, new Vector3(0.2f, 0.2f, 0.3f), grey, tankTex);
        MakePart(PrimitiveType.Cube, root, "Handle", new Vector3(0, 0.16f, -0.08f), Vector3.zero, new Vector3(0.05f, 0.18f, 0.05f), dark, darkTex);
        MakePart(PrimitiveType.Cylinder, root, "Neck", new Vector3(0, 0, 0.32f), new Vector3(90, 0, 0), new Vector3(0.09f, 0.12f, 0.09f), grey, tankTex);
        MakePart(PrimitiveType.Cylinder, root, "Mouth", new Vector3(0, 0, 0.46f), new Vector3(90, 0, 0), new Vector3(0.24f, 0.02f, 0.24f), dark, darkTex);

        nozzle = new GameObject("Nozzle").transform;
        nozzle.SetParent(root, false);
        nozzle.localPosition = new Vector3(0, 0, 0.5f);
    }

    /// <summary>Pomocná funkce pro skládání modelů z primitiv (bez collideru). Volitelná textura.</summary>
    public static GameObject MakePart(PrimitiveType type, Transform parent, string name,
                                      Vector3 pos, Vector3 euler, Vector3 scale, Color color, Texture2D texture = null)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        // nový materiál, ať se nemění shared asset
        var mat = new Material(r.sharedMaterial != null ? r.sharedMaterial.shader : Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        mat.color = color;
        if (texture != null)
        {
            mat.mainTexture = texture;
            // URP i Standard
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", texture);
        }
        r.material = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }
}
