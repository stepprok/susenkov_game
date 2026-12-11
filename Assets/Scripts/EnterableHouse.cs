using UnityEngine;

/// <summary>
/// Značka "do tohoto domu se dá vejít". Přidává ji HouseEntrySystem automaticky.
/// Obrys je samostatný child renderer se stejným meshem (nemění materiály domu).
/// </summary>
public class EnterableHouse : MonoBehaviour
{
    public int HouseId { get; private set; }
    public string HouseType { get; private set; }
    public Vector3 Center { get; private set; }
    public float Radius { get; private set; }
    public bool OutlineVisible { get; private set; }

    Collider col;
    Renderer rend;
    Bounds bounds;
    MeshRenderer outline;
    Material[] matsBuf;

    public void Init(int id, string type, Material outlineMat)
    {
        HouseId = id;
        HouseType = type;
        col = GetComponent<Collider>();
        var r = rend = GetComponent<Renderer>();
        bounds = col != null ? col.bounds : r.bounds;
        Center = bounds.center;
        Radius = bounds.extents.magnitude;

        var mf = GetComponent<MeshFilter>();
        if (outlineMat != null && mf != null && mf.sharedMesh != null)
        {
            var go = new GameObject("Outline");
            go.layer = 2; // Ignore Raycast
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            outline = go.AddComponent<MeshRenderer>();
            outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            outline.receiveShadows = false;
            matsBuf = new Material[Mathf.Max(1, mf.sharedMesh.subMeshCount)];
            SetMat(outlineMat);
            outline.enabled = false;
        }
    }

    void SetMat(Material m)
    {
        if (outline == null) return;
        for (int i = 0; i < matsBuf.Length; i++) matsBuf[i] = m;
        outline.sharedMaterials = matsBuf;
    }

    public void SetOutlineVisible(bool v)
    {
        // když dům schová DistanceRenderCulling, schovat i obrys
        if (rend != null && !rend.enabled) v = false;
        OutlineVisible = v;
        if (outline != null && outline.enabled != v) outline.enabled = v;
    }

    public void SetHighlight(bool on, Material m) => SetMat(m);

    /// <summary>Vzdálenost bodu od povrchu domu (0 = uvnitř / dotýká se).</summary>
    public float DistanceTo(Vector3 p)
    {
        if (col != null && col.enabled && (col is BoxCollider || col is SphereCollider || col is CapsuleCollider || (col is MeshCollider mc && mc.convex)))
            return Vector3.Distance(p, col.ClosestPoint(p));
        return Mathf.Sqrt(bounds.SqrDistance(p));
    }

    /// <summary>Kam hráče postavit po odchodu z domu - kousek před místem, kde vešel.</summary>
    public Vector3 ExitPointFor(Vector3 playerPos)
    {
        Vector3 dir = playerPos - Center; dir.y = 0;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
        dir.Normalize();
        Vector3 p = playerPos + dir * 0.5f;
        // přistát na zem
        if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore))
            p.y = hit.point.y + 0.05f;
        return p;
    }
}
