using System.Collections;
using UnityEngine;

public class ParkourArcMover : MonoBehaviour
{
    public Animator animator;
    public bool IsBusy { get; private set; }
    CharacterController cc;

    void Awake() { cc = GetComponent<CharacterController>(); }

    void MoveTo(Vector3 target)
    {
        if (cc != null && cc.enabled) cc.Move(target - transform.position);
        else transform.position = target;
    }

    static float Smooth(float s) { s = Mathf.Clamp01(s); return s * s * (3f - 2f * s); }

    // y = 4*H*s*(1-s), z = D*s over T seconds
    public IEnumerator VaultArc(float T, float H, float D, float clipLength = 0f)
    {
        IsBusy = true;
        float old = animator ? animator.speed : 1f;
        if (animator && clipLength > 0f) animator.speed = clipLength / T;
        Vector3 start = transform.position;
        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        for (float t = 0f; t < T; t += Time.deltaTime)
        {
            float s = t / T;
            MoveTo(start + fwd * (D * s) + Vector3.up * (4f * H * s * (1f - s)));
            yield return null;
        }
        MoveTo(start + fwd * D);
        if (animator) animator.speed = old;
        IsBusy = false;
    }

    // first 65% straight up (pull-up), last 35% forward (mantle)
    public IEnumerator ClimbPath(float T, float dy, float dz, float clipLength = 0f)
    {
        IsBusy = true;
        float old = animator ? animator.speed : 1f;
        if (animator && clipLength > 0f) animator.speed = clipLength / T;
        Vector3 start = transform.position;
        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        for (float t = 0f; t < T; t += Time.deltaTime)
        {
            float s = t / T;
            float up = Smooth(s / 0.65f);
            float fw = Smooth((s - 0.65f) / 0.35f);
            MoveTo(start + Vector3.up * (dy * up) + fwd * (dz * fw));
            yield return null;
        }
        MoveTo(start + Vector3.up * dy + fwd * dz);
        if (animator) animator.speed = old;
        IsBusy = false;
    }

    // linear deceleration: x(t) = v0*t - v0*t^2/(2T), total distance v0*T/2
    public IEnumerator RollSlide(float T, float v0, float clipLength = 0f)
    {
        IsBusy = true;
        float old = animator ? animator.speed : 1f;
        if (animator && clipLength > 0f) animator.speed = clipLength / T;
        Vector3 start = transform.position;
        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        for (float t = 0f; t < T; t += Time.deltaTime)
        {
            MoveTo(start + fwd * (v0 * t - v0 * t * t / (2f * T)));
            yield return null;
        }
        MoveTo(start + fwd * (v0 * T * 0.5f));
        if (animator) animator.speed = old;
        IsBusy = false;
    }
}
