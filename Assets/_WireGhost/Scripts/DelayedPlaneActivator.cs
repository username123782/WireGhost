using UnityEngine;

public class DelayedPlaneActivator : MonoBehaviour
{
    public GameObject targetPlane;
    public float delaySeconds = 120f;

    private bool activated = false;
    private float timer = 0f;

    void Start()
    {
        if (targetPlane != null)
            targetPlane.SetActive(false);
    }

    void Update()
    {
        if (activated || targetPlane == null) return;
        timer += Time.deltaTime;
        if (timer >= delaySeconds)
        {
            activated = true;
            PlayerRunner player = FindFirstObjectByType<PlayerRunner>();
            if (player != null)
                targetPlane.transform.position = new Vector3(0f, player.transform.position.y + 14f, player.transform.position.z + 45f);
            targetPlane.SetActive(true);
            Debug.Log("[2MinCourse] Helicopter activated!");
        }
    }
}
