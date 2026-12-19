using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerRunner : MonoBehaviour
{
    public bool isClimbingLedge = false;
    public float climbClipLength = 2.0f;
    [Header("Movement & Lanes")]
    public float forwardSpeed = 11f;
    public float maxSpeed = 24f;
    public float speedAcceleration = 0.15f;
    public float laneWidth = 2.6f;
    public float laneSwitchSpeed = 14f;

    [Header("Run Animation Sync")]
    public float runAnimReferenceSpeed = 14f; // Higher = slower leg cycle at the same speed
    public float minRunAnimSpeed = 0.75f;
    public float maxRunAnimSpeed = 1.35f;

    [Header("Jump & Gravity")]
    public float jumpForce = 9.2f;
    public float gravity = -26f;
    public float fastFallGravityMultiplier = 2.2f;

    [Header("Parkour Detection")]
    public float rollDropHeight = 2.0f;

    [Header("Parkour / QTE Sync")]
    [Tooltip("Freeze the runner at the launch point while the QTE is open, so the action always starts exactly at the obstacle edge.")]
    public bool holdDuringQTE = true;
    public bool enableAutoJump = false;
    [Tooltip("Upper limit for the animation speed used to fit a clip into a short movement. Lower = more natural, but the clip may still be playing after landing.")]
    public float maxParkourAnimSpeed = 2f;

    [Header("Ledge Climb")]
    [Tooltip("How far below the ledge the character's pivot (feet) hangs while gripping it. About body height minus arm length. Raise it if the hands sit above the ledge, lower it if they sit below.")]
    public float ledgeHangReach = 1.75f;
    [Tooltip("Seconds used to step up to the wall and settle into the hang before the pull-up.")]
    public float ledgeGrabTime = 0.12f;

    [Header("Slide Timing & Cooldown")]
    public float slideDuration = 0.62f;
    public float slideCooldown = 0.15f;
    public float standingHeight = 1.8f;
    public float slideHeight = 0.85f;

    [Header("Sprint Punch (Against Dropped Cops)")]
    public float punchDuration = 0.35f;
    public float punchCooldown = 0.25f;
    public float punchRange = 2.4f;

    [Header("Health (Ready for Boss Fight Healthbar)")]
    public int maxHealth = 1;
    public float invincibleTime = 1.2f;
    public float respawnDelay = 1.6f;
    public UnityEvent<int, int> onHealthChanged; // (currentHealth, maxHealth)

    [Header("Visual Lean & Slide Alignment")]
    public Transform visualModel;
    public float laneLeanAngle = 15f;
    public float visualLerpSpeed = 14f;
    public float slideYawOffset = 0f;

    public int Health { get; private set; }
    public bool IsSliding { get; private set; }
    public bool IsPunching { get; private set; }
    public bool IsDead { get; private set; }

    private CharacterController controller;
    private Animator animator;
    private Renderer[] renderers;
    private ObstacleSpawner spawner;

    private Vector3 startPosition;
    private float initialForwardSpeed;
    private int currentLane = 0; // -1 = Left, 0 = Center, 1 = Right
    private float verticalVelocity;
    private float slideTimer;
    private float slideCooldownTimer;
    private float punchTimer;
    private float punchCooldownTimer;
    private float invincibleTimer;
    private float score;
    private float currentRoll;

    private bool wasGrounded;
    private float fallStartY;

    // Parkour / QTE sync state
    private bool qteHolding;
    private bool qteResolved;
    private float qteHoldUntil;
    private ParkourZone pendingZone;
    private ParkourZone lastExecutedZone;
    private bool suppressFreeFall;
    private Coroutine fitRoutine;
    private bool rollArmed;
    private float rollArmedTime;

    private static readonly int AnimSpeed = Animator.StringToHash("Speed");
    private static readonly int AnimGrounded = Animator.StringToHash("Grounded");
    private static readonly int AnimJump = Animator.StringToHash("Jump");
    private static readonly int AnimFreeFall = Animator.StringToHash("FreeFall");
    private static readonly int AnimMotionSpeed = Animator.StringToHash("MotionSpeed");
    private static readonly int AnimSlide = Animator.StringToHash("Slide");
    private static readonly int AnimPunch = Animator.StringToHash("Punch");
    private static readonly int AnimDie = Animator.StringToHash("Die");
    private static readonly int AnimLandRoll = Animator.StringToHash("LandRoll");
    private static readonly int AnimLedgeGrab = Animator.StringToHash("LedgeGrab");

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        renderers = GetComponentsInChildren<Renderer>();
        spawner = FindFirstObjectByType<ObstacleSpawner>();

        if (visualModel == null && transform.childCount > 0)
            visualModel = transform.GetChild(0);

        startPosition = transform.position;
        initialForwardSpeed = forwardSpeed;
        Health = maxHealth;
        wasGrounded = controller.isGrounded;
        fallStartY = transform.position.y;
    }

    void Start()
    {
        onHealthChanged?.Invoke(Health, maxHealth);
    }

    void Update()
    {
        if (IsDead) return;

        // QTE open or answered: launch exactly at the zone's launch point
        if (pendingZone != null)
            UpdatePendingZone();

        // 1. Invincibility flash after taking a hit
        if (invincibleTimer > 0f)
        {
            invincibleTimer -= Time.deltaTime;
            bool visible = invincibleTimer <= 0f || Mathf.Repeat(invincibleTimer * 12f, 1f) > 0.5f;
            SetRenderersVisible(visible);
        }

        // 2. Speed progression & score
        forwardSpeed = Mathf.Min(maxSpeed, forwardSpeed + speedAcceleration * Time.deltaTime);
        score += forwardSpeed * Time.deltaTime;

        // 3. Tick cooldowns
        if (!IsSliding && slideCooldownTimer > 0f)
            slideCooldownTimer -= Time.deltaTime;
        if (!IsPunching && punchCooldownTimer > 0f)
            punchCooldownTimer -= Time.deltaTime;

        // 4. Read Input
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb != null)
        {
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
                ChangeLane(-1);
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
                ChangeLane(1);

            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                Jump();

            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame)
                TryStartSlide();

            if (kb.fKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)
                TryStartPunch();
        }
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            TryStartPunch();

        // 5. Slide & Punch timers
        if (IsSliding)
        {
            slideTimer -= Time.deltaTime;
            if (slideTimer <= 0f)
                EndSlide();
        }

        if (IsPunching)
        {
            punchTimer -= Time.deltaTime;
            PunchNearbyCops();
            if (punchTimer <= 0f)
                EndPunch();
        }

        float targetX = currentLane * laneWidth;
        float deltaX = (targetX - transform.position.x) * laneSwitchSpeed;

        if (!isClimbingLedge && !qteHolding)
        {
            // 6. Gravity & fast-fall
            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }
            else
            {
                float gravMult = (IsSliding && verticalVelocity < 0f) ? fastFallGravityMultiplier : 1f;
                verticalVelocity += gravity * gravMult * Time.deltaTime;
            }

            // 7. Move forward & across lanes
            Vector3 move = new Vector3(deltaX, verticalVelocity, forwardSpeed);
            controller.Move(move * Time.deltaTime);
        }

        // 8. Drive Animator, drop-roll detection & visual lean
        UpdateAnimationsAndPose(targetX - transform.position.x);

        // 9. Fall check -> Respawn from the beginning
        if (transform.position.y < -5f)
            Respawn();
    }

    void ChangeLane(int direction)
    {
        currentLane = Mathf.Clamp(currentLane + direction, -1, 1);
    }

    void Jump()
    {
        if (!controller.isGrounded) return;
        if (IsSliding || isClimbingLedge || pendingZone != null) return;

        verticalVelocity = jumpForce;
        fallStartY = transform.position.y;

        if (animator != null)
            animator.SetBool(AnimJump, true);
    }

    void TryStartSlide()
    {
        if (IsSliding || slideCooldownTimer > 0f || pendingZone != null || isClimbingLedge) return;

        if (IsPunching) EndPunch();

        IsSliding = true;
        slideTimer = slideDuration;
        controller.height = slideHeight;
        controller.center = new Vector3(0f, slideHeight * 0.5f, 0f);
    }

    void EndSlide()
    {
        IsSliding = false;
        slideCooldownTimer = slideCooldown;
        controller.height = standingHeight;
        controller.center = new Vector3(0f, standingHeight * 0.5f, 0f);
    }

    void TryStartPunch()
    {
        if (IsPunching || punchCooldownTimer > 0f || IsSliding || pendingZone != null || isClimbingLedge) return;

        IsPunching = true;
        punchTimer = punchDuration;
        if (animator != null)
            animator.SetTrigger(AnimPunch);
    }

    void EndPunch()
    {
        IsPunching = false;
        punchCooldownTimer = punchCooldown;
    }

    void PunchNearbyCops()
    {
        DroppedCop[] cops = FindObjectsByType<DroppedCop>(FindObjectsSortMode.None);
        for (int i = 0; i < cops.Length; i++)
        {
            if (cops[i] == null) continue;
            Vector3 diff = cops[i].transform.position - transform.position;
            if (diff.z >= -0.5f && diff.z <= punchRange && Mathf.Abs(diff.x) <= 1.2f && Mathf.Abs(diff.y) <= 1.4f)
            {
                cops[i].KnockOut(diff.x >= 0f ? 1f : -1f);
            }
        }
    }

    public void TakeHit(int damage)
    {
        if (IsDead || invincibleTimer > 0f) return;

        Health = Mathf.Max(0, Health - damage);
        invincibleTimer = invincibleTime;
        onHealthChanged?.Invoke(Health, maxHealth);
        Debug.Log($"Hit! Health: {Health}/{maxHealth}");

        if (Health <= 0)
            StartCoroutine(DieAndRespawn());
    }

    IEnumerator DieAndRespawn()
    {
        IsDead = true;
        SetRenderersVisible(true);

        if (IsSliding) EndSlide();
        if (IsPunching) EndPunch();
        CancelParkour();

        if (animator != null)
        {
            animator.speed = 1f;
            animator.SetBool(AnimSlide, false);
            animator.SetBool(AnimJump, false);
            animator.SetBool(AnimFreeFall, false);
            animator.SetFloat(AnimSpeed, 0f);
            animator.ResetTrigger(AnimPunch);
            animator.ResetTrigger(AnimLandRoll);
            animator.ResetTrigger(AnimLedgeGrab);
            animator.SetTrigger(AnimDie);
        }

        yield return new WaitForSeconds(respawnDelay);
        Respawn();
    }

    public void Respawn()
    {
        Debug.Log("Respawning from the beginning! Score reached: " + Mathf.FloorToInt(score));

        CancelParkour();

        if (IsSliding)
            EndSlide();
        if (IsPunching)
            EndPunch();

        slideCooldownTimer = 0f;
        punchCooldownTimer = 0f;
        invincibleTimer = 0f;
        SetRenderersVisible(true);

        controller.enabled = false;
        transform.position = startPosition;
        controller.enabled = true;

        currentLane = 0;
        verticalVelocity = 0f;
        forwardSpeed = initialForwardSpeed;
        score = 0f;
        Health = maxHealth;
        IsDead = false;
        wasGrounded = true;
        fallStartY = startPosition.y;

        onHealthChanged?.Invoke(Health, maxHealth);

        if (animator != null)
        {
            animator.ResetTrigger(AnimDie);
            animator.ResetTrigger(AnimPunch);
            animator.ResetTrigger(AnimLandRoll);
            animator.ResetTrigger(AnimLedgeGrab);
            animator.SetBool(AnimSlide, false);
            animator.SetBool(AnimJump, false);
            animator.SetBool(AnimFreeFall, false);
            animator.SetFloat(AnimSpeed, 6f);
            animator.Play("Idle Walk Run Blend", 0, 0f);
        }

        if (spawner == null)
            spawner = FindFirstObjectByType<ObstacleSpawner>();
        if (spawner != null)
            spawner.ResetLevel();

        // Parkour training course: rebuild it, otherwise the stations behind us are gone
        ParkourTrainingSpawner parkourSpawner = FindFirstObjectByType<ParkourTrainingSpawner>();
        if (parkourSpawner != null)
            parkourSpawner.ResetLevel();
    }

    // Stops any running parkour action and clears every flag that could leave the runner frozen,
    // floating or with a stuck animator speed.
    void CancelParkour()
    {
        if (activeParkourRoutine != null) StopCoroutine(activeParkourRoutine);
        activeParkourRoutine = null;
        if (fitRoutine != null) StopCoroutine(fitRoutine);
        fitRoutine = null;
        isClimbingLedge = false;
        qteHolding = false;
        qteResolved = false;
        pendingZone = null;
        lastExecutedZone = null;
        suppressFreeFall = false;
        rollArmed = false;
        lastRollTriggerTime = -10f;

        if (ParkourQTEController.Instance != null)
            ParkourQTEController.Instance.CancelQTE();

        foreach (ParkourZone z in FindObjectsByType<ParkourZone>(FindObjectsSortMode.None))
            z.ResetZone();

        if (animator != null)
        {
            animator.speed = 1f;
            animator.ResetTrigger(AnimLedgeGrab);
            animator.ResetTrigger(AnimLandRoll);
        }
    }

    void SetRenderersVisible(bool visible)
    {
        if (renderers == null) return;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].enabled = visible;
        }
    }

    void UpdateAnimationsAndPose(float xError)
    {
        bool grounded = controller.isGrounded;

        if (!grounded && wasGrounded)
        {
            fallStartY = transform.position.y;
        }
        else if (grounded && !wasGrounded)
        {
            float dropDist = fallStartY - transform.position.y;
            if (animator != null && (dropDist >= rollDropHeight || rollArmed))
                TryLandRoll();
            rollArmed = false;
        }
        else if (!grounded && transform.position.y > fallStartY)
        {
            fallStartY = transform.position.y;
        }

        if (rollArmed && Time.time - rollArmedTime > 2.5f) rollArmed = false;

        wasGrounded = grounded;

        if (animator != null)
        {
            float animSpeedMult = Mathf.Clamp(forwardSpeed / runAnimReferenceSpeed, minRunAnimSpeed, maxRunAnimSpeed);

            animator.SetFloat(AnimSpeed, qteHolding ? 0f : 6f);
            animator.SetFloat(AnimMotionSpeed, animSpeedMult);
            animator.SetBool(AnimGrounded, grounded);
            animator.SetBool(AnimSlide, IsSliding);

            if (grounded && verticalVelocity <= 0f)
                animator.SetBool(AnimJump, false);

            animator.SetBool(AnimFreeFall, !grounded && verticalVelocity < -1.5f && !suppressFreeFall);
        }

        if (visualModel != null)
        {
            float targetRoll = Mathf.Clamp(-xError * laneLeanAngle, -laneLeanAngle, laneLeanAngle);
            currentRoll = Mathf.Lerp(currentRoll, targetRoll, visualLerpSpeed * Time.deltaTime);
        }
    }

    void LateUpdate()
    {
        if (visualModel != null)
        {
            // Keep the mesh dead-center on the lane line
            Vector3 lp = visualModel.localPosition;
            lp.x = 0f;
            visualModel.localPosition = lp;

            float yaw = IsSliding ? slideYawOffset : 0f;
            visualModel.localRotation = Quaternion.Euler(0f, yaw, currentRoll);
        }
    }

    public void OnFootstep(AnimationEvent animationEvent) { }

    public void OnLand(AnimationEvent animationEvent) { }

    private float lastRollTriggerTime = -10f;
    private Coroutine activeParkourRoutine;

    // Fires when CharacterController physically bumps into a solid BoxCollider (Is Trigger = false)
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (IsDead || invincibleTimer > 0f) return;

        Obstacle obs = hit.collider.GetComponentInParent<Obstacle>();
        if (obs != null)
        {
            Debug.Log($"[CP1] Solid hit obstacle: {hit.collider.name}");
            TakeHit(obs.damage);
        }
    }

    // Fires for triggers (ParkourZone AND any Obstacle with Is Trigger = true)
    void OnTriggerEnter(Collider other)
    {
        if (IsDead) return;

        Obstacle obs = other.GetComponentInParent<Obstacle>();
        if (obs != null)
        {
            Debug.Log($"[CP1] Trigger hit obstacle: {other.name}");
            TakeHit(obs.damage);
            return;
        }

        ParkourZone zone = other.GetComponent<ParkourZone>();
        if (zone == null || animator == null) return;

        if (!enableAutoJump) return;
        if (zone.UsesQTE && ParkourQTEController.Instance != null)
        {
            // ParkourZone opens the QTE and calls OnQTEStarted(); the action runs at the zone launch point (UpdatePendingZone).
            Debug.Log($"[QTE] Holding auto-jump on {zone.name} until button pressed.");
            return;
        }

        ExecuteParkourZone(zone);
    }

    // Called by ParkourZone once its QTE is actually open (the QTE opens before the launch point).
    public void OnQTEStarted(ParkourZone zone)
    {
        if (IsDead || zone == null) return;
        pendingZone = zone;
        qteResolved = false;
        qteHolding = false;
        float qteTime = ParkourQTEController.Instance != null ? ParkourQTEController.Instance.qteRealDuration : 1.8f;
        qteHoldUntil = Time.unscaledTime + qteTime + 0.75f;   // failsafe if the callback never arrives
    }

    public void OnParkourQTESuccess(ParkourZone zone) { FinishQTE(zone); }
    public void OnParkourQTEFail(ParkourZone zone) { FinishQTE(zone); }

    void FinishQTE(ParkourZone zone)
    {
        if (IsDead || zone == null || animator == null) return;
        if (pendingZone == zone)
        {
            if (holdDuringQTE)
            {
                qteResolved = true;      // UpdatePendingZone() launches it when the runner reaches the launch point
                return;
            }
            pendingZone = null;
        }
        ExecuteParkourZone(zone);
    }

    void UpdatePendingZone()
    {
        if (Time.unscaledTime > qteHoldUntil) qteResolved = true;

        bool atLaunch = transform.position.z >= pendingZone.LaunchZ;
        if (qteResolved && atLaunch)
        {
            ParkourZone z = pendingZone;
            pendingZone = null;
            qteHolding = false;
            qteResolved = false;
            ExecuteParkourZone(z);
        }
        else if (!qteResolved && atLaunch && holdDuringQTE)
        {
            qteHolding = true;           // reached the launch point before the QTE was answered: wait here
        }
    }

    // Starts a parkour movement routine. If stateName is given, the Animator state's speed is
    // fitted so the clip lasts 'dur' seconds (until the state's exit point 'useFraction').
    void StartParkour(IEnumerator routine, string stateName = null, float dur = 0f, float useFraction = 0.9f, float fallbackClipLen = 0f)
    {
        if (activeParkourRoutine != null) StopCoroutine(activeParkourRoutine);
        ResetAnimSpeed();
        suppressFreeFall = false;
        activeParkourRoutine = StartCoroutine(routine);
        if (!string.IsNullOrEmpty(stateName) && dur > 0f)
            fitRoutine = StartCoroutine(FitClipToDuration(stateName, dur, useFraction, fallbackClipLen));
    }

    void ResetAnimSpeed()
    {
        if (fitRoutine != null) StopCoroutine(fitRoutine);
        fitRoutine = null;
        if (animator != null) animator.speed = 1f;
    }

    // Reads the REAL length of the clip from the Animator (including the state's own Speed value,
    // e.g. Freehang Climb = 2.5) and sets animator.speed so the clip fits the movement.
    IEnumerator FitClipToDuration(string stateName, float dur, float useFraction, float fallbackClipLen)
    {
        int hash = Animator.StringToHash(stateName);
        float clipSeconds = fallbackClipLen;   // real seconds at animator.speed = 1
        bool measured = false;

        for (int i = 0; i < 8 && !measured; i++)
        {
            yield return null;
            AnimatorStateInfo info = animator.IsInTransition(0)
                ? animator.GetNextAnimatorStateInfo(0)
                : animator.GetCurrentAnimatorStateInfo(0);
            if (info.shortNameHash == hash)
            {
                clipSeconds = info.length / Mathf.Max(0.01f, info.speedMultiplier);
                measured = true;
            }
        }

        if (clipSeconds > 0f)
        {
            float spd = Mathf.Clamp(clipSeconds * useFraction / Mathf.Max(0.2f, dur), 0.5f, maxParkourAnimSpeed);
            animator.speed = spd;
            Debug.Log($"[Sync] {stateName}: clip {clipSeconds:F2}s ({(measured ? "measured" : "fallback")}), movement {dur:F2}s -> animator speed x{spd:F2}");
        }
        fitRoutine = null;
    }

    // One roll per landing: the landing check and the roll zone share this cooldown.
    void TryLandRoll()
    {
        if (animator == null || IsSliding || IsPunching) return;
        if (Time.time - lastRollTriggerTime < 0.6f) return;
        lastRollTriggerTime = Time.time;
        animator.ResetTrigger(AnimLandRoll);
        animator.SetTrigger(AnimLandRoll);
    }

    void ExecuteParkourZone(ParkourZone zone)
    {
        if (zone == lastExecutedZone) return;   // QTE callback + failsafe must not fire the action twice
        lastExecutedZone = zone;

        switch (zone.actionType)
        {
            case ParkourActionType.FreehangClimb:
                if (isClimbingLedge) break;
                pendingZone = null;
                qteHolding = false;
                qteResolved = false;
                verticalVelocity = 0f;
                animator.SetBool(AnimJump, false);
                animator.ResetTrigger(AnimLedgeGrab);
                animator.SetTrigger(AnimLedgeGrab);
                StartParkour(ClimbLedgeRoutine(
                    zone.climbTargetY + 0.05f,
                    zone.climbEndZ,
                    zone.climbDuration,
                    zone.climbForwardClearance),
                    "Freehang Climb", Mathf.Max(0.3f, zone.climbDuration), 0.93f, climbClipLength);
                break;

            case ParkourActionType.GapJump:
                // Normal jump animation; free-fall may take over on the way down.
                animator.SetBool(AnimJump, true);
                StartParkour(LeapRoutine(zone.vaultBoostY, zone.vaultBoostZ, zone.vaultDuration, true));
                break;

            case ParkourActionType.JumpUpOnto:
                // ParkourJumpUp removed from Animator -> use normal Jump
                animator.SetBool(AnimJump, true);
                StartParkour(LeapRoutine(zone.vaultBoostY, zone.vaultBoostZ, zone.vaultDuration, true));
                break;

            case ParkourActionType.BarrierVault:
                // Replaced vault with normal jump animation
                animator.SetBool(AnimJump, true);
                StartParkour(LeapRoutine(zone.vaultBoostY, zone.vaultBoostZ, zone.vaultDuration, true));
                break;

            case ParkourActionType.FallToRoll:
                // Roll on touchdown, not on entering the zone mid-air
                if (controller.isGrounded)
                    TryLandRoll();
                else
                {
                    rollArmed = true;
                    rollArmedTime = Time.time;
                }
                break;
        }
    }

    // Distance to the wall in front of the runner (Z of the wall face), or NaN if there is none.
    float FindWallZ()
    {
        Vector3 origin = transform.position + Vector3.up * 0.5f;
        if (Physics.Raycast(origin, Vector3.forward, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point.z;
        return float.NaN;
    }

    IEnumerator ClimbLedgeRoutine(float targetY, float endZ, float duration, float forwardClearance)
    {
        isClimbingLedge = true;
        suppressFreeFall = true;
        float dur = Mathf.Max(0.3f, duration);

        float startY = transform.position.y;
        float startZ = transform.position.z;
        float deckY = Mathf.Max(startY, targetY);

        // Where is the wall? Hands must grip the ledge, so the body has to be AGAINST the wall,
        // not a metre in front of it.
        float wallZ = FindWallZ();
        bool haveWall = !float.IsNaN(wallZ);
        float standZ = haveWall ? Mathf.Max(startZ, wallZ - (controller.radius + controller.skinWidth + 0.03f)) : startZ;
        float hangY = deckY - ledgeHangReach;
        float mantleEndZ = haveWall
            ? wallZ + Mathf.Max(0.35f, forwardClearance - (wallZ - startZ))
            : startZ + forwardClearance;

        float grabTime = Mathf.Min(ledgeGrabTime, dur * 0.25f);
        float liftTime = Mathf.Max(0.2f, dur * 0.6f - grabTime);
        float mantleTime = dur * 0.4f;

        // Phase 0: step up to the wall and settle into the hang
        float t = 0f;
        while (t < grabTime && !IsDead)
        {
            t += Time.deltaTime;
            float s = Mathf.Clamp01(t / grabTime);
            s = s * s * (3f - 2f * s);
            Vector3 want = new Vector3(transform.position.x, Mathf.Lerp(startY, hangY, s), Mathf.Lerp(startZ, standZ, s));
            verticalVelocity = 0f;
            controller.Move(want - transform.position);
            yield return null;
        }

        // Phase 1: straight up the wall
        float liftStartY = transform.position.y;
        t = 0f;
        while (t < liftTime && !IsDead)
        {
            t += Time.deltaTime;
            float s = Mathf.Clamp01(t / liftTime);
            float y = Mathf.Lerp(liftStartY, deckY + 0.05f, s * s * (3f - 2f * s));
            verticalVelocity = 0f;
            controller.Move(new Vector3(0f, y - transform.position.y, 0f));
            yield return null;
        }

        // Phase 2: forward over the lip
        float mantleStartZ = transform.position.z;
        t = 0f;
        while (t < mantleTime && !IsDead)
        {
            t += Time.deltaTime;
            float s = Mathf.Clamp01(t / mantleTime);
            float z = Mathf.Lerp(mantleStartZ, mantleEndZ, s * s * (3f - 2f * s));
            verticalVelocity = 0f;
            controller.Move(new Vector3(0f, 0f, z - transform.position.z));
            yield return null;
        }

        // Phase 3: run across the deck; small downward move keeps the controller grounded
        while (!IsDead && transform.position.z < endZ)
        {
            verticalVelocity = 0f;
            controller.Move(new Vector3(0f, -3f * Time.deltaTime, forwardSpeed * Time.deltaTime));
            yield return null;
        }

        ResetAnimSpeed();
        suppressFreeFall = false;
        isClimbingLedge = false;
        verticalVelocity = -5f;
        activeParkourRoutine = null;
    }

    // Launches the runner (gravity does the arc). holdAnim blocks the free-fall animation so it cannot cut
    // the parkour clip short. The routine ends at the planned flight time, or as soon as the runner lands.
    IEnumerator LeapRoutine(float boostY, float forwardDist, float duration, bool holdAnim)
    {
        float dur = Mathf.Max(0.2f, duration);
        suppressFreeFall = holdAnim;

        verticalVelocity = Mathf.Max(verticalVelocity, boostY);
        float forwardPerSec = forwardDist / Mathf.Max(0.12f, dur);
        float elapsed = 0f;

        while (elapsed < dur && !IsDead)
        {
            elapsed += Time.deltaTime;
            if (forwardPerSec > 0f) controller.Move(new Vector3(0f, 0f, forwardPerSec * Time.deltaTime));
            if (elapsed > 0.15f && controller.isGrounded && verticalVelocity <= 0f) break;   // landed early
            yield return null;
        }

        ResetAnimSpeed();
        suppressFreeFall = false;
        activeParkourRoutine = null;
    }
}



