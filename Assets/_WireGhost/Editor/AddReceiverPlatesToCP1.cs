using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AddReceiverPlatesToCP1
{
    [MenuItem("WireGhost/CP1/Add Big Receiver Plates")]
    public static void AddPlates()
    {
        var section = GameObject.Find("CP1_Section");
        if (section == null)
        {
            Debug.LogError("[CP1] Could not find 'CP1_Section' in the active scene.");
            return;
        }

        var obstacles = section.transform.Find("Obstacles");
        if (obstacles == null)
        {
            obstacles = new GameObject("Obstacles").transform;
            obstacles.SetParent(section.transform, false);
        }

        // Clean up any previous receiver plates spawned by this tool
        var toDelete = new List<GameObject>();
        foreach (Transform child in obstacles)
        {
            if (child.name.StartsWith("ReceiverPlate_"))
                toDelete.Add(child.gameObject);
        }
        foreach (var go in toDelete)
            Object.DestroyImmediate(go);

        // Measure playable roof deck bounds
        var roofObj = section.transform.Find("Roof");
        float roofTopY = 0f;
        float roofMinX = -4.5f;
        float roofMaxX = 4.5f;
        if (roofObj != null)
        {
            Bounds rb = GetBounds(roofObj.gameObject);
            roofTopY = rb.max.y;
            roofMinX = rb.min.x;
            roofMaxX = rb.max.x;
        }

        float laneW = (roofMaxX - roofMinX) / 3f;
        float laneLeft   = roofMinX + laneW * 0.5f;
        float laneCenter = (roofMinX + roofMaxX) * 0.5f;
        float laneRight  = roofMaxX - laneW * 0.5f;

        // Find old receiver plate / satellite dish prefabs automatically
        var platePaths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string lower = p.ToLowerInvariant();
            if (lower.Contains("receiver") || lower.Contains("reciever") ||
                lower.Contains("plate") || lower.Contains("satellitedish") ||
                lower.Contains("satellite_dish") || lower.Contains("dish"))
            {
                platePaths.Add(p);
            }
        }

        if (platePaths.Count == 0)
        {
            Debug.LogWarning("[CP1] No receiver plate prefab found. Check your prefab name and add it manually under Assets.");
            return;
        }

        // Spawn bigger jumpable receiver plates across your 3 lanes
        var placements = new (float x, float z, string label)[]
        {
            (laneLeft,   58f,  "58_L"),
            (laneCenter, 108f, "108_C"),
            (laneRight,  156f, "156_R"),
            (laneLeft,   188f, "188_L")
        };

        float plateScale = 2.2f;

        for (int i = 0; i < placements.Length; i++)
        {
            var slot = placements[i];
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(platePaths[i % platePaths.Count]);
            if (prefab == null) continue;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, obstacles);
            inst.name = $"ReceiverPlate_{slot.label}";
            inst.transform.position = new Vector3(slot.x, roofTopY, slot.z);
            inst.transform.rotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one * plateScale;

            // Sit firmly on top of the playable roof deck
            Bounds pb = GetBounds(inst);
            inst.transform.position += Vector3.up * (roofTopY - pb.min.y);

            // Ensure there is a solid collider so the player can jump over / collide properly
            if (inst.GetComponentInChildren<Collider>() == null)
            {
                var box = inst.AddComponent<BoxCollider>();
                Bounds localB = GetBounds(inst);
                box.center = inst.transform.InverseTransformPoint(localB.center);
                box.size = localB.size / plateScale;
            }
        }

        EditorSceneManager.MarkSceneDirty(section.scene);
        Debug.Log($"[CP1] Added {placements.Length} big receiver plates (scale {plateScale}x) using {platePaths.Count} prefab(s): {string.Join(", ", platePaths)}");
    }

    private static Bounds GetBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }
}
