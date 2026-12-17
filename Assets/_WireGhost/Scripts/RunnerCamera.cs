using UnityEngine;

public class RunnerCamera : MonoBehaviour
{
    [Header("Target")]
    public Transform player;
    public PlayerRunner playerRunner;

    [Header("Framing Offsets")]
    public Vector3 baseOffset = new Vector3(0f, 2.75f, -5.2f);
    public float basePitch = 14f;

    [Header("Ground Run Motion (Prevents Static Feel)")]
    public float runBobAmplitude = 0.09f;    // Subtle vertical camera motion while sprinting on ground
    public float runBobFrequency = 11f;      // Matches footstep cadence
    public float runSwayAmplitude = 0.06f;   // Subtle horizontal step sway

    [Header("Smooth Tracking")]
    [Range(0f, 1f)] public float horizontalFollowRatio = 0.78f;
    public float horizontalSmoothTime = 0.07f;
    public float verticalSmoothTime = 0.08f;

    [Header("Slide Camera Response")]
    public float slideCameraDrop = -1.55f;   // Drops low to the ground during slide
    public float slideZSurge = 0.75f;        // Moves closer with the slide
    public float slidePitchOffset = -8f;     // Tilts slightly up while low
    public float slideInSmoothTime = 0.07f;
    public float slideOutSmoothTime = 0.22f; // Rises smoothly with the GetUp animation

    private float currentX;
    private float currentY;
    private float currentZOffset;
    private float currentPitch;
    private float bobTimer;

    private float xVelocity;
    private float yVelocity;
    private float zVelocity;
    private float pitchVelocity;

    void Awake()
    {
        var brain = GetComponent("CinemachineBrain") as Behaviour;
        if (brain != null)
            brain.enabled = false;

        if (playerRunner == null)
            playerRunner = player != null ? player.GetComponent<PlayerRunner>() : FindFirstObjectByType<PlayerRunner>();

        if (player == null && playerRunner != null)
            player = playerRunner.transform;
    }

    void Start()
    {
        if (player != null)
        {
            currentX = player.position.x * horizontalFollowRatio;
            currentY = player.position.y + baseOffset.y;
        }
        currentZOffset = baseOffset.z;
        currentPitch = basePitch;
    }

    void LateUpdate()
    {
        if (player == null) return;

        bool isSliding = playerRunner != null && playerRunner.IsSliding;
        float smoothTime = isSliding ? slideInSmoothTime : slideOutSmoothTime;

        // Subtle dynamic camera bob/sway while running on the ground (stops during slide)
        float bobY = 0f;
        float swayX = 0f;
        if (!isSliding)
        {
            bobTimer += Time.deltaTime * runBobFrequency;
            bobY = Mathf.Sin(bobTimer) * runBobAmplitude;
            swayX = Mathf.Cos(bobTimer * 0.5f) * runSwayAmplitude;
        }

        float targetX = (player.position.x * horizontalFollowRatio) + swayX;
        float targetY = player.position.y + baseOffset.y + bobY + (isSliding ? slideCameraDrop : 0f);
        float targetZOffset = baseOffset.z + (isSliding ? slideZSurge : 0f);
        float targetPitch = basePitch + (isSliding ? slidePitchOffset : 0f);

        currentX = Mathf.SmoothDamp(currentX, targetX, ref xVelocity, horizontalSmoothTime);
        currentY = Mathf.SmoothDamp(currentY, targetY, ref yVelocity, isSliding ? slideInSmoothTime : verticalSmoothTime);
        currentZOffset = Mathf.SmoothDamp(currentZOffset, targetZOffset, ref zVelocity, smoothTime);
        currentPitch = Mathf.SmoothDamp(currentPitch, targetPitch, ref pitchVelocity, smoothTime);

        transform.position = new Vector3(currentX, currentY, player.position.z + currentZOffset);
        transform.rotation = Quaternion.Euler(currentPitch, 0f, 0f);
    }
}