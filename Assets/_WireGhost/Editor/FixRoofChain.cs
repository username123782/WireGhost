#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FixRoofChain
{
    private static readonly string[] RoofKeywords =
    {
        "Roof", "Station_", "ApproachRoof", "HigherRoof", "EdgeStrip", "Floor", "Ground"
    };

    [MenuItem("WireGhost/Fix/Clean RoofChain (Solid Roofs, No Obstacles)")]
    public static void Clean()
    {
        GameObject roofChain = GameObject.Find("RoofChain");
        if (roofChain == null)
        {
            Debug.LogWarning("[FixRoofChain] Could not find 'RoofChain' in the active scene.");
            return;
        }

        int fixedCount = 0;
        foreach (Transform t in roofChain.GetComponentsInChildren<Transform>(true))
        {
            // Never touch anything inside an Obstacles folder
            if (IsUnderObstaclesFolder(t, roofChain.transform)) continue;

            string n = t.name;
            bool isRoofPart = false;
            foreach (string kw in RoofKeywords)
            {
                if (n.Contains(kw)) { isRoofPart = true; break; }
            }
            if (!isRoofPart) continue;

            GameObject go = t.gameObject;
            bool changed = false;

            Obstacle obs = go.GetComponent<Obstacle>();
            if (obs != null)
            {
                Object.DestroyImmediate(obs);
                changed = true;
            }

            foreach (Collider c in go.GetComponents<Collider>())
            {
                if (c.isTrigger)
                {
                    c.isTrigger = false;
                    changed = true;
                }
            }

            if (changed) fixedCount++;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[FixRoofChain] Fixed {fixedCount} roof/station objects under RoofChain.");
    }

    private static bool IsUnderObstaclesFolder(Transform t, Transform root)
    {
        Transform cur = t;
        while (cur != null && cur != root)
        {
            if (cur.name == "Obstacles") return true;
            cur = cur.parent;
        }
        return false;
    }
}
#endif
