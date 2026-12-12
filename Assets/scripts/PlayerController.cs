using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float forwardSpeed = 10f;
    public float laneDistance = 3f;
    public float laneChangeSpeed = 20f;

    [Header("Jump")]
    public float jumpHeight = 2f;
    public float gravity = -25f;

    [Header("Slide")]
    public float slideDuration = 0.8f;
    public float slideHeight = 0.8f;

    [Header("Health")]
    public int maxHealth = 3;
    public float invincibleTime = 1.5f;

    public int Health { get; private set; }

    CharacterController controller;
    Renderer[] renderers;
    Vector3 startPosition;
    int currentLane = 1; // 0 = left, 1 = middle, 2 = right
    float verticalVelocity;
    float normalHeight;
    Vector3 normalCenter;
    bool isSliding;
    float slideTimer;
    float invincibleTimer;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        renderers = GetComponentsInChildren<Renderer>();
        normalHeight = controller.height;
        normalCenter = controller.center;
        startPosition = transform.position;
        Health = maxHealth;
    }

    void Update()
    {
        // Blink while invincible after a hit
        if (invincibleTimer > 0f)
        {
            invincibleTimer -= Time.deltaTime;
            bool visible = invincibleTimer <= 0f || Mathf.Repeat(invincibleTimer * 10f, 1f) > 0.5f;
            SetVisible(visible);
        }

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        // Lane switching
        if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
            currentLane = Mathf.Max(0, currentLane - 1);
        if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
            currentLane = Mathf.Min(2, currentLane + 1);

        // Jump & slide (only on the ground)
        if (controller.isGrounded)
        {
            if (verticalVelocity < 0f) verticalVelocity = -2f;

            if (kb.spaceKey.wasPressedThisFrame)
            {
                if (isSliding) EndSlide();
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
            else if (kb.sKey.wasPressedThisFrame && !isSliding)
            {
                StartSlide();
            }
        }

        verticalVelocity += gravity * Time.deltaTime;

        if (isSliding)
        {
            slideTimer -= Time.deltaTime;
            if (slideTimer <= 0f) EndSlide();
        }

        // Auto-run forward + move to the target lane
        float targetX = (currentLane - 1) * laneDistance;
        float newX = Mathf.MoveTowards(transform.position.x, targetX, laneChangeSpeed * Time.deltaTime);

        Vector3 move = new Vector3(
            newX - transform.position.x,
            verticalVelocity * Time.deltaTime,
            forwardSpeed * Time.deltaTime);

        controller.Move(move);
    }

    // Called by Obstacle.cs when we touch a dish or a billboard
    public void TakeHit(int damage)
    {
        if (invincibleTimer > 0f) return;

        Health -= damage;
        invincibleTimer = invincibleTime;
        Debug.Log("Hit! Health = " + Health);

        if (Health <= 0) Die();
    }

    void Die()
    {
        Debug.Log("GAME OVER - restarting from the beginning");

        controller.enabled = false;
        transform.position = startPosition;
        controller.enabled = true;

        if (isSliding) EndSlide();
        currentLane = 1;
        verticalVelocity = 0f;
        Health = maxHealth;
        invincibleTimer = invincibleTime;

        ObstacleSpawner spawner = FindFirstObjectByType<ObstacleSpawner>();
        if (spawner != null) spawner.ResetSpawner();
    }

    void SetVisible(bool visible)
    {
        foreach (Renderer r in renderers)
            if (r != null) r.enabled = visible;
    }

    void StartSlide()
    {
        isSliding = true;
        slideTimer = slideDuration;
        controller.height = slideHeight;
        controller.center = new Vector3(
            normalCenter.x,
            normalCenter.y - (normalHeight - slideHeight) / 2f,
            normalCenter.z);
    }

    void EndSlide()
    {
        isSliding = false;
        controller.height = normalHeight;
        controller.center = normalCenter;
    }
}
