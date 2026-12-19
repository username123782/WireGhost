using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FixCP1Obstacles
{
    private static readonly string[] Prefabs =
    {
        "Assets/_WireGhost/Prefabs/CP1_Obstacles/CP1_VaultBarrier.prefab",
        "Assets/_WireGhost/Prefabs/CP1_Obstacles/CP1_SlidePipe.prefab",
        "Assets/_WireGhost/Prefabs/CP1_Obstacles/CP1_Fence.prefab",
        "Assets/_WireGhost/Prefabs/CP1_Obstacles/CP1_ACUnit.prefab",
        "Assets/_WireGhost/Prefabs/CP1_Obstacles/CP1_Cop.prefab"
    };

    [MenuItem("WireGhost/CP1/Make All CP1 Obstacles Deal Damage")]
    public static void FixAll()
    {
        // 1. Fix all CP1 prefabs
        foreach (var path in Prefabs)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            if (root == null) continue;

            EnsureObstacleTrigger(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log($"[CP1] Fixed prefab: {path}");
        }

        // 2. Fix scene props (WaterTank, Scaffolding) inside CP1_Section/Obstacles
        var section = GameObject.Find("CP1_Section");
        if (section != null)
        {
            var obstacles = section.transform.Find("Obstacles");
            if (obstacles != null)
            {
                foreach (Transform child in obstacles)
                {
                    EnsureObstacleTrigger(child.gameObject);
                }
            }
            EditorSceneManager.MarkSceneDirty(section.scene);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[CP1] Done! All CP1 obstacles now have Obstacle.cs and Is Trigger = true.");
    }

    private static void EnsureObstacleTrigger(GameObject go)
    {
        if (go.GetComponent<Obstacle>() == null)
            go.AddComponent<Obstacle>();

        var col = go.GetComponent<BoxCollider>();
        if (col != null)
            col.isTrigger = true;
    }
}
