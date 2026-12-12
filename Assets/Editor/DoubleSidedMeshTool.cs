using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Patří do složky Assets/Editor. Žádný další skript nepotřebuje.
public static class DoubleSidedMeshTool
{
    private const string Folder = "Assets/DoubleSidedMeshes";
    private const string Suffix = "_DoubleSided";

    [MenuItem("Tools/Mesh/Udělat oboustranný")]
    private static void Convert()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets", "DoubleSidedMeshes");

        var done = new Dictionary<Mesh, Mesh>(); // stejný mesh se převede jen jednou
        int changed = 0;

        foreach (GameObject go in Selection.gameObjects)
        {
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh source = mf.sharedMesh;
                if (source == null || source.name.EndsWith(Suffix)) continue; // už hotový

                if (!done.TryGetValue(source, out Mesh result))
                {
                    result = MakeDoubleSided(source);
                    string path = AssetDatabase.GenerateUniqueAssetPath(
                        $"{Folder}/{SafeName(source.name)}{Suffix}.asset");
                    AssetDatabase.CreateAsset(result, path);
                    done.Add(source, result);
                }

                Undo.RecordObject(mf, "Oboustranný mesh");
                mf.sharedMesh = result;
                PrefabUtility.RecordPrefabInstancePropertyModifications(mf);
                EditorUtility.SetDirty(mf);
                changed++;
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"Oboustranný mesh: upraveno objektů: {changed}");
    }

    [MenuItem("Tools/Mesh/Udělat oboustranný", true)]
    private static bool CanConvert() => Selection.gameObjects.Length > 0;

    private static string SafeName(string name)
    {
        foreach (char c in System.IO.Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name;
    }

    private static Mesh MakeDoubleSided(Mesh source)
    {
        Vector3[] v = source.vertices;
        Vector3[] n = source.normals;
        Vector4[] t = source.tangents;
        Vector2[] uv = source.uv;
        Vector2[] uv2 = source.uv2;
        Color32[] col = source.colors32;
        int count = v.Length;

        Mesh mesh = new Mesh { name = source.name + "_DoubleSided" };
        if (count * 2 > 65535) mesh.indexFormat = IndexFormat.UInt32;

        // vrcholy se zdvojí, zadní strana má otočené normály (správné světlo)
        mesh.vertices = Twice(v);

        if (n.Length == count)
        {
            Vector3[] normals = Twice(n);
            for (int i = count; i < count * 2; i++) normals[i] = -normals[i];
            mesh.normals = normals;
        }
        if (t.Length == count)
        {
            Vector4[] tangents = Twice(t);
            for (int i = count; i < count * 2; i++) tangents[i].w = -tangents[i].w;
            mesh.tangents = tangents;
        }
        if (uv.Length == count) mesh.uv = Twice(uv);
        if (uv2.Length == count) mesh.uv2 = Twice(uv2);
        if (col.Length == count) mesh.colors32 = Twice(col);

        mesh.subMeshCount = source.subMeshCount;
        for (int s = 0; s < source.subMeshCount; s++)
        {
            int[] tri = source.GetTriangles(s);
            int[] result = new int[tri.Length * 2];
            tri.CopyTo(result, 0);

            for (int i = 0; i < tri.Length; i += 3)
            {
                // obrácené pořadí = trojúhelník viditelný z druhé strany
                result[tri.Length + i] = tri[i] + count;
                result[tri.Length + i + 1] = tri[i + 2] + count;
                result[tri.Length + i + 2] = tri[i + 1] + count;
            }
            mesh.SetTriangles(result, s);
        }

        mesh.RecalculateBounds();
        return mesh;
    }

    private static T[] Twice<T>(T[] a)
    {
        T[] r = new T[a.Length * 2];
        a.CopyTo(r, 0);
        a.CopyTo(r, a.Length);
        return r;
    }
}
