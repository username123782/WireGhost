using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BuildCP1Dressing
{
    private const float StartZ = -20f;
    private const float EndZ = 210f;
    private const string MatFolder = "Assets/_WireGhost/Materials";

    [MenuItem("WireGhost/CP1/Build Spider-Man Style Alex View")]
    public static void BuildAlexView()
    {
        var section = GameObject.Find("CP1_Section");
        if (section == null)
        {
            Debug.LogError("[CP1] Could not find 'CP1_Section' in the active scene.");
            return;
        }

        string[] oldGroups = { "Dressing", "LeftBuildings", "HorizonTowers", "RightCoast", "LeftBillboards", "RoofVisual", "LaneWalls" };
        foreach (var g in oldGroups)
        {
            var found = section.transform.Find(g);
            if (found != null) Object.DestroyImmediate(found.gameObject);
        }

        var leftParent      = CreateGroup("LeftBuildings", section.transform);
        var billboardParent = CreateGroup("LeftBillboards", section.transform);
        var horizonParent   = CreateGroup("HorizonTowers", section.transform);
        var coastParent     = CreateGroup("RightCoast", section.transform);
        var laneWallsParent = CreateGroup("LaneWalls", section.transform);

        // Restore playable Roof mesh with dusty sandstone/concrete color
        Material roofMat = GetOrFixOpaqueUrpMat("Building_AlexRoof.mat", new Color(0.62f, 0.56f, 0.47f, 1f));
        roofMat.SetFloat("_Smoothness", 0.12f);

        float roofTopY = 0f;
        float roofMinX = -4.5f;
        float roofMaxX = 4.5f;
        float roofMinZ = StartZ;
        float roofMaxZ = EndZ;

        var roofObj = section.transform.Find("Roof");
        if (roofObj != null)
        {
            foreach (var r in roofObj.GetComponentsInChildren<Renderer>())
            {
                r.enabled = true;
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                    mats[m] = roofMat;
                r.sharedMaterials = mats;
            }

            Bounds rb = GetBounds(roofObj.gameObject);
            roofTopY = rb.max.y;
            roofMinX = rb.min.x;
            roofMaxX = rb.max.x;
            roofMinZ = rb.min.z;
            roofMaxZ = rb.max.z;
        }

        // Dusty outer parapet walls only (NO yellow divider lines between lanes)
        float roofLength = roofMaxZ - roofMinZ;
        float roofCenterZ = (roofMinZ + roofMaxZ) * 0.5f;
        Material wallMat = GetOrFixOpaqueUrpMat("Lane_ParapetWall.mat", new Color(0.50f, 0.45f, 0.38f, 1f));

        CreateBar("Left_Parapet",  new Vector3(roofMinX + 0.18f, roofTopY + 0.35f, roofCenterZ), new Vector3(0.35f, 0.70f, roofLength), wallMat, laneWallsParent.transform);
        CreateBar("Right_Parapet", new Vector3(roofMaxX - 0.18f, roofTopY + 0.35f, roofCenterZ), new Vector3(0.35f, 0.70f, roofLength), wallMat, laneWallsParent.transform);

        // Detailed Buildings Models pack (original materials/textures preserved)
        string[] leftBuildings =
        {
            "Assets/Buildings Models/Prefabs/SM_Building1.prefab",
            "Assets/Buildings Models/Prefabs/SM_Building2.prefab",
            "Assets/Buildings Models/Prefabs/SM_building5.prefab",
            "Assets/Buildings Models/Prefabs/SM_building6.prefab"
        };

        string[] horizonBuildings =
        {
            "Assets/Buildings Models/Prefabs/SM_Building1.prefab",
            "Assets/Buildings Models/Prefabs/SM_Building2.prefab",
            "Assets/Buildings Models/Prefabs/SM_building5.prefab",
            "Assets/Buildings Models/Prefabs/SM_building6.prefab",
            "Assets/Buildings Models/Prefabs/tvtower.prefab"
        };

        float groundY = -12f;

        // 1. LEFT VIEW — Front row rooftops snapped near your playable roof level
        PlacePackedRowZ(
            leftBuildings,
            leftParent.transform,
            targetFrontFaceX: roofMinX - 3.5f,
            groundY: groundY,
            snapTopY: true,
            targetTopY: roofTopY + 1.0f,
            startZ: StartZ,
            endZ: EndZ + 35f,
            alleyGap: 0f,
            scale: 1.12f,
            yaw: 90f,
            seedOffset: 0);

        // 1b. LEFT VIEW — Taller back row behind front row for skyline depth
        PlacePackedRowZ(
            leftBuildings,
            leftParent.transform,
            targetFrontFaceX: roofMinX - 19f,
            groundY: groundY,
            snapTopY: false,
            targetTopY: 0f,
            startZ: StartZ,
            endZ: EndZ + 55f,
            alleyGap: -0.5f,
            scale: 1.6f,
            yaw: 90f,
            seedOffset: 2);

        // 1c. BILLBOARDS — Loads prefabs from any "doctor" folder first, then ithappy billboards
        var doctorList = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string lower = p.ToLowerInvariant();
            if ((lower.Contains("/doctor") || lower.Contains("doctor") || lower.Contains("/doc") || lower.Contains("clinic") || lower.Contains("pharma"))
                && !lower.Contains("_wireghost"))
            {
                doctorList.Add(p);
            }
        }

        string[] ithappyBillboards =
        {
            "Assets/ithappy/Cartoon_City_Free/Prefabs/Billboards/Billboard_2x1_03.prefab",
            "Assets/ithappy/Cartoon_City_Free/Prefabs/Billboards/Billboard_2x1_05.prefab",
            "Assets/ithappy/Cartoon_City_Free/Prefabs/Billboards/Billboard_4x1_03.prefab",
            "Assets/ithappy/Cartoon_City_Free/Prefabs/Billboards/Billboard_4x1_03_Line.prefab",
            "Assets/ithappy/Cartoon_City_Free/Prefabs/Billboards/Billboard_4x1_04.prefab",
            "Assets/ithappy/Cartoon_City_Free/Prefabs/Billboards/Billboard_4x1_04_Line.prefab",
            "Assets/ithappy/Cartoon_City_Free/Prefabs/Billboards/Signboard_01.prefab"
        };

        var billboardPool = new List<string>();
        billboardPool.AddRange(doctorList);
        billboardPool.AddRange(ithappyBillboards);

                int bbIdx = 0;
        for (int bIdx = 0; bIdx < leftParent.transform.childCount; bIdx++)
        {
            Transform bldg = leftParent.transform.GetChild(bIdx);
            Bounds bldgBounds = GetBounds(bldg.gameObject);

            // Only front-row left buildings
            if (bldgBounds.max.x < roofMinX - 9f) continue;

            string bbPath = billboardPool[bbIdx % billboardPool.Count];
            string lowerPath = bbPath.ToLowerInvariant();
            bool isDoctor = lowerPath.Contains("/doc/") || lowerPath.Contains("\\doc\\");

            // Flip ONLY doctor billboards 180 degrees; keep the rest as they are (0f)
            float bbYaw = isDoctor ? 180f : 0f;

            // Place right at the building's actual inner edge before the lane
            Vector3 roofPos = new Vector3(
                bldgBounds.max.x - 1.0f,
                bldgBounds.max.y,
                bldgBounds.center.z);

            var bb = SpawnPrefab(
                bbPath,
                roofPos,
                Quaternion.Euler(0f, bbYaw, 0f),
                Vector3.one * 2.1f,
                billboardParent.transform);

            if (bb != null)
            {
                foreach (var col in bb.GetComponentsInChildren<Collider>())
                    Object.DestroyImmediate(col);

                Bounds bbBounds = GetBounds(bb);
                // Hard clamp outside left lane using the building's edge & lane boundary
                float clampX = Mathf.Min(bldgBounds.max.x, roofMinX - 0.8f);
                if (bbBounds.max.x > clampX)
                {
                    bb.transform.position += Vector3.left * (bbBounds.max.x - clampX);
                }

                // Sink 0.15m into the rooftop so billboards NEVER float in the air
                                // Fix black billboards by switching their material to URP/Unlit while keeping their texture
                foreach (var rend in bb.GetComponentsInChildren<Renderer>())
                {
                    var mats = rend.sharedMaterials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        var oldMat = mats[m];
                        if (oldMat == null) continue;
                        Texture tex = oldMat.HasProperty("_BaseMap") ? oldMat.GetTexture("_BaseMap") : null;
                        if (tex == null && oldMat.HasProperty("_MainTex")) tex = oldMat.GetTexture("_MainTex");
                        if (tex != null)
                        {
                            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
                            if (unlit != null)
                            {
                                oldMat.shader = unlit;
                                oldMat.SetTexture("_BaseMap", tex);
                                oldMat.SetColor("_BaseColor", Color.white);
                                EditorUtility.SetDirty(oldMat);
                            }
                        }
                    }
                }

                // Anchor firmly onto the solid flat roof below any thin parapet/spire
                float targetRoofY = bldgBounds.max.y - (bldgBounds.size.y * 0.14f);
                GroundToY(bb, targetRoofY);
            }
            bbIdx++;
        }

        // 2. CENTER HORIZON VIEW — Stopped at X=12f so road & sea on right stay open
        PlacePackedHorizonX(
            horizonBuildings,
            horizonParent.transform,
            zPos: EndZ + 32f,
            groundY: groundY,
            startX: -52f,
            endX: 12f,
            gap: 2.0f,
            scale: 1.45f,
            seedOffset: 0);

        PlacePackedHorizonX(
            horizonBuildings,
            horizonParent.transform,
            zPos: EndZ + 66f,
            groundY: groundY,
            startX: -65f,
            endX: 14f,
            gap: 1.5f,
            scale: 1.9f,
            seedOffset: 2);

        // 3. RIGHT VIEW — Seamless Corniche road strip + open Mediterranean sea
        string roadPrefab = "Assets/ithappy/Cartoon_City_Free/Prefabs/Roads/road_001.prefab";
        float roadY = -10f;
        float roadX = 22f;
        float roadLength = 20f;

        var firstRoad = SpawnPrefab(roadPrefab, new Vector3(roadX, roadY, StartZ), Quaternion.identity, Vector3.one, coastParent.transform);
        if (firstRoad != null)
        {
            Bounds rb = GetBounds(firstRoad);
            roadLength = Mathf.Max(1f, rb.size.z);
            firstRoad.transform.position += Vector3.up * (roadY - rb.min.y);

            for (float z = StartZ + roadLength; z <= EndZ + 120f; z += roadLength)
            {
                var tile = SpawnPrefab(roadPrefab, new Vector3(roadX, roadY, z), Quaternion.identity, Vector3.one, coastParent.transform);
                GroundToY(tile, roadY);
            }
        }

        var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
        sea.name = "Alexandria_Sea";
        sea.transform.SetParent(coastParent.transform, false);
        sea.transform.position = new Vector3(140f, roadY - 0.6f, 120f);
        sea.transform.localScale = new Vector3(28f, 1f, 46f);

        var seaCol = sea.GetComponent<Collider>();
        if (seaCol != null) Object.DestroyImmediate(seaCol);

        var seaMat = GetOrFixOpaqueUrpMat("Alexandria_Sea.mat", new Color(0.06f, 0.36f, 0.62f, 1f));
        seaMat.SetFloat("_Smoothness", 0.78f);
        sea.GetComponent<Renderer>().sharedMaterial = seaMat;

        // 4. CAMERA FRAMING
        var cam = Camera.main;
        if (cam != null)
        {
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 450f;
            cam.fieldOfView = 58f;
            Vector3 rot = cam.transform.eulerAngles;
            cam.transform.eulerAngles = new Vector3(11f, rot.y, rot.z);
            EditorUtility.SetDirty(cam);
        }

        UseSpawnerBillboards.RemoveStaticBillboards();
        EditorSceneManager.MarkSceneDirty(section.scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[CP1] Built! Doctor billboards found: {doctorList.Count}, yellow lane lines removed, billboards nearer & larger (2.1x).");
    }

    private static void CreateBar(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent)
    {
        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.name = name;
        bar.transform.SetParent(parent, false);
        bar.transform.position = pos;
        bar.transform.localScale = scale;
        bar.GetComponent<Renderer>().sharedMaterial = mat;

        var col = bar.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
    }

    private static void PlacePackedRowZ(
        string[] prefabs,
        Transform parent,
        float targetFrontFaceX,
        float groundY,
        bool snapTopY,
        float targetTopY,
        float startZ,
        float endZ,
        float alleyGap,
        float scale,
        float yaw,
        int seedOffset)
    {
        float cursorZ = startZ;
        int idx = seedOffset;
        int safety = 0;

        while (cursorZ < endZ && safety < 120)
        {
            string path = prefabs[idx % prefabs.Length];
            var inst = SpawnPrefab(path, new Vector3(targetFrontFaceX - 12f, groundY, cursorZ), Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, parent);
            if (inst != null)
            {
                if (snapTopY)
                {
                    Bounds bTop = GetBounds(inst);
                    float step = (idx % 3 - 1) * 1.1f;
                    inst.transform.position += Vector3.up * ((targetTopY + step) - bTop.max.y);
                }
                else
                {
                    GroundToY(inst, groundY);
                }

                Bounds b = GetBounds(inst);
                float depthZ = Mathf.Max(4f, b.size.z);

                float shiftZ = cursorZ - b.min.z;
                float shiftX = targetFrontFaceX - b.max.x;
                inst.transform.position += new Vector3(shiftX, 0f, shiftZ);

                cursorZ += depthZ + alleyGap;
            }
            else
            {
                cursorZ += 16f;
            }
            idx++;
            safety++;
        }
    }

    private static void PlacePackedHorizonX(
        string[] prefabs,
        Transform parent,
        float zPos,
        float groundY,
        float startX,
        float endX,
        float gap,
        float scale,
        int seedOffset)
    {
        float cursorX = startX;
        int idx = seedOffset;
        int safety = 0;

        while (cursorX < endX && safety < 60)
        {
            string path = prefabs[idx % prefabs.Length];
            var inst = SpawnPrefab(path, new Vector3(cursorX, groundY, zPos), Quaternion.Euler(0f, 180f, 0f), Vector3.one * scale, parent);
            if (inst != null)
            {
                GroundToY(inst, groundY);
                Bounds b = GetBounds(inst);
                float widthX = Mathf.Max(6f, b.size.x);

                if (cursorX + widthX > endX)
                {
                    Object.DestroyImmediate(inst);
                    break;
                }

                float shiftX = cursorX - b.min.x;
                inst.transform.position += new Vector3(shiftX, 0f, 0f);

                cursorX += widthX + gap;
            }
            else
            {
                cursorX += 18f;
            }
            idx++;
            safety++;
        }
    }

    private static GameObject CreateGroup(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }

    private static GameObject SpawnPrefab(string path, Vector3 pos, Quaternion rot, Vector3 scale, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning($"[CP1] Missing prefab skipped: {path}");
            return null;
        }

        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        inst.transform.position = pos;
        inst.transform.rotation = rot;
        inst.transform.localScale = scale;
        return inst;
    }

    private static Bounds GetBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }

    private static void GroundToY(GameObject go, float targetY)
    {
        if (go == null) return;
        Bounds b = GetBounds(go);
        go.transform.position += Vector3.up * (targetY - b.min.y);
    }

    private static Material GetOrFixOpaqueUrpMat(string fileName, Color color)
    {
        if (!AssetDatabase.IsValidFolder(MatFolder))
            AssetDatabase.CreateFolder("Assets/_WireGhost", "Materials");

        string matPath = $"{MatFolder}/{fileName}";
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");

        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(urpLit);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.shader = urpLit;
        }

        mat.SetFloat("_Surface", 0f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_AlphaClip", 0f);
        mat.SetFloat("_ZWrite", 1f);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
        mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;

        mat.SetColor("_BaseColor", color);
        mat.color = color;
        mat.SetFloat("_Smoothness", 0.2f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}




