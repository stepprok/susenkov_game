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

    [Header("Hráč a vzdálenosti")]
    public Transform player;              // když prázdné, najde se podle tagu Player
    public float minSpawnDistance = 25f;  // blíž než tohle se nespawnuje (ať nevidíš poof)
    public float maxSpawnDistance = 80f;  // dál než tohle se nespawnuje
    public float despawnDistance = 110f;  // dál než tohle se NPC maže (má být > maxSpawnDistance)
    public bool avoidSpawnInView = true;  // nespawnovat přímo před kamerou

    [Header("Raycast na zem")]
    public float rayStartHeight = 100f;   // výška nad hráčem, odkud se střílí dolů
    public float rayLength = 300f;
    public LayerMask groundMask = ~0;
    public float maxHeightDiff = 15f;     // zem nesmí být o moc výš/níž než hráč (ochrana proti střechám)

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

        // smaž NPC, která jsou moc daleko (render distance)
        DespawnFarNPCs();

        if (activeNPCs.Count < maxNPCs && !isSpawning)
            StartCoroutine(SpawnNPCsGradually());
    }

    private void DespawnFarNPCs()
    {
        float sqr = despawnDistance * despawnDistance;
        Vector3 p = player.position;

        for (int i = activeNPCs.Count - 1; i >= 0; i--)
        {
            GameObject npc = activeNPCs[i];
            if (npc == null) { activeNPCs.RemoveAt(i); continue; }

            Vector3 d = npc.transform.position - p;
            d.y = 0f;
            if (d.sqrMagnitude > sqr)
            {
                activeNPCs.RemoveAt(i);
                Destroy(npc);
            }
        }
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
                    activeNPCs.Add(npc);
                    failedTries = 0;
                }
                else
                {
                    failedTries++;
                }
            }

            if (failedTries > 60)
            {
                // nic vhodného v okolí, zkusíme znovu při další kontrole
                break;
            }

            yield return null;
        }

        isSpawning = false;
    }

    private bool TryGetSpawnPosition(out Vector3 result)
    {
        result = Vector3.zero;
        Vector3 pp = player.position;

        // náhodný bod v kruhu mezi min a max vzdáleností od hráče
        float angle = Random.Range(0f, Mathf.PI * 2f);
        float dist = Random.Range(minSpawnDistance, maxSpawnDistance);
        float x = pp.x + Mathf.Cos(angle) * dist;
        float z = pp.z + Mathf.Sin(angle) * dist;

        Vector3 origin = new Vector3(x, pp.y + rayStartHeight, z);

        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, rayLength, groundMask,
            QueryTriggerInteraction.Ignore))
            return false;

        // ochrana proti střechám / propastem
        if (Mathf.Abs(hit.point.y - pp.y) > maxHeightDiff)
            return false;

        // nespawnovat přímo v záběru kamery
        if (avoidSpawnInView && cam != null)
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