#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildTwoMinuteLevel
{
    private const string SpawnedRootName = "CP1_2Min_ObstaclesAndBuildings";
    private const float TargetZ = 2200f;   // 2 minutes @ 11->24 m/s (avg 17.5 m/s = 2,100 m)
    private const float LaneWidth = 2.6f;
    private const float RoofHalfWidth = 4.75f;
    private const float LeftBuildingClearance = 4.0f;

    [MenuItem("WireGhost/Level/Extend CP1 to 2 Minutes (Obstacles + Cops Only)")]
    public static void Build()
    {
        // 1. Clean up old generated courses and make sure CP1_Section is ON
        foreach (string oldName in new[] { "TwoMinCourse", "FiveMinCourse", SpawnedRootName })
        {
            GameObject old = GameObject.Find(oldName);
            if (old != null) Object.DestroyImmediate(old);
        }

        GameObject cp1 = GameObject.Find("CP1_Section");
        if (cp1 == null)
        {
            Debug.LogError("[2Min] Could not find CP1_Section in the scene!");
            return;
        }
        cp1.SetActive(true);

        // 2. Scale existing Roof, Road, and Sea (if present) along Z to 2,200 m
        ScaleAlongZ(cp1.transform, new[] { "Roof", "Road", "Sea", "Water", "RightCoast" }, TargetZ);

        // 3. Create clean container for ONLY spawned obstacles, cops, and extended left buildings
        GameObject root     = new GameObject(SpawnedRootName);
        GameObject obsRoot  = new GameObject("Obstacles");     obsRoot.transform.SetParent(root.transform);
        GameObject copRoot  = new GameObject("Cops");          copRoot.transform.SetParent(root.transform);
        GameObject bldgRoot = new GameObject("LeftBuildings"); bldgRoot.transform.SetParent(root.transform);

        GameObject pBarrier = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_WireGhost/Prefabs/CP1_Obstacles/CP1_VaultBarrier.prefab");
        GameObject pSlide   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_WireGhost/Prefabs/CP1_Obstacles/CP1_SlidePipe.prefab");
        GameObject pFence   = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_WireGhost/Prefabs/CP1_Obstacles/CP1_Fence.prefab");
        GameObject pAC      = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_WireGhost/Prefabs/CP1_Obstacles/CP1_ACUnit.prefab");
        GameObject pCop     = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_WireGhost/Prefabs/CP1_Obstacles/CP1_Cop.prefab")
                           ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_WireGhost/Prefabs/SwatCop.prefab");

        string[] bldgPaths = new[]
        {
            "Assets/Low Poly Simple Urban City 3D Asset Pack/Prefabs/Buildings/Building_1.prefab",
            "Assets/Buildings Models/Prefabs/SM_building5.prefab",
            "Assets/Low Poly Simple Urban City 3D Asset Pack/Prefabs/Buildings/Building_4.prefab",
            "Assets/Buildings Models/Prefabs/SM_building6.prefab",
            "Assets/Low Poly Simple Urban City 3D Asset Pack/Prefabs/Buildings/Building_2.prefab",
            "Assets/Buildings Models/Prefabs/SM_Building1.prefab"
        };
        List<GameObject> buildings = new List<GameObject>();
        foreach (string p in bldgPaths)
        {
            GameObject g = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (g != null) buildings.Add(g);
        }

        // 4. Spawn organized obstacles & cops along Z = 60 -> 2,160 m (every 45 m)
        int patternIndex = 0;
        for (float z = 60f; z < TargetZ - 40f; z += 45f)
        {
            int pat = patternIndex % 4;
            if (pat == 0)
            {
                SpawnObs(pBarrier, new Vector3(0f, 0f, z), obsRoot.transform);
                SpawnObs(pSlide,   new Vector3(0f, 0f, z + 15f), obsRoot.transform);
                SpawnObs(pAC,      new Vector3(LaneWidth, 0f, z + 30f), obsRoot.transform);
            }
            else if (pat == 1)
            {
                SpawnObs(pFence,   new Vector3(-LaneWidth, 0f, z), obsRoot.transform);
                SpawnObs(pAC,      new Vector3(LaneWidth, 0f, z + 15f), obsRoot.transform);
                SpawnObs(pBarrier, new Vector3(0f, 0f, z + 30f), obsRoot.transform);
            }
            else if (pat == 2)
            {
                SpawnObs(pAC,    new Vector3(-LaneWidth, 0f, z), obsRoot.transform);
                SpawnObs(pAC,    new Vector3(LaneWidth, 0f, z), obsRoot.transform);
                SpawnObs(pSlide, new Vector3(0f, 0f, z + 18f), obsRoot.transform);
                SpawnObs(pFence, new Vector3(LaneWidth, 0f, z + 32f), obsRoot.transform);
            }
            else
            {
                // 3 cops standing across the 3 lanes
                SpawnObs(pCop, new Vector3(-LaneWidth, 0f, z + 15f), copRoot.transform);
                SpawnObs(pCop, new Vector3(0f,         0f, z + 15f), copRoot.transform);
                SpawnObs(pCop, new Vector3(LaneWidth,  0f, z + 15f), copRoot.transform);
            }
            patternIndex++;
        }

        // 5. Extend left buildings from Z = 260 -> 2,200 m (never entering the 3 lanes)
        int bIdx = 0;
        for (float z = 260f; z < TargetZ; z += 42f)
        {
            if (buildings.Count == 0) break;
            GameObject bldg = (GameObject)PrefabUtility.InstantiatePrefab(buildings[bIdx % buildings.Count], bldgRoot.transform);
            bldg.transform.position = new Vector3(-24f, -12f, z);
            Renderer[] rends = bldg.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                float maxAllowedRightX = -RoofHalfWidth - LeftBuildingClearance; // -8.75m
                if (b.max.x > maxAllowedRightX)
                    bldg.transform.position += new Vector3(maxAllowedRightX - b.max.x, 0f, 0f);
            }
            bIdx++;
        }

        // 6. PlayerRunner: 2-minute speed ramp (11 -> 24 m/s) + instant death on touch
        PlayerRunner runner = Object.FindFirstObjectByType<PlayerRunner>();
        if (runner != null)
        {
            runner.forwardSpeed = 11f;
            runner.maxSpeed = 24f;
            runner.speedAcceleration = (24f - 11f) / 120f;
            runner.maxHealth = 1;
            EditorUtility.SetDirty(runner);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[2Min] Extended CP1_Section to {TargetZ}m! Spawned {patternIndex} obstacle/cop patterns and {bIdx} left buildings.");
    }

    private static void ScaleAlongZ(Transform parent, string[] names, float length)
    {
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
        {
            foreach (string n in names)
            {
                if (t.name.Equals(n, System.StringComparison.OrdinalIgnoreCase))
                {
                    Vector3 s = t.localScale;
                    if (s.z < length)
                    {
                        s.z = length;
                        t.localScale = s;
                    }
                    Vector3 p = t.position;
                    if (p.z < length * 0.4f)
                    {
                        p.z = length * 0.5f;
                        t.position = p;
                    }
                }
            }
        }
    }

    private static void SpawnObs(GameObject prefab, Vector3 pos, Transform parent)
    {
        if (prefab == null) return;
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = pos;

        BoxCollider bc = go.GetComponent<BoxCollider>();
        if (bc == null) bc = go.AddComponent<BoxCollider>();
        bc.isTrigger = true;

        Obstacle obs = go.GetComponent<Obstacle>();
        if (obs == null) obs = go.AddComponent<Obstacle>();
        obs.damage = 999;
    }
}
#endif
