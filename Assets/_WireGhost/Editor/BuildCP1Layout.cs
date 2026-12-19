using UnityEditor;
using UnityEngine;

public static class BuildCP1Layout
{
    private const string PrefabFolder = "Assets/_WireGhost/Prefabs/CP1_Obstacles";
    private const float LaneX = 2.6f;

    [MenuItem("WireGhost/CP1/Place CP1 Obstacles")]
    public static void PlaceAll()
    {
        var section = GameObject.Find("CP1_Section");
        if (section == null)
        {
            Debug.LogError("[CP1] Could not find 'CP1_Section' in the open scene.");
            return;
        }

        // Remove any previous run so re-running is safe
        var existing = section.transform.Find("Obstacles");
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing.gameObject);
        }

        var container = new GameObject("Obstacles");
        Undo.RegisterCreatedObjectUndo(container, "Create CP1 Obstacles");
        container.transform.SetParent(section.transform, false);

        var barrier = LoadPrefab("CP1_VaultBarrier.prefab");
        var pipe = LoadPrefab("CP1_SlidePipe.prefab");
        var ac = LoadPrefab("CP1_ACUnit.prefab");
        var fence = LoadPrefab("CP1_Fence.prefab");
        var cop = LoadPrefab("CP1_Cop.prefab");

        // CP1 Layout Table (distances in metres from z = 0)
        Spawn(barrier, container.transform, "Barrier_20_C", 0f, 20f);
        Spawn(pipe, container.transform, "SlidePipe_40", 0f, 40f);

        Spawn(ac, container.transform, "AC_58_L", -LaneX, 58f);
        Spawn(ac, container.transform, "AC_58_C", 0f, 58f);

        Spawn(barrier, container.transform, "Barrier_75_L", -LaneX, 75f);
        Spawn(barrier, container.transform, "Barrier_75_R", LaneX, 75f);

        Spawn(cop, container.transform, "Cop_92_C", 0f, 92f);

        Spawn(fence, container.transform, "Fence_125_C", 0f, 125f);
        Spawn(fence, container.transform, "Fence_125_R", LaneX, 125f);
        Spawn(pipe, container.transform, "SlidePipe_131", 0f, 131f);

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(section.scene);
        Debug.Log("[CP1] Placed all CP1 obstacles under CP1_Section/Obstacles.");
    }

    private static GameObject LoadPrefab(string fileName)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{fileName}");
        if (prefab == null)
        {
            Debug.LogWarning($"[CP1] Missing prefab: {PrefabFolder}/{fileName}");
        }
        return prefab;
    }

    private static void Spawn(GameObject prefab, Transform parent, string name, float x, float z)
    {
        if (prefab == null) return;
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.name = name;
        instance.transform.localPosition = new Vector3(x, 0f, z);
    }
}
