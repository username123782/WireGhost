using UnityEngine;

// Cop drops from the helicopter, lands, waits in a fighting stance,
// jabs the player when he gets close, and dies instantly (falls backwards)
// when the player punches him.
public class DroppedCop : MonoBehaviour
{
    [Header("Drop")]
    public float dropGravity = -24f;
    public float groundY = 0f;

    [Header("Jab Attack")]
    [Tooltip("Cop starts the jab when the player is this close (Z distance, in front of the cop).")]
    public float attackTriggerDistance = 2.6f;
    [Tooltip("Lane tolerance: how far sideways the player can be and still get jabbed.")]
    public float laneTolerance = 1.2f;
    [Tooltip("Seconds from jab start until the fist connects.")]
    public float jabHitDelay = 0.18f;
    [Tooltip("Total jab time before the cop can jab again.")]
    public float jabDuration = 0.6f;
    [Tooltip("Distance at the moment of impact within which the jab lands.")]
    public float jabReach = 2.5f;
    [Tooltip("Player above this height difference (jumping) dodges the jab.")]
    public float jabVerticalReach = 1.3f;
    public int contactDamage = 1;

    [Header("Death")]
    [Tooltip("How long the body stays on the floor before disappearing.")]
    public float deathLingerTime = 1.5f;
    public float facingYawOffset = 0f;

    // kept so older code (HelicopterCopDropper / editor tools) still compiles
    [HideInInspector] public float runTowardPlayerSpeed = 0f;
    [HideInInspector] public float hitRadius = 0.85f;
    [HideInInspector] public float punchKnockbackSpeed = 0f;
    [HideInInspector] public float punchUpwardVelocity = 0f;

    private Animator animator;
    private PlayerRunner player;
    private float verticalVelocity;
    private bool hasLanded;
    private bool isDead;
    private bool isAttacking;
    private bool damageDealt;
    private float attackTime;
    private float despawnTimer = 20f;

    private static readonly int AnimGrounded = Animator.StringToHash("Grounded");
    private static readonly int AnimSpeed = Animator.StringToHash("Speed");
    private static readonly int AnimAttack = Animator.StringToHash("Attack");
    private static readonly int AnimDie = Animator.StringToHash("Die");

    private Quaternion TargetYawRotation => Quaternion.Euler(0f, 180f + facingYawOffset, 0f);

    public void Initialize(PlayerRunner targetPlayer, float targetGroundY, float approachSpeed)
    {
        player = targetPlayer;
        groundY = targetGroundY;
        hasLanded = false;
        isDead = false;
        isAttacking = false;
        damageDealt = false;
        attackTime = 0f;
        verticalVelocity = 0f;
        transform.rotation = TargetYawRotation;
        // approachSpeed is ignored now: cops stand still and wait.
    }

    void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        if (player == null)
            player = FindFirstObjectByType<PlayerRunner>();

        foreach (Rigidbody r in GetComponentsInChildren<Rigidbody>())
        {
            r.isKinematic = true;
            r.useGravity = false;
            r.constraints = RigidbodyConstraints.FreezeAll;
        }

        transform.rotation = TargetYawRotation;
    }

    void Update()
    {
        despawnTimer -= Time.deltaTime;
        if (despawnTimer <= 0f)
        {
            // Disabled so cops do not vanish
            return;
        }

        // Dead: the animation does all the work, nothing moves in code.
        if (isDead) return;

        if (!hasLanded)
        {
            DropStep();
            return;
        }

        if (player == null || player.IsDead) return;

        // Despawn once well behind the player
        if (transform.position.z < player.transform.position.z - 12f)
        {
            // Disabled so cops stay for respawn
            return;
        }

        if (isAttacking)
            UpdateJab();
        else
            CheckStartJab();
    }

    void DropStep()
    {
        transform.rotation = TargetYawRotation;

        verticalVelocity += dropGravity * Time.deltaTime;
        Vector3 pos = transform.position;
        pos.y += verticalVelocity * Time.deltaTime;

        if (pos.y <= groundY)
        {
            pos.y = groundY;
            verticalVelocity = 0f;
            hasLanded = true;
            transform.rotation = TargetYawRotation;
            if (animator != null)
            {
                animator.SetBool(AnimGrounded, true);
                animator.SetFloat(AnimSpeed, 0f);
            }
        }
        transform.position = pos;
    }

    void CheckStartJab()
    {
        Vector3 toCop = transform.position - player.transform.position;
        bool inFront = toCop.z <= attackTriggerDistance && toCop.z > -1f;
        bool sameLane = Mathf.Abs(toCop.x) <= laneTolerance;

        if (inFront && sameLane)
        {
            isAttacking = true;
            damageDealt = false;
            attackTime = 0f;
            if (animator != null)
                animator.SetTrigger(AnimAttack);
        }
    }

    void UpdateJab()
    {
        attackTime += Time.deltaTime;

        if (!damageDealt && attackTime >= jabHitDelay)
        {
            damageDealt = true;
            Vector3 d = player.transform.position - transform.position;
            float flatDist = new Vector2(d.x, d.z).magnitude;
            if (flatDist <= jabReach && Mathf.Abs(d.y) <= jabVerticalReach)
                player.TakeHit(contactDamage);
        }

        if (attackTime >= jabDuration)
            isAttacking = false;
    }

    // Called by PlayerRunner when the player's punch connects. Instant death.
    public void KnockOut(float sideDir)
    {
        if (isDead) return;
        isDead = true;
        isAttacking = false;
        despawnTimer = deathLingerTime;

        // Stop colliding / being punched again
        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.enabled = false;

        if (animator != null)
        {
            animator.ResetTrigger(AnimAttack);
            animator.SetTrigger(AnimDie);
        }
    }
}

