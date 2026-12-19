using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections.Generic;

public static class UseSpawnerBillboards
{
    const float BillboardScale = 3.5f;
    const float HeightMultiplier = 1.2f;

    [MenuItem("WireGhost/CP1/Use Spawner Billboards (bigger)")]
    public static void Run()
    {
        var sp = Object.FindFirstObjectByType<CP1FrontLineSpawner>();
        if (sp == null)
        {
            Debug.LogError("[Billboards] No CP1FrontLineSpawner in the open scene. Run WireGhost > CP1 > Enable Level1-Style Front Row Spawner first.");
            return;
        }
        Undo.RecordObject(sp, "Bigger spawner billboards");
        sp.billboardScale = BillboardScale;
        sp.billboardHeightMultiplier = HeightMultiplier;
        sp.measureRoofWithRays = true;
        sp.billboardSink = 0.03f;
        EditorUtility.SetDirty(sp);

        if (sp.billboardPrefabs == null || sp.billboardPrefabs.Length == 0)
            Debug.LogWarning("[Billboards] The spawner has no billboard prefabs. Run WireGhost > CP1 > Enable Level1-Style Front Row Spawner once.");

        int removed = RemoveStaticBillboards();
        EditorSceneManager.MarkSceneDirty(sp.gameObject.scene);
        Debug.Log("[Billboards] Spawner billboardScale=" + sp.billboardScale + ", height x" + sp.billboardHeightMultiplier +
                  ". Removed static LeftBillboards groups: " + removed + ". Press Play to see them.");
    }

    public static int RemoveStaticBillboards()
    {
        var targets = new List<GameObject>();
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t.name != "LeftBillboards") continue;
            if (EditorUtility.IsPersistent(t)) continue;
            if (!t.gameObject.scene.IsValid() || !t.gameObject.scene.isLoaded) continue;
            targets.Add(t.gameObject);
        }
        foreach (var go in targets) Undo.DestroyObjectImmediate(go);
        return targets.Count;
    }
}