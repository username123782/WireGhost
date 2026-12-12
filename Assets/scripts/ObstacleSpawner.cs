using System.Collections.Generic;
using UnityEngine;

// Spawns dishes and billboards in front of the player and removes the ones left behind.
// Prefabs are loaded automatically from Assets/Resources/Obstacles/...
// (create them with the menu: Wire Ghost > Build Obstacle Prefabs)
public class ObstacleSpawner : MonoBehaviour
{
    [Header("References")]
    public Transform player;

    [Header("Layout")]
    public float laneDistance = 3f;
    public float firstSpawnDistance = 30f;
    public float spawnAhead = 80f;
    public float despawnBehind = 20f;
    public float minGap = 14f;
    public float maxGap = 22f;

    [Header("Chances")]
    [Range(0f, 1f)] public float billboardChance = 0.4f;
    [Range(0f, 1f)] public float doctorChance = 0.4f;     // among billboards
    [Range(0f, 1f)] public float doubleDishChance = 0.3f; // two dishes, one free lane

    GameObject[] dishes;
    GameObject[] billboards;
    GameObject[] doctorBillboards;
    readonly List<GameObject> spawned = new List<GameObject>();
    float nextSpawnZ;
    bool firstBillboardDone;

    void Start()
    {
        if (player == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }

        dishes = Resources.LoadAll<GameObject>("Obstacles/Dishes");
        billboards = Resources.LoadAll<GameObject>("Obstacles/Billboards");
        doctorBillboards = Resources.LoadAll<GameObject>("Obstacles/Doctor");

        if (dishes.Length + billboards.Length + doctorBillboards.Length == 0)
            Debug.LogWarning("No obstacle prefabs found. Run: Wire Ghost > Build Obstacle Prefabs");

        ResetSpawner();
    }

    public void ResetSpawner()
    {
        foreach (GameObject go in spawned)
            if (go != null) Destroy(go);
        spawned.Clear();

        firstBillboardDone = false;
        nextSpawnZ = (player != null ? player.position.z : 0f) + firstSpawnDistance;
    }

    void Update()
    {
        if (player == null) return;

        while (nextSpawnZ < player.position.z + spawnAhead)
        {
            SpawnAt(nextSpawnZ);
            nextSpawnZ += Random.Range(minGap, maxGap);
        }

        for (int i = spawned.Count - 1; i >= 0; i--)
        {
            if (spawned[i] == null)
            {
                spawned.RemoveAt(i);
            }
            else if (spawned[i].transform.position.z < player.position.z - despawnBehind)
            {
                Destroy(spawned[i]);
                spawned.RemoveAt(i);
            }
        }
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
            Spawn(PickBillboard(), lane, z);
        }
        else
        {
            Spawn(dishes[Random.Range(0, dishes.Length)], lane, z);

            if (Random.value < doubleDishChance)
            {
                int other = (lane + Random.Range(1, 3)) % 3;
                Spawn(dishes[Random.Range(0, dishes.Length)], other, z);
            }
        }
    }

    GameObject PickBillboard()
    {
        bool hasDoctor = doctorBillboards.Length > 0;
        bool hasAds = billboards.Length > 0;

        // The very first billboard of every run is always the doctor's
        bool doctor = hasDoctor && (!hasAds || !firstBillboardDone || Random.value < doctorChance);
        firstBillboardDone = true;

        GameObject[] pool = doctor ? doctorBillboards : billboards;
        return pool[Random.Range(0, pool.Length)];
    }

    void Spawn(GameObject prefab, int lane, float z)
    {
        Vector3 pos = new Vector3((lane - 1) * laneDistance, 0f, z);
        GameObject go = Instantiate(prefab, pos, Quaternion.identity, transform);
        spawned.Add(go);
    }
}
