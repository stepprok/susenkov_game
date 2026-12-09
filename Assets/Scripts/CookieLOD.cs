using UnityEngine;

/// <summary>
/// Dvì podoby sušenky: daleko = jednoduchý válec, blízko = pùvodní model.
/// Pøidává se za bìhu z CookieSpawner.RegisterLod(), na prefab ji dávat nemusíš.
/// Fyzika, collidery i ItemPickup zùstávají beze zmìny, pøepíná se jen vzhled.
/// </summary>
public class CookieLOD : MonoBehaviour
{
    private Renderer[] modelRenderers;
    private GameObject proxy;
    private bool isNear;

    public bool IsNear => isNear;

    public void Init(Mesh cylinderMesh, Material material, float diameter, float height)
    {
        if (proxy != null) return; // už inicializováno

        // renderery pùvodního modelu (zjistit PØED vytvoøením válce)
        modelRenderers = GetComponentsInChildren<Renderer>(true);

        if (material == null && modelRenderers.Length > 0)
            material = modelRenderers[0].sharedMaterial;

        proxy = new GameObject("LOD_Cylinder");
        proxy.transform.SetParent(transform, false);
        // Unity válec má výšku 2 a prùmìr 1
        proxy.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);

        var mf = proxy.AddComponent<MeshFilter>();
        mf.sharedMesh = cylinderMesh;

        var mr = proxy.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        ApplyState(false);
    }

    public void SetNear(bool near)
    {
        if (proxy == null || near == isNear) return;
        ApplyState(near);
    }

    private void ApplyState(bool near)
    {
        isNear = near;
        for (int i = 0; i < modelRenderers.Length; i++)
            if (modelRenderers[i] != null) modelRenderers[i].enabled = near;
        proxy.SetActive(!near);
    }

    private void OnDestroy()
    {
        if (CookieSpawner.Instance != null)
            CookieSpawner.Instance.UnregisterLod(this);
    }
}