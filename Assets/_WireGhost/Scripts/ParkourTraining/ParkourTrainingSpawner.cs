using System.Collections.Generic;
using UnityEngine;

public enum ParkourActionType
{
    FallToRoll = 0,
    FreehangClimb = 1,
    // Plain jump off an edge across a gap. This replaces the old vault-over action
    // (value 2 is kept so zones already saved in your scenes still load correctly).
    GapJump = 2,
    JumpUpOnto = 3,
    BarrierVault = 4
}

public class ParkourZone : MonoBehaviour
{
    public ParkourActionType actionType;

    public bool useQTE = true;
    private bool qteTriggered = false;

    // The roll is driven by the landing itself, so a roll zone never opens a QTE.
    public bool UsesQTE => useQTE && actionType == ParkourActionType.FallToRoll;

    // Called by PlayerRunner on respawn so scene-placed zones work again on the next run.
    public void ResetZone() { qteTriggered = false; }

    [Header("QTE timing")]
    [Tooltip("The QTE opens this many metres BEFORE the launch point. The jump/vault itself still starts exactly at the launch point.")]
    public float qteLeadDistance = 5.0f;

    const float LaunchLeadIn = 0.28f;   // capsule radius: launch when the capsule would first touch the original zone
    private float launchZ = float.NegativeInfinity;
    private bool leadApplied;

    // World Z where the action starts. -infinity = start as soon as the QTE is answered.
    public float LaunchZ => launchZ;

    void Start()
    {
        if (leadApplied) return;
        leadApplied = true;

        bool leads = actionType == ParkourActionType.GapJump
                  || actionType == ParkourActionType.JumpUpOnto
                  || actionType == ParkourActionType.BarrierVault;
        BoxCollider bc = GetComponent<BoxCollider>();
        if (!leads || qteLeadDistance <= 0f || bc == null) return;

        // Launch point = start of the original (short) zone. Then stretch the zone backwards so the QTE opens earlier.
        launchZ = transform.TransformPoint(bc.center + new Vector3(0f, 0f, -bc.size.z * 0.5f)).z - LaunchLeadIn;
        float lead = qteLeadDistance / Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.z));
        bc.size = new Vector3(bc.size.x, bc.size.y, bc.size.z + lead);
        bc.center = bc.center + new Vector3(0f, 0f, -lead * 0.5f);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!UsesQTE || qteTriggered) return;

        // Match player even if the collider is on a child object or not tagged "Player"
        var runner = other.GetComponentInParent<PlayerRunner>();
        if (runner == null && !other.CompareTag("Player") && !other.name.Contains("Kyle")) return;

        qteTriggered = true;
        Debug.Log($"[QTE] Zone triggered: {name} ({actionType}) by {other.name}");

        if (ParkourQTEController.Instance == null)
        {
            Debug.LogError("[QTE] ParkourQTEController.Instance is NULL! Add ParkourQTEController to the scene.");
            return;
        }

        bool started = ParkourQTEController.Instance.StartQTE(
            onSuccess: () =>
            {
                Debug.Log($"[QTE] Success on {actionType} ({name})");
                if (runner != null)
                    runner.SendMessage("OnParkourQTESuccess", this, SendMessageOptions.DontRequireReceiver);
            },
            onFail: () =>
            {
                Debug.Log($"[QTE] Missed on {actionType} ({name})");
                if (runner != null)
                    runner.SendMessage("OnParkourQTEFail", this, SendMessageOptions.DontRequireReceiver);
            }
        );

        if (runner == null) return;
        if (started)
            runner.OnQTEStarted(this);          // runner launches at LaunchZ once the QTE is answered
        else
            runner.OnParkourQTEFail(this);      // QTE could not open -> just perform the action
    }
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
        JumpUpHigherRoof,
        BarrierVault
    }

    // heights: -3.0, +2.1, +0.9, 0.0  -> sum 0, the course never drifts
    static readonly ParkourStationType[] Cycle =
    {
        ParkourStationType.HighToLowRoll,
        ParkourStationType.LowToHighClimb,
        ParkourStationType.JumpUpHigherRoof,
        ParkourStationType.BarrierVault
    };

    [Header("References")]
    public PlayerRunner playerRunner;
    [Tooltip("Switched off at start. A 'Floor' under a 'Segment*' object is found automatically.")]
    public GameObject[] disableOnStart;

    [Header("Legacy fields (kept so saved scene data stays valid)")]
    public GameObject[] segmentPrefabs;
    public Transform startingSegment;
    public float defaultSegmentLength = 220f;
    public float highRoofHeight = 2.2f;
    public float climbRoofHeight = 2.0f;
    public float climbDuration = 0.42f;
    public float climbForwardClearance = 2.6f;
    public float vaultBoostZ = 2.2f;
    public float vaultBoostY = 4.2f;
    public float vaultDuration = 0.28f;

    [Header("Course streaming")]
    public float spawnAhead = 350f;
    public float despawnBehind = 260f;
    public float firstStationZ = 28f;
    public float minStationGap = 36f;
    public float maxStationGap = 46f;

    [Header("Design speeds - every station works for any speed in this range")]
    public float designMinSpeed = 11f;
    public float designMaxSpeed = 24f;

    [Header("Rooftops")]
    public float runwayY = 0f;
    public float roofWidth = 9.4f;
    public float streetY = -42f;
    public float startRunwayBehind = 14f;
    public float seamOverlap = 0.5f;
    public Color roofColor = new Color(0.52f, 0.53f, 0.55f);
    public Color streetColor = new Color(0.07f, 0.07f, 0.08f);

    [Header("Drop: high jump down across a gap, then roll")]
    public float dropHeight = 3f;
    public float dropGap = 9.0f;
    public float dropBoostY = 12.0f;
    public float dropFlightTime = 1.15f;
    public float dropLowRoofLength = 26f;

    [Header("Hang: jump up to a higher roof and climb")]
    public float hangRoofHeight = 1.5f;
    public float hangGap = 0f;
    public float hangBoostY = 9.2f;
    public float hangJumpTime = 0.45f;
    public float hangHighRoofLength = 28f;
    public float hangClimbDuration = 1.3f;
    public float hangForwardClearance = 1.3f;
    public float hangRunAcross = 4f;

    [Header("Jump up: connected, slightly higher roof")]
    public float stepHeight = 0.9f;
    public float jumpUpBoostY = 9.2f;
    public float jumpUpFlightTime = 0.59f;
    public float jumpUpClearance = 0.1f;
    public float jumpUpRoofLength = 26f;

    [Header("Barrier vault")]
    public float barrierHeight = 1.0f;
    public float barrierDepth = 0.6f;
    public float barrierBoostY = 9.2f;
    public float barrierFlightTime = 0.71f;
    public float barrierClearance = 0.1f;
    public float barrierRoofLengthAfter = 26f;

    const float CapsuleRadius = 0.28f;
    const float LaunchBeforeEdge = 0.5f;
    const float ZoneLength = 0.6f;

    class Piece { public GameObject go; public float endZ; }
    readonly List<Piece> pieces = new List<Piece>();

    Material roofMat, streetMat, concreteMat, redMat;
    Transform street;
    bool ready;
    float originZ;
    bool originSet;
    float nextZ;
    float currentY;
    int stationCounter;
    bool firstStation;
    float barrierLaunchDist = 4.5f;
    float jumpUpLaunchDist = 5f;

    void Start()
    {
        Setup();
        ResetLevel();
    }

    void Setup()
    {
        if (ready) return;
        ready = true;

        if (playerRunner == null)
            playerRunner = FindFirstObjectByType<PlayerRunner>();
        if (playerRunner != null)
        {
            originZ = playerRunner.transform.position.z;
            originSet = true;
            designMaxSpeed = Mathf.Max(designMaxSpeed, playerRunner.maxSpeed);
        }

        roofMat = MakeMat(roofColor);
        streetMat = MakeMat(streetColor);
        concreteMat = MakeMat(new Color(0.62f, 0.62f, 0.60f));
        redMat = MakeMat(new Color(0.80f, 0.10f, 0.10f));

        GameObject st = GameObject.CreatePrimitive(PrimitiveType.Cube);
        st.name = "Street";
        DestroyImmediate(st.GetComponent<Collider>());
        st.transform.SetParent(transform, true);
        st.transform.localScale = new Vector3(800f, 2f, 1400f);
        st.GetComponent<Renderer>().sharedMaterial = streetMat;
        street = st.transform;

        DisableStaticFloor();

        barrierLaunchDist = LaunchDistance("Barrier", barrierBoostY, barrierHeight + barrierClearance, barrierDepth, false);
        jumpUpLaunchDist = LaunchDistance("JumpUp", jumpUpBoostY, stepHeight + jumpUpClearance, 0f, true);
    }

    Material MakeMat(Color c)
    {
        GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tmp.transform.position = new Vector3(0f, -1000f, 0f);
        Material m = new Material(tmp.GetComponent<Renderer>().sharedMaterial);
        Destroy(tmp);
        m.color = c;
        return m;
    }

    void DisableStaticFloor()
    {
        foreach (Transform tr in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (tr.parent != null && tr.name == "Floor" && tr.parent.name.StartsWith("Segment") && tr.gameObject.activeSelf)
            {
                tr.gameObject.SetActive(false);
                Debug.Log("[Parkour] Disabled static floor: " + tr.parent.name + "/Floor");
            }
        }
        if (disableOnStart != null)
        {
            for (int i = 0; i < disableOnStart.Length; i++)
                if (disableOnStart[i] != null) disableOnStart[i].SetActive(false);
        }
    }

    // Distance from the launch point (player centre) to the obstacle's front face that
    // clears it for every speed in [designMinSpeed, designMaxSpeed].
    float LaunchDistance(string label, float vy, float clearTop, float depth, bool openEnded)
    {
        float g = playerRunner != null ? Mathf.Abs(playerRunner.gravity) : 26f;
        float disc = vy * vy - 2f * g * clearTop;
        if (disc <= 0f)
        {
            Debug.LogWarning("[Parkour] " + label + ": launch speed " + vy + " cannot reach " + clearTop + " m");
            return 3f;
        }
        float s = Mathf.Sqrt(disc);
        float t1 = (vy - s) / g;
        float t2 = (vy + s) / g;
        float dMin = designMaxSpeed * t1 + CapsuleRadius;
        float dMax = designMinSpeed * t2 + (openEnded ? CapsuleRadius : -depth - CapsuleRadius);
        float d = Mathf.Max(1.5f, 0.5f * (dMin + dMax));
        if (dMax < dMin)
            Debug.LogWarning("[Parkour] " + label + ": no launch distance works for the whole speed range (" + dMin.ToString("F2") + " > " + dMax.ToString("F2") + ")");
        else
            Debug.Log("[Parkour] " + label + " launch distance " + d.ToString("F2") + " m (valid " + dMin.ToString("F2") + " - " + dMax.ToString("F2") + ")");
        return d;
    }

    public void ResetLevel()
    {
        Setup();
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            if (pieces[i].go != null) Destroy(pieces[i].go);
        }
        pieces.Clear();

        stationCounter = 0;
        firstStation = true;
        currentY = runwayY;
        float z0 = originSet ? originZ : (playerRunner != null ? playerRunner.transform.position.z : 0f);
        nextZ = z0 - startRunwayBehind;

        FillAhead();
    }

    void Update()
    {
        if (playerRunner == null) return;

        FillAhead();

        float playerZ = playerRunner.transform.position.z;
        if (street != null)
            street.position = new Vector3(0f, streetY - 1f, playerZ + 300f);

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
            SpawnStation(Cycle[stationCounter % Cycle.Length]);
            stationCounter++;
        }
    }

    float JumpZoneStart(float edge)
    {
        return edge - LaunchBeforeEdge + CapsuleRadius;
    }

    void SpawnStation(ParkourStationType type)
    {
        float z0 = nextZ;
        float baseY = currentY;
        float E = firstStation ? (firstStationZ + startRunwayBehind) : Random.Range(minStationGap, maxStationGap);
        bool extendStart = !firstStation;
        firstStation = false;

        GameObject root = new GameObject("ParkourStation_" + type + "_" + stationCounter);
        root.transform.SetParent(transform, true);
        root.transform.position = new Vector3(0f, baseY, z0);
        Transform t = root.transform;

        float length = 0f;
        float deltaY = 0f;

        switch (type)
        {
            case ParkourStationType.HighToLowRoll:
                {
                    float lowTop = -dropHeight;
                    float far = E + dropGap;
                    CreateRoof(t, "HighRoof", 0f, E, 0f, extendStart);
                    CreateRoof(t, "LowRoof", far, far + dropLowRoofLength, lowTop, false);

                    float zs = JumpZoneStart(E);
                    ParkourZone jump = AddZone(t, "JumpZone", zs, zs + ZoneLength, -0.5f, 3f, ParkourActionType.GapJump, 0f, 0f);
                    jump.vaultBoostY = dropBoostY;
                    jump.vaultBoostZ = 0f;
                    jump.vaultDuration = dropFlightTime;

                    ParkourZone roll = AddZone(t, "RollZone", far + 1f, far + dropLowRoofLength - 1f, lowTop - 0.5f, lowTop + 1.2f, ParkourActionType.FallToRoll, 0f, 0f);
                    roll.useQTE = true;

                    length = far + dropLowRoofLength;
                    deltaY = -dropHeight;
                    break;
                }

            case ParkourStationType.LowToHighClimb:
                {
                    float wall = E + hangGap;
                    CreateRoof(t, "ApproachRoof", 0f, E, 0f, extendStart);
                    CreateRoof(t, "HigherRoof", wall, wall + hangHighRoofLength, hangRoofHeight, false);

                    float zs = JumpZoneStart(E);
                    ParkourZone jump = AddZone(t, "JumpZone", zs, zs + ZoneLength, -0.5f, 3f, ParkourActionType.GapJump, 0f, 0f);
                    jump.vaultBoostY = hangBoostY;
                    jump.vaultBoostZ = 0f;
                    jump.vaultDuration = hangJumpTime;

                    ParkourZone climb = AddZone(t, "ClimbZone", wall - 0.7f, wall - 0.1f, -1f, hangRoofHeight + 0.5f,
                                                ParkourActionType.FreehangClimb, baseY + hangRoofHeight, z0 + wall + hangRunAcross);
                    climb.climbDuration = hangClimbDuration;
                    climb.climbForwardClearance = hangForwardClearance;
                    climb.useQTE = false;

                    length = wall + hangHighRoofLength;
                    deltaY = hangRoofHeight;
                    break;
                }

            case ParkourStationType.JumpUpHigherRoof:
                {
                    CreateRoof(t, "LowRoof", 0f, E, 0f, extendStart);
                    CreateRoof(t, "HigherRoof", E, E + jumpUpRoofLength, stepHeight, false);

                    float zs = E - jumpUpLaunchDist + CapsuleRadius;
                    ParkourZone jump = AddZone(t, "JumpUpZone", zs, zs + ZoneLength, -0.5f, 3f, ParkourActionType.JumpUpOnto, 0f, 0f);
                    jump.vaultBoostY = jumpUpBoostY;
                    jump.vaultBoostZ = 0f;
                    jump.vaultDuration = jumpUpFlightTime;

                    length = E + jumpUpRoofLength;
                    deltaY = stepHeight;
                    break;
                }

            case ParkourStationType.BarrierVault:
                {
                    CreateRoof(t, "Roof", 0f, E + barrierDepth + barrierRoofLengthAfter, 0f, extendStart);
                    BuildBarrier(t, E);

                    float zs = E - barrierLaunchDist + CapsuleRadius;
                    ParkourZone vault = AddZone(t, "BarrierVaultZone", zs, zs + ZoneLength, -0.5f, 3f, ParkourActionType.BarrierVault, 0f, 0f);
                    vault.vaultBoostY = barrierBoostY;
                    vault.vaultBoostZ = 0f;
                    vault.vaultDuration = barrierFlightTime;

                    length = E + barrierDepth + barrierRoofLengthAfter;
                    deltaY = 0f;
                    break;
                }

            default:
                Debug.LogWarning("[Parkour] station type not supported: " + type);
                length = E;
                CreateRoof(t, "Roof", 0f, E, 0f, extendStart);
                break;
        }

        pieces.Add(new Piece { go = root, endZ = z0 + length });
        nextZ = z0 + length;
        currentY = baseY + deltaY;
    }

    // One visual box per roof. Roofs reach down into the street so they never float.
    // Collider is the box's own; it is stretched backwards at same-height joints so there is no seam.
    void CreateRoof(Transform parent, string objName, float z0, float z1, float yTop, bool extendStart)
    {
        float len = z1 - z0;
        float localBottom = (streetY - 1f) - parent.position.y;
        float height = yTop - localBottom;

        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = objName;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = new Vector3(0f, (yTop + localBottom) * 0.5f, (z0 + z1) * 0.5f);
        box.transform.localScale = new Vector3(roofWidth, height, len);
        box.GetComponent<Renderer>().sharedMaterial = roofMat;

        if (extendStart && seamOverlap > 0f)
        {
            BoxCollider bc = box.GetComponent<BoxCollider>();
            bc.size = new Vector3(1f, 1f, (len + seamOverlap) / len);
            bc.center = new Vector3(0f, 0f, -seamOverlap / (2f * len));
        }
    }

    void BuildBarrier(Transform parent, float zFront)
    {
        GameObject root = new GameObject("Barrier");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(0f, 0f, zFront + barrierDepth * 0.5f);

        BoxCollider bc = root.AddComponent<BoxCollider>();
        bc.size = new Vector3(roofWidth, barrierHeight, barrierDepth);
        bc.center = new Vector3(0f, barrierHeight * 0.5f, 0f);

        float w = roofWidth;
        float d = barrierDepth;
        float k = barrierHeight;   // visuals are authored for 1.0 m and scaled in height
        Part(root.transform, "Base", new Vector3(0f, 0.17f * k, 0f), new Vector3(w, 0.34f * k, d), concreteMat);
        Part(root.transform, "Middle", new Vector3(0f, 0.54f * k, 0f), new Vector3(w, 0.40f * k, d * 0.72f), concreteMat);
        Part(root.transform, "Top", new Vector3(0f, 0.87f * k, 0f), new Vector3(w, 0.26f * k, d * 0.50f), concreteMat);
        Part(root.transform, "Stripe", new Vector3(0f, 0.60f * k, 0f), new Vector3(w + 0.02f, 0.10f * k, d * 0.72f + 0.02f), redMat);
    }

    void Part(Transform parent, string objName, Vector3 pos, Vector3 size, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = objName;
        DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = m;
    }

    ParkourZone AddZone(Transform parent, string objName, float zMin, float zMax, float yMin, float yMax,
                        ParkourActionType action, float targetYWorld, float endZWorld)
    {
        Vector3 center = new Vector3(0f, (yMin + yMax) * 0.5f, (zMin + zMax) * 0.5f);
        Vector3 size = new Vector3(roofWidth - 0.4f, yMax - yMin, zMax - zMin);
        return CreateZone(parent, objName, center, size, action, targetYWorld, endZWorld);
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









