using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Runtime spawner that recycles ONLY the front-row buildings & billboards close to the roof, Level1-style
public static class SetupCP1FrontLineSpawner
{
    [MenuItem("WireGhost/CP1/Enable Level1-Style Front Row Spawner")]
    public static void Setup()
    {
        var section = GameObject.Find("CP1_Section");
        if (section == null)
        {
            Debug.LogError("[CP1] Could not find 'CP1_Section'.");
            return;
        }

        // Remove old static front-row spawner if present
        var old = GameObject.Find("CP1_FrontLineSpawner");
        if (old != null) Object.DestroyImmediate(old);

        var spawnerObj = new GameObject("CP1_FrontLineSpawner");
        var spawner = spawnerObj.AddComponent<CP1FrontLineSpawner>();

        var player = GameObject.Find("KyleRobot");
        if (player != null) spawner.player = player.transform;

        var roofObj = section.transform.Find("Roof");
        if (roofObj != null)
        {
            var renderers = roofObj.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds rb = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) rb.Encapsulate(renderers[i].bounds);
                spawner.roofMinX = rb.min.x;
                spawner.roofTopY = rb.max.y;
            }
        }

        // Same CP1 building assets
        string[] bPaths =
        {
            "Assets/Buildings Models/Prefabs/SM_Building1.prefab",
            "Assets/Buildings Models/Prefabs/SM_Building2.prefab",
            "Assets/Buildings Models/Prefabs/SM_building5.prefab",
            "Assets/Buildings Models/Prefabs/SM_building6.prefab"
        };
        var bList = new List<GameObject>();
        foreach (var p in bPaths)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go != null) bList.Add(go);
        }
        spawner.buildingPrefabs = bList.ToArray();

        // Same CP1 billboard assets (doctor folder + ithappy)
        var bbList = new List<GameObject>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string lower = p.ToLowerInvariant();
            if ((lower.Contains("/doc/") || lower.Contains("/doctor")) && !lower.Contains("_wireghost"))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null) bbList.Add(go);
            }
        }
        string[] itPaths =
        {
            "Assets/ithappy/Cartoon_City_Free/Prefabs/Billboards/Billboard_2x1_03.prefab",
            "Assets/ithappy/Cartoon_City_Free/Prefabs/Billboards/Billboard_2x1_05.prefab",
            "Assets/ithappy/Cartoon_City_Free/Prefabs/Billboards/Billboard_4x1_03.prefab"
        };
        foreach (var p in itPaths)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go != null) bbList.Add(go);
        }
        spawner.billboardPrefabs = bbList.ToArray();

        EditorSceneManager.MarkSceneDirty(section.scene);
        Debug.Log($"[CP1] Level1-style front-row spawner ready! ({bList.Count} buildings, {bbList.Count} billboards)");
    }
}

