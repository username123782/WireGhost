using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using DG.Tweening;

public class ParkourQTEController : MonoBehaviour
{
    public static ParkourQTEController Instance { get; private set; }

    [Header("References")]
    public Camera mainCamera;
    public Transform player;
    public GameObject qtePanel;        // Parent UI panel containing the button + timer ring/bar
    public Button qteButton;           // On-screen button player taps/clicks
    public Image timerFillImage;       // Optional: Filled Image (Radial/Horizontal) for countdown

    [Header("Timing & Slow-Mo")]
    [Range(0.05f, 0.5f)]
    public float slowMoScale = 0.2f;
    public float slowMoBlendIn = 0.15f;
    public float slowMoBlendOut = 0.25f;
    public float qteRealDuration = 1.8f; // Real-time seconds player has to hit the QTE

    [Header("Action Camera Offset (relative to Player)")]
    public Vector3 actionCamOffset = new Vector3(1.8f, 1.4f, -2.6f);
    public Vector3 actionCamLookOffset = new Vector3(0f, 1.1f, 0.8f);
    public float actionCamFOV = 52f;
    public float actionCamDutchRoll = -6f;

    [Header("Input")]
    public KeyCode triggerKey = KeyCode.Space;

    private bool isActive = false;
    private float timer = 0f;
    private Action onSuccessCallback;
    private Action onFailCallback;

    // Saved camera state to restore after QTE
    private Vector3 savedLocalPos;
    private Quaternion savedLocalRot;
    private float savedFOV;
    private float fixedDeltaBase;

    private Tween timeTween;
    private Tween fovTween;
    private Tween posTween;
    private Tween rotTween;

    private void Awake()
    {
        Instance = this;
        fixedDeltaBase = Time.fixedDeltaTime;

        if (mainCamera == null) mainCamera = Camera.main;
        if (player == null)
        {
            var p = GameObject.Find("KyleRobot");
            if (p != null) player = p.transform;
        }

        if (qtePanel != null) qtePanel.SetActive(false);
        if (qteButton != null)
        {
            qteButton.onClick.RemoveAllListeners();
            qteButton.onClick.AddListener(ConfirmQTE);
        }
    }

    private void Update()
    {
        if (!isActive) return;

        // Countdown in UNSCALED time so slow-mo doesn't freeze the timer
        timer -= Time.unscaledDeltaTime;
        if (timerFillImage != null)
            timerFillImage.fillAmount = Mathf.Clamp01(timer / qteRealDuration);

        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            ConfirmQTE();
            return;
        }

        if (timer <= 0f)
        {
            EndQTE(false);
        }
    }

    /// <summary>
    /// Call this right when the player enters a jump/climb/roll moment.
    /// </summary>
    public bool StartQTE(Action onSuccess = null, Action onFail = null)
    {
        if (isActive || mainCamera == null || player == null) return false;

        isActive = true;
        timer = qteRealDuration;
        onSuccessCallback = onSuccess;
        onFailCallback = onFail;

        // 1. Save current camera state
        savedLocalPos = mainCamera.transform.localPosition;
        savedLocalRot = mainCamera.transform.localRotation;
        savedFOV = mainCamera.fieldOfView;

        // 2. Kill any leftover tweens
        KillTweens();

        // 3. Smooth Slow-Mo (unscaled)
        timeTween = DOTween.To(
            () => Time.timeScale,
            x =>
            {
                Time.timeScale = x;
                Time.fixedDeltaTime = fixedDeltaBase * x;
            },
            slowMoScale,
            slowMoBlendIn
        ).SetUpdate(true).SetEase(Ease.OutQuad);

        // 4. Action Camera swing
        Vector3 worldTargetPos = player.TransformPoint(actionCamOffset);
        Vector3 lookTarget = player.TransformPoint(actionCamLookOffset);
        Quaternion targetRot = Quaternion.LookRotation(lookTarget - worldTargetPos) * Quaternion.Euler(0f, 0f, actionCamDutchRoll);

        posTween = mainCamera.transform.DOMove(worldTargetPos, slowMoBlendIn)
            .SetUpdate(true).SetEase(Ease.OutCubic);
        rotTween = mainCamera.transform.DORotateQuaternion(targetRot, slowMoBlendIn)
            .SetUpdate(true).SetEase(Ease.OutCubic);
        fovTween = mainCamera.DOFieldOfView(actionCamFOV, slowMoBlendIn)
            .SetUpdate(true).SetEase(Ease.OutCubic);

        // 5. Pop in the on-screen QTE button
        if (qtePanel != null)
        {
            qtePanel.SetActive(true);
            qtePanel.transform.localScale = Vector3.zero;
            qtePanel.transform.DOScale(1f, 0.18f).SetUpdate(true).SetEase(Ease.OutBack);
        }
        if (timerFillImage != null) timerFillImage.fillAmount = 1f;
        return true;
    }

    public void ConfirmQTE()
    {
        if (!isActive) return;
        EndQTE(true);
    }

    // Abort an open QTE without firing any callback (used on death / respawn).
    public void CancelQTE()
    {
        if (!isActive) return;
        onSuccessCallback = null;
        onFailCallback = null;
        EndQTE(false);
    }

    private void EndQTE(bool success)
    {
        isActive = false;
        KillTweens();

        if (qtePanel != null)
        {
            qtePanel.transform.DOScale(0f, 0.12f)
                .SetUpdate(true)
                .OnComplete(() => qtePanel.SetActive(false));
        }

        // Restore normal speed smoothly
        timeTween = DOTween.To(
            () => Time.timeScale,
            x =>
            {
                Time.timeScale = x;
                Time.fixedDeltaTime = fixedDeltaBase * x;
            },
            1f,
            slowMoBlendOut
        ).SetUpdate(true).SetEase(Ease.InQuad);

        // Restore camera smoothly
        posTween = mainCamera.transform.DOLocalMove(savedLocalPos, slowMoBlendOut)
            .SetUpdate(true).SetEase(Ease.OutCubic);
        rotTween = mainCamera.transform.DOLocalRotateQuaternion(savedLocalRot, slowMoBlendOut)
            .SetUpdate(true).SetEase(Ease.OutCubic);
        fovTween = mainCamera.DOFieldOfView(savedFOV, slowMoBlendOut)
            .SetUpdate(true).SetEase(Ease.OutCubic);

        if (success) onSuccessCallback?.Invoke();
        else onFailCallback?.Invoke();
    }

    private void KillTweens()
    {
        timeTween?.Kill();
        fovTween?.Kill();
        posTween?.Kill();
        rotTween?.Kill();
    }

    private void OnDestroy()
    {
        KillTweens();
        Time.timeScale = 1f;
        Time.fixedDeltaTime = fixedDeltaBase;
    }
}