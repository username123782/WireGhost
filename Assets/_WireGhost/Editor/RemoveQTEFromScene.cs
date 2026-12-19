#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RemoveQTEFromScene
{
    // Run this ONCE with the CP! scene open, then save the scene.
    [MenuItem("WireGhost/Cleanup/Remove QTE From Scene")]
    public static void Run()
    {
        int removed = 0;
        foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (go == null) continue;
            if (!go.scene.IsValid() || !go.scene.isLoaded) continue;
            if (go.hideFlags != HideFlags.None) continue;

            string n = go.name;
            if (n != "ParkourQTEController" && n != "QTE_Button") continue;

            try
            {
                Debug.Log("[Cleanup] Removing " + n);
                Object.DestroyImmediate(go);
                removed++;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Cleanup] Could not remove " + n + ": " + e.Message);
            }
        }

        if (removed > 0)
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Cleanup] Removed " + removed + " QTE object(s). Save the scene (Ctrl+S).");
    }
}
#endif
