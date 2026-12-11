using System.Collections.Generic;
using UnityEngine;

public class StreetLampAutoLights : MonoBehaviour
{
    [Header("Mesh se všemi lampami")]
    public MeshFilter lampsMesh;              // přetáhni sem objekt StreetLights
    public int glassMaterialIndex = 0;        // City_Lamp_Glow = Element 0

    [Header("Světlo: hlavní kužel dolů")]
    public Color lightColor = new Color(1f, 0.85f, 0.55f);
    [Tooltip("Jak daleko kužel dosvítí.")]
    public float lightRange = 20f;
    [Tooltip("Síla hlavního světla (dřív 2).")]
    public float lightIntensity = 18f;
    [Tooltip("Šířka kuželu ve stupních. 150 = svítí dolů a hodně do stran, ne nahoru.")]
    [Range(30f, 179f)] public float spotAngle = 150f;
    [Tooltip("Plně jasný střed kuželu ve stupních (zbytek k okraji slábne).")]
    [Range(1f, 179f)] public float spotInnerAngle = 70f;

    [Header("Světlo: slabší záře do stran")]
    [Tooltip("Přidá ke každé lampě slabé bodové světlo, ať je osvětlené i okolí do stran. Vypni, když hra sekne.")]
    public bool sideFill = true;
    public float sideFillRange = 12f;
    public float sideFillIntensity = 3f;
    public Vector3 lightOffset = new Vector3(0f, -0.3f, 0f); // posun ve světě (mírně pod sklo)
    public LightShadows shadows = LightShadows.None;

    [Header("Záře skla")]
    public bool emissiveGlass = true;
    public Color glowColor = new Color(1f, 0.85f, 0.5f);
    public float glowIntensity = 3f;

    [Header("Slučování")]
    [Tooltip("Části skla blíž než tato vzdálenost (ve světě) se berou jako jedna lampa.")]
    public float mergeDistance = 1.0f;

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
        foreach (Vector3 c in centers)
        {
            GameObject lg = new GameObject("LampLight");
            lg.transform.SetParent(holder, false);
            lg.transform.position = c + lightOffset;
            lg.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // kužel míří kolmo dolů

            Light l = lg.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = lightColor;
            l.range = lightRange;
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
                f.range = sideFillRange;
                f.intensity = sideFillIntensity;
                f.shadows = LightShadows.None;
            }
        }

        Debug.Log("StreetLampAutoLights: vytvořeno světel: " + centers.Count);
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
