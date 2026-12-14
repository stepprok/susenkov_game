using UnityEngine;

/// <summary>
/// Posuvné dveře. Dej na každé dveře. Když přijde hráč, odjedou doprava, když odejde, zavřou se.
/// Podřízené objekty (sklo, kov, klika) jedou s nimi.
/// </summary>
public class SlidingDoor : MonoBehaviour
{
    public float openDistance = 2.5f;   // jak blízko musí hráč být
    public float closeExtra = 0.7f;     // zavře se až o kousek dál, ať dveře necukají
    public float speed = 2.5f;          // metry za sekundu
    [Tooltip("Zaškrtni, když dveře jedou na špatnou stranu.")]
    public bool reverse;

    private Transform player;
    private Vector3 closedPos, center, axis;
    private float width, offset, side = 1f;
    private bool open;

    private void Start()
    {
        closedPos = transform.position;

        // střed a šířka ze všech meshů na dveřích a pod nimi
        bool first = true;
        Bounds bounds = new Bounds(transform.position, Vector3.zero);

        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
        {
            Renderer r = mf.GetComponent<Renderer>();
            if (r == null || mf.sharedMesh == null) continue;

            if (r.isPartOfStaticBatch)
                Debug.LogWarning("[SlidingDoor] '" + mf.name + "' je Static, vypni to, jinak se nepohne.", mf);

            if (first) { bounds = r.bounds; first = false; }
            else bounds.Encapsulate(r.bounds);

            // nejdelší vodorovná strana = šířka dveří
            Vector3 size = mf.sharedMesh.bounds.size;
            for (int i = 0; i < 3; i++)
            {
                Vector3 local = Vector3.zero;
                local[i] = size[i];
                Vector3 world = mf.transform.TransformVector(local);
                float length = world.magnitude;
                if (length <= width || Mathf.Abs(world.y) > length * 0.5f) continue;
                width = length;
                axis = new Vector3(world.x, 0f, world.z).normalized;
            }
        }
        center = bounds.center;

        if (first)
        {
            Debug.LogWarning("[SlidingDoor] '" + name + "' nemá žádný mesh.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        // sleduje kameru - ta se hýbe s hráčem vždycky (objekt s tagem Player někdy stojí na místě)
        if (player == null)
        {
            if (Camera.main == null) return;
            player = Camera.main.transform;
        }

        Vector3 diff = player.position - center;
        bool sameFloor = Mathf.Abs(diff.y) < 3f;
        diff.y = 0f;
        float dist = diff.magnitude;

        if (!open && sameFloor && dist < openDistance)
        {
            open = true;
            Debug.Log("[SlidingDoor] Otvírám " + name + " (posun " + width.ToString("0.00") + " m)", this);
            // "doprava" z pohledu hráče, který ke dveřím přichází
            if (offset == 0f)
                side = Vector3.Dot(Vector3.Cross(Vector3.up, -diff), axis) >= 0f ? 1f : -1f;
        }
        else if (open && (!sameFloor || dist > openDistance + closeExtra))
        {
            open = false;
        }

        offset = Mathf.MoveTowards(offset, open ? width : 0f, speed * Time.deltaTime);
        transform.position = closedPos + axis * side * (reverse ? -offset : offset);
    }
}
