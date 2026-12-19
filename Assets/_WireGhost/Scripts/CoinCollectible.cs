using UnityEngine;

public class CoinCollectible : MonoBehaviour
{
    [Header("Motion (Subway Surfers style)")]
    public float rotateSpeed = 180f;
    public float floatAmplitude = 0.2f;
    public float floatFrequency = 2.5f;

    [Header("Pickup")]
    public int value = 1;
    public AudioClip pickupSound;
    public GameObject pickupVfx;

    public static int TotalCoins { get; private set; }

    private Vector3 startPos;
    private float phaseOffset;

    void Start()
    {
        startPos = transform.position;
        phaseOffset = transform.position.z * 0.6f;
    }

    void Update()
    {
        transform.Rotate(0f, rotateSpeed * Time.deltaTime, 0f, Space.World);
        float newY = startPos.y + Mathf.Sin(Time.time * floatFrequency + phaseOffset) * floatAmplitude;
        transform.position = new Vector3(startPos.x, newY, startPos.z);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") || other.GetComponent<CharacterController>() != null)
        {
            TotalCoins += value;

            if (pickupSound != null)
                AudioSource.PlayClipAtPoint(pickupSound, transform.position);

            if (pickupVfx != null)
                Instantiate(pickupVfx, transform.position, Quaternion.identity);

            Destroy(gameObject);
        }
    }

    public static void ResetCoins()
    {
        TotalCoins = 0;
    }
}
