using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// =====================================================================================
//  WireGhost > CP1 > Build Multi-Roof Chain
//
//  Builds ONE handcrafted chain of connected rooftops inside CP1_Section, using the same
//  tuned parkour zones that already work in your ParkourTraining scene:
//
//      flat start roof  (your CP1 obstacle table: barrier, slide pipe, AC units, cop)
//   -> JumpUp          slightly higher connected roof     (ParkourActionType.JumpUpOnto)
//   -> DropRoll        high roof -> jump a gap -> LOWER roof, fall-to-roll
//                                                          (GapJump + FallToRoll)
//   -> HangClimb       lower roof -> jump a gap -> HIGHER roof, free-hang climb
//                                                          (GapJump + FreehangClimb)
//   -> BarrierVault    full-width concrete barrier, auto vault (BarrierVault)
//   -> finale roof     fences, slide pipe, AC units, barriers, cop, then an exit marker
//
//  Heights go +0.9, -3.0, +2.1, 0  (net 0), so the lowest roof is 2.1 m under the start roof
//  and the "fall below y = -5 -> respawn" check in PlayerRunner is never triggered.
//
//  Re-running the tool rebuilds the chain. "Remove Multi-Roof Chain" restores your old flat roof.
//  Put this file in:  Assets/_WireGhost/Editor/
// =====================================================================================
public static partial class BuildCP1RoofChain
{
    const string ChainName = "RoofChain";
    const string PrefabFolder = "Assets/_WireGhost/Prefabs/CP1_Obstacles";
    const string MatFolder = "Assets/_WireGhost/Materials";
    const float LaneX = 2.6f;

    // ---- Layout: edit these numbers to reshape the chain ---------------------------------------
    const float StartFlatEndZ = 108f;   // z where the flat start roof ends (obstacle table lives before it)

    enum Kind { JumpUp, DropRoll, HangClimb, BarrierVault }

    struct Step
    {
        public Kind kind;
        public float approach;   // meters of roof BEFORE the edge / barrier (run-up)
        public float after;      // meters of roof AFTER the edge / barrier
        public Step(Kind k, float a, float f) { kind = k; approach = a; after = f; }
    }

    static readonly Step[] Steps =
    {
        new Step(Kind.JumpUp,       22f, 26f),
        new Step(Kind.DropRoll,     26f, 26f),
        new Step(Kind.HangClimb,    26f, 28f),
        new Step(Kind.BarrierVault, 22f, 70f),
    };

    // ---- Parkour tuning (same values as ParkourTrainingSpawner) -------------------------------
    const float DropHeight = 3f;
    const float DropGap = 11.5f;
    const float DropBoostY = 13.0f;
    const float DropFlightTime = 1.19f;

    const float HangRoofHeight = 1.5f;
    const float HangGap = 0f;
    const float HangBoostY = 9.2f;
    const float HangJumpTime = 0.45f;
    const float HangClimbDuration = 1.3f;
    const float HangForwardClearance = 1.3f;
    const float HangRunAcross = 4f;

    const float StepHeight = 0.9f;
    const float JumpUpBoostY = 9.2f;
    const float JumpUpFlightTime = 0.59f;
    const float JumpUpClearance = 0.1f;

    const float BarrierHeight = 1.0f;
    const float BarrierDepth = 0.6f;
    const float BarrierBoostY = 9.2f;
    const float BarrierFlightTime = 0.71f;
    const float BarrierClearance = 0.1f;

    const float DesignMinSpeed = 11f;
    const float DefaultDesignMaxSpeed = 24f;
    const float CapsuleRadius = 0.28f;
    const float LaunchBeforeEdge = 0.5f;
    const float ZoneLength = 0.6f;
    const float SeamOverlap = 0.5f;
    const float BottomWorldY = -44f;     // roofs reach down to here so nothing floats

    // ---- state used while building -------------------------------------------------------------
    static float roofWidth;
    static Material roofMat, concreteMat, redMat, edgeMat;
    static float barrierLaunchDist, jumpUpLaunchDist;

    // =============================================================================================
    [MenuItem("WireGhost/CP1/Build Multi-Roof Chain")]
    public static void Build()
    {
        GameObject section = GameObject.Find("CP1_Section");
        if (section == null)
        {
            Debug.LogError("[RoofChain] Could not find 'CP1_Section' in the open scene. Open your CP1 scene first.");
            return;
        }

        // Start clean (also brings the old roof back so it can be measured).
        RemoveInternal(section, false);

        // 1. Measure the existing flat roof: start z, top height, width, material.
        float startZ = -20f, topY = 0f;
        roofWidth = 9.4f;
        Material baseRoofMat = null;
        Transform oldRoof = section.transform.Find("Roof");
        if (oldRoof != null)
        {
            Renderer[] rends = oldRoof.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                startZ = b.min.z;
                topY = b.max.y;
                if (b.size.x >= 6f && b.size.x <= 14f) roofWidth = b.size.x;
                baseRoofMat = rends[0].sharedMaterial;
            }
        }

        // 2. Launch distances (identical maths to ParkourTrainingSpawner).
        PlayerRunner player = Object.FindFirstObjectByType<PlayerRunner>();
        float gravity = player != null ? Mathf.Abs(player.gravity) : 26f;
        float designMax = player != null ? Mathf.Max(DefaultDesignMaxSpeed, player.maxSpeed) : DefaultDesignMaxSpeed;
        barrierLaunchDist = LaunchDistance("Barrier", gravity, designMax, BarrierBoostY, BarrierHeight + BarrierClearance, BarrierDepth, false);
        jumpUpLaunchDist = LaunchDistance("JumpUp", gravity, designMax, JumpUpBoostY, StepHeight + JumpUpClearance, 0f, true);

        // 3. Materials.
        roofMat = baseRoofMat != null ? baseRoofMat : GetMat("RoofChain_Roof.mat", new Color(0.62f, 0.56f, 0.47f), 0.12f);
        concreteMat = GetMat("RoofChain_Concrete.mat", new Color(0.62f, 0.62f, 0.60f), 0.1f);
        redMat = GetMat("RoofChain_Red.mat", new Color(0.80f, 0.10f, 0.10f), 0.2f);
        edgeMat = GetMat("RoofChain_EdgeStrip.mat", new Color(0.95f, 0.78f, 0.12f), 0.2f);

        // 4. Hide the old flat roof, lane walls, old obstacle table and endless roof spawner.
        DeactivateOld(section);

        // 5. Create the chain root.
        GameObject root = new GameObject(ChainName);
        Undo.RegisterCreatedObjectUndo(root, "Build CP1 Roof Chain");
        root.transform.SetParent(section.transform, false);

        GameObject obstacles = new GameObject("Obstacles");
        obstacles.transform.SetParent(root.transform, false);

        GameObject barrierPrefab = LoadPrefab("CP1_VaultBarrier.prefab");
        GameObject pipePrefab = LoadPrefab("CP1_SlidePipe.prefab");
        GameObject acPrefab = LoadPrefab("CP1_ACUnit.prefab");
        GameObject fencePrefab = LoadPrefab("CP1_Fence.prefab");
        GameObject copPrefab = LoadPrefab("CP1_Cop.prefab");

        // 6. Flat start roof + your CP1 obstacle table.
        {
            GameObject st = NewStation(root.transform, "Station_00_StartRoof", startZ, topY);
            CreateRoof(st.transform, "Roof", 0f, StartFlatEndZ - startZ, 0f, false);

            Place(barrierPrefab, obstacles.transform, "Barrier_20_C", 0f, topY, 20f);
            Place(pipePrefab, obstacles.transform, "SlidePipe_40", 0f, topY, 40f);
            Place(acPrefab, obstacles.transform, "AC_58_L", -LaneX, topY, 58f);
            Place(acPrefab, obstacles.transform, "AC_58_C", 0f, topY, 58f);
            Place(barrierPrefab, obstacles.transform, "Barrier_75_L", -LaneX, topY, 75f);
            Place(barrierPrefab, obstacles.transform, "Barrier_75_R", LaneX, topY, 75f);
            Place(copPrefab, obstacles.transform, "Cop_92_C", 0f, topY, 92f);
        }

        // 7. The parkour stations.
        float curZ = StartFlatEndZ;
        float curY = topY;
        float finaleStartZ = 0f;
        float finaleY = 0f;
        float finaleEndZ = 0f;

        for (int i = 0; i < Steps.Length; i++)
        {
            Step s = Steps[i];
            GameObject st = NewStation(root.transform, "Station_" + (i + 1).ToString("00") + "_" + s.kind, curZ, curY);
            Transform t = st.transform;
            float E = s.approach;
            float length;
            float deltaY;

            switch (s.kind)
            {
                case Kind.JumpUp:
                    {
                        CreateRoof(t, "LowRoof", 0f, E, 0f, true);
                        CreateRoof(t, "HigherRoof", E, E + s.after, StepHeight, false);

                        float zs = E - jumpUpLaunchDist + CapsuleRadius;
                        ParkourZone jump = AddZone(t, "JumpUpZone", zs, zs + ZoneLength, -0.5f, 3f, ParkourActionType.JumpUpOnto, 0f, 0f);
                        jump.vaultBoostY = JumpUpBoostY;
                        jump.vaultBoostZ = 0f;
                        jump.vaultDuration = JumpUpFlightTime;

                        length = E + s.after;
                        deltaY = StepHeight;
                        break;
                    }

                case Kind.DropRoll:
                    {
                        float lowTop = -DropHeight;
                        float far = E + DropGap;
                        CreateRoof(t, "HighRoof", 0f, E, 0f, true);
                        CreateRoof(t, "LowRoof", far, far + s.after, lowTop, false);
                        AddEdgeStrip(t, E, 0f);

                        float zs = JumpZoneStart(E);
                        ParkourZone jump = AddZone(t, "JumpZone", zs, zs + ZoneLength, -0.5f, 3f, ParkourActionType.GapJump, 0f, 0f);
                        jump.vaultBoostY = DropBoostY;
                        jump.vaultBoostZ = 0f;
                        jump.vaultDuration = DropFlightTime;

                        ParkourZone roll = AddZone(t, "RollZone", far + 1f, far + s.after - 1f, lowTop - 0.5f, lowTop + 1.2f, ParkourActionType.FallToRoll, 0f, 0f);

                        length = far + s.after;
                        deltaY = -DropHeight;
                        break;
                    }

                case Kind.HangClimb:
                    {
                        float wall = E + HangGap;
                        CreateRoof(t, "ApproachRoof", 0f, E, 0f, true);
                        CreateRoof(t, "HigherRoof", wall, wall + s.after, HangRoofHeight, false);
                        AddEdgeStrip(t, E, 0f);

                        float zs = JumpZoneStart(E);
                        ParkourZone jump = AddZone(t, "JumpZone", zs, zs + ZoneLength, -0.5f, 3f, ParkourActionType.GapJump, 0f, 0f);
                        jump.vaultBoostY = HangBoostY;
                        jump.vaultBoostZ = 0f;
                        jump.vaultDuration = HangJumpTime;

                        ParkourZone climb = AddZone(t, "ClimbZone", wall - 0.7f, wall - 0.1f, -1f, HangRoofHeight + 0.5f,
                                                    ParkourActionType.FreehangClimb,
                                                    t.position.y + HangRoofHeight,
                                                    t.position.z + wall + HangRunAcross);
                        climb.climbDuration = HangClimbDuration;
                        climb.climbForwardClearance = HangForwardClearance;

                        length = wall + s.after;
                        deltaY = HangRoofHeight;
                        break;
                    }

                default: // Kind.BarrierVault
                    {
                        CreateRoof(t, "Roof", 0f, E + BarrierDepth + s.after, 0f, true);
                        BuildBarrier(t, E);

                        float zs = E - barrierLaunchDist + CapsuleRadius;
                        ParkourZone vault = AddZone(t, "BarrierVaultZone", zs, zs + ZoneLength, -0.5f, 3f, ParkourActionType.BarrierVault, 0f, 0f);
                        vault.vaultBoostY = BarrierBoostY;
                        vault.vaultBoostZ = 0f;
                        vault.vaultDuration = BarrierFlightTime;

                        length = E + BarrierDepth + s.after;
                        deltaY = 0f;

                        finaleStartZ = curZ + E + BarrierDepth;
                        finaleY = curY;
                        finaleEndZ = curZ + length;
                        break;
                    }
            }

            curZ += length;
            curY += deltaY;
        }

        // 8. Finale roof obstacles (after the last barrier, roof height back to the start height).
        if (finaleEndZ > finaleStartZ)
        {
            Place(fencePrefab, obstacles.transform, "Fence_Finale_C", 0f, finaleY, finaleStartZ + 10f);
            Place(fencePrefab, obstacles.transform, "Fence_Finale_R", LaneX, finaleY, finaleStartZ + 10f);
            Place(pipePrefab, obstacles.transform, "SlidePipe_Finale", 0f, finaleY, finaleStartZ + 18f);
            Place(acPrefab, obstacles.transform, "AC_Finale_L", -LaneX, finaleY, finaleStartZ + 30f);
            Place(acPrefab, obstacles.transform, "AC_Finale_C", 0f, finaleY, finaleStartZ + 30f);
            Place(barrierPrefab, obstacles.transform, "Barrier_Finale_L", -LaneX, finaleY, finaleStartZ + 44f);
            Place(barrierPrefab, obstacles.transform, "Barrier_Finale_R", LaneX, finaleY, finaleStartZ + 44f);
            Place(copPrefab, obstacles.transform, "Cop_Finale_C", 0f, finaleY, finaleStartZ + 54f);

            // Where the warp pipe goes next.
            GameObject marker = new GameObject("CP1_ExitMarker");
            marker.transform.SetParent(root.transform, false);
            marker.transform.localPosition = new Vector3(0f, finaleY, finaleEndZ - 4f);
        }

        EditorSceneManager.MarkSceneDirty(section.scene);
            ApplyDensePhase2(section, root.transform, obstacles.transform, curZ, curY, roofWidth, barrierPrefab, pipePrefab, acPrefab, fencePrefab, copPrefab);
        Debug.Log("[RoofChain] Built: " + root.transform.childCount + " parts, ends at z = " + curZ.ToString("F1") + ", final roof height = " + curY.ToString("F2") + ". Press Play to test.");
    }

    // =============================================================================================
    [MenuItem("WireGhost/CP1/Remove Multi-Roof Chain (restore flat roof)")]
    public static void Remove()
    {
        GameObject section = GameObject.Find("CP1_Section");
        if (section == null)
        {
            Debug.LogError("[RoofChain] Could not find 'CP1_Section' in the open scene.");
            return;
        }
        RemoveInternal(section, true);
        Debug.Log("[RoofChain] Chain removed, flat roof and old obstacles restored.");
    }

    static void RemoveInternal(GameObject section, bool markDirty)
    {
        Transform chain = section.transform.Find(ChainName);
        if (chain != null) Undo.DestroyObjectImmediate(chain.gameObject);

        string[] names = { "Roof", "LaneWalls", "Obstacles" };
        for (int i = 0; i < names.Length; i++)
        {
            Transform t = section.transform.Find(names[i]);
            if (t != null && !t.gameObject.activeSelf)
            {
                Undo.RecordObject(t.gameObject, "Restore " + names[i]);
                t.gameObject.SetActive(true);
            }
        }

        GameObject spawner = FindIncludingInactive("CP1_EndlessRoofSpawner");
        if (spawner != null && !spawner.activeSelf)
        {
            Undo.RecordObject(spawner, "Restore endless roof spawner");
            spawner.SetActive(true);
        }

        if (markDirty) EditorSceneManager.MarkSceneDirty(section.scene);
    }

    static void DeactivateOld(GameObject section)
    {
        string[] names = { "Roof", "LaneWalls", "Obstacles" };
        for (int i = 0; i < names.Length; i++)
        {
            Transform t = section.transform.Find(names[i]);
            if (t != null && t.gameObject.activeSelf)
            {
                Undo.RecordObject(t.gameObject, "Hide " + names[i]);
                t.gameObject.SetActive(false);
            }
        }

        GameObject spawner = FindIncludingInactive("CP1_EndlessRoofSpawner");
        if (spawner != null && spawner.activeSelf)
        {
            Undo.RecordObject(spawner, "Hide endless roof spawner");
            spawner.SetActive(false);
        }
    }

    static GameObject FindIncludingInactive(string objName)
    {
        Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name == objName && all[i].gameObject.scene.IsValid())
                return all[i].gameObject;
        }
        return null;
    }

    // =============================================================================================
    //  Geometry (same construction as ParkourTrainingSpawner)
    // =============================================================================================
    static GameObject NewStation(Transform parent, string stationName, float z, float y)
    {
        GameObject go = new GameObject(stationName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, y, z);
        return go;
    }

    // One box per roof. It reaches down to BottomWorldY so it never floats.
    // extendStart stretches only the COLLIDER backwards a little so there is no seam at joints.
    static void CreateRoof(Transform parent, string objName, float z0, float z1, float yTop, bool extendStart)
    {
        float len = z1 - z0;
        float localBottom = BottomWorldY - parent.position.y;
        float height = yTop - localBottom;

        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = objName;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = new Vector3(0f, (yTop + localBottom) * 0.5f, (z0 + z1) * 0.5f);
        box.transform.localScale = new Vector3(roofWidth, height, len);
        box.GetComponent<Renderer>().sharedMaterial = roofMat;

        if (extendStart && SeamOverlap > 0f)
        {
            BoxCollider bc = box.GetComponent<BoxCollider>();
            bc.size = new Vector3(1f, 1f, (len + SeamOverlap) / len);
            bc.center = new Vector3(0f, 0f, -SeamOverlap / (2f * len));
        }
    }

    // Yellow strip on the roof edge before a gap, so the player reads "jump here". No collider.
    static void AddEdgeStrip(Transform parent, float zEdge, float yTop)
    {
        GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
        strip.name = "EdgeStrip";
        Object.DestroyImmediate(strip.GetComponent<Collider>());
        strip.transform.SetParent(parent, false);
        strip.transform.localPosition = new Vector3(0f, yTop + 0.03f, zEdge - 0.35f);
        strip.transform.localScale = new Vector3(roofWidth, 0.06f, 0.7f);
        strip.GetComponent<Renderer>().sharedMaterial = edgeMat;
    }

    static void BuildBarrier(Transform parent, float zFront)
    {
        GameObject barrier = new GameObject("Barrier");
        barrier.transform.SetParent(parent, false);
        barrier.transform.localPosition = new Vector3(0f, 0f, zFront + BarrierDepth * 0.5f);

        BoxCollider bc = barrier.AddComponent<BoxCollider>();
        bc.size = new Vector3(roofWidth, BarrierHeight, BarrierDepth);
        bc.center = new Vector3(0f, BarrierHeight * 0.5f, 0f);

        float w = roofWidth;
        float d = BarrierDepth;
        float k = BarrierHeight;
        Part(barrier.transform, "Base", new Vector3(0f, 0.17f * k, 0f), new Vector3(w, 0.34f * k, d), concreteMat);
        Part(barrier.transform, "Middle", new Vector3(0f, 0.54f * k, 0f), new Vector3(w, 0.40f * k, d * 0.72f), concreteMat);
        Part(barrier.transform, "Top", new Vector3(0f, 0.87f * k, 0f), new Vector3(w, 0.26f * k, d * 0.50f), concreteMat);
        Part(barrier.transform, "Stripe", new Vector3(0f, 0.60f * k, 0f), new Vector3(w + 0.02f, 0.10f * k, d * 0.72f + 0.02f), redMat);
    }

    static void Part(Transform parent, string partName, Vector3 pos, Vector3 size, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = partName;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = m;
    }

    static float JumpZoneStart(float edge)
    {
        return edge - LaunchBeforeEdge + CapsuleRadius;
    }

    static ParkourZone AddZone(Transform parent, string zoneName, float zMin, float zMax, float yMin, float yMax,
                               ParkourActionType action, float targetYWorld, float endZWorld)
    {
        GameObject zoneObj = new GameObject(zoneName);
        zoneObj.transform.SetParent(parent, false);
        zoneObj.transform.localPosition = new Vector3(0f, (yMin + yMax) * 0.5f, (zMin + zMax) * 0.5f);

        BoxCollider col = zoneObj.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(roofWidth - 0.4f, yMax - yMin, zMax - zMin);

        ParkourZone zone = zoneObj.AddComponent<ParkourZone>();
        zone.actionType = action;
        zone.climbTargetY = targetYWorld;
        zone.climbEndZ = endZWorld;
        zone.climbDuration = 0.42f;
        zone.climbForwardClearance = 2.6f;
        zone.vaultBoostZ = 2.2f;
        zone.vaultBoostY = 4.2f;
        zone.vaultDuration = 0.28f;
        return zone;
    }

    // Distance from the launch point to the obstacle's front face that clears it for every speed
    // between DesignMinSpeed and designMax (identical to ParkourTrainingSpawner.LaunchDistance).
    static float LaunchDistance(string label, float g, float designMax, float vy, float clearTop, float depth, bool openEnded)
    {
        float disc = vy * vy - 2f * g * clearTop;
        if (disc <= 0f)
        {
            Debug.LogWarning("[RoofChain] " + label + ": launch speed " + vy + " cannot reach " + clearTop + " m");
            return 3f;
        }
        float s = Mathf.Sqrt(disc);
        float t1 = (vy - s) / g;
        float t2 = (vy + s) / g;
        float dMin = designMax * t1 + CapsuleRadius;
        float dMax = DesignMinSpeed * t2 + (openEnded ? CapsuleRadius : -depth - CapsuleRadius);
        float d = Mathf.Max(1.5f, 0.5f * (dMin + dMax));
        if (dMax < dMin)
            Debug.LogWarning("[RoofChain] " + label + ": no launch distance works for the whole speed range (" + dMin.ToString("F2") + " > " + dMax.ToString("F2") + ")");
        else
            Debug.Log("[RoofChain] " + label + " launch distance " + d.ToString("F2") + " m (valid " + dMin.ToString("F2") + " - " + dMax.ToString("F2") + ")");
        return d;
    }

    // =============================================================================================
    //  Assets
    // =============================================================================================
    static GameObject LoadPrefab(string fileName)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "/" + fileName);
        if (prefab == null)
            Debug.LogWarning("[RoofChain] Missing prefab: " + PrefabFolder + "/" + fileName);
        return prefab;
    }

    static void Place(GameObject prefab, Transform parent, string objName, float x, float y, float z)
    {
        if (prefab == null) return;
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.name = objName;
        instance.transform.localPosition = new Vector3(x, y, z);
    }

    static Material GetMat(string fileName, Color c, float smoothness)
    {
        string path = MatFolder + "/" + fileName;
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;

        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}