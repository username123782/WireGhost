using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class BuildCP1RoofChain
{
    public const bool DenseMode = true;
    public const float DenseLevelLength = 5300f;
    public const float DenseMinSameLaneGap = 5.5f;
    public const float DenseStationClearanceZ = 6.0f;
    public const float DenseCopClearanceZ = 18.0f;
    public const float DenseAcHeightScale = 0.65f;

    enum ObstacleKind { Barrier, Pipe, AC, Fence, Dish, Cop }

    readonly struct RouteStop
    {
        public readonly float Z;
        public readonly int Lane;
        public readonly ObstacleKind Kind;
        public RouteStop(float z, int lane, ObstacleKind kind) { Z = z; Lane = lane; Kind = kind; }
    }

    public static GameObject LoadDenseDishPrefab()
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Obstacles/Dishes/Dish.prefab")
               ?? Resources.Load<GameObject>("Obstacles/Dishes/Dish");
    }

    public static GameObject[] LoadDenseBillboardPrefabs()
    {
        string[] paths =
        {
            "Assets/Resources/Obstacles/Billboards/Billboard_ad_albaraka.prefab",
            "Assets/Resources/Obstacles/Billboards/Billboard_ad_blaban.prefab",
            "Assets/Resources/Obstacles/Billboards/Billboard_ad_blaban_cup.prefab",
            "Assets/Resources/Obstacles/Billboards/Billboard_ad_mcdonalds.prefab",
            "Assets/Resources/Obstacles/Billboards/Billboard_ad_salb_burger.prefab",
            "Assets/Resources/Obstacles/Billboards/Doctor/Billboard_doctor_1.prefab",
            "Assets/Resources/Obstacles/Billboards/Doctor/Billboard_doctor_2.prefab"
        };

        return paths
            .Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p))
            .Where(go => go != null)
            .GroupBy(go => go.name)
            .Select(g => g.First())
            .ToArray();
    }

    static void ExtendRoofToFinish(Transform root, float chainEndZ, float finishZ, float roofY, float width)
    {
        Transform existing = root.Find("RoofChain_DeckExtension");
        if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);

        float startZ = chainEndZ - 0.5f;
        float length = Mathf.Max(10f, (finishZ + 12f) - startZ);
        float thickness = 4f;

        GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
        deck.name = "RoofChain_DeckExtension";
        deck.transform.SetParent(root, false);
        deck.transform.localScale = new Vector3(width, thickness, length);
        deck.transform.position = new Vector3(0f, roofY - thickness * 0.5f, startZ + length * 0.5f);

        Renderer rend = deck.GetComponent<Renderer>();
        if (rend != null && roofMat != null)
            rend.sharedMaterial = roofMat;

        Undo.RegisterCreatedObjectUndo(deck, "Extend RoofChain to Finish");
    }

    static List<float> CollectExistingObstacleZ(Transform root, Transform baseObstacles)
    {
        var zs = new List<float>();
        void AddFrom(Transform t)
        {
            if (t == null) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                zs.Add(r.bounds.center.z);
        }
        AddFrom(baseObstacles);
        if (root != null)
        {
            foreach (Transform child in root)
            {
                if (child.name.StartsWith("Station_", StringComparison.OrdinalIgnoreCase))
                    AddFrom(child);
            }
        }
        return zs;
    }

    static bool IsNearExistingZ(float z, List<float> existingZs, float clearance)
    {
        for (int i = 0; i < existingZs.Count; i++)
        {
            if (Mathf.Abs(existingZs[i] - z) < clearance) return true;
        }
        return false;
    }

    static List<RouteStop> BuildDeterministicRouteMap(float startZ, float finishZ)
    {
        // Structured, readable 2-obstacle rows (1 guaranteed safe lane per row, rhythmic cadence)
        ObstacleKind[] rowPattern =
        {
            ObstacleKind.Barrier,
            ObstacleKind.Pipe,
            ObstacleKind.AC,
            ObstacleKind.Fence,
            ObstacleKind.Dish,
            ObstacleKind.Barrier,
            ObstacleKind.Cop,
            ObstacleKind.Pipe,
            ObstacleKind.AC,
            ObstacleKind.Dish
        };

        // Smooth slalom safe-lane progression (no chaotic jumps)
        int[] safeLanes = { 1, 0, 1, 2, 1, 0, 2, 1, 0, 1 };

        var stops = new List<RouteStop>();
        int row = 0;

        for (float z = startZ; z <= finishZ - 10f; row++)
        {
            float progress = Mathf.Clamp01((z - startZ) / Mathf.Max(1f, finishZ - startZ));
            float stepZ = Mathf.Lerp(9.5f, 6.5f, progress);

            int safeLane = safeLanes[row % safeLanes.Length];
            ObstacleKind primary = rowPattern[row % rowPattern.Length];
            ObstacleKind secondary = rowPattern[(row + 3) % rowPattern.Length];

            int blockedCount = 0;
            for (int lane = 0; lane < 3; lane++)
            {
                if (lane == safeLane) continue;

                ObstacleKind kind = (blockedCount == 0) ? primary : secondary;
                if (kind == ObstacleKind.Cop && (row % 7 != 6 || blockedCount != 0))
                    kind = ObstacleKind.Fence;
                if (kind == ObstacleKind.Dish && lane == 1)
                    kind = ObstacleKind.AC;

                stops.Add(new RouteStop(z, lane, kind));
                blockedCount++;
            }

            z += stepZ;
        }
        return stops;
    }

    static bool TrySampleSurfaceY(float x, float z, float fallbackY, out float surfaceY)
    {
        Vector3 origin = new Vector3(x, fallbackY + 40f, z);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore);
        if (hits != null && hits.Length > 0)
        {
            Array.Sort(hits, (a, b) => b.point.y.CompareTo(a.point.y));
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                string n = h.collider.gameObject.name;
                if (n.StartsWith("Map_", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("Dense_", StringComparison.OrdinalIgnoreCase) ||
                    n.IndexOf("Obstacle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Cop", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Player", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Finish", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                surfaceY = h.point.y;
                return true;
            }
        }
        surfaceY = fallbackY;
        return false;
    }

    static Type FindObstacleType()
    {
        return AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(a => { try { return a.GetTypes(); } catch { return Array.Empty<Type>(); } })
            .FirstOrDefault(t => typeof(Component).IsAssignableFrom(t) && t.Name == "Obstacle");
    }

    static void EnsureObstacleComponent(GameObject go, ObstacleKind kind, Type obstacleType)
    {
        if (go == null || obstacleType == null) return;
        Component comp = go.GetComponent(obstacleType) ?? go.GetComponentInChildren(obstacleType, true);
        if (comp == null)
            comp = go.AddComponent(obstacleType);
        if (comp is Behaviour b) b.enabled = true;

        if (kind == ObstacleKind.Cop)
        {
            var hook = go.GetComponent<CP1CopRespawnHook>() ?? go.AddComponent<CP1CopRespawnHook>();
            hook.ResetCopState();
        }
    }

    static void GroundObjectOnSurface(GameObject go, float x, float z, float surfaceY, ObstacleKind kind, Type obstacleType)
    {
        if (kind == ObstacleKind.AC)
        {
            var s = go.transform.localScale;
            s.y *= DenseAcHeightScale;
            go.transform.localScale = s;
        }

        go.transform.position = new Vector3(x, surfaceY, z);
        Physics.SyncTransforms();

        var rends = go.GetComponentsInChildren<Renderer>(true);
        if (rends.Length > 0)
        {
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            go.transform.position += new Vector3(0f, surfaceY - b.min.y, 0f);
        }

        EnsureObstacleComponent(go, kind, obstacleType);

        if (kind == ObstacleKind.Cop)
        {
            var hook = go.GetComponent<CP1CopRespawnHook>() ?? go.AddComponent<CP1CopRespawnHook>();
            hook.anchoredPosition = go.transform.position;
            hook.ResetCopState();
        }
    }

    static GameObject ResolvePrefab(
        ObstacleKind kind,
        GameObject dish,
        GameObject barrier,
        GameObject pipe,
        GameObject ac,
        GameObject fence,
        GameObject cop)
    {
        switch (kind)
        {
            case ObstacleKind.Dish:    return dish ?? ac ?? barrier;
            case ObstacleKind.Pipe:    return pipe ?? barrier;
            case ObstacleKind.AC:      return ac ?? barrier;
            case ObstacleKind.Fence:   return fence ?? barrier;
            case ObstacleKind.Cop:     return cop ?? barrier;
            default:                   return barrier ?? ac;
        }
    }

    static void ApplyDensePhase2(
        GameObject section,
        Transform root,
        Transform baseObstacles,
        float chainEndZ,
        float chainEndY,
        float chainRoofWidth,
        GameObject barrierPrefab,
        GameObject pipePrefab,
        GameObject acPrefab,
        GameObject fencePrefab,
        GameObject copPrefab)
    {
        if (!DenseMode || section == null || root == null) return;

        var legacyGroup = GameObject.Find("CP1_2Min_ObstaclesAndBuildings");
        if (legacyGroup != null && legacyGroup.activeSelf)
        {
            Undo.RecordObject(legacyGroup, "Disable legacy CP1 obstacles");
            legacyGroup.SetActive(false);
        }

        var spawner = UnityEngine.Object.FindFirstObjectByType<CP1FrontLineSpawner>();
        var billboards = LoadDenseBillboardPrefabs();
        if (spawner != null && billboards.Length > 0)
        {
            Undo.RecordObject(spawner, "Assign CP1 billboard pool");
            spawner.billboardPrefabs = billboards;
            EditorUtility.SetDirty(spawner);

            var usbType = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a => { try { return a.GetTypes(); } catch { return Array.Empty<Type>(); } })
                .FirstOrDefault(t => t.Name == "UseSpawnerBillboards");
            var removeMethod = usbType?.GetMethod("RemoveStaticBillboards", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (removeMethod != null) removeMethod.Invoke(null, null);
        }

        float finishZ = Mathf.Max(chainEndZ + 40f, DenseLevelLength - 20f);
        ExtendRoofToFinish(root, chainEndZ, finishZ, chainEndY, chainRoofWidth);
        StretchAlongZ(section.transform, new[] { "Road", "Sea", "Water", "RightCoast" }, finishZ + 40f);
        Physics.SyncTransforms();

        Transform mappedRoot = root.Find("MappedObstacles");
        if (mappedRoot != null) UnityEngine.Object.DestroyImmediate(mappedRoot.gameObject);
        var mappedGo = new GameObject("MappedObstacles");
        mappedGo.transform.SetParent(root, false);

        List<float> existingZs = CollectExistingObstacleZ(root, baseObstacles);
        Type obstacleType = FindObstacleType();
        GameObject dishPrefab = LoadDenseDishPrefab();

        float[] laneX = { -2.6f, 0f, 2.6f };
        float[] laneLastZ = { 100f, 100f, 100f };
        float lastCopZ = -999f;

        List<RouteStop> route = BuildDeterministicRouteMap(115f, finishZ);
        foreach (RouteStop stop in route)
        {
            if (IsNearExistingZ(stop.Z, existingZs, DenseStationClearanceZ)) continue;
            if ((stop.Z - laneLastZ[stop.Lane]) < DenseMinSameLaneGap) continue;

            ObstacleKind kind = stop.Kind;
            if (kind == ObstacleKind.Cop && (stop.Z - lastCopZ) < DenseCopClearanceZ)
                kind = ObstacleKind.Fence;

            GameObject prefab = ResolvePrefab(kind, dishPrefab, barrierPrefab, pipePrefab, acPrefab, fencePrefab, copPrefab);
            if (prefab == null) continue;

            float x = laneX[stop.Lane];
            TrySampleSurfaceY(x, stop.Z, chainEndY, out float surfaceY);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, mappedGo.transform)
                       ?? UnityEngine.Object.Instantiate(prefab, mappedGo.transform);
            inst.name = $"Map_{kind}_L{stop.Lane}_{Mathf.RoundToInt(stop.Z)}";

            bool isCop = kind == ObstacleKind.Cop || inst.name.IndexOf("Cop", StringComparison.OrdinalIgnoreCase) >= 0;
            GroundObjectOnSurface(inst, x, stop.Z, surfaceY, isCop ? ObstacleKind.Cop : kind, obstacleType);

            laneLastZ[stop.Lane] = stop.Z;
            if (isCop) lastCopZ = stop.Z;
        }

        Debug.Log($"[RoofChain] MappedObstacles: {mappedGo.transform.childCount} placed up to z={finishZ:F1}");

        Transform oldFinish = root.Find("CP1_FinishLine");
        if (oldFinish != null) UnityEngine.Object.DestroyImmediate(oldFinish.gameObject);

        TrySampleSurfaceY(0f, finishZ, chainEndY, out float finishSurfaceY);
        var finish = GameObject.CreatePrimitive(PrimitiveType.Cube);
        finish.name = "CP1_FinishLine";
        finish.transform.SetParent(root, false);
        finish.transform.position = new Vector3(0f, finishSurfaceY + 3.2f, finishZ);
        finish.transform.localScale = new Vector3(chainRoofWidth + 1f, 6.4f, 1.2f);
        var col = finish.GetComponent<Collider>();
        if (col != null) col.isTrigger = true;
    }

    static void StretchAlongZ(Transform parent, string[] names, float targetLength)
    {
        foreach (string n in names)
        {
            Transform t = parent.Find(n);
            if (t == null) continue;
            var rends = t.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) continue;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            if (b.size.z <= 0.01f || b.size.z >= targetLength) continue;
            float factor = targetLength / b.size.z;
            Undo.RecordObject(t, "Stretch CP1 environment Z");
            var s = t.localScale;
            s.z *= factor;
            t.localScale = s;
            EditorUtility.SetDirty(t);
        }
    }

    [MenuItem("WireGhost/CP1/Log Missing Scripts In Active Scene")]
    static void LogMissingScriptsInScene()
    {
        int total = 0;
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                if (count > 0)
                {
                    total += count;
                    Debug.LogWarning($"[MissingScript] {count} on {GetHierarchyPath(t)}", t.gameObject);
                }
            }
        }
        Debug.Log($"[MissingScript] Total missing components in active scene: {total}");
    }

    [MenuItem("WireGhost/CP1/Strip Missing Scripts In MappedObstacles Only")]
    static void StripMissingScriptsInMappedObstacles()
    {
        int removed = 0;
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "MappedObstacles") continue;
                foreach (Transform child in t.GetComponentsInChildren<Transform>(true))
                {
                    int c = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject);
                    if (c > 0)
                    {
                        Undo.RegisterCompleteObjectUndo(child.gameObject, "Strip missing scripts in MappedObstacles");
                        removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(child.gameObject);
                    }
                }
            }
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"[MissingScript] Removed {removed} missing script(s) under MappedObstacles.");
    }

    static string GetHierarchyPath(Transform t)
    {
        var stack = new Stack<string>();
        while (t != null) { stack.Push(t.name); t = t.parent; }
        return string.Join("/", stack);
    }
}

public class CP1CopRespawnHook : MonoBehaviour
{
    public Vector3 anchoredPosition;

    void OnEnable() => ResetCopState();
    void OnPlayerRespawn() => ResetCopState();

    public void ResetCopState()
    {
        gameObject.SetActive(true);

        Vector3 p = anchoredPosition.sqrMagnitude > 0.01f ? anchoredPosition : transform.position;
        if (Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out RaycastHit hit, 50f, ~0, QueryTriggerInteraction.Ignore))
            p.y = hit.point.y;
        transform.position = p;

        foreach (var col in GetComponentsInChildren<Collider>(true))
            col.enabled = true;

        foreach (var anim in GetComponentsInChildren<Animator>(true))
        {
            anim.enabled = true;
            foreach (var param in anim.parameters)
            {
                if (param.type == AnimatorControllerParameterType.Bool &&
                    (param.name.IndexOf("Dead", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     param.name.IndexOf("Death", StringComparison.OrdinalIgnoreCase) >= 0))
                    anim.SetBool(param.name, false);
            }
        }

        foreach (var mb in GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb == this) continue;
            string n = mb.GetType().Name;
            if (n.IndexOf("Cop", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Health", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Enemy", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                mb.enabled = true;
            }
        }
    }
}
