using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Udržuje sušenky na zemi v kruhu kolem hráče. Poloměry a raycast bere z CookieSpawner.
/// Prefab: vlastní (cookiePrefab), jinak ten z CookieSpawneru.
/// </summary>
public class DynamicCookieSpawner : MonoBehaviour
{
    public static DynamicCookieSpawner Instance;

    [Header("Nastavení")]
    public Transform player;                // když prázdné, najde se podle tagu Player
    [Tooltip("Prefab sušenky (např. Cookies_simplified (1)). Prázdné = prefab z CookieSpawneru.")]
    public GameObject cookiePrefab;
    [Tooltip("Kolik sušenek má být max v kruhu kolem hráče.")]
    public int maxActiveCookies = 150;
    [Tooltip("Kolik metrů musí hráč ujít, aby se doplnily sušenky.")]
    public float stepThreshold = 5.0f;
    [Tooltip("Max. počet nových sušenek za jedno doplnění (ať to nesekne).")]
    public int maxSpawnPerCheck = 40;
    [Tooltip("Kolik sušenek se vytvoří za jeden snímek (proti sekání).")]
    public int spawnPerFrame = 4;

    [Header("Dopad na zem")]
    public float dropHeight = 1.0f;
    public float settleSeconds = 2.0f;
    public float sinkTolerance = 0.15f;

    [Header("Stav")]
    public bool isSystemActive = false;     // zapne se po dešti sušenek

    private readonly List<GameObject> activeCookies = new List<GameObject>();
    private Vector3 lastCheckPosition;
    private CookieSpawner cs;
    private int queuedSpawns;
    private bool spawning;

    private GameObject Prefab => cookiePrefab != null ? cookiePrefab : (cs != null ? cs.cookiePrefab : null);

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(this); return; }     // jen komponentu, ne celý objekt
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Start()
    {
        cs = CookieSpawner.Instance;
        FindPlayer();
        if (player != null) lastCheckPosition = player.position;
    }

    private void FindPlayer()
    {
        if (player != null) return;
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
    }

    private void Update()
    {
        if (!isSystemActive) return;
        if (player == null) { FindPlayer(); return; }

        if ((player.position - lastCheckPosition).sqrMagnitude >= stepThreshold * stepThreshold)
        {
            lastCheckPosition = player.position;
            ManageCookiesAroundPlayer();
        }
    }

    public void ActivateSystem()
    {
        if (cs == null) cs = CookieSpawner.Instance;
        FindPlayer();
        isSystemActive = true;
        if (player != null) lastCheckPosition = player.position;

        if (cs == null) Debug.LogWarning("DynamicCookieSpawner: ve scéně chybí CookieSpawner.");
        else if (Prefab == null) Debug.LogWarning("DynamicCookieSpawner: není nastavený prefab sušenky.");

        ManageCookiesAroundPlayer();
    }

    /// <summary>Zavolat po načtení hry (až je hráč na místě).</summary>
    public void ResetAfterLoad()
    {
        StopAllCoroutines();          // pojistka proti zaseknutému SpawnRoutine
        spawning = false;
        queuedSpawns = 0;
        activeCookies.Clear();        // staré sušenky řeší despawn podle ItemPickup.All

        cs = CookieSpawner.Instance;
        player = null;                // znovu najít hráče (po loadu může být nový objekt)
        ActivateSystem();
    }

    private void ManageCookiesAroundPlayer()
    {
        if (cs == null || Prefab == null || player == null) return;

        // 1) odstranit sušenky mimo kruh (nebo už sebrané)
        float limitSq = cs.DespawnRadius * cs.DespawnRadius;
        for (int i = activeCookies.Count - 1; i >= 0; i--)
        {
            var c = activeCookies[i];
            if (c == null) { activeCookies.RemoveAt(i); continue; }

            Vector3 d = c.transform.position - player.position;
            d.y = 0f;
            if (d.sqrMagnitude > limitSq)
            {
                Destroy(c);
                activeCookies.RemoveAt(i);
            }
        }

        // 2) doplnit do limitu, rozloženě do více snímků
        int needed = Mathf.Min(maxActiveCookies - activeCookies.Count - queuedSpawns, maxSpawnPerCheck);
        if (needed > 0) queuedSpawns += needed;
        if (queuedSpawns > 0 && !spawning) StartCoroutine(SpawnRoutine());
    }

    private IEnumerator SpawnRoutine()
    {
        spawning = true;
        try
        {
            while (queuedSpawns > 0 && isSystemActive)
            {
                for (int i = 0; i < spawnPerFrame && queuedSpawns > 0; i++)
                {
                    queuedSpawns--;
                    if (player == null || !TryGetGroundPosition(out Vector3 groundPos)) continue;

                    var cookie = Instantiate(Prefab, groundPos + Vector3.up * dropHeight,
                        Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

                    Rigidbody rb = cs.PrepareCookie(cookie);   // Rigidbody + ItemPickup + collidery
                    cookie.SetActive(true);
                    cs.RegisterLod(cookie);
                    activeCookies.Add(cookie);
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

    /// <summary>Nechá sušenku spadnout, pak ji zmrazí a ohlídá, aby nebyla pod povrchem.</summary>
    private IEnumerator SettleRoutine(GameObject cookie, Rigidbody rb, float groundY)
    {
        if (cookie == null || rb == null) yield break;

        rb.isKinematic = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.solverIterations = cs.solverIterations;
        rb.solverVelocityIterations = 1;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        yield return new WaitForSeconds(settleSeconds);
        if (cookie == null || rb == null) yield break;

        // propadla se? vrať ji na zem
        if (cookie.transform.position.y < groundY - sinkTolerance)
        {
            Vector3 p = cookie.transform.position;
            p.y = groundY + 0.05f;
            cookie.transform.position = p;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            yield return new WaitForSeconds(0.5f);
            if (cookie == null || rb == null) yield break;

            if (cookie.transform.position.y < groundY - sinkTolerance)
            {
                activeCookies.Remove(cookie);
                Destroy(cookie);
                yield break;
            }
        }

        // usazená = zmrazit (kinematic jde pořád sebrat kliknutím i vysavačem)
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        rb.isKinematic = true;
    }

    private bool TryGetGroundPosition(out Vector3 result)
    {
        result = Vector3.zero;
        Vector3 pp = player.position;

        float minSq = cs.minSpawnRadius * cs.minSpawnRadius;
        float maxSq = cs.spawnRadius * cs.spawnRadius;

        for (int attempt = 0; attempt < 8; attempt++)
        {
            float r = Mathf.Sqrt(Random.Range(minSq, maxSq));
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector3 origin = new Vector3(pp.x + Mathf.Cos(a) * r, pp.y + cs.rayStartHeight, pp.z + Mathf.Sin(a) * r);

            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, cs.rayLength, cs.groundMask,
                QueryTriggerInteraction.Ignore))
            {
                if (Mathf.Abs(hit.point.y - pp.y) > cs.maxHeightDiff) continue;
                if (hit.collider.GetComponentInParent<ItemPickup>() != null) continue; // ne na jinou sušenku
                result = hit.point;
                return true;
            }
        }
        return false;
    }
}