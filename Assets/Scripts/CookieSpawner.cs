using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CookieSpawner : MonoBehaviour
{
    public static CookieSpawner Instance;

    [Header("Nastavení sušenkové exploze")]
    public GameObject cookiePrefab;
    public int cookieCount = 500;

    [Tooltip("Počet sušenek vytvořených v jedné dávce.")]
    public int spawnPerFrame = 5;

    [Tooltip("Vnější poloměr kruhu kolem hráče.")]
    public float spawnRadius = 75f;

    [Tooltip("Vnitřní poloměr.")]
    public float minSpawnRadius = 5f;

    public float spawnHeight = 12f;

    [Header("Postupný déšť")]
    [Tooltip("Prodleva mezi dávkami sušenek.")]
    public float spawnBatchInterval = 0.1f;

    [Header("Odlet po dopadu")]
    [Tooltip("Jak rychle sušenka vyletí nahoru.")]
    public float flyAwayAcceleration = 25f;

    [Tooltip("Max. doba pádu – pak sušenka odletí, i když se neusadila.")]
    public float maxFallTime = 5f;

    [Tooltip("Max. čekání na konec deště, pak se DynamicCookieSpawner zapne vždy.")]
    public float maxRainWait = 10f;

    [Tooltip("Jak dlouho trvá odlet a zmizení.")]
    public float flyAwaySeconds = 1.5f;

    [Tooltip("Minimální doba pádu před kontrolou dopadu.")]
    public float minFallTime = 0.25f;

    [Header("Spawn na zem")]
    public LayerMask groundMask = ~0;
    public float rayStartHeight = 100f;
    public float rayLength = 300f;
    public float maxHeightDiff = 15f;

    [Header("Mazání mimo kruh")]
    public bool despawnOutsideRadius = true;
    public float despawnMargin = 5f;
    public float despawnCheckInterval = 1f;

    [Header("Optimalizace")]
    public int prewarmPerFrame = 20;
    public int solverIterations = 3;

    [Header("LOD optimalizace")]
    public int lodObjectsPerFrame = 200;

    private int lodUpdateIndex = 0;

    private readonly List<CookieLOD> lodList =
        new List<CookieLOD>();

    [Header("LOD: 4 úrovně detailu")]
    public bool useLod = true;

    public float lodNearDistance = 20f;
    public float lodMediumDistance = 100f;
    public float lodFarDistance = 500f;
    public float lodCullDistance = 1000f;
    public float lodCheckInterval = 0.5f;
    public float lodDiameter = 1f;
    public float lodHeight = 0.2f;
    public Material lodMaterial;

    public float DespawnRadius => spawnRadius + despawnMargin;

    private bool isTriggered = false;

    /// <summary>Jestli už déšť sušenek proběhl. Ukládej do savu.</summary>
    public bool IsTriggered => isTriggered;

    private Coroutine rainCoroutine;

    private readonly List<GameObject> pool =
        new List<GameObject>();

    private readonly List<ItemPickup> despawnTemp =
        new List<ItemPickup>();

    private Transform playerT;

    private float nextDespawnCheck;
    private float nextLodCheck;

    private static Mesh cylinderMesh;

    private bool warnedMissingCollider = false;

    // Stav jedné padající nebo odlétající sušenky.
    private class CookieFlight
    {
        public GameObject cookie;
        public Rigidbody rb;

        public float fallTime;
        public float flyTime;

        public bool flying;

        public Vector3 originalScale;
    }

    private readonly List<CookieFlight> activeFlights =
        new List<CookieFlight>();

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        if (SettingsManager.CookieAnimation)
            StartCoroutine(PrewarmRoutine());
    }

    private void Update()
    {
        UpdateCookieFlights();

        if (despawnOutsideRadius &&
            Time.time >= nextDespawnCheck)
        {
            nextDespawnCheck =
                Time.time + despawnCheckInterval;

            DespawnFarCookies();
        }

        if (useLod && Time.time >= nextLodCheck)
        {
            nextLodCheck =
                Time.time + lodCheckInterval;

            UpdateLod();
        }
    }

    private Transform GetPlayer()
    {
        if (playerT == null)
        {
            GameObject p =
                GameObject.FindGameObjectWithTag("Player");

            if (p != null)
                playerT = p.transform;
        }

        return playerT;
    }

    // -------------------------------------------------
    // LOAD
    // -------------------------------------------------

    /// <summary>
    /// Zavolat po načtení savu, až je hráč už na uložené pozici.
    /// rainWasTriggered = hodnota IsTriggered uložená v savu.
    /// </summary>
    public void RestoreAfterLoad(bool rainWasTriggered)
    {
        // zastavit rozběhnutý déšť (kdyby běžel při loadu)
        if (rainCoroutine != null)
        {
            StopCoroutine(rainCoroutine);
            rainCoroutine = null;
        }

        // zahodit zastaralé reference
        playerT = null;
        activeFlights.Clear();
        lodList.Clear();
        lodUpdateIndex = 0;
        nextDespawnCheck = 0f;
        nextLodCheck = 0f;

        isTriggered = rainWasTriggered;

        // déšť už proběhl -> rovnou zapnout průběžné doplňování
        if (rainWasTriggered && DynamicCookieSpawner.Instance != null)
            DynamicCookieSpawner.Instance.ResetAfterLoad();
    }

    // -------------------------------------------------
    // LOD
    // -------------------------------------------------

    private static Mesh GetCylinderMesh()
    {
        if (cylinderMesh == null)
        {
            GameObject tmp =
                GameObject.CreatePrimitive(PrimitiveType.Cylinder);

            cylinderMesh =
                tmp.GetComponent<MeshFilter>().sharedMesh;

            Destroy(tmp);
        }

        return cylinderMesh;
    }

    public void RegisterLod(GameObject cookie)
    {
        if (cookie == null)
            return;

        if (!cookie.TryGetComponent(out CookieOutline outline))
            cookie.AddComponent<CookieOutline>();

        if (!useLod)
            return;

        if (!cookie.TryGetComponent(out CookieLOD lod))
            lod = cookie.AddComponent<CookieLOD>();

        lod.Init(
            GetCylinderMesh(),
            lodMaterial,
            lodDiameter,
            lodHeight
        );

        if (!lod.registered)
        {
            lod.registered = true;
            lodList.Add(lod);
        }

        Transform pt = GetPlayer();

        if (pt != null)
        {
            float d = Vector3.Distance(
                cookie.transform.position,
                pt.position
            );

            if (d <= lodNearDistance)
                lod.SetLOD(0);
            else if (d <= lodMediumDistance)
                lod.SetLOD(1);
            else if (d <= lodFarDistance)
                lod.SetLOD(2);
            else
                lod.SetLOD(3);
        }
    }

    public void UnregisterLod(CookieLOD lod)
    {
        if (lod != null)
            lod.registered = false;
    }

    private void UpdateLod()
    {
        Transform pt = GetPlayer();

        if (pt == null || lodList.Count == 0)
            return;

        Vector3 playerPos = pt.position;

        float nearSq = lodNearDistance * lodNearDistance;
        float mediumSq = lodMediumDistance * lodMediumDistance;
        float farSq = lodFarDistance * lodFarDistance;

        int processed = 0;

        while (processed < lodObjectsPerFrame &&
               processed < lodList.Count)
        {
            if (lodUpdateIndex >= lodList.Count)
                lodUpdateIndex = 0;

            CookieLOD lod = lodList[lodUpdateIndex];

            processed++;

            if (lod == null || !lod.registered)
            {
                int last = lodList.Count - 1;

                lodList[lodUpdateIndex] = lodList[last];
                lodList.RemoveAt(last);

                continue;
            }

            lodUpdateIndex++;

            float distanceSq =
                (lod.transform.position - playerPos).sqrMagnitude;

            int level;

            if (distanceSq <= nearSq)
                level = 0;
            else if (distanceSq <= mediumSq)
                level = 1;
            else if (distanceSq <= farSq)
                level = 2;
            else
                level = 3;

            lod.SetLOD(level);
        }
    }

    // -------------------------------------------------
    // MAZÁNÍ MIMO KRUH
    // -------------------------------------------------

    private void DespawnFarCookies()
    {
        Transform pt = GetPlayer();

        if (pt == null)
            return;

        float limitSq = DespawnRadius * DespawnRadius;
        Vector3 pp = pt.position;

        despawnTemp.Clear();
        despawnTemp.AddRange(ItemPickup.All);

        foreach (ItemPickup c in despawnTemp)
        {
            if (c == null)
                continue;

            Vector3 d = c.transform.position - pp;
            d.y = 0f;

            if (d.sqrMagnitude > limitSq)
                Destroy(c.gameObject);
        }
    }

    // -------------------------------------------------
    // POOL
    // -------------------------------------------------

    private IEnumerator PrewarmRoutine()
    {
        if (cookiePrefab == null)
            yield break;

        int created = 0;

        while (created < cookieCount)
        {
            for (int i = 0;
                 i < prewarmPerFrame && created < cookieCount;
                 i++)
            {
                GameObject c = Instantiate(
                    cookiePrefab,
                    new Vector3(0f, -1000f, 0f),
                    Quaternion.identity
                );

                c.SetActive(false);
                pool.Add(c);
                created++;
            }

            yield return null;
        }
    }

    private GameObject GetCookie()
    {
        // pool může obsahovat zničené objekty (např. po změně scény)
        while (pool.Count > 0)
        {
            int last = pool.Count - 1;

            GameObject c = pool[last];
            pool.RemoveAt(last);

            if (c != null)
                return c;
        }

        GameObject n = Instantiate(cookiePrefab);
        n.SetActive(false);

        return n;
    }

    /// <summary>
    /// Připraví sušenku tak, aby padala a šla sebrat (déšť i DynamicCookieSpawner).
    /// ItemPickup + Rigidbody na rootu, zapnuté konvexní collidery, ne vrstva Ignore Raycast.
    /// </summary>
    public Rigidbody PrepareCookie(GameObject cookie)
    {
        // Ignore Raycast (vrstva 2) = OnMouseDown se nezavolá
        if (cookie.layer == 2) cookie.layer = 0;

        // ItemPickup musí být na rootu (kvůli Rigidbody dostává OnMouseDown root)
        if (!cookie.TryGetComponent(out ItemPickup pickup))
        {
            ItemPickup child = cookie.GetComponentInChildren<ItemPickup>(true);
            pickup = cookie.AddComponent<ItemPickup>();
            if (child != null)
            {
                pickup.itemName = child.itemName;
                pickup.pickupDistance = child.pickupDistance;
                pickup.multiPickupRadius = child.multiPickupRadius;
                Destroy(child);
            }
        }
        pickup.enabled = true;

        // collidery: zapnout, MeshCollider musí být convex (jinak propadne zemí)
        bool hasCollider = false;
        foreach (Collider col in cookie.GetComponentsInChildren<Collider>(true))
        {
            if (col == null || col.isTrigger) continue;
            if (col is MeshCollider mc && !mc.convex) mc.convex = true;
            col.enabled = true;
            if (col.gameObject.layer == 2) col.gameObject.layer = 0;
            hasCollider = true;
        }

        // prefab nemá collider -> vyrobit box podle modelu
        if (!hasCollider)
        {
            if (!warnedMissingCollider)
            {
                Debug.LogWarning("CookiePrefab nemá Collider – přidávám BoxCollider automaticky.");
                warnedMissingCollider = true;
            }
            BoxCollider box = cookie.AddComponent<BoxCollider>();
            Renderer[] rends = cookie.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                foreach (Renderer r in rends) b.Encapsulate(r.bounds);
                Vector3 s = cookie.transform.lossyScale;
                box.center = cookie.transform.InverseTransformPoint(b.center);
                box.size = new Vector3(
                    b.size.x / Mathf.Max(0.0001f, Mathf.Abs(s.x)),
                    b.size.y / Mathf.Max(0.0001f, Mathf.Abs(s.y)),
                    b.size.z / Mathf.Max(0.0001f, Mathf.Abs(s.z)));
            }
        }

        // Rigidbody na rootu, žádné další v childech (rozbíjí to kliknutí i fyziku)
        if (!cookie.TryGetComponent(out Rigidbody rb))
            rb = cookie.AddComponent<Rigidbody>();
        foreach (Rigidbody crb in cookie.GetComponentsInChildren<Rigidbody>(true))
            if (crb != rb) Destroy(crb);

        rb.useGravity = true;
        rb.detectCollisions = true;
        return rb;
    }

    // -------------------------------------------------
    // SPUŠTĚNÍ DEŠTĚ
    // -------------------------------------------------

    public void TriggerCookieRain(Vector3 playerPosition)
    {
        if (isTriggered)
            return;

        isTriggered = true;

        if (SettingsManager.CookieAnimation)
        {
            rainCoroutine = StartCoroutine(RainRoutine(playerPosition));
        }
        else if (DynamicCookieSpawner.Instance != null)
        {
            DynamicCookieSpawner.Instance.ActivateSystem();
        }
    }

    private IEnumerator RainRoutine(Vector3 playerPosition)
    {
        if (cookiePrefab == null)
            yield break;

        int spawnedCount = 0;

        // POSTUPNÉ SPAWNOVÁNÍ
        while (spawnedCount < cookieCount)
        {
            int batch = Mathf.Min(
                Mathf.Max(1, spawnPerFrame),
                cookieCount - spawnedCount
            );

            for (int i = 0; i < batch; i++)
            {
                Vector3 groundPoint =
                    GetSpawnPosition(playerPosition);

                GameObject cookie = GetCookie();

                cookie.transform.SetPositionAndRotation(
                    groundPoint + Vector3.up * spawnHeight,
                    Quaternion.Euler(
                        0f,
                        Random.Range(0f, 360f),
                        0f
                    )
                );

                Rigidbody rb = PrepareCookie(cookie);

                rb.isKinematic = false;
                rb.useGravity = true;
                rb.detectCollisions = true;

                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;

                rb.solverIterations = solverIterations;
                rb.solverVelocityIterations = 1;

                rb.sleepThreshold = 0.5f;
                rb.angularDamping = 1f;

                rb.collisionDetectionMode =
                    CollisionDetectionMode.ContinuousSpeculative;

                cookie.SetActive(true);

                rb.WakeUp();

                rb.AddTorque(
                    Random.insideUnitSphere * 2f,
                    ForceMode.Impulse
                );

                RegisterLod(cookie);

                CookieFlight flight = new CookieFlight();

                flight.cookie = cookie;
                flight.rb = rb;
                flight.fallTime = 0f;
                flight.flyTime = 0f;
                flight.flying = false;
                flight.originalScale = cookie.transform.localScale;

                activeFlights.Add(flight);

                spawnedCount++;
            }

            // Pauza mezi dávkami.
            yield return new WaitForSeconds(spawnBatchInterval);
        }

        // Počkat, dokud sušenky neodletí – ale max. maxRainWait sekund.
        float waited = 0f;
        while (activeFlights.Count > 0 && waited < maxRainWait)
        {
            waited += Time.deltaTime;
            yield return null;
        }

        rainCoroutine = null;

        // Předání systému.
        if (DynamicCookieSpawner.Instance != null)
            DynamicCookieSpawner.Instance.ActivateSystem();
    }

    // -------------------------------------------------
    // INDIVIDUÁLNÍ PADÁNÍ A ODLET
    // -------------------------------------------------

    private void UpdateCookieFlights()
    {
        for (int i = activeFlights.Count - 1; i >= 0; i--)
        {
            CookieFlight flight = activeFlights[i];

            GameObject cookie = flight.cookie;

            if (cookie == null)
            {
                activeFlights.RemoveAt(i);
                continue;
            }

            // SUŠENKA PADÁ
            if (!flight.flying)
            {
                flight.fallTime += Time.deltaTime;

                bool settled = flight.rb == null
                               || flight.rb.IsSleeping()
                               || flight.rb.linearVelocity.sqrMagnitude < 0.01f;

                if ((flight.fallTime >= minFallTime && settled) ||
                    flight.fallTime >= maxFallTime)   // pojistka: propadlá/kutálející se
                {
                    StartCookieFlight(flight);
                }

                continue;
            }

            // SUŠENKA LETÍ NAHORU
            float dt = Time.deltaTime;

            flight.flyTime += dt;

            float k = Mathf.Clamp01(
                flight.flyTime / flyAwaySeconds
            );

            float speed =
                flyAwayAcceleration * dt;

            cookie.transform.position +=
                Vector3.up * speed;

            cookie.transform.Rotate(
                0f,
                360f * dt,
                0f,
                Space.World
            );

            cookie.transform.localScale =
                flight.originalScale * (1f - k);

            // KONEC LETU - VRÁCENÍ DO POOLU
            if (flight.flyTime >= flyAwaySeconds)
            {
                if (flight.cookie.TryGetComponent(out CookieLOD lod))
                    UnregisterLod(lod);

                cookie.transform.localScale =
                    flight.originalScale;

                cookie.SetActive(false);

                pool.Add(cookie);

                activeFlights.RemoveAt(i);
            }
        }
    }

    private void StartCookieFlight(CookieFlight flight)
    {
        flight.flying = true;
        flight.flyTime = 0f;

        // Vypnout fyziku, aby se sušenka mohla animovat.
        if (flight.rb != null)
        {
            flight.rb.linearVelocity = Vector3.zero;
            flight.rb.angularVelocity = Vector3.zero;

            flight.rb.isKinematic = true;
        }

        // Sušenka už nejde sebrat.
        ItemPickup[] pickups =
            flight.cookie.GetComponentsInChildren<ItemPickup>(true);

        foreach (ItemPickup pickup in pickups)
        {
            if (pickup != null)
                pickup.enabled = false;
        }
    }

    // -------------------------------------------------
    // POZICE SPAWNU
    // -------------------------------------------------

    private Vector3 GetSpawnPosition(Vector3 center)
    {
        float minSq = minSpawnRadius * minSpawnRadius;
        float maxSq = spawnRadius * spawnRadius;

        for (int attempt = 0; attempt < 12; attempt++)
        {
            float r = Mathf.Sqrt(
                Random.Range(minSq, maxSq)
            );

            float a = Random.Range(0f, Mathf.PI * 2f);

            float x = center.x + Mathf.Cos(a) * r;
            float z = center.z + Mathf.Sin(a) * r;

            Vector3 origin = new Vector3(
                x,
                center.y + rayStartHeight,
                z
            );

            if (Physics.Raycast(
                origin,
                Vector3.down,
                out RaycastHit hit,
                rayLength,
                groundMask,
                QueryTriggerInteraction.Ignore))
            {
                if (Mathf.Abs(hit.point.y - center.y) > maxHeightDiff)
                    continue;

                return hit.point;
            }
        }

        return center;
    }

    // -------------------------------------------------
    // GIZMOS
    // -------------------------------------------------

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        DrawCircle(transform.position, spawnRadius);

        Gizmos.color = Color.blue;
        DrawCircle(transform.position, minSpawnRadius);

        Gizmos.color = Color.yellow;
        DrawCircle(transform.position, lodNearDistance);
    }

    private void DrawCircle(Vector3 c, float r)
    {
        Vector3 prev = c + new Vector3(r, 0f, 0f);

        for (int i = 1; i <= 48; i++)
        {
            float a = i / 48f * Mathf.PI * 2f;

            Vector3 next = c + new Vector3(
                Mathf.Cos(a) * r,
                0f,
                Mathf.Sin(a) * r
            );

            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}