using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// LOD jedné sušenky: 0 = model, 1 a 2 = jednoduchý válec, 3 = schovaná.
/// Válec má přesně velikost modelu (počítá se z meshe), takže v dálce nejsou obří placky.
/// </summary>
public class CookieLOD : MonoBehaviour
{
    private Renderer[] modelRenderers;
    private GameObject proxy;
    private int currentLOD = -1;

    /// <summary>Už je v seznamu CookieSpawneru (místo pomalého List.Contains).</summary>
    [System.NonSerialized] public bool registered;

    public bool IsNear => currentLOD == 0;

    private static Material brownMaterial;

    /// <summary>diameter/height se už nepoužívají, velikost se bere z modelu. Nechané kvůli kompatibilitě.</summary>
    public void Init(Mesh cylinderMesh, Material material, float diameter = 0f, float height = 0f)
    {
        if (proxy != null) return;

        modelRenderers = GetComponentsInChildren<Renderer>(true);
        if (!TryLocalBounds(out Bounds lb)) return;

        proxy = new GameObject("LOD_Proxy");
        var pt = proxy.transform;
        pt.SetParent(transform, false);
        pt.localPosition = lb.center;

        // osa válce = nejtenčí rozměr (sušenka je plochý disk)
        Vector3 e = lb.size;
        if (e.y <= e.x && e.y <= e.z)
        {
            pt.localRotation = Quaternion.identity;
            pt.localScale = new Vector3((e.x + e.z) * 0.5f, e.y * 0.5f, (e.x + e.z) * 0.5f);
        }
        else if (e.x <= e.z)
        {
            pt.localRotation = Quaternion.Euler(0f, 0f, 90f);
            pt.localScale = new Vector3((e.y + e.z) * 0.5f, e.x * 0.5f, (e.y + e.z) * 0.5f);
        }
        else
        {
            pt.localRotation = Quaternion.Euler(90f, 0f, 0f);
            pt.localScale = new Vector3((e.x + e.y) * 0.5f, e.z * 0.5f, (e.x + e.y) * 0.5f);
        }

        proxy.AddComponent<MeshFilter>().sharedMesh = cylinderMesh;
        var mr = proxy.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material != null ? material
                          : (modelRenderers.Length > 0 && modelRenderers[0].sharedMaterial != null
                             ? modelRenderers[0].sharedMaterial : GetBrownMaterial());
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

        // collider válce nepotřebujeme (CreatePrimitive mesh žádný nemá, ale pro jistotu)
        proxy.SetActive(false);
        currentLOD = -1;
    }

    private bool TryLocalBounds(out Bounds result)
    {
        bool has = false;
        result = new Bounds();
        foreach (var r in modelRenderers)
        {
            if (r == null) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;

            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + new Vector3(
                    (i & 1) == 0 ? -mb.extents.x : mb.extents.x,
                    (i & 2) == 0 ? -mb.extents.y : mb.extents.y,
                    (i & 4) == 0 ? -mb.extents.z : mb.extents.z);
                Vector3 p = transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (!has) { result = new Bounds(p, Vector3.zero); has = true; }
                else result.Encapsulate(p);
            }
        }
        return has;
    }

    private static Material GetBrownMaterial()
    {
        if (brownMaterial != null) return brownMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        brownMaterial = new Material(shader) { name = "Cookie LOD Brown" };
        Color brown = new Color(0.35f, 0.16f, 0.055f);
        if (brownMaterial.HasProperty("_BaseColor")) brownMaterial.SetColor("_BaseColor", brown);
        if (brownMaterial.HasProperty("_Color")) brownMaterial.SetColor("_Color", brown);
        return brownMaterial;
    }

    public void SetLOD(int lod)
    {
        if (currentLOD == lod) return;
        currentLOD = lod;

        SetModelVisible(lod == 0);
        if (proxy != null) proxy.SetActive(lod == 1 || lod == 2);
    }

    // kompatibilita se starším kódem
    public void SetNear(bool near) { SetLOD(near ? 0 : 1); }

    private void SetModelVisible(bool visible)
    {
        if (modelRenderers == null) return;
        foreach (var r in modelRenderers)
            if (r != null) r.enabled = visible;
    }

    private void OnDestroy()
    {
        if (CookieSpawner.Instance != null) CookieSpawner.Instance.UnregisterLod(this);
    }
}