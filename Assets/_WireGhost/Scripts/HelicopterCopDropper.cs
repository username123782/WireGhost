using UnityEngine;

public class HelicopterCopDropper : MonoBehaviour
{
    [Header("References")]
    public PlayerRunner player;
    public GameObject swatsCopPrefab;
    public Transform dropPoint;
    public Transform[] rotorBlades;

    [Header("Flight & Positioning")]
    public float leadDistanceZ = 34f;
    public float hoverHeight = 4.5f;
    [Tooltip("Extra offset applied on top of hoverHeight (negative lowers the helicopter)")]
    public float heightOffset = 0f;
    public float laneFollowLerp = 3.5f;
    public float rotorSpinSpeed = 1400f;

    [Header("Cop Spawning")]
    public float dropInterval = 3.2f;
    public float minDropInterval = 1.6f;
    public float copRunSpeed = 5.5f;
    public float laneWidth = 2.6f;

    private float dropTimer;
    private int targetDropLane;

    void Start()
    {
        if (player == null)
            player = FindFirstObjectByType<PlayerRunner>();

        if (player != null)
        {
            laneWidth = player.laneWidth;

            // Snap to the target hover height immediately on Play
            Vector3 startPos = transform.position;
            startPos.y = player.transform.position.y + hoverHeight + heightOffset;
            startPos.z = player.transform.position.z + leadDistanceZ;
            transform.position = startPos;
        }

        dropTimer = dropInterval;
        PickNextLane();
    }

    void Update()
    {
        // Spin main & tail rotors
        if (rotorBlades != null)
        {
            for (int i = 0; i < rotorBlades.Length; i++)
            {
                if (rotorBlades[i] != null)
                    rotorBlades[i].Rotate(Vector3.up, rotorSpinSpeed * Time.deltaTime, Space.Self);
            }
        }

        if (player == null || player.IsDead) return;

        // Fly ahead of the player and align over the chosen drop lane
        float desiredX = targetDropLane * laneWidth;
        float desiredY = player.transform.position.y + hoverHeight + heightOffset;
        float desiredZ = player.transform.position.z + leadDistanceZ;

        Vector3 current = transform.position;
        float nextX = Mathf.Lerp(current.x, desiredX, laneFollowLerp * Time.deltaTime);
        float nextY = Mathf.Lerp(current.y, desiredY, 4f * Time.deltaTime);
        transform.position = new Vector3(nextX, nextY, desiredZ);

        // Bank slightly when strafing between lanes
        float tiltZ = Mathf.Clamp((current.x - desiredX) * 6f, -20f, 20f);
        transform.rotation = Quaternion.Euler(8f, 180f, tiltZ);

        // Countdown & drop cop
        dropTimer -= Time.deltaTime;
        if (dropTimer <= 0f)
        {
            DropCop();
            dropInterval = Mathf.Max(minDropInterval, dropInterval - 0.05f);
            dropTimer = dropInterval;
            PickNextLane();
        }
    }

    void PickNextLane()
    {
        targetDropLane = Random.Range(-1, 2); // -1, 0, or +1
    }

    void DropCop()
    {
        if (swatsCopPrefab == null) return;

        Vector3 spawnPos = dropPoint != null
            ? dropPoint.position
            : new Vector3(targetDropLane * laneWidth, transform.position.y - 1.2f, transform.position.z);

        // Snap X cleanly to the lane center so cops always run down a valid lane
        spawnPos.x = targetDropLane * laneWidth;

        GameObject copObj = Instantiate(swatsCopPrefab, spawnPos, Quaternion.Euler(0f, 180f, 0f));
        DroppedCop cop = copObj.GetComponent<DroppedCop>();
        if (cop == null)
            cop = copObj.AddComponent<DroppedCop>();

        float rooftopY = player != null ? player.transform.position.y : 0f;
        cop.Initialize(player, rooftopY, copRunSpeed);
    }
}
