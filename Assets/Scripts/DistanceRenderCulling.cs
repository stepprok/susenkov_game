
using System.Collections.Generic;
using UnityEngine;

public class DistanceRenderCulling : MonoBehaviour
{
    [Header("Nastavení")]

    [Tooltip("Od koho se měří vzdálenost. Když prázdné, použije se hlavní kamera.")]
    public Transform target;

    [Tooltip("Maximální vzdálenost renderování v metrech.")]
    public float renderDistance = 1000f;

    [Tooltip("Jak často se kontrola provádí (sekundy).")]
    public float checkInterval = 0.5f;

    [Tooltip("Kolik objektů se zpracuje za jeden frame.")]
    public int objectsPerFrame = 500;

    [Tooltip("Rodič celé mapy. Když prázdné, najdou se všechny Renderery ve scéně.")]
    public Transform mapRoot;

    [Tooltip("Na začátku vypnout render celé mapy.")]
    public bool startHidden = true;


    [Header("Ignorované vrstvy")]

    [Tooltip("Objekty na těchto vrstvách nebude culling ovlivňovat.")]
    public LayerMask ignoredLayers;


    private readonly List<Renderer> renderers = new List<Renderer>();
    private readonly List<bool> originalEnabled = new List<bool>();

    private float sqrDistance;
    private int currentIndex;
    private float timer;


    void Start()
    {
        if (target == null && Camera.main != null)
            target = Camera.main.transform;

        sqrDistance = renderDistance * renderDistance;

        CollectRenderers();

        // Na začátku vypnout objekty, které culling spravuje.
        if (startHidden)
        {
            foreach (Renderer r in renderers)
            {
                if (r != null)
                    r.enabled = false;
            }
        }

        // Hned zapnout objekty v dosahu.
        UpdateAll();
    }


    void OnDisable()
    {
        // Vrátit renderery do původního stavu.
        for (int i = 0; i < renderers.Count; i++)
        {
            Renderer r = renderers[i];

            if (r != null)
                r.enabled = originalEnabled[i];
        }
    }


    // Kontrola objektu a všech jeho rodičů.
    bool IsIgnoredObject(Transform obj)
    {
        Transform current = obj;

        while (current != null)
        {
            int layerBit = 1 << current.gameObject.layer;

            if ((ignoredLayers.value & layerBit) != 0)
                return true;

            current = current.parent;
        }

        return false;
    }


    void CollectRenderers()
    {
        renderers.Clear();
        originalEnabled.Clear();

        Renderer[] found = mapRoot != null
            ? mapRoot.GetComponentsInChildren<Renderer>(true)
            : FindObjectsByType<Renderer>(FindObjectsSortMode.None);

        foreach (Renderer r in found)
        {
            if (r == null)
                continue;

            // Ignorovat vybrané vrstvy včetně rodičů.
            if (IsIgnoredObject(r.transform))
                continue;

            // Sušenky mají vlastní LOD systém.
            if (r.GetComponentInParent<CookieLOD>() != null)
                continue;

            renderers.Add(r);
            originalEnabled.Add(r.enabled);
        }
    }


    void UpdateAll()
    {
        if (target == null)
            return;

        Vector3 pos = target.position;

        for (int i = 0; i < renderers.Count; i++)
        {
            Renderer r = renderers[i];

            if (r == null)
                continue;

            // transform.position je levnější než bounds.center (bounds se přepočítává)
            r.enabled = originalEnabled[i] &&
                (r.transform.position - pos).sqrMagnitude <= sqrDistance;
        }
    }


    void Update()
    {
        if (target == null || renderers.Count == 0)
            return;

        timer += Time.deltaTime;

        if (timer < checkInterval && currentIndex == 0)
            return;

        Vector3 pos = target.position;
        int processed = 0;

        while (processed < objectsPerFrame &&
               currentIndex < renderers.Count)
        {
            Renderer r = renderers[currentIndex];

            if (r != null)
            {
                bool shouldRender = originalEnabled[currentIndex] &&
                    (r.transform.position - pos).sqrMagnitude <= sqrDistance;

                if (r.enabled != shouldRender)
                    r.enabled = shouldRender;
            }

            currentIndex++;
            processed++;
        }

        if (currentIndex >= renderers.Count)
        {
            currentIndex = 0;
            timer = 0f;
        }
    }


    void OnDrawGizmosSelected()
    {
        if (target == null)
            return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(target.position, renderDistance);
    }


    public void SetDistance(float meters)
    {
        renderDistance = meters;
        sqrDistance = meters * meters;
    }
}
