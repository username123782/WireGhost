using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class BuildCP1RoofChain
{
    public const bool DenseMode = true;
    public const float DenseLevelLength = 5300f;
    public const float DenseGapMinStart = 9f;
    public const float DenseGapMaxStart = 13f;
    public const float DenseGapMinEnd = 6f;
    public const float DenseGapMaxEnd = 9f;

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

        var spawner = Object.FindFirstObjectByType<CP1FrontLineSpawner>();
        var billboards = LoadDenseBillboardPrefabs();
        if (spawner != null && billboards.Length > 0)
        {
            Undo.RecordObject(spawner, "Assign CP1 billboard pool");
            spawner.billboardPrefabs = billboards;
            EditorUtility.SetDirty(spawner);
            UseSpawnerBillboards.RemoveStaticBillboards();
        }

        Transform denseRoot = root.Find("DenseObstacles");
        if (denseRoot != null) Object.DestroyImmediate(denseRoot.gameObject);
        var denseGo = new GameObject("DenseObstacles");
        denseGo.transform.SetParent(root, false);

        GameObject dishPrefab = LoadDenseDishPrefab();
        var rng = new System.Random(20261220);
        float[] lanes = { -2.6f, 0f, 2.6f };
        float z = 115f;
        float targetZ = Mathf.Max(chainEndZ, DenseLevelLength - 40f);
        int lastSafeLane = 1;

        while (z < targetZ)
        {
            float t = Mathf.Clamp01(z / Mathf.Max(1f, targetZ));
            float gap = Mathf.Lerp(
                (float)(rng.NextDouble() * (DenseGapMaxStart - DenseGapMinStart) + DenseGapMinStart),
                (float)(rng.NextDouble() * (DenseGapMaxEnd - DenseGapMinEnd) + DenseGapMinEnd),
                t
            );

            int safeLane = Mathf.Clamp(lastSafeLane + rng.Next(-1, 2), 0, 2);
            lastSafeLane = safeLane;

            for (int l = 0; l < lanes.Length; l++)
            {
                if (l == safeLane) continue;
                if (rng.NextDouble() < 0.22) continue;

                GameObject chosen = PickDensePrefab(rng, dishPrefab, barrierPrefab, pipePrefab, acPrefab, fencePrefab, copPrefab);
                if (chosen == null) continue;

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(chosen, denseGo.transform);
                if (inst == null) inst = Object.Instantiate(chosen, denseGo.transform);
                inst.name = $"Dense_{chosen.name}_{l}_{Mathf.RoundToInt(z)}";
                inst.transform.position = new Vector3(lanes[l], chainEndY, z);
            }

            z += gap;
        }

        StretchAlongZ(section.transform, new[] { "Road", "Sea", "Water", "RightCoast" }, DenseLevelLength);

        Transform oldFinish = root.Find("CP1_FinishLine");
        if (oldFinish != null) Object.DestroyImmediate(oldFinish.gameObject);

        var finish = GameObject.CreatePrimitive(PrimitiveType.Cube);
        finish.name = "CP1_FinishLine";
        finish.transform.SetParent(root, false);
        finish.transform.position = new Vector3(0f, chainEndY + 3.2f, chainEndZ + 2f);
        finish.transform.localScale = new Vector3(chainRoofWidth + 1f, 6.4f, 1.2f);
        var col = finish.GetComponent<Collider>();
        if (col != null) col.isTrigger = true;
    }

    static GameObject PickDensePrefab(
        System.Random rng,
        GameObject dish,
        GameObject barrier,
        GameObject pipe,
        GameObject ac,
        GameObject fence,
        GameObject cop)
    {
        double r = rng.NextDouble();
        if (dish != null && r < 0.22) return dish;
        if (r < 0.44) return barrier ?? ac;
        if (r < 0.62) return pipe ?? fence;
        if (r < 0.80) return ac ?? barrier;
        if (r < 0.93) return fence ?? barrier;
        return cop ?? barrier;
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