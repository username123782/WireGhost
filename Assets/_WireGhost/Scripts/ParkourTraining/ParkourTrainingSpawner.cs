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

    public float vaultBoostZ = 2.6f;
    public float vaultBoostY = 4.6f;
    public float vaultDuration = 0.30f;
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

    [Header("White Roof Settings")]
    public GameObject roofDeckPrefab;
    public float roofWidth = 8f;
    public float roofThickness = 1.0f;
    public float minRoofLength = 14f;
    public float maxRoofLength = 22f;
    public float spawnAhead = 120f;
    public float despawnBehind = 45f;

    [Header("Height & Gap Tuning")]
    public float climbStepUp = 2.0f;
    public float climbGap = 2.6f;
    public float rollStepDown = 2.4f;
    public float rollGap = 3.0f;
    public float vaultGap = 0.3f;          // Small / connected gap for VaultOverBox
    public float maxRoofHeight = 6.0f;
    public float minRoofHeight = 0.0f;

    [Header("Parkour Sync Tuning")]
    public float climbDuration = 0.42f;
    public float climbForwardClearance = 2.6f;
    public float vaultBoostZ = 2.6f;
    public float vaultBoostY = 4.6f;
    public float vaultDuration = 0.30f;

    private readonly List<GameObject> activeRoofs = new List<GameObject>();
    private float nextRoofZ;
    private float currentRoofY;
    private int roofCounter;

    void Start()
    {
        if (playerRunner == null)
            playerRunner = FindFirstObjectByType<PlayerRunner>();

        ResetLevel();
    }

    public void ResetLevel()
    {
        for (int i = activeRoofs.Count - 1; i >= 0; i--)
        {
            if (activeRoofs[i] != null) Destroy(activeRoofs[i]);
        }
        activeRoofs.Clear();

        roofCounter = 0;
        float startZ = playerRunner != null ? playerRunner.transform.position.z - 6f : -6f;
        currentRoofY = playerRunner != null ? playerRunner.transform.position.y : 0f;

        // First white roof directly under the player
        float firstLen = 20f;
        SpawnWhiteRoof(startZ, firstLen, currentRoofY, "WhiteRoof_Start");
        nextRoofZ = startZ + firstLen;
    }

    void Update()
    {
        if (playerRunner == null) return;
        float playerZ = playerRunner.transform.position.z;

        while (nextRoofZ < playerZ + spawnAhead)
        {
            SpawnNextTransition();
        }

        for (int i = activeRoofs.Count - 1; i >= 0; i--)
        {
            if (activeRoofs[i] == null)
            {
                activeRoofs.RemoveAt(i);
                continue;
            }
            if (activeRoofs[i].transform.position.z < playerZ - despawnBehind)
            {
                Destroy(activeRoofs[i]);
                activeRoofs.RemoveAt(i);
            }
        }
    }

    void SpawnNextTransition()
    {
        roofCounter++;
        ParkourStationType type = PickNextType();
        float roofLen = Random.Range(minRoofLength, maxRoofLength);

        switch (type)
        {
            case ParkourStationType.LowToHighClimb:
            {
                float targetY = currentRoofY + climbStepUp;
                float roofStartZ = nextRoofZ + climbGap;
                float roofEndZ = roofStartZ + roofLen;

                GameObject roof = SpawnWhiteRoof(roofStartZ, roofLen, targetY, $"WhiteRoof_Climb_{roofCounter}");

                // Climb trigger right at the front lip of the higher white roof
                CreateZone(
                    roof.transform,
                    "ClimbZone",
                    new Vector3(0f, (targetY - 0.5f), roofStartZ - 0.8f),
                    new Vector3(roofWidth * 0.95f, climbStepUp + 1.2f, 2.2f),
                    ParkourActionType.FreehangClimb,
                    targetY,
                    roofEndZ
                );

                currentRoofY = targetY;
                nextRoofZ = roofEndZ;
                break;
            }

            case ParkourStationType.HighToLowRoll:
            {
                float targetY = Mathf.Max(minRoofHeight, currentRoofY - rollStepDown);
                float roofStartZ = nextRoofZ + rollGap;
                float roofEndZ = roofStartZ + roofLen;

                GameObject roof = SpawnWhiteRoof(roofStartZ, roofLen, targetY, $"WhiteRoof_Roll_{roofCounter}");

                // Roll trigger on the landing edge of the lower white roof
                CreateZone(
                    roof.transform,
                    "RollZone",
                    new Vector3(0f, targetY + 0.7f, roofStartZ + 1.8f),
                    new Vector3(roofWidth * 0.95f, 2.4f, 3.6f),
                    ParkourActionType.FallToRoll,
                    targetY,
                    roofEndZ
                );

                currentRoofY = targetY;
                nextRoofZ = roofEndZ;
                break;
            }

            case ParkourStationType.BoxGapVault:
            default:
            {
                float targetY = currentRoofY;
                float roofStartZ = nextRoofZ + vaultGap;
                float roofEndZ = roofStartZ + roofLen;

                GameObject roof = SpawnWhiteRoof(roofStartZ, roofLen, targetY, $"WhiteRoof_Vault_{roofCounter}");

                // Vault trigger at the seam between the two connected white roofs
                CreateZone(
                    roof.transform,
                    "VaultZone",
                    new Vector3(0f, targetY + 0.8f, nextRoofZ - 0.4f),
                    new Vector3(roofWidth * 0.95f, 2.2f, 2.2f),
                    ParkourActionType.VaultOverBox,
                    targetY,
                    roofEndZ
                );

                currentRoofY = targetY;
                nextRoofZ = roofEndZ;
                break;
            }
        }
    }

    ParkourStationType PickNextType()
    {
        if (currentRoofY <= minRoofHeight + 0.1f)
            return (Random.value > 0.35f) ? ParkourStationType.LowToHighClimb : ParkourStationType.BoxGapVault;

        if (currentRoofY >= maxRoofHeight - 0.1f)
            return (Random.value > 0.35f) ? ParkourStationType.HighToLowRoll : ParkourStationType.BoxGapVault;

        return (ParkourStationType)Random.Range(0, 3);
    }

    GameObject SpawnWhiteRoof(float startZ, float length, float topY, string objName)
    {
        GameObject roof;
        if (roofDeckPrefab != null)
        {
            roof = Instantiate(roofDeckPrefab, transform);
        }
        else
        {
            roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.transform.SetParent(transform, true);
            Renderer rend = roof.GetComponent<Renderer>();
            if (rend != null)
                rend.material.color = Color.white;
        }

        roof.name = objName;
        roof.transform.position = new Vector3(0f, topY - (roofThickness * 0.5f), startZ + (length * 0.5f));
        roof.transform.localScale = new Vector3(roofWidth, roofThickness, length);

        activeRoofs.Add(roof);
        return roof;
    }

    void CreateZone(Transform parent, string objName, Vector3 worldPos, Vector3 worldSize, ParkourActionType action, float targetY, float endZ)
    {
        GameObject zoneObj = new GameObject(objName);
        zoneObj.transform.position = worldPos;
        zoneObj.transform.SetParent(transform, true);

        BoxCollider col = zoneObj.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = worldSize;

        ParkourZone zone = zoneObj.AddComponent<ParkourZone>();
        zone.actionType = action;
        zone.climbTargetY = targetY;
        zone.climbEndZ = endZ;
        zone.climbDuration = climbDuration;
        zone.climbForwardClearance = climbForwardClearance;
        zone.vaultBoostZ = vaultBoostZ;
        zone.vaultBoostY = vaultBoostY;
        zone.vaultDuration = vaultDuration;

        activeRoofs.Add(zoneObj);
    }
}
