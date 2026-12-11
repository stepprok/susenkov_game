using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Obrys (outline) susenky. Prida na vsechny renderery modelu druhy material s outline shaderem.
/// Pouziti: dej tento skript na prefab susenky (cookiePrefab v CookieSpawneru).
/// Rezim "Jen kdyz se na ni divam" = obrys se ukaze, kdyz hrac miri na susenku.
/// Diky tomu, ze je outline na stejnem rendereru, CookieLOD ho automaticky vypne u vzdalenych susenek.
/// </summary>
public class CookieOutline : MonoBehaviour
{
    public enum Mode { Vzdy, JenKdyzSeNaNiDivam }

    public Mode mode = Mode.JenKdyzSeNaNiDivam;
    public Color outlineColor = new Color(1f, 0.85f, 0.2f, 1f);
    [Range(0f, 0.1f)] public float outlineWidth = 0.02f;
    [Tooltip("Max vzdalenost pro zvyrazneni pri pohledu")]
    public float lookDistance = 6f;

    private static readonly int ColorId = Shader.PropertyToID("_OutlineColor");
    private static readonly int WidthId = Shader.PropertyToID("_OutlineWidth");
    private static Shader shader;
    // sdilene materialy podle barvy+tloustky (500 susenek = 1 material, ne 500)
    private static readonly Dictionary<(Color, float), Material> cache = new Dictionary<(Color, float), Material>();

    // jedna sdilena kontrola pohledu pro vsechny susenky (ne raycast z kazde susenky)
    private static CookieOutline lookedAt;
    private static int lastLookFrame = -1;
    private static Camera cachedCam;

    private Renderer[] renderers;
    private Material mat;
    private bool shown;

    private void Awake()
    {
        if (shader == null) shader = Shader.Find("Susenkov/CookieOutline");
        if (shader == null) { Debug.LogWarning("CookieOutline: shader nenalezen"); enabled = false; return; }

        var key = (outlineColor, outlineWidth);
        if (!cache.TryGetValue(key, out mat) || mat == null)
        {
            mat = new Material(shader) { name = "Cookie Outline" };
            mat.SetColor(ColorId, outlineColor);
            mat.SetFloat(WidthId, outlineWidth);
            cache[key] = mat;
        }

        renderers = GetComponentsInChildren<Renderer>(true);
    }

    private void Start()
    {
        if (mode == Mode.Vzdy) SetShown(true);
    }

    private void Update()
    {
        if (mode != Mode.JenKdyzSeNaNiDivam) return;

        if (lastLookFrame != Time.frameCount)
        {
            lastLookFrame = Time.frameCount;
            lookedAt = null;
            if (cachedCam == null) cachedCam = Camera.main;
            lookedAt = FindLookedAt(cachedCam);
        }

        bool want = lookedAt == this;
        if (want != shown) SetShown(want);
    }

    private static readonly RaycastHit[] hitBuffer = new RaycastHit[32];

    /// <summary>
    /// Raycast ze stredu kamery. Ignoruje collidery hrace (kapsle, ruce, vysavac) a cizi triggery
    /// (domy, autobusove zastavky...), ktere by jinak ray "snedly" driv, nez dosahne susenky.
    /// Vraci nejblizsi zasah, ktery je bud susenka, nebo pevna prekazka (zed).
    /// </summary>
    private CookieOutline FindLookedAt(Camera cam)
    {
        if (cam == null) return null;

        Transform camRoot = cam.transform.root;
        int count = Physics.RaycastNonAlloc(cam.transform.position, cam.transform.forward,
            hitBuffer, lookDistance, ~0, QueryTriggerInteraction.Collide);

        float best = float.MaxValue;
        CookieOutline result = null;

        for (int i = 0; i < count; i++)
        {
            RaycastHit h = hitBuffer[i];
            if (h.collider == null || h.distance >= best) continue;

            CookieOutline co = h.collider.GetComponentInParent<CookieOutline>();
            if (co == null)
            {
                // vlastni hrac / jeho ruce a predmety v rukou
                if (h.collider.transform.root == camRoot) continue;
                if (h.collider.GetComponentInParent<CharacterController>() != null) continue;
                // cizi triggery nejsou prekazka
                if (h.collider.isTrigger) continue;
            }

            best = h.distance;
            result = co; // null = pevna prekazka pred susenkou -> nic se nezvyrazni
        }
        return result;
    }

    public void SetShown(bool value)
    {
        shown = value;
        if (renderers == null) return;
        foreach (Renderer r in renderers)
        {
            if (r == null || r.gameObject.name.StartsWith("LOD_")) continue;
            var mats = new List<Material>(r.sharedMaterials);
            mats.Remove(mat);
            if (value) mats.Add(mat);
            r.sharedMaterials = mats.ToArray();
        }
    }

    private void OnDisable()
    {
        if (shown) SetShown(false);
        if (lookedAt == this) lookedAt = null;
    }
}