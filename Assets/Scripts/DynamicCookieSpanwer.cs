using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Po dešti sušenek:
///  - před hráčem spawn
///  - za hráčem / daleko = smazat (uvolní místo pro nové)
/// </summary>
public class DynamicCookieSpawner : MonoBehaviour
{
    public static DynamicCookieSpawner Instance;

    [Header("Nastavení")]
    public Transform player;
    [Tooltip("Prázdné = prefab z CookieSpawneru.")]
    public GameObject cookiePrefab;
    public int maxActiveCookies = 120;
    [Tooltip("Jak často se kontroluje doplnění/mazání (sekundy).")]
    public float checkInterval = 0.45f;
    [Tooltip("Pohyb hráče, který spustí kontrolu hned.")]
    public float stepThreshold = 2.0f;
    public int maxSpawnPerCheck = 50;
    public int spawnPerFrame = 8;

    [Header("Mazání za hráčem")]
    [Tooltip("Sušenka za zády dál než tolik metrů se smaže (i když je ještě v kruhu).")]
    public float behindDespawnDistance = 18f;
    [Tooltip("Úhel 'za zády' ve stupních (180 = celá zadní polovina).")]
    [Range(90f, 180f)] public float behindAngle = 140f;

    [Header("Spawn před hráčem")]
    [Range(0f, 1f)] public float frontBias = 0.85f;
    public float frontAngle = 90f;
    [Tooltip("Min. vzdálenost spawnu před hráčem.")]
    public float frontMinDistance = 6f;

    [Header("Dopad na zem")]
    public float dropHeight = 0.8f;
    public float settleSeconds = 1.0f;
    public float sinkTolerance = 0.15f;

    [Header("Debug")]
    public bool verbose;

    [Header("Stav")]
    public bool isSystemActive;

    private readonly List<GameObject> activeCookies = new List<GameObject>();
    private readonly List<ItemPickup> tempPickups = new List<ItemPickup>(256);
    private Vector3 lastCheckPosition;
    private CookieSpawner cs;
    private int queuedSpawns;
    private bool spawning;
    private float nextCheck;

    private GameObject Prefab =>
        cookiePrefab != null ? cookiePrefab : (cs != null ? cs.cookiePrefab : null);

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(this); return; }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        cs = CookieSpawner.Instance;
        FindPlayer();
        if (player != null) lastCheckPosition = player.position;

        if (cs != null && cs.IsTriggered && !isSystemActive)
            ActivateSystem();
    }

    private void FindPlayer()
    {
        if (player != null) return;
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
    }

    private void Update()
    {
        if (!isSystemActive)
        {
            if (cs == null) cs = CookieSpawner.Instance;
            if (cs != null && cs.IsTriggered)
                ActivateSystem();
            return;
        }

        if (player == null)
        {
            FindPlayer();
            return;
        }

        bool moved = (player.position - lastCheckPosition).sqrMagnitude >=
                     stepThreshold * stepThreshold;
        if (moved || Time.time >= nextCheck)
        {
            lastCheckPosition = player.position;
            nextCheck = Time.time + checkInterval;
            ManageCookiesAroundPlayer();
        }
    }

    public void ActivateSystem()
    {
        if (cs == null) cs = CookieSpawner.Instance;
        FindPlayer();
        isSystemActive = true;
        if (player != null) lastCheckPosition = player.position;
        nextCheck = 0f;

        if (verbose)
            Debug.Log("[DynamicCookies] ActivateSystem");

        if (cs == null) Debug.LogWarning("DynamicCookieSpawner: chybí CookieSpawner.");
        else if (Prefab == null) Debug.LogWarning("DynamicCookieSpawner: chybí prefab.");

        ManageCookiesAroundPlayer();
    }

    public void ResetAfterLoad()
    {
        StopAllCoroutines();
        spawning = false;
        queuedSpawns = 0;
        activeCookies.Clear();
        cs = CookieSpawner.Instance;
        player = null;
        ActivateSystem();
    }

    private bool IsCookiePickup(ItemPickup p)
    {
        if (p == null) return false;
        var inv = InventoryManager.Instance;
        if (inv != null) return inv.IsCookie(p.itemName);
        // fallback bez InventoryManageru
        string n = p.itemName;
        return n != null && n.IndexOf("cookie", System.StringComparison.OrdinalIgnoreCase) >= 0
            || n != null && n.IndexOf("sušen", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void ManageCookiesAroundPlayer()
    {
        if (cs == null) cs = CookieSpawner.Instance;
        if (cs == null || player == null) return;

        Vector3 pp = player.position;
        Vector3 forward = player.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        forward.Normalize();

        float outerLimitSq = cs.DespawnRadius * cs.DespawnRadius;
        float behindDistSq = behindDespawnDistance * behindDespawnDistance;

        int removed = 0;

        // --- smaž podle ItemPickup.All (pravda ve scéně), ne jen podle našeho listu ---
        tempPickups.Clear();
        var all = ItemPickup.All;
        for (int i = 0, n = all.Count; i < n; i++)
        {
            var p = all[i];
            if (IsCookiePickup(p)) tempPickups.Add(p);
        }

        for (int i = 0; i < tempPickups.Count; i++)
        {
            var p = tempPickups[i];
            if (p == null) continue;

            Vector3 d = p.transform.position - pp;
            d.y = 0f;
            float distSq = d.sqrMagnitude;

            bool tooFar = distSq > outerLimitSq;
            // za zády a dál než behindDespawnDistance → smazat (uvolní místo pro spawn vpředu)
            bool behindFar = distSq > behindDistSq && Vector3.Dot(forward, d) < 0f;

            if (tooFar || behindFar)
            {
                Destroy(p.gameObject);
                removed++;
            }
        }

        // obnov activeCookies ze zbylých
        activeCookies.Clear();
        all = ItemPickup.All;
        for (int i = 0, n = all.Count; i < n; i++)
        {
            var p = all[i];
            if (IsCookiePickup(p))
                activeCookies.Add(p.gameObject);
        }

        if (verbose && removed > 0)
            Debug.Log("[DynamicCookies] smazáno " + removed + ", zbývá " + activeCookies.Count);

        if (Prefab == null) return;

        // --- doplnit před hráče ---
        int have = activeCookies.Count + queuedSpawns;
        int needed = Mathf.Min(maxActiveCookies - have, maxSpawnPerCheck);
        if (needed > 0) queuedSpawns += needed;

        if (queuedSpawns > 0 && !spawning)
            StartCoroutine(SpawnRoutine());
    }

    private IEnumerator SpawnRoutine()
    {
        spawning = true;
        try
        {
            while (queuedSpawns > 0 && isSystemActive)
            {
                int batch = Mathf.Min(spawnPerFrame, queuedSpawns);
                for (int i = 0; i < batch; i++)
                {
                    queuedSpawns--;
                    if (player == null) continue;
                    if (!TryGetGroundPositionFront(out Vector3 groundPos)) continue;

                    var cookie = Instantiate(Prefab, groundPos + Vector3.up * dropHeight,
                        Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

                    Rigidbody rb = cs.PrepareCookie(cookie);
                    cookie.SetActive(true);
                    cs.RegisterLod(cookie);
                    activeCookies.Add(cookie);
                    if (rb != null)
                        StartCoroutine(SettleRoutine(cookie, rb, groundPos.y));
                }
                yield return null;
            }
        }
        finally
        {
            spawning = false;
        }
    }

    private IEnumerator SettleRoutine(GameObject cookie, Rigidbody rb, float groundY)
    {
        if (cookie == null || rb == null) yield break;

        rb.isKinematic = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.solverIterations = cs != null ? cs.solverIterations : 3;
        rb.solverVelocityIterations = 1;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        yield return new WaitForSeconds(settleSeconds);
        if (cookie == null || rb == null) yield break;

        if (cookie.transform.position.y < groundY - sinkTolerance)
        {
            Vector3 p = cookie.transform.position;
            p.y = groundY + 0.05f;
            cookie.transform.position = p;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        if (cookie == null || rb == null) yield break;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        rb.isKinematic = true;
    }

    /// <summary>Spawn hlavně před hráčem.</summary>
    private bool TryGetGroundPositionFront(out Vector3 result)
    {
        result = Vector3.zero;
        Vector3 pp = player.position;

        float minR = Mathf.Max(cs.minSpawnRadius, frontMinDistance);
        float maxR = cs.spawnRadius;
        if (maxR <= minR) maxR = minR + 10f;
        float minSq = minR * minR;
        float maxSq = maxR * maxR;

        Vector3 forward = player.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        forward.Normalize();
        float baseA = Mathf.Atan2(forward.x, forward.z);

        for (int attempt = 0; attempt < 16; attempt++)
        {
            float r = Mathf.Sqrt(Random.Range(minSq, maxSq));
            float a;

            if (Random.value < frontBias)
            {
                float half = frontAngle * 0.5f * Mathf.Deg2Rad;
                a = baseA + Random.Range(-half, half);
            }
            else
            {
                // občas i boky, nikdy přímo vzadu
                float half = 100f * Mathf.Deg2Rad;
                a = baseA + Random.Range(-half, half);
            }

            Vector3 origin = new Vector3(
                pp.x + Mathf.Sin(a) * r,
                pp.y + cs.rayStartHeight,
                pp.z + Mathf.Cos(a) * r);

            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, cs.rayLength, cs.groundMask,
                    QueryTriggerInteraction.Ignore))
            {
                if (Mathf.Abs(hit.point.y - pp.y) > cs.maxHeightDiff) continue;
                if (hit.collider.GetComponentInParent<ItemPickup>() != null) continue;

                // pojistka: nespawnuj za zády
                Vector3 flat = hit.point - pp;
                flat.y = 0f;
                if (Vector3.Dot(forward, flat) < 0f) continue;

                result = hit.point;
                return true;
            }
        }
        return false;
    }
}
