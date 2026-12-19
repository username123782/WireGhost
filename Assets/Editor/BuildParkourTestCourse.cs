using UnityEditor;
using UnityEngine;

public class BuildParkourTestCourse
{
    [MenuItem("WireGhost/Build Parkour Test Course")]
    public static void Build()
    {
        var old = GameObject.Find("ParkourTestCourse");
        if (old != null) Undo.DestroyObjectImmediate(old);

        GameObject root = new GameObject("ParkourTestCourse");
        Undo.RegisterCreatedObjectUndo(root, "Build Parkour Test Course");

        float startZ = 20f;
        var player = Object.FindFirstObjectByType<PlayerRunner>();
        if (player != null) startZ = player.transform.position.z + 18f;

        CreateBox("Vault_Box", root.transform, new Vector3(0f, 0.55f, startZ), new Vector3(2.4f, 1.1f, 0.9f), new Color(0.9f, 0.6f, 0.1f));
        CreateBox("LedgeGrab_Wall", root.transform, new Vector3(0f, 1.35f, startZ + 18f), new Vector3(6f, 2.7f, 1.2f), new Color(0.2f, 0.6f, 0.9f));
        CreateBox("Building_High", root.transform, new Vector3(0f, 1.5f, startZ + 38f), new Vector3(9f, 3f, 12f), new Color(0.35f, 0.35f, 0.4f));
        CreateBox("Building_Lower_LandRoll", root.transform, new Vector3(0f, -0.5f, startZ + 58f), new Vector3(9f, 3f, 18f), new Color(0.25f, 0.3f, 0.35f));

        Debug.Log("[WireGhost] Built ParkourTestCourse!");
    }

    static void CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position = pos;
        go.transform.localScale = scale;

        var renderer = go.GetComponent<Renderer>();
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        mat.color = color;
        renderer.sharedMaterial = mat;
    }
}
