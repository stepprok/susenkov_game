using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mapa je na začátku celá vypnutá (nerenderuje se).
/// Renderují se jen objekty do zadané vzdálenosti od hráče / kamery.
/// </summary>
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

    private readonly List<Renderer> renderers = new List<Renderer>();
    private float sqrDistance;
    private int currentIndex;
    private float timer;

    void Start()
    {
        if (target == null && Camera.main != null)
            target = Camera.main.transform;

        sqrDistance = renderDistance * renderDistance;
        CollectRenderers();

        // 1) Vypnout celou mapu
        if (startHidden)
        {
            foreach (Renderer r in renderers)
                if (r != null) r.enabled = false;
        }

        // 2) Hned zapnout to, co je v dosahu hráče
        UpdateAll();
    }

    
void CollectRenderers()
{
    renderers.Clear();

    Renderer[] found = mapRoot != null
        ? mapRoot.GetComponentsInChildren<Renderer>(true)
        : FindObjectsByType<Renderer>(FindObjectsSortMode.None);

    foreach (Renderer r in found)
    {
        if (r == null)
            continue;

        // Sušenky si spravuji vlastni LOD system.
        if (r.GetComponentInParent<CookieLOD>() != null)
            continue;

        renderers.Add(r);
    }
}


    // Jednorázově projde všechny objekty (použito při startu)
    void UpdateAll()
    {
        if (target == null) return;
        Vector3 pos = target.position;

        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            r.enabled = (r.bounds.center - pos).sqrMagnitude <= sqrDistance;
        }
    }

    void Update()
    {
        if (target == null || renderers.Count == 0) return;

        timer += Time.deltaTime;
        if (timer < checkInterval && currentIndex == 0) return;

        Vector3 pos = target.position;
        int processed = 0;

        while (processed < objectsPerFrame && currentIndex < renderers.Count)
        {
            Renderer r = renderers[currentIndex];

            if (r != null)
            {
                bool shouldRender = (r.bounds.center - pos).sqrMagnitude <= sqrDistance;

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
        if (target == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(target.position, renderDistance);
    }

    public void SetDistance(float meters)
{
    renderDistance = meters;
    sqrDistance = meters * meters;
}
}
