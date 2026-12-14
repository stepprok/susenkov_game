using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AddMeshColliders
{
    [MenuItem("Tools/Přidat Mesh Collidery")]
    private static void Add()
    {
        int added = 0;

        // i vypnuté objekty ve scéně
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mf.sharedMesh == null) continue;
            if (mf.GetComponent<Collider>() != null) continue; // už nějaký collider má

            var col = Undo.AddComponent<MeshCollider>(mf.gameObject);
            col.sharedMesh = mf.sharedMesh;
            added++;
        }

        if (added > 0) EditorSceneManager.MarkAllScenesDirty();
        Debug.Log("Přidáno Mesh Colliderů: " + added);
    }
}