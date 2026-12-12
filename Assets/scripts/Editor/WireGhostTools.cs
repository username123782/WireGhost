using UnityEditor;
using UnityEngine;

// Menu: Wire Ghost > Build Obstacle Prefabs
// Builds the satellite dish and one billboard per texture found in Assets/textures/billboards
public static class WireGhostTools
{
    const string BillboardTextures = "Assets/textures/billboards";

    [MenuItem("Wire Ghost/Build Obstacle Prefabs")]
    public static void BuildAll()
    {
        EnsureFolder("Assets/Resources");
        EnsureFolder("Assets/Resources/Obstacles");
        EnsureFolder("Assets/Resources/Obstacles/Dishes");
        EnsureFolder("Assets/Resources/Obstacles/Billboards");
        EnsureFolder("Assets/Resources/Obstacles/Doctor");

        BuildDish();
        int boards = BuildBillboards();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Wire Ghost: built 1 dish + " + boards + " billboards (Assets/Resources/Obstacles)");
    }

    // ---------- Dish ----------
    static void BuildDish()
    {
        Material white = MakeLit("Dish_White", new Color(0.93f, 0.93f, 0.93f));
        Material metal = MakeLit("Dish_Metal", new Color(0.55f, 0.57f, 0.60f));
        Material dark = MakeLit("Dish_LNB", new Color(0.12f, 0.12f, 0.14f));

        GameObject root = new GameObject("Dish");

        // bolted base + mast
        Part(PrimitiveType.Cylinder, "BasePlate", root.transform, new Vector3(0f, 0.03f, 0f), Vector3.zero, new Vector3(0.6f, 0.03f, 0.6f), metal);
        Part(PrimitiveType.Cylinder, "Mast", root.transform, new Vector3(0f, 0.55f, 0.05f), Vector3.zero, new Vector3(0.09f, 0.55f, 0.09f), metal);

        // oval reflector, tilted up toward the sky / the player
        Part(PrimitiveType.Sphere, "Reflector", root.transform, new Vector3(0f, 1.25f, 0.05f), new Vector3(25f, 0f, 0f), new Vector3(1.0f, 1.25f, 0.2f), white);

        // arm + LNB at the focal point
        Part(PrimitiveType.Cylinder, "Arm", root.transform, new Vector3(0f, 1.14f, -0.44f), new Vector3(-27f, 0f, 0f), new Vector3(0.035f, 0.505f, 0.035f), metal);
        Part(PrimitiveType.Cylinder, "LNB", root.transform, new Vector3(0f, 1.59f, -0.67f), new Vector3(-65f, 0f, 0f), new Vector3(0.12f, 0.08f, 0.12f), dark);

        // trigger that hurts the player
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 0.9f, -0.1f);
        box.size = new Vector3(1.1f, 1.8f, 1.0f);
        root.AddComponent<Obstacle>();

        // total height ~1.3 m so the player can jump over it
        root.transform.localScale = Vector3.one * 0.7f;

        PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/Obstacles/Dishes/Dish.prefab");
        Object.DestroyImmediate(root);
    }

    // ---------- Billboards ----------
    static int BuildBillboards()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { BillboardTextures });
        if (guids.Length == 0)
        {
            Debug.LogWarning("No textures found in " + BillboardTextures + " - copy the billboard PNGs there first.");
            return 0;
        }

        Material frameMat = MakeLit("Billboard_Frame", new Color(0.16f, 0.17f, 0.20f));
        Material poleMat = MakeLit("Billboard_Pole", new Color(0.45f, 0.47f, 0.50f));
        int count = 0;

        foreach (string guid in guids)
        {
            string texPath = AssetDatabase.GUIDToAssetPath(guid);
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            string texName = System.IO.Path.GetFileNameWithoutExtension(texPath);
            bool isDoctor = texName.ToLower().StartsWith("doctor");

            Material adMat = MakeTexturedUnlit("Ad_" + texName, tex);
            GameObject root = new GameObject("Billboard_" + texName);

            // board: 3 m x 1.5 m, bottom edge ~1.3 m above the roof (slide under it, or change lane)
            Part(PrimitiveType.Cube, "Frame", root.transform, new Vector3(0f, 2.1f, 0.05f), Vector3.zero, new Vector3(3.15f, 1.65f, 0.1f), frameMat);
            Part(PrimitiveType.Quad, "Face", root.transform, new Vector3(0f, 2.1f, -0.02f), Vector3.zero, new Vector3(3.0f, 1.5f, 1f), adMat);
            Part(PrimitiveType.Cylinder, "PoleL", root.transform, new Vector3(-1.3f, 1.4f, 0.15f), Vector3.zero, new Vector3(0.1f, 1.4f, 0.1f), poleMat);
            Part(PrimitiveType.Cylinder, "PoleR", root.transform, new Vector3(1.3f, 1.4f, 0.15f), Vector3.zero, new Vector3(0.1f, 1.4f, 0.1f), poleMat);

            BoxCollider box = root.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 2.1f, 0.05f);
            box.size = new Vector3(3.15f, 1.65f, 0.6f);
            root.AddComponent<Obstacle>();

            string folder = isDoctor ? "Assets/Resources/Obstacles/Doctor/" : "Assets/Resources/Obstacles/Billboards/";
            PrefabUtility.SaveAsPrefabAsset(root, folder + root.name + ".prefab");
            Object.DestroyImmediate(root);
            count++;
        }
        return count;
    }

    // ---------- helpers ----------
    static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static Shader FindShader(params string[] names)
    {
        foreach (string n in names)
        {
            Shader s = Shader.Find(n);
            if (s != null) return s;
        }
        return null;
    }

    static Material MakeLit(string assetName, Color color)
    {
        string path = "Assets/materials/" + assetName + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(FindShader("Universal Render Pipeline/Lit", "Standard"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = color;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material MakeTexturedUnlit(string assetName, Texture2D tex)
    {
        string path = "Assets/materials/" + assetName + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(FindShader("Universal Render Pipeline/Unlit", "Unlit/Texture"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.mainTexture = tex;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        string name = path.Substring(slash + 1);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
