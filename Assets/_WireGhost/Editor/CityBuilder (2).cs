#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

// Wire Ghost > Build City
// Builds the city INSIDE the Segment prefab, so every streamed segment brings its own city.
// LEFT  : buildings lower than the player's roof, billboards on their roofs
// RIGHT : street, corniche wall, sand and sea far below
public class CityBuilder : EditorWindow
{
    bool autoDetect = true;
    float roofTopY = 0.7f;
    float roofCenterX = 0f;
    float roofHalfWidth = 4.5f;
    float segmentLengthFallback = 217f;

    int seed = 7;
    float streetDrop = 25f;
    float minLower = 3f;
    float maxLower = 9f;
    float alleyGap = 8f;

    float billboardChance = 0.85f;
    float doctorEvery = 4f;
    float billboardScale = 4f;
    float billboardYaw = -45f;
    float billboardYOffset = 0f;

    [MenuItem("Wire Ghost/Build City")]
    static void Open() { GetWindow<CityBuilder>("Build City"); }

    void OnGUI()
    {
        autoDetect = EditorGUILayout.Toggle("Auto-detect roof", autoDetect);
        if (!autoDetect)
        {
            roofTopY = EditorGUILayout.FloatField("Roof top Y", roofTopY);
            roofCenterX = EditorGUILayout.FloatField("Roof center X", roofCenterX);
            roofHalfWidth = EditorGUILayout.FloatField("Roof half width", roofHalfWidth);
        }
        segmentLengthFallback = EditorGUILayout.FloatField("Length if no Endpoint", segmentLengthFallback);
        seed = EditorGUILayout.IntField("Random seed", seed);
        streetDrop = EditorGUILayout.FloatField("Street below roof by", streetDrop);
        minLower = EditorGUILayout.FloatField("Left bldg lower (min)", minLower);
        maxLower = EditorGUILayout.FloatField("Left bldg lower (max)", maxLower);
        alleyGap = EditorGUILayout.FloatField("Gap to left buildings", alleyGap);
        GUILayout.Space(4);
        billboardChance = EditorGUILayout.Slider("Billboard chance", billboardChance, 0f, 1f);
        doctorEvery = EditorGUILayout.FloatField("Doctor every Nth", doctorEvery);
        billboardScale = EditorGUILayout.FloatField("Billboard scale", billboardScale);
        billboardYaw = EditorGUILayout.FloatField("Billboard Y rotation", billboardYaw);
        billboardYOffset = EditorGUILayout.FloatField("Billboard Y offset", billboardYOffset);
        GUILayout.Space(8);
        if (GUILayout.Button("Build / Rebuild City", GUILayout.Height(32))) Build();
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    void Build()
    {
        GameObject seg = GameObject.Find("Segment");
        if (seg == null)
        {
            Debug.LogWarning("Wire Ghost: no object called 'Segment' in the scene. Open Level1 (stop Play mode) and try again.");
            return;
        }

        // remove the old static City from the scene root
        foreach (GameObject go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == "City") DestroyImmediate(go);

        GameObject inst = PrefabUtility.GetOutermostPrefabInstanceRoot(seg);
        if (inst != null)
        {
            GameObject src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(inst);
            string path = AssetDatabase.GetAssetPath(src);
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform segRoot = (inst == seg) ? contents.transform : FindDeep(contents.transform, "Segment");
                if (segRoot == null) segRoot = contents.transform;
                BuildAt(segRoot);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            Debug.Log("Wire Ghost: city saved INTO the prefab at " + path + " (every new segment will have it).");
        }
        else
        {
            BuildAt(seg.transform);
            Debug.Log("Wire Ghost: Segment is not a prefab, city built under the scene Segment only.");
        }
    }

    bool Detect(Transform seg)
    {
        float minTop = float.MaxValue;
        Bounds all = new Bounds();
        bool any = false;
        foreach (string n in new[] { "RoofA", "RoofB" })
        {
            Transform t = FindDeep(seg, n);
            if (t == null) continue;
            Bounds b = new Bounds();
            bool has = false;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
            {
                if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            }
            if (!has) continue;
            minTop = Mathf.Min(minTop, b.max.y);
            if (!any) { all = b; any = true; } else all.Encapsulate(b);
        }
        if (!any) return false;
        roofTopY = minTop;
        roofCenterX = all.center.x;
        roofHalfWidth = Mathf.Clamp(all.extents.x, 3f, 15f);
        return true;
    }

    Material MakeMat(string name, Color c, float smooth = 0.1f)
    {
        string dir = "Assets/materials";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets", "materials");
        string path = dir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent);
        g.transform.position = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }

    GameObject Slab(string name, Transform parent, float xMin, float xMax, float y, float thick, float zMid, float len, Material mat)
    {
        return Box(name, parent, new Vector3((xMin + xMax) * 0.5f, y - thick * 0.5f, zMid),
                   new Vector3(Mathf.Abs(xMax - xMin), thick, len), mat);
    }

    GameObject SpawnBillboard(GameObject prefab, Transform parent, Vector3 pos)
    {
        GameObject b = Instantiate(prefab);
        b.name = prefab.name;
        b.transform.SetParent(parent);
        b.transform.position = pos;
        b.transform.rotation = Quaternion.Euler(0f, billboardYaw, 0f);
        b.transform.localScale = Vector3.one * billboardScale;
        foreach (var mb in b.GetComponentsInChildren<MonoBehaviour>())
            if (mb != null && mb.GetType().Name == "Obstacle") DestroyImmediate(mb);
        foreach (var col in b.GetComponentsInChildren<Collider>())
            DestroyImmediate(col);
        return b;
    }

    void BuildAt(Transform segRoot)
    {
        if (autoDetect && !Detect(segRoot))
        {
            Debug.LogWarning("Wire Ghost: RoofA/RoofB not found under Segment. Turn off Auto-detect and type the values.");
            return;
        }

        // remove the old City under the segment
        Transform oldCity = FindDeep(segRoot, "City");
        if (oldCity != null) DestroyImmediate(oldCity.gameObject);

        GameObject root = new GameObject("City");
        root.transform.SetParent(segRoot);
        root.transform.position = segRoot.position;
        root.transform.rotation = Quaternion.identity;
        Random.InitState(seed);

        Color[] wallColors = {
            new Color(0.86f, 0.78f, 0.63f), new Color(0.80f, 0.72f, 0.60f),
            new Color(0.90f, 0.86f, 0.78f), new Color(0.72f, 0.62f, 0.52f),
            new Color(0.78f, 0.80f, 0.82f)
        };
        List<Material> walls = new List<Material>();
        for (int i = 0; i < wallColors.Length; i++) walls.Add(MakeMat("City_Wall_" + i, wallColors[i]));
        Material roofMat = MakeMat("City_Roof", new Color(0.35f, 0.35f, 0.37f));
        Material windowMat = MakeMat("City_Window", new Color(0.20f, 0.28f, 0.38f), 0.6f);
        Material sidewalkMat = MakeMat("City_Sidewalk", new Color(0.62f, 0.62f, 0.60f));
        Material coastRoadMat = MakeMat("City_CoastRoad", new Color(0.18f, 0.18f, 0.20f));
        Material lineMat = MakeMat("City_RoadLine", new Color(0.9f, 0.9f, 0.9f));
        Material wallStone = MakeMat("City_CornicheWall", new Color(0.75f, 0.70f, 0.60f));
        Material seaMat = MakeMat("City_Sea", new Color(0.05f, 0.35f, 0.55f), 0.9f);
        Material sandMat = MakeMat("City_Sand", new Color(0.85f, 0.77f, 0.55f));

        GameObject[] ads = Resources.LoadAll<GameObject>("Obstacles/Billboards");
        GameObject[] doctors = Resources.LoadAll<GameObject>("Obstacles/Doctor");

        float streetY = roofTopY - streetDrop;
        float zStart = segRoot.position.z;
        Transform endpoint = FindDeep(segRoot, "Endpoint");
        float zEnd = endpoint != null ? endpoint.position.z : zStart + segmentLengthFallback;
        float zMid = (zStart + zEnd) * 0.5f, len = zEnd - zStart;
        float cx = roofCenterX, hw = roofHalfWidth;

        // ===== the player's building (under the roof) =====
        Transform mine = new GameObject("PlayerBuilding").transform;
        mine.SetParent(root.transform);
        float bodyTop = roofTopY - 0.08f;
        float bodyH = bodyTop - streetY;
        Box("Body", mine, new Vector3(cx, streetY + bodyH * 0.5f, zMid), new Vector3(hw * 2f, bodyH, len), walls[2]);
        for (float wy = streetY + 3f; wy < bodyTop - 2f; wy += 4f)
        {
            Box("WindowsL", mine, new Vector3(cx - hw - 0.02f, wy, zMid), new Vector3(0.1f, 1.6f, len - 2f), windowMat);
            Box("WindowsR", mine, new Vector3(cx + hw + 0.02f, wy, zMid), new Vector3(0.1f, 1.6f, len - 2f), windowMat);
        }

        // ===== LEFT : lower buildings + billboards =====
        Transform leftT = new GameObject("LeftSide_Buildings").transform;
        leftT.SetParent(root.transform);

        float nearX = cx - hw - alleyGap;
        Slab("AlleyFloor", leftT, nearX, cx - hw, streetY, 0.2f, zMid, len, coastRoadMat);
        Slab("LeftBackGround", leftT, nearX - 300f, nearX, streetY, 0.2f, zMid, len, sidewalkMat);

        float z = zStart;
        int adCount = 0;
        while (z < zEnd - 4f)
        {
            float w = Random.Range(12f, 20f);
            if (z + w > zEnd) w = zEnd - z;
            float d = Random.Range(14f, 20f);
            float topY = roofTopY - Random.Range(minLower, maxLower);
            float h = topY - streetY;
            float bx = nearX - d * 0.5f;
            float bz = z + w * 0.5f;

            Material wm = walls[Random.Range(0, walls.Count)];
            Box("Building", leftT, new Vector3(bx, streetY + h * 0.5f, bz), new Vector3(d, h, w - 0.6f), wm);
            Box("Roof", leftT, new Vector3(bx, topY + 0.15f, bz), new Vector3(d + 0.4f, 0.3f, w - 0.2f), roofMat);

            for (float wy = streetY + 3f; wy < topY - 1.5f; wy += 4f)
                Box("Windows", leftT, new Vector3(nearX + 0.02f, wy, bz), new Vector3(0.1f, 1.6f, Mathf.Max(1f, w - 3f)), windowMat);

            if (w >= 10f && Random.value < billboardChance)
            {
                adCount++;
                GameObject prefab = null;
                bool useDoctor = doctors.Length > 0 && (adCount % Mathf.Max(1, (int)doctorEvery) == 0);
                if (useDoctor) prefab = doctors[Random.Range(0, doctors.Length)];
                else if (ads.Length > 0) prefab = ads[Random.Range(0, ads.Length)];
                else if (doctors.Length > 0) prefab = doctors[Random.Range(0, doctors.Length)];

                if (prefab != null)
                    SpawnBillboard(prefab, leftT, new Vector3(nearX - 2.5f, topY + 0.3f + billboardYOffset, bz));
            }
            z += w + Random.Range(0f, 1f);
        }

        // ===== RIGHT : street, corniche wall, sand, sea (all low) =====
        Transform rightT = new GameObject("RightSide_Corniche").transform;
        rightT.SetParent(root.transform);

        float x = cx + hw;
        float swW = 3f;
        Slab("Sidewalk_Right", rightT, x, x + swW, streetY, 0.2f, zMid, len, sidewalkMat);
        x += swW;

        float roadW = 14f;
        Slab("CoastRoad", rightT, x, x + roadW, streetY, 0.2f, zMid, len, coastRoadMat);
        for (float lz = zStart + 2f; lz < zEnd - 2f; lz += 8f)
            Box("RoadLine", rightT, new Vector3(x + roadW * 0.5f, streetY + 0.03f, lz), new Vector3(0.25f, 0.02f, 4f), lineMat);
        x += roadW;

        float promW = 4f;
        Slab("Promenade", rightT, x, x + promW, streetY, 0.2f, zMid, len, sidewalkMat);
        x += promW;

        Box("CornicheWall", rightT, new Vector3(x + 0.4f, streetY + 0.6f, zMid), new Vector3(0.8f, 1.2f, len), wallStone);
        for (float pz = zStart + 3f; pz < zEnd - 2f; pz += 6f)
            Box("Post", rightT, new Vector3(x + 0.4f, streetY + 1.6f, pz), new Vector3(0.25f, 0.8f, 0.25f), wallStone);
        x += 0.8f;

        float sandW = 12f;
        Slab("Sand", rightT, x, x + sandW, streetY - 0.3f, 0.2f, zMid, len, sandMat);
        x += sandW;

        float seaW = 800f;
        Slab("Sea", rightT, x, x + seaW, streetY - 0.8f, 0.3f, zMid, len, seaMat);

        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.75f, 0.85f, 0.95f);
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 150f;
        RenderSettings.fogEndDistance = 600f;

        AssetDatabase.SaveAssets();
        Debug.Log("Wire Ghost: city built. roofTopY=" + roofTopY + " centerX=" + roofCenterX +
                  " halfWidth=" + roofHalfWidth + " z=" + zStart + ".." + zEnd +
                  " | billboards: " + adCount + " (ads: " + ads.Length + ", doctor: " + doctors.Length + ")");
    }
}
#endif