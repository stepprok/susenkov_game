using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Posuvné dveře jen v továrně. Dej skript na prázdný objekt uprostřed továrny.
/// Najde meshe s "door" v názvu do vzdálenosti searchRadius od tohoto objektu.
/// </summary>
public class SlidingDoors : MonoBehaviour
{
    [Tooltip("Dveře dál než tohle od objektu se ignorují (žlutá koule ve scéně).")]
    public float searchRadius = 30f;
    public float openDistance = 2.5f;   // jak blízko musí hráč být
    public float closeExtra = 0.7f;     // zavře se až o kousek dál, ať dveře necukají
    public float speed = 2.5f;          // metry za sekundu

    // co se v názvu nehýbe (stěna kolem dveří, zárubeň)
    private static readonly Regex Ignore = new Regex("wall|frame|doorway|zarub|zárub", RegexOptions.IgnoreCase);
    // hledají se jen objekty, které mají v názvu "door"
    private static readonly Regex DoorName = new Regex("door", RegexOptions.IgnoreCase);

    private class Door
    {
        public readonly List<Transform> parts = new List<Transform>();
        public readonly List<Vector3> closed = new List<Vector3>();
        public Bounds bounds;       // zavřené dveře
        public Vector3 axis;        // vodorovný směr podél dveří
        public float width;
        public float side = 1f;
        public float offset;        // o kolik jsou teď odsunuté
        public bool open;
    }

    private readonly List<Door> doors = new List<Door>();
    private Transform player;

    private void Start()
    {
        foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            var r = mf.GetComponent<Renderer>();
            if (mf.sharedMesh == null || r == null) continue;

            if (!DoorName.IsMatch(mf.name) || Ignore.IsMatch(mf.name)) continue;
            if (Vector3.Distance(r.bounds.center, transform.position) > searchRadius) continue;
            if (HasDoorParent(mf.transform)) continue; // jede s rodičem

            if (r.isPartOfStaticBatch)
            {
                Debug.LogWarning("[SlidingDoors] '" + mf.name + "' je Static, vypni to, jinak se nepohne.", mf);
                continue;
            }

            // každý mesh jsou samostatné dveře (podřízené objekty jedou s ním)
            var door = new Door { bounds = r.bounds };
            doors.Add(door);

            door.parts.Add(mf.transform);
            door.closed.Add(mf.transform.position);
            MeasureWidth(door, mf);
        }

        Debug.Log("[SlidingDoors] Nalezeno dveří: " + doors.Count);
    }

    private static bool HasDoorParent(Transform t)
    {
        for (Transform p = t.parent; p != null; p = p.parent)
            if (p.GetComponent<MeshFilter>() != null && DoorName.IsMatch(p.name) && !Ignore.IsMatch(p.name))
                return true;
        return false;
    }

    // nejdelší vodorovná strana ze všech částí = šířka dveří
    private static void MeasureWidth(Door door, MeshFilter mf)
    {
        Vector3 size = mf.sharedMesh.bounds.size;
        for (int i = 0; i < 3; i++)
        {
            Vector3 local = Vector3.zero;
            local[i] = size[i];
            Vector3 world = mf.transform.TransformVector(local);
            float length = world.magnitude;
            if (length <= door.width || Mathf.Abs(world.y) > length * 0.5f) continue; // svislá osa ne
            door.width = length;
            door.axis = new Vector3(world.x, 0f, world.z).normalized;
        }
    }

    private void Update()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            player = p.transform;
        }

        foreach (var d in doors)
        {
            Vector3 diff = player.position - d.bounds.center;
            bool sameFloor = Mathf.Abs(diff.y) < 3f;
            diff.y = 0f;
            float dist = diff.magnitude;

            if (!d.open && sameFloor && dist < openDistance)
            {
                d.open = true;
                // "doprava" z pohledu hráče, který ke dveřím přichází
                if (d.offset == 0f)
                    d.side = Vector3.Dot(Vector3.Cross(Vector3.up, -diff), d.axis) >= 0f ? 1f : -1f;
            }
            else if (d.open && (!sameFloor || dist > openDistance + closeExtra))
            {
                d.open = false;
            }

            d.offset = Mathf.MoveTowards(d.offset, d.open ? d.width : 0f, speed * Time.deltaTime);

            for (int i = 0; i < d.parts.Count; i++)
                if (d.parts[i] != null)
                    d.parts[i].position = d.closed[i] + d.axis * d.side * d.offset;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, searchRadius);
    }
}
