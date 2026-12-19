using System.Collections.Generic;
using UnityEngine;

public enum ParkourActionType
{
    FallToRoll,
    FreehangClimb,
    VaultOverBox
}

public class ParkourZone : MonoBehaviour
{
    public ParkourActionType actionType;
    public float climbTargetY = 2.0f;
    public float climbEndZ = 8.5f;
    public float climbDuration = 0.42f;
    public float climbForwardClearance = 2.6f;

    public float vaultBoostZ = 2.2f;
    public float vaultBoostY = 4.2f;
    public float vaultDuration = 0.28f;
}

public class ParkourTrainingSpawner : MonoBehaviour
{
    public enum ParkourStationType
    {
        HighToLowRoll,
        LowToHighClimb,
        BoxGapVault
    }

    [Header("References")]
    public PlayerRunner playerRunner;
    [Tooltip("Switched off at start (the old static floor). A 'Floor' under a 'Segment*' object is found automatically.")]
    public GameObject[] disableOnStart;

    [Header("Legacy fields (kept so saved scene data stays valid)")]
    public GameObject[] segmentPrefabs;
    public Transform startingSegment;
    public float defaultSegmentLength = 220f;
    public float highRoofHeight = 2.2f;
    public float climbRoofHeight = 2.0f;
    public float boxGapWidth = 1.5f;
    public float climbDuration = 0.42f;
    public float climbForwardClearance = 2.6f;
    public float vaultBoostZ = 2.2f;
    public float vaultBoostY = 4.2f;
    public float vaultDuration = 0.28f;

    [Header("Course streaming")]
    public float spawnAhead = 350f;
    public float despawnBehind = 260f;
    public float firstStationZ = 28f;
    public float minStationGap = 36f;   // runway length between stations
    public float maxStationGap = 46f;

    [Header("Rooftops (physics for gravity -26, run speed 11-24 m/s)")]
    public float runwayY = 0f;
    public float roofWidth = 9.4f;
    public float buildingDepth = 30f;
    public float startRunwayBehind = 14f;

    [Header("Station: vault up onto a connected, slightly higher roof")]
    public float vaultStepHeight = 0.9f;
    public float vaultLaunchBoostY = 8.53f;
    public float vaultFlightTime = 0.52f;
    public float vaultApproachLength = 8f;
    public float vaultLaunchToLip = 4.6f;
    public float vaultHighRoofLength = 20f;

    [Header("Station: high jump down across a gap, then roll")]
    public float dropHeight = 3f;
    public float dropGap = 7f;
    public float dropBoostY = 9.2f;
    public float dropFlightTime = 0.95f;
    public float dropApproachLength = 12f;
    public float dropLowRoofLength = 26f;

    [Header("Station: jump up to a higher roof and hang-climb")]
    public float hangRoofHeight = 2.1f;
    public float hangGap = 1.5f;
    public float hangBoostY = 9.2f;
    public float hangJumpTime = 0.45f;
    public float hangApproachLength = 10f;
    public float hangHighRoofLength = 28f;
    public float hangClimbDuration = 1.3f;
    public float hangForwardClearance = 1.3f;
    public float hangRunAcross = 4f;

    const float CapsuleRadius = 0.28f;
    const float LaunchBeforeEdge = 0.5f;   // the jump starts this far before a roof edge

    class Piece { public GameObject go; public float endZ; }
    readonly List<Piece> pieces = new List<Piece>();

    float originZ;
    bool originSet;
    float nextZ;
    float currentY;
    bool nextIsRunway;
    bool firstRunway;
    int stationCounter;

    void Start()
    {
        if (playerRunner == null)
            playerRunner = FindFirstObjectByType<PlayerRunner>();

        DisableStaticFloor();

        if (playerRunner != null)
        {
            originZ = playerRunner.transform.position.z;
            originSet = true;
        }

        ResetLevel();
    }

    void DisableStaticFloor()
    {
        foreach (Transform tr in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (tr.parent != null && tr.name == "Floor" && tr.parent.name.StartsWith("Segment") && tr.gameObject.activeSelf)
            {
                tr.gameObject.SetActive(false);
                Debug.Log("[ParkourTrainingSpawner] Disabled static floor: " + tr.parent.name + "/Floor");
            }
        }

        if (disableOnStart != null)
        {
            for (int i = 0; i < disableOnStart.Length; i++)
            {
                if (disableOnStart[i] != null) disableOnStart[i].SetActive(false);
            }
        }
    }

    public void ResetLevel()
    {
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            if (pieces[i].go != null) Destroy(pieces[i].go);
        }
        pieces.Clear();

        stationCounter = 0;
        currentY = runwayY;
        float z0 = originSet ? originZ : (playerRunner != null ? playerRunner.transform.position.z : 0f);
        nextZ = z0 - startRunwayBehind;
        nextIsRunway = true;
        firstRunway = true;

        FillAhead();
    }

    void Update()
    {
        if (playerRunner == null) return;

        FillAhead();

        float playerZ = playerRunner.transform.position.z;
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            if (pieces[i].go == null) { pieces.RemoveAt(i); continue; }
            if (pieces[i].endZ < playerZ - despawnBehind)
            {
                Destroy(pieces[i].go);
                pieces.RemoveAt(i);
            }
        }
    }

    void FillAhead()
    {
        if (playerRunner == null) return;
        float playerZ = playerRunner.transform.position.z;

        int guard = 0;
        while (nextZ < playerZ + spawnAhead && guard++ < 64)
        {
            if (nextIsRunway)
            {
                SpawnRunway();
            }
            else
            {
                SpawnStation((ParkourStationType)(stationCounter % 3));
                stationCounter++;
            }
            nextIsRunway = !nextIsRunway;
        }
    }

    GameObject NewRoot(string objName, float z)
    {
        GameObject root = new GameObject(objName);
        root.transform.SetParent(transform, true);
        root.transform.position = new Vector3(0f, currentY, z);
        return root;
    }

    void Register(GameObject root, float endZ)
    {
        pieces.Add(new Piece { go = root, endZ = endZ });
    }

    void SpawnRunway()
    {
        float len = firstRunway ? (firstStationZ + startRunwayBehind) : Random.Range(minStationGap, maxStationGap);
        firstRunway = false;

        GameObject root = NewRoot("Runway", nextZ);
        AddRoof(root.transform, "RunwayRoof", 0f, len, 0f);
        Register(root, nextZ + len);
        nextZ += len;
    }

    void SpawnStation(ParkourStationType type)
    {
        float z0 = nextZ;
        float baseY = currentY;
        GameObject root = NewRoot("ParkourStation_" + type + "_" + stationCounter, z0);
        Transform t = root.transform;
        float length = 0f;
        float deltaY = 0f;

        switch (type)
        {
            case ParkourStationType.HighToLowRoll:
            {
                float edge = dropApproachLength;
                float farEdge = edge + dropGap;
                float lowTop = -dropHeight;

                AddRoof(t, "HighRoof", 0f, edge, 0f);
                AddRoof(t, "LowRoof", farEdge, farEdge + dropLowRoofLength, lowTop);

                ParkourZone jump = AddZone(t, "JumpZone", edge - LaunchBeforeEdge + CapsuleRadius, edge + 1.0f, -0.5f, 3f,
                                           ParkourActionType.VaultOverBox, 0f, 0f);
                jump.vaultBoostY = dropBoostY;
                jump.vaultBoostZ = 0f;
                jump.vaultDuration = dropFlightTime;

                AddZone(t, "RollZone", farEdge + 1f, farEdge + dropLowRoofLength - 1f, lowTop - 0.5f, lowTop + 1.2f,
                        ParkourActionType.FallToRoll, 0f, 0f);

                length = farEdge + dropLowRoofLength;
                deltaY = -dropHeight;
                break;
            }

            case ParkourStationType.LowToHighClimb:
            {
                float edge = hangApproachLength;
                float wallZ = edge + hangGap;
                float roofEnd = wallZ + hangHighRoofLength;

                AddRoof(t, "ApproachRoof", 0f, edge, 0f);
                AddRoof(t, "HigherRoof", wallZ, roofEnd, hangRoofHeight);

                ParkourZone jump = AddZone(t, "JumpZone", edge - LaunchBeforeEdge + CapsuleRadius, edge + 1.0f, -0.5f, 3f,
                                           ParkourActionType.VaultOverBox, 0f, 0f);
                jump.vaultBoostY = hangBoostY;
                jump.vaultBoostZ = 0f;
                jump.vaultDuration = hangJumpTime;

                ParkourZone climb = AddZone(t, "ClimbZone", wallZ - 0.4f, wallZ + 0.2f, -1f, hangRoofHeight + 0.5f,
                                            ParkourActionType.FreehangClimb, baseY + hangRoofHeight, z0 + wallZ + hangRunAcross);
                climb.climbDuration = hangClimbDuration;
                climb.climbForwardClearance = hangForwardClearance;

                length = roofEnd;
                deltaY = hangRoofHeight;
                break;
            }

            case ParkourStationType.BoxGapVault:
            {
                float launchZ = vaultApproachLength;
                float lipZ = launchZ + vaultLaunchToLip;
                float roofEnd = lipZ + vaultHighRoofLength;

                AddRoof(t, "LowRoof", 0f, lipZ, 0f);
                AddRoof(t, "HigherRoof", lipZ, roofEnd, vaultStepHeight);

                ParkourZone vault = AddZone(t, "VaultZone", launchZ + CapsuleRadius, launchZ + CapsuleRadius + 1.2f, -0.5f, 3f,
                                            ParkourActionType.VaultOverBox, 0f, 0f);
                vault.vaultBoostY = vaultLaunchBoostY;
                vault.vaultBoostZ = 0f;
                vault.vaultDuration = vaultFlightTime;

                length = roofEnd;
                deltaY = vaultStepHeight;
                break;
            }
        }

        Register(root, z0 + length);
        nextZ = z0 + length;
        currentY = baseY + deltaY;
    }

    void AddRoof(Transform parent, string objName, float z0, float z1, float yTop)
    {
        float len = (z1 - z0) + 0.05f;
        CreateBox(parent, objName,
                  new Vector3(0f, yTop - buildingDepth * 0.5f, (z0 + z1) * 0.5f),
                  new Vector3(roofWidth, buildingDepth, len));
    }

    ParkourZone AddZone(Transform parent, string objName, float zMin, float zMax, float yMin, float yMax,
                        ParkourActionType action, float targetYWorld, float endZWorld)
    {
        Vector3 center = new Vector3(0f, (yMin + yMax) * 0.5f, (zMin + zMax) * 0.5f);
        Vector3 size = new Vector3(roofWidth - 0.4f, yMax - yMin, zMax - zMin);
        return CreateZone(parent, objName, center, size, action, targetYWorld, endZWorld);
    }

    void CreateBox(Transform parent, string objName, Vector3 localPos, Vector3 scale)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = objName;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPos;
        box.transform.localScale = scale;
    }

    ParkourZone CreateZone(Transform parent, string objName, Vector3 localPos, Vector3 size, ParkourActionType action, float targetY, float endZ)
    {
        GameObject zoneObj = new GameObject(objName);
        zoneObj.transform.SetParent(parent, false);
        zoneObj.transform.localPosition = localPos;

        BoxCollider col = zoneObj.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = size;

        ParkourZone zone = zoneObj.AddComponent<ParkourZone>();
        zone.actionType = action;
        zone.climbTargetY = targetY;
        zone.climbEndZ = endZ;
        zone.climbDuration = climbDuration;
        zone.climbForwardClearance = climbForwardClearance;
        zone.vaultBoostZ = vaultBoostZ;
        zone.vaultBoostY = vaultBoostY;
        zone.vaultDuration = vaultDuration;
        return zone;
    }
}
