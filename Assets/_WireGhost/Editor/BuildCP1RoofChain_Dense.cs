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
}
