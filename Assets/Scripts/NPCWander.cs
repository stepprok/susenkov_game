using System;
using UnityEngine;

public class NPCWander : MonoBehaviour
{
    [Header("Chůze")]
    public float walkSpeed = 0.7f;        // metry za sekundu (hráč chodí cca 4-6)
    public float turnSpeed = 90f;         // stupně za sekundu
    public float stopNearPlayer = 4f;     // zastaví se, ať se s ním dá obchodovat

    [Header("Střídání chůze a stání (sekundy)")]
    public Vector2 walkTime = new Vector2(3f, 8f);
    public Vector2 idleTime = new Vector2(1f, 4f);

    [Header("Prostředí")]
    public LayerMask groundMask = ~0;
    public float maxStep = 0.5f;          // větší schod / sráz nepřejde

    private Transform player;
    private float timer;
    private bool walking;
    private float targetYaw;
    private float heightOffset;

    // ---------- Kontrola řeky (používá ji i NPCSpawner) ----------
    public static bool IsRiver(Vector3 point, float margin = 1f)
    {
        Vector3[] offsets =
        {
            Vector3.zero,
            Vector3.forward * margin, Vector3.back * margin,
            Vector3.left * margin, Vector3.right * margin
        };

        foreach (Vector3 o in offsets)
        {
            // všechny vrstvy a i triggery, aby se našla i voda nad dnem
            RaycastHit[] hits = Physics.RaycastAll(point + o + Vector3.up * 20f, Vector3.down, 25f,
                Physics.AllLayers, QueryTriggerInteraction.Collide);

            foreach (RaycastHit h in hits)
            {
                // most nad řekou: co je výrazně pod nohama, to nevadí
                if (h.point.y < point.y - 1.5f) continue;

                for (Transform t = h.collider.transform; t != null; t = t.parent)
                {
                    if (t.name.StartsWith("River", StringComparison.OrdinalIgnoreCase) || t.tag == "River")
                        return true;
                }
            }
        }
        return false;
    }

    private void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        if (FindGround(transform.position, out float y))
            heightOffset = transform.position.y - y;

        targetYaw = transform.eulerAngles.y;
        walking = UnityEngine.Random.value > 0.5f;
        timer = UnityEngine.Random.Range(0.5f, 3f);
    }

    private void Update()
    {
        if (player != null && (player.position - transform.position).sqrMagnitude < stopNearPlayer * stopNearPlayer)
            return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            walking = !walking;
            Vector2 range = walking ? walkTime : idleTime;
            timer = UnityEngine.Random.Range(range.x, range.y);
            if (walking) targetYaw = UnityEngine.Random.Range(0f, 360f);
        }

        if (!walking) return;

        float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, targetYaw, turnSpeed * Time.deltaTime);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        // nejdřív se otočí, pak jde
        if (Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw)) > 5f) return;

        Vector3 dir = transform.forward;
        Vector3 next = transform.position + dir * walkSpeed * Time.deltaTime;
        Vector3 ahead = transform.position + dir * 1f;

        if (IsBlocked(dir) ||
            !FindGround(ahead, out float aheadY) ||
            Mathf.Abs(aheadY + heightOffset - transform.position.y) > maxStep ||
            IsRiver(new Vector3(ahead.x, aheadY, ahead.z), 0.5f))
        {
            targetYaw = yaw + UnityEngine.Random.Range(120f, 240f); // otočí se jinam
            return;
        }

        if (FindGround(next, out float nextY)) next.y = nextY + heightOffset;
        transform.position = next;
    }

    private bool FindGround(Vector3 pos, out float y)
    {
        y = float.MinValue;
        float feet = pos.y - heightOffset;
        Vector3 origin = new Vector3(pos.x, feet + 1.5f, pos.z);

        foreach (RaycastHit h in Physics.RaycastAll(origin, Vector3.down, 6f, groundMask,
            QueryTriggerInteraction.Ignore))
        {
            if (h.collider.GetComponentInParent<NPCWander>() != null) continue; // sebe a ostatní NPC ne
            if (h.point.y > y) y = h.point.y;
        }
        return y > float.MinValue;
    }

    private bool IsBlocked(Vector3 dir)
    {
        Vector3 origin = transform.position + Vector3.up * (1f - heightOffset);

        foreach (RaycastHit h in Physics.RaycastAll(origin, dir, 1f, Physics.AllLayers,
            QueryTriggerInteraction.Ignore))
        {
            if (!h.collider.transform.IsChildOf(transform)) return true;
        }
        return false;
    }
}