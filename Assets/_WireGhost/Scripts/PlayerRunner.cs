using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerRunner : MonoBehaviour
{
    public bool isClimbingLedge = false;
    public float climbClipLength = 2.0f;
    public float vaultClipLength = 0.9f;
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
    public float parkourCheckDistance = 2.8f;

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
    public int maxHealth = 3;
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

    private static readonly int AnimSpeed = Animator.StringToHash("Speed");
    private static readonly int AnimGrounded = Animator.StringToHash("Grounded");
    private static readonly int AnimJump = Animator.StringToHash("Jump");
    private static readonly int AnimFreeFall = Animator.StringToHash("FreeFall");
    private static readonly int AnimMotionSpeed = Animator.StringToHash("MotionSpeed");
    private static readonly int AnimSlide = Animator.StringToHash("Slide");
    private static readonly int AnimPunch = Animator.StringToHash("Punch");
    private static readonly int AnimDie = Animator.StringToHash("Die");
    private static readonly int AnimLandRoll = Animator.StringToHash("LandRoll");
    private static readonly int AnimHighJump = Animator.StringToHash("HighJump");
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

        if (!isClimbingLedge)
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
        if (IsSliding) return;

        verticalVelocity = jumpForce;
        fallStartY = transform.position.y;

        if (animator != null)
        {
            // Check for a higher obstacle / ledge ahead
            Vector3 chestOrigin = transform.position + Vector3.up * 0.9f;
            Vector3 highOrigin = transform.position + Vector3.up * 1.9f;

            bool blockedLow = Physics.Raycast(chestOrigin, Vector3.forward, parkourCheckDistance);
            bool blockedHigh = Physics.Raycast(highOrigin, Vector3.forward, parkourCheckDistance);

            if (blockedLow && !blockedHigh)
            {
                animator.SetTrigger(AnimHighJump);
            }
            else if (blockedLow && blockedHigh)
            {
                animator.SetTrigger(AnimLedgeGrab);
            }
            else
            {
                animator.SetBool(AnimJump, true);
            }
        }
    }

    void TryStartSlide()
    {
        if (IsSliding || slideCooldownTimer > 0f) return;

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
        if (IsPunching || punchCooldownTimer > 0f || IsSliding) return;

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

        if (animator != null)
        {
            animator.SetFloat(AnimSpeed, 0f);
            animator.SetTrigger(AnimDie);
        }

        yield return new WaitForSeconds(respawnDelay);
        Respawn();
    }

    public void Respawn()
    {
        Debug.Log("Respawning from the beginning! Score reached: " + Mathf.FloorToInt(score));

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
            animator.ResetTrigger(AnimHighJump);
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
            if (dropDist >= rollDropHeight && !IsSliding && !IsPunching && animator != null)
            {
                animator.SetTrigger(AnimLandRoll);
            }
        }
        else if (!grounded && transform.position.y > fallStartY)
        {
            fallStartY = transform.position.y;
        }

        wasGrounded = grounded;

        if (animator != null)
        {
            float animSpeedMult = Mathf.Clamp(forwardSpeed / runAnimReferenceSpeed, minRunAnimSpeed, maxRunAnimSpeed);

            animator.SetFloat(AnimSpeed, 6f);
            animator.SetFloat(AnimMotionSpeed, animSpeedMult);
            animator.SetBool(AnimGrounded, grounded);
            animator.SetBool(AnimSlide, IsSliding);

            if (grounded && verticalVelocity <= 0f)
                animator.SetBool(AnimJump, false);

            animator.SetBool(AnimFreeFall, !grounded && verticalVelocity < -1.5f);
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

    void OnTriggerEnter(Collider other)
    {
        ParkourZone zone = other.GetComponent<ParkourZone>();
        if (zone == null || animator == null || IsDead) return;

        switch (zone.actionType)
        {
            case ParkourActionType.FreehangClimb:
                if (isClimbingLedge) break;
                animator.ResetTrigger(AnimLedgeGrab);
                animator.SetTrigger(AnimLedgeGrab);
                if (activeParkourRoutine != null) StopCoroutine(activeParkourRoutine); animator.speed = 1f;
                activeParkourRoutine = StartCoroutine(ClimbLedgeRoutine(
                    zone.climbTargetY + 0.05f,
                    zone.climbEndZ,
                    zone.climbDuration,
                    zone.climbForwardClearance));
                break;

            case ParkourActionType.VaultOverBox:
                animator.ResetTrigger(AnimHighJump);
                animator.SetTrigger(AnimHighJump);
                if (activeParkourRoutine != null) StopCoroutine(activeParkourRoutine); animator.speed = 1f;
                activeParkourRoutine = StartCoroutine(VaultOverBoxRoutine(
                    zone.vaultBoostY,
                    zone.vaultBoostZ,
                    zone.vaultDuration));
                break;

            case ParkourActionType.FallToRoll:
                if (!IsSliding && !IsPunching && Time.time - lastRollTriggerTime > 0.6f)
                {
                    lastRollTriggerTime = Time.time;
                    animator.ResetTrigger(AnimLandRoll);
                    animator.SetTrigger(AnimLandRoll);
                }
                break;
        }
    }

        IEnumerator ClimbLedgeRoutine(float targetY, float endZ, float duration, float forwardClearance)
    {
        isClimbingLedge = true;
        float prevAnimSpeed = animator.speed;
        float dur = Mathf.Max(0.3f, duration);
        animator.speed = Mathf.Clamp(climbClipLength / dur, 0.8f, 1.6f);

        float startY = transform.position.y;
        float deckY = Mathf.Max(startY, targetY);
        float liftTime = dur * 0.6f;
        float mantleTime = dur * 0.4f;

        // Phase 1: straight up, no horizontal push into the wall
        float t = 0f;
        while (t < liftTime && !IsDead)
        {
            t += Time.deltaTime;
            float s = Mathf.Clamp01(t / liftTime);
            float y = Mathf.Lerp(startY, deckY + 0.1f, s * s * (3f - 2f * s));
            verticalVelocity = 0f;
            controller.Move(new Vector3(0f, y - transform.position.y, 0f));
            yield return null;
        }

        // Phase 2: forward over the lip while slightly above the deck
        t = 0f;
        float fwdPerSec = forwardClearance / mantleTime;
        while (t < mantleTime && !IsDead)
        {
            t += Time.deltaTime;
            verticalVelocity = 0f;
            controller.Move(new Vector3(0f, 0f, fwdPerSec * Time.deltaTime));
            yield return null;
        }

        // Phase 3: run across the deck; small downward move keeps the controller grounded
        while (!IsDead && transform.position.z < endZ)
        {
            verticalVelocity = 0f;
            controller.Move(new Vector3(0f, -3f * Time.deltaTime, forwardSpeed * Time.deltaTime));
            yield return null;
        }

        animator.speed = prevAnimSpeed;
        isClimbingLedge = false;
        verticalVelocity = -5f;
        activeParkourRoutine = null;
    }

    IEnumerator VaultOverBoxRoutine(float boostY, float forwardDist, float duration)
    {
        float prevAnimSpeed = animator.speed;
        animator.speed = Mathf.Clamp(vaultClipLength / Mathf.Max(0.2f, duration), 0.8f, 1.6f);
        verticalVelocity = Mathf.Max(verticalVelocity, boostY);   // launch only; gravity does the arc
        float forwardPerSec = forwardDist / Mathf.Max(0.12f, duration);
        float elapsed = 0f;

        while (elapsed < duration && !IsDead)
        {
            elapsed += Time.deltaTime;
            if (forwardPerSec > 0f) controller.Move(new Vector3(0f, 0f, forwardPerSec * Time.deltaTime));
            yield return null;
        }

        animator.speed = prevAnimSpeed;
        activeParkourRoutine = null;
    }
}



