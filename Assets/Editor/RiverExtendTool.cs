using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Patří do Assets/Editor. Protáhne okraje řeky do břehu, aby nevznikaly díry.
public static class RiverExtendTool
{
    const float MaxDistance = 30f; // nejdál, kam se okraj protáhne (metry)
    const float Step = 0.25f;      // přesnost hledání břehu
    const float Overlap = 1f;      // o kolik zajede pod břeh

    [MenuItem("Tools/River/Protáhnout řeku do terénu")]
    static void Extend()
    {
        GameObject river = null, ground = null;
        foreach (GameObject go in Selection.gameObjects)
        {
            if (go.name.StartsWith("River", System.StringComparison.OrdinalIgnoreCase)) river = go;
            else ground = go;
        }

        MeshFilter mf = river != null ? river.GetComponentInChildren<MeshFilter>() : null;
        if (Selection.gameObjects.Length != 2 || mf == null || mf.sharedMesh == null || ground == null)
        {
            Debug.LogError("Označ (Ctrl+klik) přesně dva objekty: řeku (název začíná River) a Terrain.");
            return;
        }
        if (mf.sharedMesh.name.Contains("_Extended"))
        {
            Debug.LogWarning("Tahle řeka už je protažená. Nejdřív vrať původní mesh (Ctrl+Z).");
            return;
        }

        // collidery terénu; když žádný není, dočasně se přidá
        var temp = new List<Collider>();
        var colliders = new List<Collider>(ground.GetComponentsInChildren<Collider>());
        if (colliders.Count == 0)
            foreach (MeshFilter g in ground.GetComponentsInChildren<MeshFilter>())
            {
                MeshCollider c = g.gameObject.AddComponent<MeshCollider>();
                temp.Add(c);
                colliders.Add(c);
            }
        Physics.SyncTransforms();

        Mesh source = mf.sharedMesh;
        Mesh mesh = Object.Instantiate(source);
        mesh.name = source.name + "_Extended";

        Transform tr = mf.transform;
        var verts = new List<Vector3>(source.vertices);
        var uvs = new List<Vector2>(source.uv);
        bool hasUv = uvs.Count == verts.Count;
        int originalCount = verts.Count;
        var colors = new List<Color>(source.colors);
        bool hasColors = colors.Count == originalCount;

        // spojení vrcholů na stejném místě
        var ids = new Dictionary<Vector3Int, int>();
        var weld = new int[originalCount];
        var world = new Vector3[originalCount];
        for (int i = 0; i < originalCount; i++)
        {
            world[i] = tr.TransformPoint(verts[i]);
            Vector3Int key = Vector3Int.RoundToInt(world[i] * 100f);
            if (!ids.TryGetValue(key, out int id)) ids.Add(key, id = i);
            weld[i] = id;
        }

        // okrajová hrana = patří jen jednomu trojúhelníku
        var edges = new Dictionary<(int, int), (int a, int b, int c, int sub, int count)>();
        for (int s = 0; s < source.subMeshCount; s++)
        {
            int[] t = source.GetTriangles(s);
            for (int i = 0; i < t.Length; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = t[i + e], b = t[i + (e + 1) % 3], c = t[i + (e + 2) % 3];
                    var key = (Mathf.Min(weld[a], weld[b]), Mathf.Max(weld[a], weld[b]));
                    if (edges.TryGetValue(key, out var old))
                        edges[key] = (old.a, old.b, old.c, old.sub, old.count + 1);
                    else
                        edges.Add(key, (a, b, c, s, 1));
                }
        }

        // směr ven pro každý okrajový vrchol
        var outDir = new Dictionary<int, Vector3>();
        foreach (var e in edges.Values)
        {
            if (e.count != 1) continue;
            Vector3 along = world[e.b] - world[e.a];
            Vector3 n = new Vector3(along.z, 0f, -along.x).normalized;
            if (Vector3.Dot(n, world[e.c] - world[e.a]) > 0f) n = -n;
            foreach (int v in new[] { weld[e.a], weld[e.b] })
            {
                outDir.TryGetValue(v, out Vector3 sum);
                outDir[v] = sum + n;
            }
        }

        var distance = new Dictionary<int, float>();
        int missed = 0;
        foreach (var pair in outDir)
        {
            float d = FindShore(world[pair.Key], pair.Value.normalized, colliders);
            if (d < 0f) { missed++; d = 0f; }
            distance.Add(pair.Key, d);
        }

        var outer = new Dictionary<int, int>();
        int Outer(int v, int third)
        {
            if (outer.TryGetValue(v, out int index)) return index;
            Vector3 offset = outDir[weld[v]].normalized * distance[weld[v]];
            index = verts.Count;
            verts.Add(tr.InverseTransformPoint(world[v] + offset));
            if (hasColors) colors.Add(colors[v]);
            if (hasUv)
            {
                // UV pokračuje ve stejném měřítku, ať se textura neroztáhne
                float len = Vector3.Distance(world[v], world[third]);
                float scale = len > 0.001f ? Vector2.Distance(uvs[v], uvs[third]) / len : 0f;
                Vector2 dir = (uvs[v] - uvs[third]).normalized;
                uvs.Add(uvs[v] + dir * scale * offset.magnitude);
            }
            outer.Add(v, index);
            return index;
        }

        var triangles = new List<int>[source.subMeshCount];
        for (int s = 0; s < triangles.Length; s++) triangles[s] = new List<int>(source.GetTriangles(s));

        foreach (var e in edges.Values)
        {
            if (e.count != 1) continue;
            int a2 = Outer(e.a, e.c), b2 = Outer(e.b, e.c);
            // opačný směr hrany = stejná orientace jako původní mesh
            triangles[e.sub].AddRange(new[] { e.b, e.a, a2, e.b, a2, b2 });
        }

        if (verts.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
        mesh.Clear();
        mesh.SetVertices(verts);
        if (hasUv) mesh.SetUVs(0, uvs);
        if (hasColors) mesh.SetColors(colors);
        mesh.subMeshCount = triangles.Length;
        for (int s = 0; s < triangles.Length; s++) mesh.SetTriangles(triangles[s], s);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        foreach (Collider c in temp) Object.DestroyImmediate(c);

        if (!AssetDatabase.IsValidFolder("Assets/RiverMeshes"))
            AssetDatabase.CreateFolder("Assets", "RiverMeshes");
        AssetDatabase.CreateAsset(mesh,
            AssetDatabase.GenerateUniqueAssetPath("Assets/RiverMeshes/River_Extended.asset"));

        Undo.RecordObject(mf, "Protáhnout řeku");
        mf.sharedMesh = mesh;
        PrefabUtility.RecordPrefabInstancePropertyModifications(mf);

        MeshCollider riverCollider = mf.GetComponent<MeshCollider>();
        if (riverCollider != null)
        {
            Undo.RecordObject(riverCollider, "Protáhnout řeku");
            riverCollider.sharedMesh = mesh;
        }

        EditorUtility.SetDirty(mf);
        AssetDatabase.SaveAssets();
        Debug.Log($"Řeka protažena. Okrajových bodů: {outDir.Count}, bez nalezeného břehu: {missed}");
    }

    // Vzdálenost k místu, kde je terén nad hladinou. -1 = břeh nenalezen.
    static float FindShore(Vector3 start, Vector3 dir, List<Collider> colliders)
    {
        for (float d = 0f; d <= MaxDistance; d += Step)
        {
            Ray ray = new Ray(start + dir * d + Vector3.up * 500f, Vector3.down);
            foreach (Collider c in colliders)
                if (c.Raycast(ray, out RaycastHit hit, 1000f) && hit.point.y > start.y + 0.05f)
                    return d + Overlap;
        }
        return -1f;
    }
}
