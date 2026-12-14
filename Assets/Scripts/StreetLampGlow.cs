using System.Collections.Generic;
using UnityEngine;

public class StreetLampAutoLights : MonoBehaviour
{
    [Header("Mesh se všemi lampami")]
    public MeshFilter lampsMesh;              // přetáhni sem objekt StreetLights
    public int glassMaterialIndex = 0;        // City_Lamp_Glow = Element 0

    [Header("Světlo: kužel dolů na silnici")]
    public Color lightColor = new Color(1f, 0.85f, 0.55f);
    [Tooltip("Síla světla. Při větší výšce lamp zvyš.")]
    public float lightIntensity = 40f;
    [Tooltip("Šířka kuželu ve stupních. ~110 = jako běžná pouliční lampa.")]
    [Range(30f, 179f)] public float spotAngle = 110f;
    [Tooltip("Plně jasný střed kuželu (zbytek k okraji plynule slábne).")]
    [Range(1f, 179f)] public float spotInnerAngle = 45f;
    public LightShadows shadows = LightShadows.None;

    [Header("Automatický dosah podle výšky lampy")]
    [Tooltip("Pod lampou se paprskem zjistí výška nad zemí/silnicí a dosah = výška * tento násobek.")]
    public bool autoRangeFromGround = true;
    public float rangeHeightMultiplier = 2.4f;
    [Tooltip("Které vrstvy se berou jako země (silnice, terén...).")]
    public LayerMask groundMask = ~0;
    [Tooltip("Dosah, když se pod lampou nenajde žádný collider.")]
    public float fallbackRange = 20f;
    public Vector3 lightOffset = new Vector3(0f, -0.3f, 0f); // posun ve světě (mírně pod sklo)

    [Header("Slabší záře do stran")]
    [Tooltip("Slabé bodové světlo navíc, ať je trochu osvětlené i okolí. Vypni, když hra sekne.")]
    public bool sideFill = true;
    public float sideFillRangeMultiplier = 1.2f;
    public float sideFillIntensity = 3f;

    [Header("Výkon")]
    [Tooltip("Světla se zapínají jen blízko kamery (hodně lamp = hodně světel).")]
    public bool distanceCulling = true;
    public float activeDistance = 60f;
    public float cullInterval = 0.3f;

    [Header("Záře skla")]
    public bool emissiveGlass = true;
    public Color glowColor = new Color(1f, 0.85f, 0.5f);
    public float glowIntensity = 3f;

    [Header("Slučování")]
    [Tooltip("Části skla blíž než tato vzdálenost (ve světě) se berou jako jedna lampa.")]
    public float mergeDistance = 1.0f;

    class Lamp { public GameObject go; public Vector3 pos; public bool on = true; }
    readonly List<Lamp> lamps = new List<Lamp>();
    float cullTimer;

    void Start()
    {
        if (lampsMesh == null)
        {
            GameObject go = GameObject.Find("StreetLights");
            if (go) lampsMesh = go.GetComponent<MeshFilter>();
        }
        if (lampsMesh == null || lampsMesh.sharedMesh == null)
        {
            Debug.LogError("StreetLampAutoLights: nenašel jsem mesh StreetLights.");
            return;
        }

        Mesh mesh = lampsMesh.sharedMesh;
        if (!mesh.isReadable)
        {
            Debug.LogError("StreetLampAutoLights: mesh '" + mesh.name + "' není čitelný. " +
                           "Klikni na mesh v Project okně a zapni Read/Write v Inspectoru, pak Apply.");
            return;
        }
        if (glassMaterialIndex >= mesh.subMeshCount)
        {
            Debug.LogError("StreetLampAutoLights: mesh má jen " + mesh.subMeshCount + " submeshů.");
            return;
        }

        if (emissiveGlass) MakeGlassEmissive();

        List<Vector3> centers = FindLampCenters(mesh);
        centers = MergeClose(centers, mergeDistance);

        Transform holder = new GameObject("AutoLampLights").transform; // bez scale, aby se nezkreslilo
        int grounded = 0;

        foreach (Vector3 c in centers)
        {
            Vector3 pos = c + lightOffset;

            // výška lampy nad silnicí -> dosah
            float range = fallbackRange;
            if (autoRangeFromGround &&
                Physics.Raycast(pos, Vector3.down, out RaycastHit hit, 200f, groundMask, QueryTriggerInteraction.Ignore))
            {
                range = Mathf.Max(3f, hit.distance * rangeHeightMultiplier);
                grounded++;
            }

            GameObject lg = new GameObject("LampLight");
            lg.transform.SetParent(holder, false);
            lg.transform.position = pos;
            lg.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // kužel míří kolmo dolů

            Light l = lg.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = lightColor;
            l.range = range;
            l.intensity = lightIntensity;
            l.spotAngle = spotAngle;
            l.innerSpotAngle = Mathf.Min(spotInnerAngle, spotAngle);
            l.shadows = shadows;

            if (sideFill)
            {
                Light f = new GameObject("LampSideFill").AddComponent<Light>();
                f.transform.SetParent(lg.transform, false);
                f.type = LightType.Point;
                f.color = lightColor;
                f.range = range * sideFillRangeMultiplier;
                f.intensity = sideFillIntensity;
                f.shadows = LightShadows.None;
            }

            lamps.Add(new Lamp { go = lg, pos = pos });
        }

        Debug.Log("StreetLampAutoLights: světel " + centers.Count +
                  (autoRangeFromGround ? " (výška zjištěna u " + grounded + ", ostatní fallback dosah)" : ""));
        if (autoRangeFromGround && grounded == 0)
            Debug.LogWarning("StreetLampAutoLights: pod lampami nebyl nalezen žádný collider (silnice nemá Collider?). " +
                             "Použit fallbackRange – případně ho uprav ručně.");
    }

    void Update()
    {
        if (!distanceCulling || lamps.Count == 0) return;
        cullTimer -= Time.deltaTime;
        if (cullTimer > 0f) return;
        cullTimer = cullInterval;

        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 cp = cam.transform.position;
        float sq = activeDistance * activeDistance;

        foreach (Lamp lamp in lamps)
        {
            bool shouldBeOn = (lamp.pos - cp).sqrMagnitude <= sq;
            if (shouldBeOn != lamp.on)
            {
                lamp.on = shouldBeOn;
                lamp.go.SetActive(shouldBeOn);
            }
        }
    }

    // ---------- najde středy jednotlivých skel
    List<Vector3> FindLampCenters(Mesh mesh)
    {
        Vector3[] verts = mesh.vertices;
        int[] tris = mesh.GetTriangles(glassMaterialIndex);

        // sloučí duplicitní vrcholy se stejnou pozicí
        Dictionary<Vector3Int, int> posToId = new Dictionary<Vector3Int, int>();
        List<Vector3> uniquePos = new List<Vector3>();
        int[] vertToId = new int[verts.Length];
        for (int i = 0; i < vertToId.Length; i++) vertToId[i] = -1;

        int GetId(int vi)
        {
            if (vertToId[vi] >= 0) return vertToId[vi];
            Vector3 p = verts[vi];
            Vector3Int key = new Vector3Int(
                Mathf.RoundToInt(p.x * 1000f),
                Mathf.RoundToInt(p.y * 1000f),
                Mathf.RoundToInt(p.z * 1000f));
            if (!posToId.TryGetValue(key, out int id))
            {
                id = uniquePos.Count;
                posToId[key] = id;
                uniquePos.Add(p);
            }
            vertToId[vi] = id;
            return id;
        }

        // union-find přes trojúhelníky
        List<int> parent = new List<int>();
        int Find(int a)
        {
            while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; }
            return a;
        }

        int[] triIds = new int[tris.Length];
        for (int i = 0; i < tris.Length; i++) triIds[i] = GetId(tris[i]);
        for (int i = 0; i < uniquePos.Count; i++) parent.Add(i);

        for (int i = 0; i < triIds.Length; i += 3)
        {
            int a = Find(triIds[i]);
            int b = Find(triIds[i + 1]);
            int c = Find(triIds[i + 2]);
            parent[b] = a;
            parent[Find(c)] = Find(a);
        }

        // bounds každé skupiny
        Dictionary<int, Bounds> groups = new Dictionary<int, Bounds>();
        HashSet<int> used = new HashSet<int>(triIds);
        foreach (int id in used)
        {
            int root = Find(id);
            Vector3 p = uniquePos[id];
            if (groups.TryGetValue(root, out Bounds bnd)) { bnd.Encapsulate(p); groups[root] = bnd; }
            else groups[root] = new Bounds(p, Vector3.zero);
        }

        Transform t = lampsMesh.transform;
        List<Vector3> result = new List<Vector3>();
        foreach (var kv in groups)
            result.Add(t.TransformPoint(kv.Value.center));  // lokální -> světové
        return result;
    }

    // ---------- sloučí body, které jsou moc blízko sebe
    List<Vector3> MergeClose(List<Vector3> pts, float dist)
    {
        List<Vector3> sums = new List<Vector3>();
        List<int> counts = new List<int>();

        foreach (Vector3 p in pts)
        {
            bool merged = false;
            for (int i = 0; i < sums.Count; i++)
            {
                Vector3 avg = sums[i] / counts[i];
                if ((avg - p).sqrMagnitude < dist * dist)
                {
                    sums[i] += p;
                    counts[i]++;
                    merged = true;
                    break;
                }
            }
            if (!merged) { sums.Add(p); counts.Add(1); }
        }

        List<Vector3> res = new List<Vector3>();
        for (int i = 0; i < sums.Count; i++) res.Add(sums[i] / counts[i]);
        return res;
    }

    // ---------- záře skla
    void MakeGlassEmissive()
    {
        MeshRenderer mr = lampsMesh.GetComponent<MeshRenderer>();
        if (mr == null) return;

        Material[] mats = mr.materials;           // instance, originální asset se nezmění
        if (glassMaterialIndex >= mats.Length) return;

        Material m = mats[glassMaterialIndex];
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        Color c = glowColor * glowIntensity;
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c);
        if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", c);
        mr.materials = mats;
    }
}