using UnityEngine;

// Attach to any obstacle prefab (dishes, billboards, AC units, etc.).
// Requires a Collider with "Is Trigger" checked.
public class Obstacle : MonoBehaviour
{
    public int damage = 1;

    void OnTriggerEnter(Collider other)
    {
        PlayerRunner player = other.GetComponentInParent<PlayerRunner>();
        if (player != null)
        {
            Debug.Log($"[OBSTACLE HIT] {name} | parent={(transform.parent != null ? transform.parent.name : "NONE")} | damage={damage}", gameObject);
            player.TakeHit(damage);
        }
    }
}
