using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class BuildCP1RoofChain
{
    public const bool DenseMode = true;
    public const float DenseLevelLength = 5300f;
    public const float DenseMinSameLaneGap = 9.0f;
    public const float DenseCopClearanceZ = 14.0f;

    enum ObstacleKind { Barrier, Pipe, AC, Fence, Dish, Cop }

    readonly struct RouteStop
    {
        public readonly float Z;
        public readonly int Lane; // 0 = Left (-2.6), 1 = Center (0), 2 = Right (+2.6)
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

    static List<RouteStop> BuildDeterministicRouteMap(float startZ, float finishZ)
    {
        // Repeating handcrafted pattern (no RNG): keeps at least 1 clear lane per row
        ObstacleKind[] pattern =
        {
            ObstacleKind.Barrier,
            ObstacleKind.Pipe,
            ObstacleKind.AC,
            ObstacleKind.Dish,
            ObstacleKind.Fence,
            ObstacleKind.Cop
        };

        var stops = new List<RouteStop>();
        float stepZ = 16f;
        int row = 0;

        for (float z = startZ; z <= finishZ - 12f; z += stepZ, row++)
        {
            float progress = Mathf.Clamp01((z - startZ) / Mathf.Max(1f, finishZ - startZ));
            stepZ = Mathf.Lerp(18f, 11f, progress);

            int safeLane = (row * 1) % 3;
            ObstacleKind primary = pattern[row % pattern.Length];
            ObstacleKind secondary = pattern[(row + 2) % pattern.Length];

            for (int lane = 0; lane < 3; lane++)
            {
                if (lane == safeLane) continue;

                // Only 1 cop per row, and only on every 3rd row
                ObstacleKind kind = (lane == ((safeLane + 1) % 3)) ? primary : secondary;
                if (kind == ObstacleKind.Cop && (row % 3 != 0 || lane != ((safeLane + 1) % 3)))
                    kind = ObstacleKind.Barrier;

                // Keep Dish off center lane if you want cleaner sightlines
                if (kind == ObstacleKind.Dish && lane == 1)
                    kind = ObstacleKind.AC;

                stops.Add(new RouteStop(z, lane, kind));
            }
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
                if (n.IndexOf("Obstacle", StringComparison.OrdinalIgnoreCase) >= 0 ||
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

    static void GroundObjectOnSurface(GameObject go, float x, float z, float surfaceY, bool isCop)
    {
        go.transform.position = new Vector3(x, surfaceY, z);
        Physics.SyncTransforms();

        var rends = go.GetComponentsInChildren<Renderer>(true);
        if (rends.Length > 0)
        {
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            float deltaY = surfaceY - b.min.y;
            go.transform.position += new Vector3(0f, deltaY, 0f);
        }

        if (isCop)
        {
            var grounder = go.GetComponent<CP1CopGrounder>() ?? go.AddComponent<CP1CopGrounder>();
            grounder.surfaceY = go.transform.position.y;
            grounder.SnapAndRevive();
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

        // 1. Billboards (deduplicated)
        var spawner = UnityEngine.Object.FindFirstObjectByType<CP1FrontLineSpawner>();
        var billboards = LoadDenseBillboardPrefabs();
        if (spawner != null && billboards.Length > 0)
        {
            Undo.RecordObject(spawner, "Assign CP1 billboard pool");
            spawner.billboardPrefabs = billboards;
            EditorUtility.SetDirty(spawner);
            UseSpawnerBillboards.RemoveStaticBillboards();
        }

        // 2. Stretch Road/Sea/Water/RightCoast to match route length
        float finishZ = Mathf.Max(chainEndZ, DenseLevelLength - 20f);
        StretchAlongZ(section.transform, new[] { "Road", "Sea", "Water", "RightCoast" }, finishZ + 40f);
        Physics.SyncTransforms();

        // 3. Deterministic roof-mapped obstacles & cops up to finishZ
        Transform mappedRoot = root.Find("MappedObstacles");
        if (mappedRoot != null) UnityEngine.Object.DestroyImmediate(mappedRoot.gameObject);
        var mappedGo = new GameObject("MappedObstacles");
        mappedGo.transform.SetParent(root, false);

        GameObject dishPrefab = LoadDenseDishPrefab();
        float[] laneX = { -2.6f, 0f, 2.6f };
        float[] laneLastZ = { 100f, 100f, 100f };
        float lastCopZ = -999f;

        List<RouteStop> route = BuildDeterministicRouteMap(115f, finishZ);
        foreach (RouteStop stop in route)
        {
            if ((stop.Z - laneLastZ[stop.Lane]) < DenseMinSameLaneGap) continue;

            ObstacleKind kind = stop.Kind;
            if (kind == ObstacleKind.Cop && (stop.Z - lastCopZ) < DenseCopClearanceZ)
                kind = ObstacleKind.Barrier;

            GameObject prefab = ResolvePrefab(kind, dishPrefab, barrierPrefab, pipePrefab, acPrefab, fencePrefab, copPrefab);
            if (prefab == null) continue;

            float x = laneX[stop.Lane];
            TrySampleSurfaceY(x, stop.Z, chainEndY, out float surfaceY);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, mappedGo.transform)
                       ?? UnityEngine.Object.Instantiate(prefab, mappedGo.transform);
            inst.name = $"Map_{kind}_L{stop.Lane}_{Mathf.RoundToInt(stop.Z)}";

            bool isCop = kind == ObstacleKind.Cop || inst.name.IndexOf("Cop", StringComparison.OrdinalIgnoreCase) >= 0;
            GroundObjectOnSurface(inst, x, stop.Z, surfaceY, isCop);

            laneLastZ[stop.Lane] = stop.Z;
            if (isCop) lastCopZ = stop.Z;
        }

        // 4. Finish line grounded at finishZ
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
}

public class CP1CopGrounder : MonoBehaviour
{
    public float surfaceY;

    void OnEnable() => SnapAndRevive();

    public void SnapAndRevive()
    {
        gameObject.SetActive(true);
        Vector3 p = transform.position;
        if (Physics.Raycast(p + Vector3.up * 15f, Vector3.down, out RaycastHit hit, 50f, ~0, QueryTriggerInteraction.Ignore))
            p.y = hit.point.y;
        else if (Mathf.Abs(surfaceY) > 0.001f)
            p.y = surfaceY;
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
    }
}
