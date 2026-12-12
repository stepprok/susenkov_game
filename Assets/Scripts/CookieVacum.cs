using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Vysavaï¿½ na suï¿½enky. Model se vytvoï¿½ï¿½ kï¿½dem a pï¿½ilepï¿½ ke kameï¿½e. V = vzï¿½t/schovat, drï¿½et LMB = vysï¿½vat.</summary>
public class CookieVacuum : MonoBehaviour
{
    public static CookieVacuum Instance;

    public Key toggleKey = Key.V;
    public float range = 6f;
    public float coneAngle = 30f;
    public float pullSpeed = 10f;
    public float collectDistance = 0.6f;
    public float collectInterval = 0.12f;

    [Header("Model v ruce (pravï¿½ strana)")]
    public Vector3 modelLocalPos = new Vector3(0.33f, -0.32f, 0.65f);
    public Vector3 modelLocalEuler = new Vector3(0f, -8f, 0f);

    private Transform model, nozzle;
    private bool equipped, rainedThisHold;
    private float nextCollect;
    private Camera cachedCam;
    private float cosCone;

    // susenky, kterym vysavac vypnul fyziku - po pusteni LMB se jim vrati (jinak by zustaly viset ve vzduchu)
    private readonly List<Rigidbody> frozen = new List<Rigidbody>();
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
        if (!sucking) { rainedThisHold = false; model.localPosition = modelLocalPos; ReleaseFrozen(); return; }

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

        for (int i = 0, n = list.Count; i < n; i++)
        {
            var p = list[i];
            if (p == null) continue;

            Vector3 to = p.transform.position - origin;
            float distSq = to.sqrMagnitude;
            if (distSq > rangeSq) continue;

            float dist = Mathf.Sqrt(distSq);
            if (dist > 0.8f && Vector3.Dot(fwd, to) < cosCone * dist) continue;

            // nevysavat pres zdi / ze zeme pod domy / z jinych mistnosti
            if (!HasLineOfSight(origin, p, dist)) continue;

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


    /// <summary>Vrati fyziku susenkam, ktere vysavac drive "zamrazil" (aby nezustaly viset ve vzduchu).</summary>
    private void ReleaseFrozen()
    {
        if (frozen.Count == 0) return;
        for (int i = 0; i < frozen.Count; i++)
        {
            var rb = frozen[i];
            if (rb == null) continue;
            rb.isKinematic = false;
            rb.WakeUp();
        }
        frozen.Clear();
    }

    private void OnDisable() { ReleaseFrozen(); }

    /// <summary>True, kdyz mezi tryskou a susenkou neni pevna prekazka (zed, dum, terén).</summary>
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
            if (c.GetComponentInParent<ItemPickup>() != null) continue;      // jina susenka nevadi
            if (c.transform.root == playerRoot) continue;                    // hrac sam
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

        MakePart(PrimitiveType.Cylinder, root, "Body", new Vector3(0, 0, 0), new Vector3(90, 0, 0), new Vector3(0.16f, 0.22f, 0.16f), red);
        MakePart(PrimitiveType.Cube, root, "Tank", new Vector3(0, -0.04f, -0.22f), Vector3.zero, new Vector3(0.2f, 0.2f, 0.3f), grey);
        MakePart(PrimitiveType.Cube, root, "Handle", new Vector3(0, 0.16f, -0.08f), Vector3.zero, new Vector3(0.05f, 0.18f, 0.05f), dark);
        MakePart(PrimitiveType.Cylinder, root, "Neck", new Vector3(0, 0, 0.32f), new Vector3(90, 0, 0), new Vector3(0.09f, 0.12f, 0.09f), grey);
        MakePart(PrimitiveType.Cylinder, root, "Mouth", new Vector3(0, 0, 0.46f), new Vector3(90, 0, 0), new Vector3(0.24f, 0.02f, 0.24f), dark);

        nozzle = new GameObject("Nozzle").transform;
        nozzle.SetParent(root, false);
        nozzle.localPosition = new Vector3(0, 0, 0.5f);
    }

    /// <summary>Pomocnï¿½ funkce pro sklï¿½dï¿½nï¿½ modelï¿½ z primitiv (bez collideru).</summary>
    public static GameObject MakePart(PrimitiveType type, Transform parent, string name,
                                      Vector3 pos, Vector3 euler, Vector3 scale, Color color)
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
        r.material.color = color;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }
}