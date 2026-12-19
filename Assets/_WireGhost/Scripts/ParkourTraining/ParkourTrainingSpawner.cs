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

    [Header("Rooftop Segments")]
    public GameObject[] segmentPrefabs;
    public Transform startingSegment;
    public float defaultSegmentLength = 220f;
    public float spawnAhead = 350f;
    public float despawnBehind = 260f;

    [Header("Parkour Stations")]
    public float firstStationZ = 28f;
    public float minStationGap = 36f;
    public float maxStationGap = 46f;
    public float highRoofHeight = 2.2f;
    public float climbRoofHeight = 2.0f;
    public float boxGapWidth = 1.5f;

    [Header("Parkour Sync Tuning")]
    public float climbDuration = 0.42f;
    public float climbForwardClearance = 2.6f;
    public float vaultBoostZ = 2.2f;
    public float vaultBoostY = 4.2f;
    public float vaultDuration = 0.28f;

    private readonly List<GameObject> activeSegments = new List<GameObject>();
    private readonly List<GameObject> activeStations = new List<GameObject>();

    private float nextSegmentZ;
    private float nextStationZ;
    private int stationCounter;

    void Start()
    {
        if (playerRunner == null)
            playerRunner = FindFirstObjectByType<PlayerRunner>();

        ResetLevel();
    }

    public void ResetLevel()
    {
        for (int i = activeSegments.Count - 1; i >= 0; i--)
        {
            if (activeSegments[i] != null) Destroy(activeSegments[i]);
        }
        activeSegments.Clear();

        for (int i = activeStations.Count - 1; i >= 0; i--)
        {
            if (activeStations[i] != null) Destroy(activeStations[i]);
        }
        activeStations.Clear();

        stationCounter = 0;
        float playerZ = playerRunner != null ? playerRunner.transform.position.z : 0f;

        if (startingSegment != null)
        {
            startingSegment.gameObject.SetActive(true);
            nextSegmentZ = GetSegmentEndZ(startingSegment);
        }
        else
        {
            nextSegmentZ = playerZ;
        }

        nextStationZ = playerZ + firstStationZ;
    }

    void Update()
    {
        if (playerRunner == null) return;
        float playerZ = playerRunner.transform.position.z;

        if (segmentPrefabs != null && segmentPrefabs.Length > 0)
        {
            while (nextSegmentZ < playerZ + spawnAhead)
            {
                GameObject prefab = segmentPrefabs[Random.Range(0, segmentPrefabs.Length)];
                if (prefab == null) break;

                GameObject seg = Instantiate(prefab, new Vector3(0f, 0f, nextSegmentZ), Quaternion.identity, transform);
                activeSegments.Add(seg);
                nextSegmentZ = GetSegmentEndZ(seg.transform);
            }
        }

        while (nextStationZ < playerZ + spawnAhead)
        {
            ParkourStationType stationType = (ParkourStationType)(stationCounter % 3);
            SpawnStation(stationType, nextStationZ);
            stationCounter++;
            nextStationZ += Random.Range(minStationGap, maxStationGap);
        }

        for (int i = activeSegments.Count - 1; i >= 0; i--)
        {
            if (activeSegments[i] == null) { activeSegments.RemoveAt(i); continue; }
            if (GetSegmentEndZ(activeSegments[i].transform) < playerZ - 40f)
            {
                Destroy(activeSegments[i]);
                activeSegments.RemoveAt(i);
            }
        }

        for (int i = activeStations.Count - 1; i >= 0; i--)
        {
            if (activeStations[i] == null) { activeStations.RemoveAt(i); continue; }
            if (activeStations[i].transform.position.z < playerZ - despawnBehind)
            {
                Destroy(activeStations[i]);
                activeStations.RemoveAt(i);
            }
        }
    }

    float GetSegmentEndZ(Transform target)
    {
        Transform endpoint = target.Find("Endpoint");
        return endpoint != null ? endpoint.position.z : target.position.z + defaultSegmentLength;
    }

    void SpawnStation(ParkourStationType type, float zPos)
    {
        float laneW = playerRunner != null ? playerRunner.laneWidth : 2.6f;
        int lane = Random.Range(-1, 2);
        float xPos = lane * laneW;

        GameObject root = new GameObject($"ParkourStation_{type}_{stationCounter}");
        root.transform.SetParent(transform, true);
        root.transform.position = new Vector3(xPos, 0f, zPos);

        switch (type)
        {
            case ParkourStationType.HighToLowRoll:
                CreateBox(root.transform, "HighRoof", new Vector3(0f, highRoofHeight * 0.5f, -4f), new Vector3(laneW * 0.9f, highRoofHeight, 8f));
                CreateBox(root.transform, "LowRoofLanding", new Vector3(0f, -0.5f, 5.5f), new Vector3(laneW * 0.9f, 1f, 9f));
                CreateZone(root.transform, "RollZone", new Vector3(0f, 0.5f, 5.5f), new Vector3(laneW * 0.85f, 2f, 3.5f), ParkourActionType.FallToRoll, 0f, zPos + 10f);
                break;

            case ParkourStationType.LowToHighClimb:
                // HigherRoof runs from local z = -0.5 to z = +8.5 (length 9, center +4)
                float higherRoofCenterZ = 4f;
                float higherRoofLength = 9f;
                float worldRoofEndZ = zPos + higherRoofCenterZ + (higherRoofLength * 0.5f);

                CreateBox(root.transform, "ApproachDeck", new Vector3(0f, -0.5f, -4f), new Vector3(laneW * 0.9f, 1f, 7f));
                CreateBox(root.transform, "HigherRoof", new Vector3(0f, climbRoofHeight * 0.5f, higherRoofCenterZ), new Vector3(laneW * 0.9f, climbRoofHeight, higherRoofLength));
                CreateZone(root.transform, "ClimbZone", new Vector3(0f, climbRoofHeight * 0.5f, -1.2f), new Vector3(laneW * 0.85f, climbRoofHeight + 0.5f, 2.0f), ParkourActionType.FreehangClimb, climbRoofHeight, worldRoofEndZ);
                break;

            case ParkourStationType.BoxGapVault:
                float halfGap = boxGapWidth * 0.5f;
                CreateBox(root.transform, "BuildingLeftZ", new Vector3(0f, -0.5f, -4.5f - halfGap), new Vector3(laneW * 0.9f, 1f, 9f));
                CreateBox(root.transform, "BuildingRightZ", new Vector3(0f, -0.5f, 4.5f + halfGap), new Vector3(laneW * 0.9f, 1f, 9f));
                CreateBox(root.transform, "VaultBox", new Vector3(0f, 0.45f, -halfGap - 0.35f), new Vector3(laneW * 0.75f, 0.9f, 0.9f));
                CreateZone(root.transform, "VaultZone", new Vector3(0f, 0.75f, -halfGap - 0.6f), new Vector3(laneW * 0.85f, 2f, 2.2f), ParkourActionType.VaultOverBox, 0f, zPos + 10f);
                break;
        }

        activeStations.Add(root);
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

