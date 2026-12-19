using System.IO;
using UnityEditor;
using UnityEngine;

public static class BuildCP1ObstacleKit
{
    private const string OutputFolder = "Assets/_WireGhost/Prefabs/CP1_Obstacles";

    [MenuItem("WireGhost/CP1/Build Obstacle Kit Prefabs")]
    public static void BuildAll()
    {
        EnsureFolder(OutputFolder);

        BuildVaultBarrier();
        BuildSlidePipe();
        BuildACUnit();
        BuildFence();
        BuildCop();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[CP1] Built obstacle kit prefabs in {OutputFolder}");
    }

    private static void BuildVaultBarrier()
    {
        string path = $"{OutputFolder}/CP1_VaultBarrier.prefab";
        var root = new GameObject("CP1_VaultBarrier");

        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Industrial Props/Prefabs/RoadDivider.prefab");
        if (source != null)
        {
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(source);
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.zero;
        }
        else
        {
            var fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fallback.name = "BarrierMesh";
            fallback.transform.SetParent(root.transform, false);
            fallback.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            fallback.transform.localScale = new Vector3(2.2f, 1.0f, 0.5f);
            Object.DestroyImmediate(fallback.GetComponent<Collider>());
        }

        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.5f, 0f);
        col.size = new Vector3(2.2f, 1.0f, 0.6f);

        SavePrefab(root, path);
    }

    private static void BuildSlidePipe()
    {
        string path = $"{OutputFolder}/CP1_SlidePipe.prefab";
        var root = new GameObject("CP1_SlidePipe");

        // Pipe horizontal bar with 0.9 m clearance underneath
        var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pipe.name = "PipeBar";
        pipe.transform.SetParent(root.transform, false);
        pipe.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        // Radius = 0.25 -> diameter = 0.5; center at y = 0.9 + 0.25 = 1.15 -> bottom at y = 0.9
        pipe.transform.localPosition = new Vector3(0f, 1.15f, 0f);
        pipe.transform.localScale = new Vector3(0.5f, 4.2f, 0.5f); // length = 8.4 m
        Object.DestroyImmediate(pipe.GetComponent<Collider>());

        // Left & right support posts (outside lanes)
        CreatePost(root.transform, "Post_L", new Vector3(-4.1f, 0.9f, 0f));
        CreatePost(root.transform, "Post_R", new Vector3(4.1f, 0.9f, 0f));

        // Collider matches the pipe bar so standing hits it and sliding passes cleanly under 0.9 m
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 1.35f, 0f);
        col.size = new Vector3(8.2f, 0.9f, 0.6f);

        SavePrefab(root, path);
    }

    private static void CreatePost(Transform parent, string name, Vector3 localPos)
    {
        var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
        post.name = name;
        post.transform.SetParent(parent, false);
        post.transform.localPosition = localPos;
        post.transform.localScale = new Vector3(0.35f, 1.8f, 0.35f);
        Object.DestroyImmediate(post.GetComponent<Collider>());
    }

    private static void BuildACUnit()
    {
        string path = $"{OutputFolder}/CP1_ACUnit.prefab";
        var root = new GameObject("CP1_ACUnit");

        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Body";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        body.transform.localScale = new Vector3(2.2f, 1.8f, 1.4f);
        Object.DestroyImmediate(body.GetComponent<Collider>());

        var fan = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        fan.name = "FanHousing";
        fan.transform.SetParent(root.transform, false);
        fan.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        fan.transform.localPosition = new Vector3(0f, 1.0f, -0.72f);
        fan.transform.localScale = new Vector3(0.9f, 0.08f, 0.9f);
        Object.DestroyImmediate(fan.GetComponent<Collider>());

        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.9f, 0f);
        col.size = new Vector3(2.2f, 1.8f, 1.4f);

        SavePrefab(root, path);
    }

    private static void BuildFence()
    {
        string path = $"{OutputFolder}/CP1_Fence.prefab";
        var root = new GameObject("CP1_Fence");

        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Industrial Props/Prefabs/Fence.prefab");
        if (source != null)
        {
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(source);
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.zero;
        }
        else
        {
            var fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fallback.name = "FenceMesh";
            fallback.transform.SetParent(root.transform, false);
            fallback.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            fallback.transform.localScale = new Vector3(2.3f, 2.0f, 0.25f);
            Object.DestroyImmediate(fallback.GetComponent<Collider>());
        }

        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 1.0f, 0f);
        col.size = new Vector3(2.3f, 2.0f, 0.4f);

        SavePrefab(root, path);
    }

    private static void BuildCop()
    {
        string path = $"{OutputFolder}/CP1_Cop.prefab";
        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_WireGhost/Prefabs/SwatCop.prefab");
        if (source != null)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(source);
            root.name = "CP1_Cop";
            SavePrefab(root, path);
        }
        else
        {
            Debug.LogWarning("[CP1] SwatCop.prefab not found at Assets/_WireGhost/Prefabs/SwatCop.prefab");
        }
    }

    private static void EnsureFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath)) return;
        string[] parts = assetPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }

    private static void SavePrefab(GameObject root, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
    }
}
