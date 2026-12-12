using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerRunner : MonoBehaviour
{
    [Header("Forward Speed")]
    public float startSpeed = 10f;
    public float maxSpeed = 24f;
    public float speedIncreaseRate = 0.2f;
    [HideInInspector] public float currentSpeed;

    [Header("Lanes (Left = -2.5, Center = 0, Right = 2.5)")]
    public float laneDistance = 2.5f;
    public float laneSwitchSpeed = 14f;
    private int currentLane = 1; // 0 = Left, 1 = Center, 2 = Right

    [Header("Jump & Gravity (Height 1.8m, Gravity -30)")]
    public float jumpHeight = 1.8f;
    public float gravity = -30f;
    private float verticalVelocity;

    [Header("Slide")]
    public float slideDuration = 0.7f;
    private bool isSliding;
    private float slideTimer;
    private float originalHeight;
    private Vector3 originalCenter;

    [Header("Combat & Stats")]
    public int maxHealth = 100;
    public int currentHealth;
    public int score;
    public float attackRange = 2.2f;
    public LayerMask enemyLayer;

    private CharacterController controller;
    private Animator animator;
    private bool isDead;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int MotionSpeedHash = Animator.StringToHash("MotionSpeed");
    private static readonly int GroundedHash = Animator.StringToHash("Grounded");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int FreeFallHash = Animator.StringToHash("FreeFall");

    void Start()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();

        originalHeight = controller.height;
        originalCenter = controller.center;
        currentSpeed = startSpeed;
        currentHealth = maxHealth;

        if (animator != null)
            animator.applyRootMotion = false;
    }

    void Update()
    {
        if (isDead) return;

        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null) return;

        currentSpeed = Mathf.Min(maxSpeed, currentSpeed + speedIncreaseRate * Time.deltaTime);

        if ((kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) && currentLane > 0)
            currentLane--;
        if ((kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) && currentLane < 2)
            currentLane++;

        bool grounded = controller.isGrounded;
        if (grounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        if (kb.spaceKey.wasPressedThisFrame && grounded)
        {
            if (isSliding) EndSlide();
            verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * jumpHeight);

            if (animator != null)
                animator.SetBool(JumpHash, true);
        }

        if ((kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) && !isSliding)
            StartSlide();

        if (isSliding)
        {
            slideTimer -= Time.deltaTime;
            if (slideTimer <= 0f) EndSlide();
        }

        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            Attack();

        verticalVelocity += gravity * Time.deltaTime;
        float targetX = (currentLane - 1) * laneDistance;
        float moveX = (targetX - transform.position.x) * laneSwitchSpeed;

        Vector3 velocity = new Vector3(moveX, verticalVelocity, currentSpeed);
        controller.Move(velocity * Time.deltaTime);

        UpdateAnimator(grounded);

        score += Mathf.RoundToInt(currentSpeed * Time.deltaTime * 10f);
        if (transform.position.y < -5f)
            Die();
    }

    void UpdateAnimator(bool grounded)
    {
        if (animator == null) return;

        animator.SetFloat(SpeedHash, currentSpeed);
        animator.SetFloat(MotionSpeedHash, 1f);
        animator.SetBool(GroundedHash, grounded);

        if (grounded)
        {
            animator.SetBool(JumpHash, false);
            animator.SetBool(FreeFallHash, false);
        }
        else if (verticalVelocity < -1f)
        {
            animator.SetBool(FreeFallHash, true);
        }
    }

    void StartSlide()
    {
        isSliding = true;
        slideTimer = slideDuration;
        controller.height = originalHeight * 0.5f;
        controller.center = new Vector3(originalCenter.x, originalCenter.y * 0.5f, originalCenter.z);
    }

    void EndSlide()
    {
        isSliding = false;
        controller.height = originalHeight;
        controller.center = originalCenter;
    }

    void Attack()
    {
        Vector3 attackOrigin = transform.position + Vector3.up * 1f + transform.forward * 1.2f;
        Collider[] hits = Physics.OverlapSphere(attackOrigin, attackRange, enemyLayer);
        foreach (Collider hit in hits)
        {
            Destroy(hit.gameObject);
            score += 100;
        }
    }

    public void TakeDamage(int damage)
    {
        if (isDead) return;
        currentHealth -= damage;
        if (currentHealth <= 0)
            Die();
    }

    void Die()
    {
        isDead = true;
        Debug.Log("Game Over! Final Score: " + score);
    }
}