using UnityEngine;

// Put on anything that should hurt the player (dishes, billboards...).
// The object needs a Collider with "Is Trigger" ticked.
public class Obstacle : MonoBehaviour
{
    public int damage = 1;

    void OnTriggerEnter(Collider other)
    {
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null) player.TakeHit(damage);
    }
}
