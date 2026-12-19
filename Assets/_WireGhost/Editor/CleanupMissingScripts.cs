using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CleanupMissingScripts
{
    [MenuItem("WireGhost/CP1/Remove Missing Scripts")]
    public static void RemoveAll()
    {
        int totalRemoved = 0;
        foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            int count = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            if (count > 0)
            {
                totalRemoved += count;
                EditorUtility.SetDirty(go);
            }
        }

        if (totalRemoved > 0)
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Debug.Log($"[CP1] Removed {totalRemoved} missing script component(s) from the scene.");
    }
}
