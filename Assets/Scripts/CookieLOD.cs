
using UnityEngine;
using UnityEngine.Rendering;

public class CookieLOD : MonoBehaviour
{
    [Header("LOD vzdalenosti")]
    public float nearDistance = 100f;
    public float mediumDistance = 500f;
    public float farDistance = 1000f;

    [Header("Kontrola")]
    public float updateInterval = 0.3f;

    private Renderer[] modelRenderers;

    private GameObject cylinder;
    private GameObject square;

    private Transform target;

    private float timer;
    private int currentLOD = -1;

    private MaterialPropertyBlock colorBlock;

    public bool IsNear => currentLOD == 0;

    public void Init(
        Mesh cylinderMesh,
        Material material,
        float diameter,
        float height)
    {
        if (cylinder != null) return;

        modelRenderers = GetComponentsInChildren<Renderer>(true);

        // Kamera jako cil pro mereni vzdalenosti
        if (Camera.main != null)
            target = Camera.main.transform;

        colorBlock = new MaterialPropertyBlock();

        // HNED ZAKAZAT ORIGINALNI MODEL
        SetModelVisible(false);

        // LOD 1 - jednoduchy hnedy valec
        cylinder = new GameObject("LOD_Cylinder");
        cylinder.transform.SetParent(transform, false);

        cylinder.transform.localPosition = Vector3.zero;
        cylinder.transform.localRotation = Quaternion.identity;
        cylinder.transform.localScale =
            new Vector3(diameter, height * 0.5f, diameter);

        MeshFilter mf = cylinder.AddComponent<MeshFilter>();
        mf.sharedMesh = cylinderMesh;

        MeshRenderer mr = cylinder.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        SetBrown(mr);

        // LOD 2 - jednoduchy plochy ctverec
        square = GameObject.CreatePrimitive(PrimitiveType.Quad);
        square.name = "LOD_Square";
        square.transform.SetParent(transform, false);

        square.transform.localPosition =
            Vector3.up * 0.02f;

        square.transform.localRotation =
            Quaternion.Euler(-90f, 0f, 0f);

        square.transform.localScale =
            new Vector3(diameter, diameter, 1f);

        // Odstranit collider z vizualniho proxy
        Collider col = square.GetComponent<Collider>();
        if (col != null)
            Destroy(col);

        MeshRenderer squareRenderer =
            square.GetComponent<MeshRenderer>();

        squareRenderer.sharedMaterial = material;
        squareRenderer.shadowCastingMode =
            ShadowCastingMode.Off;

        squareRenderer.receiveShadows = false;

        SetBrown(squareRenderer);

        cylinder.SetActive(false);
        square.SetActive(false);

        currentLOD = -1;
    }

    private void SetBrown(Renderer renderer)
    {
        renderer.GetPropertyBlock(colorBlock);

        Color brown = new Color(0.35f, 0.16f, 0.055f);

        colorBlock.SetColor("_BaseColor", brown);
        colorBlock.SetColor("_Color", brown);

        renderer.SetPropertyBlock(colorBlock);
    }

    private void Update()
    {
        if (cylinder == null)
            return;

        if (target == null && Camera.main != null)
            target = Camera.main.transform;

        if (target == null)
            return;

        timer += Time.deltaTime;

        if (timer < updateInterval)
            return;

        timer = 0f;

        float distance =
            Vector3.Distance(target.position, transform.position);

        int newLOD;

        if (distance <= nearDistance)
            newLOD = 0;
        else if (distance <= mediumDistance)
            newLOD = 1;
        else if (distance <= farDistance)
            newLOD = 2;
        else
            newLOD = 3;

        if (newLOD != currentLOD)
            ApplyLOD(newLOD);
    }

    private void ApplyLOD(int lod)
    {
        currentLOD = lod;

        SetModelVisible(lod == 0);

        cylinder.SetActive(lod == 1);
        square.SetActive(lod == 2);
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
