using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CookieSpawner : MonoBehaviour
{
    public static CookieSpawner Instance;

    [Header("Nastavení sušenkové exploze")]
    public GameObject cookiePrefab;
    public int cookieCount = 500;
    [Tooltip("Kolik sušenek se aktivuje za 1 snímek. 20-30 = plynulé, 150 = sekání.")]
    public int spawnPerFrame = 25;
    [Tooltip("Vnější poloměr kruhu kolem hráče (m). Používá ho i DynamicCookieSpawner.")]
    public float spawnRadius = 75f;
    [Tooltip("Vnitřní poloměr: blíž než tohle se nespawnuje (0 = celý kruh).")]
    public float minSpawnRadius = 5f;
    public float spawnHeight = 12.0f;

    [Header("Konec deště (sušenky odletí)")]
    [Tooltip("Za kolik sekund po dospawnování deště sušenky odletí.")]
    public float rainStaySeconds = 8f;
    [Tooltip("Jak dlouho trvá odlet nahoru.")]
    public float flyAwaySeconds = 1.5f;
    public float flyAwayAcceleration = 25f;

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
    public float freezeAfterSeconds = 2.5f;
    public int solverIterations = 3;

    [Header("LOD optimalizace")]
public int lodObjectsPerFrame = 200;
private int lodUpdateIndex = 0;
private readonly List<CookieLOD> lodList =
    new List<CookieLOD>();

    
[Header("LOD: 4 urovne detailu")]

public bool useLod = true;

[Tooltip("Plna susenka")]
public float lodNearDistance = 20f;

[Tooltip("Hnedy valec")]
public float lodMediumDistance = 100f;

[Tooltip("Jednoduchy ctverec")]
public float lodFarDistance = 500f;

[Tooltip("Za touto vzdalenosti se susenka vypne")]
public float lodCullDistance = 1000f;

[Tooltip("Kontrola LOD v sekundach")]
public float lodCheckInterval = 0.5f;

[Tooltip("Prumer valce")]
public float lodDiameter = 1f;

[Tooltip("Vyska valce")]
public float lodHeight = 0.2f;

[Tooltip("Volitelny material pro LOD")]
public Material lodMaterial;


    /// <summary>Poloměr, za kterým se sušenky mažou.</summary>
    public float DespawnRadius => spawnRadius + despawnMargin;

    private bool isTriggered = false;
    private readonly List<GameObject> pool = new List<GameObject>();
    private readonly List<GameObject> rainCookies = new List<GameObject>();
    private readonly Queue<(Rigidbody rb, float time, float groundY)> freezeQueue = new Queue<(Rigidbody, float, float)>();

    private Transform playerT;
    private float nextDespawnCheck;
    private float nextLodCheck;
    private readonly List<ItemPickup> despawnTemp = new List<ItemPickup>();

    private static Mesh cylinderMesh;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }
    }

    private void Start()
    {
        // když je animace vypnutá, sušenky pro déšť se předem nevytvářejí
        if (SettingsManager.CookieAnimation) StartCoroutine(PrewarmRoutine());
    }

    private void Update()
    {
        while (freezeQueue.Count > 0 && freezeQueue.Peek().time <= Time.time)
        {
            var item = freezeQueue.Dequeue();
            var rb = item.rb;
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rb.isKinematic = true;

                // propadla se pod zem nebo visí ve vzduchu? vrátit na povrch
                Vector3 pos = rb.transform.position;
                if (pos.y < item.groundY - 0.15f || pos.y > item.groundY + 2f)
                {
                    pos.y = item.groundY + 0.05f;
                    rb.transform.position = pos;
                }
            }
        }

        if (despawnOutsideRadius && Time.time >= nextDespawnCheck)
        {
            nextDespawnCheck = Time.time + despawnCheckInterval;
            DespawnFarCookies();
        }

        if (useLod && Time.time >= nextLodCheck)
        {
            nextLodCheck = Time.time + lodCheckInterval;
            UpdateLod();
        }
    }

    private Transform GetPlayer()
    {
        if (playerT == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerT = p.transform;
        }
        return playerT;
    }

    // ───────────────────────── LOD ─────────────────────────

    private static Mesh GetCylinderMesh()
    {
        if (cylinderMesh == null)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinderMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }
        return cylinderMesh;
    }

    /// <summary>
    /// Zaregistruje sušenku do LOD systému (daleko válec, blízko model).
    /// Volej po spawnu každé sušenky; použít jde i z DynamicCookieSpawner.
    /// </summary>
    public void RegisterLod(GameObject cookie)
{
    if (cookie == null)
        return;

    // obrys: prefab ho nema pripojeny, tak ho pridame automaticky
    if (!cookie.TryGetComponent(out CookieOutline _))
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
    // Remove() je u stovek sušenek pomalé (sekání při mazání).
    // Smazaná sušenka v seznamu zůstane jako null a UpdateLod ji levně vyhodí.
    if (lod != null) lod.registered = false;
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
    float cullSq = lodCullDistance * lodCullDistance;

    int processed = 0;

    while (processed < lodObjectsPerFrame &&
           processed < lodList.Count)
    {
        if (lodUpdateIndex >= lodList.Count)
            lodUpdateIndex = 0;

        CookieLOD lod = lodList[lodUpdateIndex];
        processed++;

        if (lod == null)
        {
            // rychlé odebrání: poslední prvek na místo smazaného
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



    // ───────────────────────── Mazání ─────────────────────────

    private void DespawnFarCookies()
    {
        var pt = GetPlayer();
        if (pt == null) return;

        float limitSq = DespawnRadius * DespawnRadius;
        Vector3 pp = pt.position;

        despawnTemp.Clear();
        despawnTemp.AddRange(ItemPickup.All);

        foreach (var c in despawnTemp)
        {
            if (c == null) continue;
            Vector3 d = c.transform.position - pp;
            d.y = 0f;
            if (d.sqrMagnitude > limitSq) Destroy(c.gameObject);
        }
    }

    // ───────────────────────── Pool ─────────────────────────

    private IEnumerator PrewarmRoutine()
    {
        int created = 0;
        while (created < cookieCount)
        {
            for (int i = 0; i < prewarmPerFrame && created < cookieCount; i++)
            {
                var c = Instantiate(cookiePrefab, new Vector3(0, -1000f, 0), Quaternion.identity);
                c.SetActive(false);
                pool.Add(c);
                created++;
            }
            yield return null;
        }
    }

    private GameObject GetCookie()
    {
        if (pool.Count > 0)
        {
            int last = pool.Count - 1;
            var c = pool[last];
            pool.RemoveAt(last);
            return c;
        }
        var n = Instantiate(cookiePrefab);
        n.SetActive(false);
        return n;
    }

    // ───────────────────────── Déšť ─────────────────────────

    public void TriggerCookieRain(Vector3 playerPosition)
    {
        if (isTriggered) return;
        isTriggered = true;

        if (SettingsManager.CookieAnimation)
            StartCoroutine(RainRoutine(playerPosition));
        else if (DynamicCookieSpawner.Instance != null)
            DynamicCookieSpawner.Instance.ActivateSystem();   // rovnou bez deště
    }

    private IEnumerator RainRoutine(Vector3 playerPosition)
    {
        // 1) déšť
        int spawnedCount = 0;
        while (spawnedCount < cookieCount)
        {
            for (int i = 0; i < spawnPerFrame && spawnedCount < cookieCount; i++)
            {
                Vector3 groundPoint = GetSpawnPosition(playerPosition);

                var cookie = GetCookie();
                cookie.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                cookie.SetActive(true);

                // položit na zem a zvednout o spawnHeight, odtud spadne
                PlaceCookieOnGround(cookie, groundPoint);
                cookie.transform.position += Vector3.up * spawnHeight;

                RegisterLod(cookie);
                rainCookies.Add(cookie);

                if (cookie.TryGetComponent(out Rigidbody rb))
                {
                    rb.isKinematic = false;   // musí padat
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.solverIterations = solverIterations;
                    rb.solverVelocityIterations = 1;
                    rb.sleepThreshold = 0.5f;
                    rb.angularDamping = 1f;
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; // nepropadne a je levné
                    rb.AddTorque(Random.insideUnitSphere * 2f, ForceMode.Impulse);
                    if (freezeAfterSeconds > 0f)
                        freezeQueue.Enqueue((rb, Time.time + freezeAfterSeconds, groundPoint.y));
                }

                spawnedCount++;
            }
            yield return null;
        }

        // 2) sušenky chvíli leží
        yield return new WaitForSeconds(rainStaySeconds);

        // 3) odletí nahoru a zmizí
        yield return StartCoroutine(FlyAwayRoutine());

        // 4) převezme DynamicCookieSpawner
        if (DynamicCookieSpawner.Instance != null)
            DynamicCookieSpawner.Instance.ActivateSystem();
    }

    private IEnumerator FlyAwayRoutine()
    {
        // vypnout fyziku a kolize, zapamatovat si původní velikost
        var scales = new List<Vector3>(rainCookies.Count);
        for (int i = 0; i < rainCookies.Count; i++)
        {
            var c = rainCookies[i];
            if (c == null) { scales.Add(Vector3.one); continue; }
            scales.Add(c.transform.localScale);

            if (c.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
            foreach (var col in c.GetComponentsInChildren<Collider>()) col.enabled = false;
            foreach (var pick in c.GetComponentsInChildren<ItemPickup>()) pick.enabled = false; // nejdou už sebrat
        }

        float t = 0f;
        float speed = 0f;
        while (t < flyAwaySeconds)
        {
            float dt = Time.deltaTime;
            t += dt;
            speed += flyAwayAcceleration * dt;
            float k = Mathf.Clamp01(t / flyAwaySeconds);

            for (int i = 0; i < rainCookies.Count; i++)
            {
                var c = rainCookies[i];
                if (c == null) continue;
                c.transform.position += Vector3.up * speed * dt;
                c.transform.Rotate(0f, 360f * dt, 0f, Space.World);
                c.transform.localScale = scales[i] * (1f - k);
            }
            yield return null;
        }

        for (int i = 0; i < rainCookies.Count; i++)
            if (rainCookies[i] != null) Destroy(rainCookies[i]);
        rainCookies.Clear();
    }

    /// <summary>Náhodný bod v mezikruží kolem hráče, nad zemí nalezenou raycastem.</summary>
    
private Vector3 GetSpawnPosition(Vector3 center)
{
    float minSq = minSpawnRadius * minSpawnRadius;
    float maxSq = spawnRadius * spawnRadius;

    for (int attempt = 0; attempt < 12; attempt++)
    {
        float r = Mathf.Sqrt(Random.Range(minSq, maxSq));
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

            // Presny bod na povrchu zeme
            return hit.point;
        }
    }

    return center;
}


private void PlaceCookieOnGround(
    GameObject cookie,
    Vector3 groundPoint)
{
    cookie.transform.position = groundPoint;

    // Vsechny susenky zustanou vodorovne.
    Vector3 angles = cookie.transform.eulerAngles;

    cookie.transform.rotation = Quaternion.Euler(
        0f,
        angles.y,
        0f
    );

    // DULEZITE: bez tohoto by col.bounds vracelo starou pozici (pool = y -1000)
    // a susenka by se "opravila" o ~1000 m nahoru
    Physics.SyncTransforms();

    Collider[] colliders =
        cookie.GetComponentsInChildren<Collider>();

    float lowestPoint = float.MaxValue;
    bool foundCollider = false;

    foreach (Collider col in colliders)
    {
        if (col == null || !col.enabled || col.isTrigger)
            continue;

        lowestPoint = Mathf.Min(
            lowestPoint,
            col.bounds.min.y
        );

        foundCollider = true;
    }

    if (foundCollider)
    {
        float correction = groundPoint.y - lowestPoint;

        cookie.transform.position +=
            Vector3.up * correction;
    }
}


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
        Vector3 prev = c + new Vector3(r, 0, 0);
        for (int i = 1; i <= 48; i++)
        {
            float a = i / 48f * Mathf.PI * 2f;
            Vector3 next = c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}