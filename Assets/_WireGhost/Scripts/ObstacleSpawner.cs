using System.Collections.Generic;
using UnityEngine;

public class ObstacleSpawner : MonoBehaviour
{
    [Header("References")]
    public PlayerRunner playerRunner;

    [Header("Rooftop Prefabs")]
    [Tooltip("Drag your Segment prefab(s) here.")]
    public GameObject[] segmentPrefabs;
    [Tooltip("Drag the existing Segment already placed in Level1 so we chain after it.")]
    public Transform startingSegment;
    [Tooltip("Fallback length if a Segment has no 'Endpoint' child.")]
    public float defaultSegmentLength = 220f;

    [Header("Infinite Streaming Distances")]
    public float spawnAhead = 350f;
    public float despawnBehind = 260f;

    [Header("Obstacle Layout")]
    public float firstSpawnDistance = 24f;
    public float minGap = 14f;
    public float maxGap = 22f;

    [Header("Chances")]
    [Range(0f, 1f)] public float billboardChance = 0.4f;
    [Range(0f, 1f)] public float doctorChance = 0.4f;
    [Range(0f, 1f)] public float doubleDishChance = 0.3f;

    private GameObject[] dishes;
    private GameObject[] billboards;
    private GameObject[] doctorBillboards;

    private readonly List<GameObject> activeSegments = new List<GameObject>();
    private readonly List<GameObject> activeObstacles = new List<GameObject>();

    private float nextSegmentZ;
    private float nextObstacleZ;
    private bool firstBillboardDone;

    void Start()
    {
        if (playerRunner == null)
            playerRunner = FindFirstObjectByType<PlayerRunner>();

        dishes = Resources.LoadAll<GameObject>("Obstacles/Dishes");
        billboards = Resources.LoadAll<GameObject>("Obstacles/Billboards");
        doctorBillboards = Resources.LoadAll<GameObject>("Obstacles/Doctor");

        ResetLevel();
    }

    public void ResetLevel()
    {
        for (int i = activeSegments.Count - 1; i >= 0; i--)
        {
            if (activeSegments[i] != null)
                Destroy(activeSegments[i]);
        }
        activeSegments.Clear();

        for (int i = activeObstacles.Count - 1; i >= 0; i--)
        {
            if (activeObstacles[i] != null)
                Destroy(activeObstacles[i]);
        }
        activeObstacles.Clear();

        firstBillboardDone = false;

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

        nextObstacleZ = playerZ + firstSpawnDistance;
    }

    void Update()
    {
        if (playerRunner == null) return;

        float playerZ = playerRunner.transform.position.z;

        // 1. Spawn rooftop segments well ahead of the player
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

        // 2. Spawn obstacles ahead
        while (nextObstacleZ < playerZ + spawnAhead)
        {
            SpawnAt(nextObstacleZ);
            nextObstacleZ += Random.Range(minGap, maxGap);
        }

        // 3. Only destroy segments after their ENDPOINT is far behind the player
        for (int i = activeSegments.Count - 1; i >= 0; i--)
        {
            if (activeSegments[i] == null)
            {
                activeSegments.RemoveAt(i);
            }
            else if (GetSegmentEndZ(activeSegments[i].transform) < playerZ - 40f)
            {
                Destroy(activeSegments[i]);
                activeSegments.RemoveAt(i);
            }
        }

        // 4. Clean up passed obstacles
        for (int i = activeObstacles.Count - 1; i >= 0; i--)
        {
            if (activeObstacles[i] == null)
            {
                activeObstacles.RemoveAt(i);
            }
            else if (activeObstacles[i].transform.position.z < playerZ - despawnBehind)
            {
                Destroy(activeObstacles[i]);
                activeObstacles.RemoveAt(i);
            }
        }
    }

    float GetSegmentEndZ(Transform target)
    {
        Transform endpoint = target.Find("Endpoint");
        if (endpoint != null)
            return endpoint.position.z;

        return target.position.z + defaultSegmentLength;
    }

    void SpawnAt(float z)
    {
        bool hasBillboards = billboards.Length + doctorBillboards.Length > 0;
        bool hasDishes = dishes.Length > 0;
        if (!hasBillboards && !hasDishes) return;

        bool billboard = hasBillboards && (!hasDishes || Random.value < billboardChance);
        int lane = Random.Range(0, 3);

        if (billboard)
        {
            SpawnObstacle(PickBillboard(), lane, z);
        }
        else
        {
            SpawnObstacle(dishes[Random.Range(0, dishes.Length)], lane, z);

            if (Random.value < doubleDishChance)
            {
                int other = (lane + Random.Range(1, 3)) % 3;
                SpawnObstacle(dishes[Random.Range(0, dishes.Length)], other, z);
            }
        }
    }

    GameObject PickBillboard()
    {
        bool hasDoctor = doctorBillboards.Length > 0;
        bool hasAds = billboards.Length > 0;

        bool doctor = hasDoctor && (!hasAds || !firstBillboardDone || Random.value < doctorChance);
        firstBillboardDone = true;

        GameObject[] pool = doctor ? doctorBillboards : billboards;
        return pool[Random.Range(0, pool.Length)];
    }

    void SpawnObstacle(GameObject prefab, int lane, float z)
    {
        if (prefab == null) return;
        float laneW = playerRunner != null ? playerRunner.laneWidth : 2.6f;
        Vector3 pos = new Vector3((lane - 1) * laneW, 0f, z);
        GameObject go = Instantiate(prefab, pos, Quaternion.identity, transform);
        activeObstacles.Add(go);
    }
}