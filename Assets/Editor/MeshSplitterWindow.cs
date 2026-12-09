using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public class MeshSplitterWindow : EditorWindow
{
    float mergeDistance = 2f;

    [MenuItem("Tools/Split Mesh Into Parts")]
    static void Open() { GetWindow<MeshSplitterWindow>("Split Mesh"); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Vyber v Hierarchy objekt s MeshFilter (napr. HighwayBridges). " +
            "Mesh se rozdeli na samostatne casti. Casti blizko sebe (do Merge distance) se slouci.",
            MessageType.Info);
        mergeDistance = EditorGUILayout.FloatField("Merge distance", mergeDistance);
        if (GUILayout.Button("Rozdelit vybrany objekt")) Split();
    }

    void Split()
    {
        var go = Selection.activeGameObject;
        if (go == null) { EditorUtility.DisplayDialog("Split", "Nic nemas vybrane.", "OK"); return; }

        var mf = go.GetComponent<MeshFilter>();
        var mr = go.GetComponent<MeshRenderer>();
        if (mf == null || mf.sharedMesh == null || mr == null)
        {
            EditorUtility.DisplayDialog("Split", "Objekt musi mit MeshFilter a MeshRenderer.", "OK");
            return;
        }

        Mesh src = mf.sharedMesh;
        if (!src.isReadable)
        {
            EditorUtility.DisplayDialog("Split",
                "Mesh neni citelny. Vyber model v Project okne, v Inspectoru (zalozka Model) zapni Read/Write a dej Apply.",
                "OK");
            return;
        }

        Vector3[] v = src.vertices;
        Vector3[] n = src.normals;
        Vector2[] uv = src.uv;
        int subs = src.subMeshCount;

        // svarit vrcholy podle pozice (kvuli duplikovanym vrcholum pro normaly/UV)
        var weld = new Dictionary<Vector3Int, int>();
        int[] wid = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var key = new Vector3Int(Mathf.RoundToInt(v[i].x * 1000f),
                                     Mathf.RoundToInt(v[i].y * 1000f),
                                     Mathf.RoundToInt(v[i].z * 1000f));
            if (!weld.TryGetValue(key, out int id)) { id = weld.Count; weld[key] = id; }
            wid[i] = id;
        }

        int[] parent = new int[weld.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Find(int a)
        {
            while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; }
            return a;
        }
        void Union(int a, int b)
        {
            a = Find(a); b = Find(b);
            if (a != b) parent[a] = b;
        }

        var tris = new List<(int sub, int a, int b, int c)>();
        for (int s = 0; s < subs; s++)
        {
            int[] t = src.GetTriangles(s);
            for (int i = 0; i < t.Length; i += 3)
            {
                tris.Add((s, t[i], t[i + 1], t[i + 2]));
                Union(wid[t[i]], wid[t[i + 1]]);
                Union(wid[t[i + 1]], wid[t[i + 2]]);
            }
        }

        // ostrovy
        var rootToIsland = new Dictionary<int, int>();
        var islandBounds = new List<Bounds>();
        int[] triIsland = new int[tris.Count];
        for (int i = 0; i < tris.Count; i++)
        {
            int root = Find(wid[tris[i].a]);
            if (!rootToIsland.TryGetValue(root, out int isl))
            {
                isl = islandBounds.Count;
                rootToIsland[root] = isl;
                islandBounds.Add(new Bounds(v[tris[i].a], Vector3.zero));
            }
            triIsland[i] = isl;
            var b = islandBounds[isl];
            b.Encapsulate(v[tris[i].a]); b.Encapsulate(v[tris[i].b]); b.Encapsulate(v[tris[i].c]);
            islandBounds[isl] = b;
        }

        int islandCount = islandBounds.Count;
        if (islandCount > 5000)
        {
            EditorUtility.DisplayDialog("Split", "Prilis mnoho casti (" + islandCount + "). Rozdel mesh radeji v Blenderu.", "OK");
            return;
        }

        // slouceni ostrovu, ktere jsou blizko sebe
        int[] ip = new int[islandCount];
        for (int i = 0; i < islandCount; i++) ip[i] = i;
        int IFind(int a)
        {
            while (ip[a] != a) { ip[a] = ip[ip[a]]; a = ip[a]; }
            return a;
        }
        for (int i = 0; i < islandCount; i++)
        {
            var bi = islandBounds[i];
            bi.Expand(mergeDistance * 2f);
            for (int j = i + 1; j < islandCount; j++)
                if (bi.Intersects(islandBounds[j]))
                {
                    int a = IFind(i), b = IFind(j);
                    if (a != b) ip[a] = b;
                }
        }

        var clusterOfRoot = new Dictionary<int, int>();
        int[] clusterOfIsland = new int[islandCount];
        for (int i = 0; i < islandCount; i++)
        {
            int r = IFind(i);
            if (!clusterOfRoot.TryGetValue(r, out int c)) { c = clusterOfRoot.Count; clusterOfRoot[r] = c; }
            clusterOfIsland[i] = c;
        }
        int clusterCount = clusterOfRoot.Count;

        // priprava vystupu
        var cVerts = new List<Vector3>[clusterCount];
        var cNorm = new List<Vector3>[clusterCount];
        var cUv = new List<Vector2>[clusterCount];
        var cTris = new List<int>[clusterCount][];
        var cMap = new Dictionary<int, int>[clusterCount];
        for (int c = 0; c < clusterCount; c++)
        {
            cVerts[c] = new List<Vector3>();
            cNorm[c] = new List<Vector3>();
            cUv[c] = new List<Vector2>();
            cMap[c] = new Dictionary<int, int>();
            cTris[c] = new List<int>[subs];
            for (int s = 0; s < subs; s++) cTris[c][s] = new List<int>();
        }

        bool hasN = n != null && n.Length == v.Length;
        bool hasUv = uv != null && uv.Length == v.Length;

        for (int i = 0; i < tris.Count; i++)
        {
            int c = clusterOfIsland[triIsland[i]];
            var t = tris[i];
            foreach (int old in new[] { t.a, t.b, t.c })
            {
                if (!cMap[c].TryGetValue(old, out int idx))
                {
                    idx = cVerts[c].Count;
                    cMap[c][old] = idx;
                    cVerts[c].Add(v[old]);
                    cNorm[c].Add(hasN ? n[old] : Vector3.up);
                    cUv[c].Add(hasUv ? uv[old] : Vector2.zero);
                }
                cTris[c][t.sub].Add(idx);
            }
        }

        if (!AssetDatabase.IsValidFolder("Assets/SplitMeshes"))
            AssetDatabase.CreateFolder("Assets", "SplitMeshes");

        var parentGo = new GameObject(go.name + "_Split");
        Undo.RegisterCreatedObjectUndo(parentGo, "Split mesh");
        parentGo.transform.SetParent(go.transform.parent, false);
        parentGo.transform.localPosition = go.transform.localPosition;
        parentGo.transform.localRotation = go.transform.localRotation;
        parentGo.transform.localScale = go.transform.localScale;
        parentGo.layer = go.layer;

        for (int c = 0; c < clusterCount; c++)
        {
            var m = new Mesh { name = go.name + "_Part_" + c, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(cVerts[c]);
            m.SetNormals(cNorm[c]);
            m.SetUVs(0, cUv[c]);
            m.subMeshCount = subs;
            for (int s = 0; s < subs; s++) m.SetTriangles(cTris[c][s], s);
            m.RecalculateBounds();
            if (!hasN) m.RecalculateNormals();

            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/SplitMeshes/" + m.name + ".asset");
            AssetDatabase.CreateAsset(m, path);

            var child = new GameObject("Part_" + c);
            child.transform.SetParent(parentGo.transform, false);
            child.layer = go.layer;
            child.AddComponent<MeshFilter>().sharedMesh = m;
            child.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
            child.AddComponent<MeshCollider>().sharedMesh = m;
        }

        AssetDatabase.SaveAssets();
        go.SetActive(false);
        Selection.activeGameObject = parentGo;
        EditorUtility.DisplayDialog("Split", "Hotovo. Vzniklo casti: " + clusterCount +
            ". Puvodni objekt je vypnuty.", "OK");
    }
}