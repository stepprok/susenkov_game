
using UnityEngine;
using UnityEngine.Rendering;

public class CookieLOD : MonoBehaviour
{
    private Renderer[] modelRenderers;

    private GameObject cylinder;
    private GameObject square;

    private int currentLOD = -1;

    public bool IsNear => currentLOD == 0;

    private static Material brownMaterial;

    public void Init(
        Mesh cylinderMesh,
        Material material,
        float diameter,
        float height)
    {
        if (cylinder != null)
            return;

        // Ulozit renderery puvodni susenky
        modelRenderers = GetComponentsInChildren<Renderer>(true);

        SetModelVisible(false);

        // Jednoduchy hnedy material bez textury
        Material proxyMaterial = material != null
            ? material
            : GetBrownMaterial();

        // LOD 1 - valec
        cylinder = new GameObject("LOD_Cylinder");
        cylinder.transform.SetParent(transform, false);

        cylinder.transform.localPosition = Vector3.zero;
        cylinder.transform.localRotation = Quaternion.identity;
        cylinder.transform.localScale =
            new Vector3(diameter, height * 0.5f, diameter);

        MeshFilter mf = cylinder.AddComponent<MeshFilter>();
        mf.sharedMesh = cylinderMesh;

        MeshRenderer mr = cylinder.AddComponent<MeshRenderer>();
        mr.sharedMaterial = proxyMaterial;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        // LOD 2 - jednoduchy ctverec
        square = new GameObject("LOD_Square");
        square.transform.SetParent(transform, false);

        square.transform.localPosition = Vector3.up * 0.02f;
        square.transform.localRotation =
            Quaternion.Euler(-90f, 0f, 0f);

        square.transform.localScale =
            new Vector3(diameter, diameter, 1f);

        MeshFilter squareFilter =
            square.AddComponent<MeshFilter>();

        MeshRenderer squareRenderer =
            square.AddComponent<MeshRenderer>();

        squareFilter.sharedMesh =
            Resources.GetBuiltinResource<Mesh>("Quad.fbx");

        squareRenderer.sharedMaterial = proxyMaterial;
        squareRenderer.shadowCastingMode =
            ShadowCastingMode.Off;

        squareRenderer.receiveShadows = false;

        cylinder.SetActive(false);
        square.SetActive(false);

        currentLOD = -1;
    }

    private static Material GetBrownMaterial()
    {
        if (brownMaterial != null)
            return brownMaterial;

        Shader shader =
            Shader.Find("Universal Render Pipeline/Lit");

        if (shader == null)
            shader = Shader.Find("Standard");

        brownMaterial = new Material(shader);
        brownMaterial.name = "Cookie LOD Brown";

        Color brown = new Color(0.35f, 0.16f, 0.055f);

        if (brownMaterial.HasProperty("_BaseColor"))
            brownMaterial.SetColor("_BaseColor", brown);

        if (brownMaterial.HasProperty("_Color"))
            brownMaterial.SetColor("_Color", brown);

        return brownMaterial;
    }

    public void SetLOD(int lod)
    {
        if (currentLOD == lod)
            return;

        currentLOD = lod;

        SetModelVisible(lod == 0);

        if (cylinder != null)
            cylinder.SetActive(lod == 1);

        if (square != null)
            square.SetActive(lod == 2);
    }

    // Zachovani kompatibility se starsim CookieSpawner
    public void SetNear(bool near)
    {
        SetLOD(near ? 0 : 1);
    }

    private void SetModelVisible(bool visible)
    {
        if (modelRenderers == null)
            return;

        foreach (Renderer r in modelRenderers)
        {
            if (r != null)
                r.enabled = visible;
        }
    }

    private void OnDestroy()
    {
        if (CookieSpawner.Instance != null)
            CookieSpawner.Instance.UnregisterLod(this);
    }
}
