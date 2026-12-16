using UnityEngine;

public class DroppedCop : MonoBehaviour
{
    [Header("Movement & Drop")]
    public float dropGravity = -24f;
    public float runTowardPlayerSpeed = 5.5f;
    public float groundY = 0f;
    public float punchKnockbackSpeed = 28f;
    public float punchUpwardVelocity = 11f;

    [Header("Hit Detection")]
    public float hitRadius = 0.85f;
    public int contactDamage = 1;

    private Animator animator;
    private PlayerRunner player;
    private float verticalVelocity;
    private bool hasLanded;
    private bool isKnockedOut;
    private Vector3 knockbackVelocity;
    private float despawnTimer = 12f;

    public void Initialize(PlayerRunner targetPlayer, float targetGroundY, float approachSpeed)
    {
        player = targetPlayer;
        groundY = targetGroundY;
        runTowardPlayerSpeed = approachSpeed;
    }

    void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        if (player == null)
            player = FindFirstObjectByType<PlayerRunner>();
    }

    void Update()
    {
        despawnTimer -= Time.deltaTime;
        if (despawnTimer <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        if (isKnockedOut)
        {
            knockbackVelocity.y += dropGravity * Time.deltaTime;
            transform.position += knockbackVelocity * Time.deltaTime;
            transform.Rotate(new Vector3(420f, 180f, 0f) * Time.deltaTime);
            return;
        }

        if (!hasLanded)
        {
            verticalVelocity += dropGravity * Time.deltaTime;
            Vector3 pos = transform.position;
            pos.y += verticalVelocity * Time.deltaTime;

            if (pos.y <= groundY)
            {
                pos.y = groundY;
                verticalVelocity = 0f;
                hasLanded = true;
                if (animator != null)
                {
                    animator.SetBool("Grounded", true);
                    animator.SetFloat("Speed", 5f);
                }
            }
            transform.position = pos;
        }
        else
        {
            // Face the player (-Z) and charge down the lane
            transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            transform.position += Vector3.back * (runTowardPlayerSpeed * Time.deltaTime);
        }

        if (player == null || player.IsDead) return;

        // Despawn once well behind the player
        if (transform.position.z < player.transform.position.z - 12f)
        {
            Destroy(gameObject);
            return;
        }

        // Check proximity to player
        Vector3 toCop = transform.position - player.transform.position;
        float horizontalDist = new Vector2(toCop.x, toCop.z).magnitude;
        float verticalDiff = Mathf.Abs(toCop.y);

        if (horizontalDist <= hitRadius && verticalDiff <= 1.3f)
        {
            if (player.IsPunching)
            {
                KnockOut(toCop.x >= 0f ? 1f : -1f);
            }
            else
            {
                player.TakeHit(contactDamage);
                Destroy(gameObject);
            }
        }
    }

    public void KnockOut(float sideDir)
    {
        if (isKnockedOut) return;
        isKnockedOut = true;
        despawnTimer = 2.5f;
        knockbackVelocity = new Vector3(sideDir * 8f, punchUpwardVelocity, punchKnockbackSpeed);
    }
}
