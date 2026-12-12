using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Zvyrazneni susenky, na kterou miris. Dava se na prefab susenky (cookiePrefab v CookieSpawneru).
///
/// Predchozi verze pridavala druhy material s outline shaderem - na plochem low-poly modelu to kreslilo
/// jen useknute zlute carky po hranach. Ted se susenka jen jemne zazlutne/zesvetli (MaterialPropertyBlock),
/// bez shaderu a bez dalsiho materialu - vypada to cisteji a nic to nestoji.
///
/// Zvyrazni se JEN kdyz je susenka v dosahu sebrani (ItemPickup.pickupDistance, s vysavacem jeho dosah),
/// takze neoznacuje susenky, ktere stejne nemuzes vzit.
/// </summary>
public class CookieOutline : MonoBehaviour
{
    public enum Mode { Vzdy, JenKdyzSeNaNiDivam }

    public Mode mode = Mode.JenKdyzSeNaNiDivam;
    public Color outlineColor = new Color(1f, 0.85f, 0.2f, 1f);
    [Range(0f, 0.1f)] public float outlineWidth = 0.02f;   // zachovano kvuli prefabum, uz se nepouziva
    [Tooltip("Max vzdalenost pro zvyrazneni pri pohledu (horni mez; skutecny dosah je dosah sebrani)")]
    public float lookDistance = 6f;
    [Tooltip("Jak moc se susenka zazlutne (0-1)")]
    [Range(0f, 1f)] public float tint = 0.35f;
    [Tooltip("Rezerva k dosahu sebrani (m), aby zvyrazneni nemrkalo na hranici")]
    public float reachMargin = 0.3f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    // jedna sdilena kontrola pohledu pro vsechny susenky (ne raycast z kazde susenky)
    private static CookieOutline lookedAt;
    private static int lastLookFrame = -1;
    private static Camera cachedCam;
    private static readonly RaycastHit[] hitBuffer = new RaycastHit[32];

    private Renderer[] renderers;
    private MaterialPropertyBlock[] onBlocks;   // zvyraznene
    private bool[] hasBase, hasColor;
    private ItemPickup pickup;
    private bool shown;

    private void Awake()
    {
        pickup = GetComponentInParent<ItemPickup>();

        var list = new List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            if (r != null && !r.gameObject.name.StartsWith("LOD_")) list.Add(r);
        renderers = list.ToArray();

        onBlocks = new MaterialPropertyBlock[renderers.Length];
        hasBase = new bool[renderers.Length];
        hasColor = new bool[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            Material m = renderers[i].sharedMaterial;
            if (m == null) continue;
            hasBase[i] = m.HasProperty(BaseColorId);
            hasColor[i] = m.HasProperty(ColorId);

            Color orig = hasBase[i] ? m.GetColor(BaseColorId) : hasColor[i] ? m.GetColor(ColorId) : Color.white;
            Color lit = Color.Lerp(orig, outlineColor, tint) * 1.12f;
            lit.a = orig.a;

            var mpb = new MaterialPropertyBlock();
            if (hasBase[i]) mpb.SetColor(BaseColorId, lit);
            if (hasColor[i]) mpb.SetColor(ColorId, lit);
            onBlocks[i] = mpb;
        }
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
            // v menu / pauze / s volnym kurzorem se nic nezvyraznuje
            if (Cursor.lockState == CursorLockMode.Locked && Time.timeScale > 0f)
            {
                if (cachedCam == null) cachedCam = Camera.main;
                lookedAt = FindLookedAt(cachedCam);
            }
        }

        bool want = lookedAt == this;
        if (want != shown) SetShown(want);
    }

    /// <summary>Dosah, do ktereho se susenka zvyrazni (dosah sebrani, s vysavacem jeho dosah).</summary>
    private float Reach()
    {
        float reach = pickup != null ? pickup.pickupDistance : 3f;
        var vac = CookieVacuum.Instance;
        if (vac != null && vac.IsEquipped) reach = Mathf.Max(reach, vac.range);
        return Mathf.Min(reach + reachMargin, lookDistance);
    }

    /// <summary>
    /// Raycast ze stredu kamery. Ignoruje collidery hrace (kapsle, ruce, vysavac) a cizi triggery
    /// (domy, autobusove zastavky...), ktere by jinak ray "snedly" driv, nez dosahne susenky.
    /// Vraci nejblizsi zasah, ktery je bud susenka, nebo pevna prekazka (zed).
    /// </summary>
    private static CookieOutline FindLookedAt(Camera cam)
    {
        if (cam == null) return null;

        Transform camRoot = cam.transform.root;
        int count = Physics.RaycastNonAlloc(cam.transform.position, cam.transform.forward,
            hitBuffer, 30f, ~0, QueryTriggerInteraction.Collide);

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

        // moc daleko na sebrani -> nezvyraznit
        if (result != null && best > result.Reach()) return null;
        return result;
    }

    public void SetShown(bool value)
    {
        shown = value;
        if (renderers == null) return;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            r.SetPropertyBlock(value ? onBlocks[i] : null);
        }
    }

    private void OnDisable()
    {
        if (shown) SetShown(false);
        if (lookedAt == this) lookedAt = null;
    }
}
