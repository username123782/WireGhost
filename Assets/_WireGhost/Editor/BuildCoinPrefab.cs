#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class BuildCoinPrefab
{
    const string PrefabPath = "Assets/_WireGhost/Prefabs/TShirtCoin.prefab";
    const string MatPath    = "Assets/_WireGhost/Materials/TShirtMat.mat";
    const string TrimPath   = "Assets/_WireGhost/Materials/TShirtTrim.mat";

    [MenuItem("WireGhost/Coins/Create T-Shirt Coin Prefab")]
    public static GameObject CreatePrefab()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        // Main shirt material
        Material shirtMat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (shirtMat == null)
        {
            shirtMat = new Material(shader);
            Color shirtColor = new Color(0.15f, 0.7f, 1f); // Bright cyan-blue
            shirtMat.color = shirtColor;
            if (shirtMat.HasProperty("_BaseColor")) shirtMat.SetColor("_BaseColor", shirtColor);
            if (shirtMat.HasProperty("_Smoothness")) shirtMat.SetFloat("_Smoothness", 0.35f);
            AssetDatabase.CreateAsset(shirtMat, MatPath);
        }

        // Collar trim material
        Material trimMat = AssetDatabase.LoadAssetAtPath<Material>(TrimPath);
        if (trimMat == null)
        {
            trimMat = new Material(shader);
            trimMat.color = Color.white;
            if (trimMat.HasProperty("_BaseColor")) trimMat.SetColor("_BaseColor", Color.white);
            if (trimMat.HasProperty("_Smoothness")) trimMat.SetFloat("_Smoothness", 0.4f);
            AssetDatabase.CreateAsset(trimMat, TrimPath);
        }

        GameObject root = new GameObject("TShirtCoin");

        // 1. Torso
        GameObject torso = GameObject.CreatePrimitive(PrimitiveType.Cube);
        torso.name = "Torso";
        torso.transform.SetParent(root.transform, false);
        torso.transform.localPosition = new Vector3(0f, 0f, 0f);
        torso.transform.localScale = new Vector3(0.55f, 0.7f, 0.16f);
        torso.GetComponent<Renderer>().sharedMaterial = shirtMat;
        Object.DestroyImmediate(torso.GetComponent<Collider>());

        // 2. Left Sleeve
        GameObject leftSleeve = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leftSleeve.name = "LeftSleeve";
        leftSleeve.transform.SetParent(root.transform, false);
        leftSleeve.transform.localPosition = new Vector3(-0.38f, 0.18f, 0f);
        leftSleeve.transform.localRotation = Quaternion.Euler(0f, 0f, 28f);
        leftSleeve.transform.localScale = new Vector3(0.32f, 0.24f, 0.15f);
        leftSleeve.GetComponent<Renderer>().sharedMaterial = shirtMat;
        Object.DestroyImmediate(leftSleeve.GetComponent<Collider>());

        // 3. Right Sleeve
        GameObject rightSleeve = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rightSleeve.name = "RightSleeve";
        rightSleeve.transform.SetParent(root.transform, false);
        rightSleeve.transform.localPosition = new Vector3(0.38f, 0.18f, 0f);
        rightSleeve.transform.localRotation = Quaternion.Euler(0f, 0f, -28f);
        rightSleeve.transform.localScale = new Vector3(0.32f, 0.24f, 0.15f);
        rightSleeve.GetComponent<Renderer>().sharedMaterial = shirtMat;
        Object.DestroyImmediate(rightSleeve.GetComponent<Collider>());

        // 4. Collar ring
        GameObject collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        collar.name = "Collar";
        collar.transform.SetParent(root.transform, false);
        collar.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        collar.transform.localScale = new Vector3(0.24f, 0.04f, 0.17f);
        collar.GetComponent<Renderer>().sharedMaterial = trimMat;
        Object.DestroyImmediate(collar.GetComponent<Collider>());

        // Trigger collider on root
        SphereCollider col = root.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 0.65f;

        // Reuse the spinning/floating CoinCollectible script
        root.AddComponent<CoinCollectible>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Selection.activeObject = prefab;
        Debug.Log("Created T-Shirt Coin prefab at " + PrefabPath);
        return prefab;
    }

    [MenuItem("WireGhost/Coins/Spawn Row of 5 T-Shirts")]
    public static void SpawnRow()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) prefab = CreatePrefab();

        GameObject parent = new GameObject("TShirtCoinRow");
        Vector3 origin = Vector3.zero;
        var player = GameObject.FindWithTag("Player");
        if (player != null)
            origin = player.transform.position + player.transform.forward * 6f + Vector3.up * 1.1f;

        parent.transform.position = origin;
        for (int i = 0; i < 5; i++)
        {
            GameObject item = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
            item.transform.localPosition = new Vector3(0f, 0f, i * 2.2f);
        }

        Selection.activeGameObject = parent;
        Undo.RegisterCreatedObjectUndo(parent, "Spawn T-Shirt Coin Row");
    }
}
#endif
