using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class NPCSpawner : MonoBehaviour
{
    [Header("Limity NPC podle Kvality")]
    public int maxNPCsLow = 10;
    public int maxNPCsMedium = 25;
    public int maxNPCsHigh = 50;
    public int maxNPCsUltra = 80;

    [Header("Dávkování Spawnu")]
    public int spawnPerFrame = 1;
    public float checkInterval = 1.0f;

    [Header("Nastavení Spawneru")]
    public GameObject[] npcPrefabs;

    [Header("Hráč a kruh kolem něj")]
    public Transform player;              // když prázdné, najde se podle tagu Player
    [Tooltip("Blíž než tohle se nespawnuje (ať nevidíš poof).")]
    public float minSpawnDistance = 25f;
    [Tooltip("Vnější poloměr kruhu, ve kterém se NPC spawnují.")]
    public float maxSpawnDistance = 75f;
    [Tooltip("Dál než tohle se NPC maže (má být > maxSpawnDistance). Doporučeno 80.")]
    public float despawnDistance = 80f;
    public bool avoidSpawnInView = true;  // nespawnovat přímo před kamerou

    [Header("Před hráčem / za hráčem")]
    [Range(0f, 1f)] public float frontBias = 0.85f;  // kolik NPC se objeví přímo před hráčem
    public float frontAngle = 100f;                  // šířka výseče před hráčem
    [Tooltip("NPC za zády dál než tolik metrů se smaže.")]
    public float behindDespawnDistance = 30f;
    [Tooltip("V záběru kamery se spawnuje až od této vzdálenosti.")]
    public float viewMinDistance = 40f;

    [Header("Raycast na zem")]
    public float rayStartHeight = 100f;
    public float rayLength = 300f;
    public LayerMask groundMask = ~0;
    public float maxHeightDiff = 15f;     // ochrana proti střechám

    [HideInInspector]
    public int maxNPCs = 50;

    private List<GameObject> activeNPCs = new List<GameObject>();
    private bool isSpawning = false;
    private Camera cam;

    private void Start()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        if (player == null)
            Debug.LogError("NPCSpawner: nenašel jsem hráče! Přetáhni ho do pole Player nebo mu dej tag Player.");

        cam = Camera.main;

        // despawn musí být dál než spawn, jinak by se NPC hned mazala
        if (despawnDistance <= maxSpawnDistance) despawnDistance = maxSpawnDistance + 5f;

        UpdateLimitByQualityLevel(QualitySettings.GetQualityLevel());
        InvokeRepeating(nameof(TriggerSpawnRoutine), 0.5f, checkInterval);
    }

    public void UpdateLimitByQualityLevel(int qualityIndex)
    {
        switch (qualityIndex)
        {
            case 0: SetMaxNPCs(maxNPCsLow); break;
            case 1: SetMaxNPCs(maxNPCsMedium); break;
            case 2: SetMaxNPCs(maxNPCsHigh); break;
            default: SetMaxNPCs(maxNPCsUltra); break;
        }
    }

    public void SetMaxNPCs(int newMax)
    {
        maxNPCs = Mathf.Max(0, newMax);

        activeNPCs.RemoveAll(npc => npc == null);
        while (activeNPCs.Count > maxNPCs)
        {
            GameObject npcToRemove = activeNPCs[activeNPCs.Count - 1];
            activeNPCs.RemoveAt(activeNPCs.Count - 1);
            if (npcToRemove != null) Destroy(npcToRemove);
        }
    }

    private void TriggerSpawnRoutine()
    {
        if (player == null) return;

        activeNPCs.RemoveAll(npc => npc == null);
        DespawnFarNPCs();

        if (activeNPCs.Count < maxNPCs && !isSpawning)
            StartCoroutine(SpawnNPCsGradually());
    }

    private void DespawnFarNPCs()
    {
        float sqr = despawnDistance * despawnDistance;
        Vector3 p = player.position;
        Vector3 forward = PlayerForward();
        float behindSqr = behindDespawnDistance * behindDespawnDistance;

        for (int i = activeNPCs.Count - 1; i >= 0; i--)
        {
            GameObject npc = activeNPCs[i];
            if (npc == null) { activeNPCs.RemoveAt(i); continue; }

            Vector3 d = npc.transform.position - p;
            d.y = 0f;
            bool behindFar = d.sqrMagnitude > behindSqr && Vector3.Dot(forward, d) < 0f;
            if (d.sqrMagnitude > sqr || behindFar)
            {
                activeNPCs.RemoveAt(i);
                Destroy(npc);
            }
        }
    }

    private Vector3 PlayerForward()
    {
        Vector3 f = player.forward;
        f.y = 0f;
        return f.sqrMagnitude < 0.01f ? Vector3.forward : f.normalized;
    }

    private IEnumerator SpawnNPCsGradually()
    {
        isSpawning = true;
        int failedTries = 0;

        while (activeNPCs.Count < maxNPCs && player != null)
        {
            if (npcPrefabs == null || npcPrefabs.Length == 0)
            {
                Debug.LogWarning("NPCSpawner: npcPrefabs je prázdné!");
                break;
            }

            for (int i = 0; i < spawnPerFrame && activeNPCs.Count < maxNPCs; i++)
            {
                if (TryGetSpawnPosition(out Vector3 spawnPos))
                {
                    GameObject prefab = npcPrefabs[Random.Range(0, npcPrefabs.Length)];
                    if (prefab == null) continue;
                    GameObject npc = Instantiate(prefab, spawnPos, Quaternion.Euler(0, Random.Range(0f, 360f), 0));
                    NPCWander wander = npc.GetComponent<NPCWander>();
                    if (wander == null) wander = npc.AddComponent<NPCWander>();
                    wander.groundMask = groundMask;
                    activeNPCs.Add(npc);
                    failedTries = 0;
                }
                else
                {
                    failedTries++;
                }
            }

            if (failedTries > 60) break; // zkusíme znovu při další kontrole

            yield return null;
        }

        isSpawning = false;
    }

    private bool TryGetSpawnPosition(out Vector3 result)
    {
        result = Vector3.zero;
        Vector3 pp = player.position;

        // rovnoměrné rozložení po ploše mezikruží (sqrt)
        float minSq = minSpawnDistance * minSpawnDistance;
        float maxSq = maxSpawnDistance * maxSpawnDistance;
        float dist = Mathf.Sqrt(Random.Range(minSq, maxSq));
        // většinou do výseče před hráčem, občas do boků, nikdy za záda
        Vector3 forward = PlayerForward();
        float half = Random.value < frontBias ? frontAngle * 0.5f : 90f;
        float angle = Mathf.Atan2(forward.z, forward.x) + Random.Range(-half, half) * Mathf.Deg2Rad;
        float x = pp.x + Mathf.Cos(angle) * dist;
        float z = pp.z + Mathf.Sin(angle) * dist;

        Vector3 origin = new Vector3(x, pp.y + rayStartHeight, z);

        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, rayLength, groundMask,
            QueryTriggerInteraction.Ignore))
            return false;

        if (Mathf.Abs(hit.point.y - pp.y) > maxHeightDiff)
            return false;

        // na řece (ani těsně u ní) se nespawnuje
        if (NPCWander.IsRiver(hit.point))
            return false;

        if (avoidSpawnInView && cam != null && dist < viewMinDistance)
        {
            Vector3 vp = cam.WorldToViewportPoint(hit.point + Vector3.up);
            if (vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f)
                return false;
        }

        result = hit.point;
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        if (player == null) return;
        Gizmos.color = Color.green;
        DrawCircle(player.position, minSpawnDistance);
        Gizmos.color = Color.yellow;
        DrawCircle(player.position, maxSpawnDistance);
        Gizmos.color = Color.red;
        DrawCircle(player.position, despawnDistance);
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