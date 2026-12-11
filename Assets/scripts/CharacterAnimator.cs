using UnityEngine;

public class CharacterAnimator : MonoBehaviour
{
    public Transform armL, armR, legL, legR, body;
    public float swingSpeed = 12f;
    public float swingAngle = 45f;

    CharacterController controller;

    void Start()
    {
        controller = GetComponentInParent<CharacterController>();
    }

    void Update()
    {
        bool grounded = controller == null || controller.isGrounded;
        bool sliding = controller != null && controller.height < 1.5f;

        float swing = Mathf.Sin(Time.time * swingSpeed) * swingAngle;

        if (!grounded)
        {
            Set(armL, -150f); Set(armR, -150f);
            Set(legL, 20f); Set(legR, -20f);
        }
        else
        {
            Set(armL, swing); Set(armR, -swing);
            Set(legL, -swing); Set(legR, swing);
        }

        if (body != null)
        {
            Quaternion target = sliding ? Quaternion.Euler(-70f, 0, 0) : Quaternion.identity;
            body.localRotation = Quaternion.Slerp(body.localRotation, target, 12f * Time.deltaTime);
        }
    }

    void Set(Transform t, float angle)
    {
        if (t != null) t.localRotation = Quaternion.Euler(angle, 0, 0);
    }
}