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
            player.TakeHit(damage);
        }
    }
}