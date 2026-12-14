using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class ItemPickup : MonoBehaviour
{
    public string itemName = "Cookies";
    public float pickupDistance = 3.0f;
    [Tooltip("Do jaké vzdálenosti od kliknuté sušenky se berou další (Větší ruce).")]
    public float multiPickupRadius = 2.0f;

    private static Transform playerTransform;
    private static float nextPickupTime;
    private static float lastCooldown;

    /// <summary>0 = cooldown prave zacal, 1 = muzu sbirat (pro kolecko v HUD).</summary>
    public static float CooldownProgress =>
        lastCooldown <= 0f ? 1f : Mathf.Clamp01(1f - (nextPickupTime - Time.time) / lastCooldown);
    private static float lastSoundTime;
    private static readonly List<ItemPickup> all = new List<ItemPickup>();
    public static IReadOnlyList<ItemPickup> All => all;
    /// <summary>Zvýší se při přidání/odebrání položky – levnější než skládat stringy v UI.</summary>
    public static int ListVersion { get; private set; }

    private bool collected;
    /// <summary>Cache Rigidbody – ať vysavač nemusí GetComponent každý frame.</summary>
    public Rigidbody CachedRb { get; private set; }

    private void Awake()
    {
        CachedRb = GetComponent<Rigidbody>();
        EnsureCollider();
    }

    private void OnEnable() { all.Add(this); ListVersion++; }
    private void OnDisable() { all.Remove(this); ListVersion++; }

    private void Start()
    {
        if (playerTransform == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerTransform = player.transform;
        }
    }

    /// <summary>Sušenka umístěná ručně ve scéně nemusí mít collider -> přidá se trigger BoxCollider podle modelu.</summary>
    private void EnsureCollider()
    {
        foreach (Collider col in GetComponentsInChildren<Collider>(true))
            if (col != null) return;

        Renderer[] rends = GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) return;

        Bounds b = rends[0].bounds;
        foreach (Renderer r in rends) b.Encapsulate(r.bounds);

        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        Vector3 sc = transform.lossyScale;
        box.center = transform.InverseTransformPoint(b.center);
        box.size = new Vector3(
            b.size.x / Mathf.Max(0.0001f, Mathf.Abs(sc.x)),
            b.size.y / Mathf.Max(0.0001f, Mathf.Abs(sc.y)),
            b.size.z / Mathf.Max(0.0001f, Mathf.Abs(sc.z)));
        box.isTrigger = true;
    }

    /// <summary>Kliknutí na sušenku (volá ItemPickupClickHandler přes raycast, ne OnMouseDown).</summary>
    public void Click()
    {
        if (playerTransform == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerTransform = player.transform;
        }
        if (playerTransform == null || collected) return;
        if (Time.time < nextPickupTime) return; // Rychlé ruce: pauza mezi sběry

        if ((playerTransform.position - transform.position).sqrMagnitude > pickupDistance * pickupDistance)
        {
            Debug.Log("Jsi příliš daleko od sušenky!");
            return;
        }

        var um = UpgradeManager.Instance;
        int count = um != null ? um.PickupCount : 1;       // Větší ruce
        float cooldown = um != null ? um.PickupCooldown : 0f;

        var targets = new List<ItemPickup> { this };

        if (count > 1)
        {
            var candidates = new List<ItemPickup>();
            float r2 = multiPickupRadius * multiPickupRadius;
            float d2 = pickupDistance * pickupDistance;
            foreach (var p in all)
            {
                if (p == this || p.collected || p.itemName != itemName) continue;
                if ((p.transform.position - transform.position).sqrMagnitude > r2) continue;
                if ((p.transform.position - playerTransform.position).sqrMagnitude > d2) continue;
                candidates.Add(p);
            }
            Vector3 origin = transform.position;
            candidates.Sort((a, b) =>
                (a.transform.position - origin).sqrMagnitude.CompareTo((b.transform.position - origin).sqrMagnitude));
            for (int i = 0; i < candidates.Count && targets.Count < count; i++) targets.Add(candidates[i]);
        }

        int picked = 0;
        foreach (var t in targets)
        {
            if (!t.TryCollect(picked == 0)) break; // déšť sušenek jen jednou
            picked++;
        }

        if (picked > 0) { nextPickupTime = Time.time + cooldown; lastCooldown = cooldown; }
    }

    /// <summary>Přidá do inventáře a zničí objekt. Používá i vysavač.</summary>
    public bool TryCollect(bool triggerRain)
    {
        if (collected || InventoryManager.Instance == null) return false;
        if (!InventoryManager.Instance.AddItem(itemName)) return false;

        collected = true;

        // celkový počet sebraných sušenek (progress bar v HUD + vstup do továrny)
        if (itemName == "Cookies") CookieProgress.Add(1);

        // při sebrání více sušenek najednou zazní zvuk jen jednou
        if (Time.unscaledTime - lastSoundTime > 0.08f)
        {
            lastSoundTime = Time.unscaledTime;
            SFX.Susenka();
        }

        if (triggerRain && CookieSpawner.Instance != null)
        {
            Vector3 pos = playerTransform != null ? playerTransform.position : transform.position;
            CookieSpawner.Instance.TriggerCookieRain(pos);
        }

        Rigidbody rootRb = GetComponentInParent<Rigidbody>();
        Destroy(rootRb != null ? rootRb.gameObject : gameObject);
        return true;
    }
}


/// <summary>
/// Sbírání sušenek kliknutím přes raycast z kamery. Nahrazuje OnMouseDown, které se nevolá,
/// když je ItemPickup na childu objektu s Rigidbody, při vrstvě Ignore Raycast nebo bez collideru.
/// Vytvoří se automaticky po načtení scény.
/// </summary>
public class ItemPickupClickHandler : MonoBehaviour
{
    private static ItemPickupClickHandler instance;
    private const float MaxRayDistance = 30f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("ItemPickupClickHandler");
        instance = go.AddComponent<ItemPickupClickHandler>();
        DontDestroyOnLoad(go);
    }

    private void Update()
    {
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
        if (Time.timeScale <= 0f) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray;
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));   // střed obrazovky
        }
        else
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        }

        // NonAlloc – bez GC alokace každý klik
        int count = Physics.RaycastNonAlloc(ray, hitBuf, MaxRayDistance, ~0, QueryTriggerInteraction.Collide);
        if (count <= 0) return;

        // najít nejbližší relevantní zásah bez Array.Sort (alokace compareru)
        int best = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (hitBuf[i].distance < bestDist)
            {
                bestDist = hitBuf[i].distance;
                best = i;
            }
        }
        // projít od nejbližšího: jednoduchý selection sort jen pro prvních pár zásahů
        for (int pass = 0; pass < count; pass++)
        {
            int idx = pass;
            float d = hitBuf[pass].distance;
            for (int j = pass + 1; j < count; j++)
            {
                if (hitBuf[j].distance < d)
                {
                    d = hitBuf[j].distance;
                    idx = j;
                }
            }
            if (idx != pass)
            {
                var tmp = hitBuf[pass];
                hitBuf[pass] = hitBuf[idx];
                hitBuf[idx] = tmp;
            }

            RaycastHit hit = hitBuf[pass];
            ItemPickup pickup = hit.collider.GetComponentInParent<ItemPickup>();
            if (pickup == null && hit.rigidbody != null)
                pickup = hit.rigidbody.GetComponentInChildren<ItemPickup>(true);

            if (pickup != null) { pickup.Click(); return; }

            if (hit.collider.isTrigger) continue;
            if (hit.collider.CompareTag("Player")) continue;
            return;
        }
    }

    private static readonly RaycastHit[] hitBuf = new RaycastHit[32];
}