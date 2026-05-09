using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class TankRecovery : MonoBehaviour
{
    [Header("Recovery Settings")]
    public float flipDetectionThreshold = 0.2f;
    public float recoveryRaiseAmount = 2.0f;
    public float recoveryDuration = 1.0f; // seconds for smooth recovery
    public float flipDelay = 2.0f;        // seconds before UI appears and recovery allowed

    [Header("References")]
    public Rigidbody rb;                  // assign in inspector or will auto-find
    public GameObject recoveryUI;         // assign your UI GameObject (Image/Text/Panel)
    public InputAction recoveryAction;    // assign your Recovery InputAction

    private bool isFlipped = false;
    private bool canRecover = false;
    private bool isRecovering = false;
    private float flipStartTime = 0f;

    void Awake()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();
        if (recoveryUI != null)
            recoveryUI.SetActive(false);
    }

    void OnEnable()
    {
        recoveryAction?.Enable();
    }

    void OnDisable()
    {
        recoveryAction?.Disable();
    }

    void Update()
    {
        // Only allow recovery if not currently recovering or paused
        if (isRecovering || PauseState.IsPaused)
        {
            if (recoveryUI != null) recoveryUI.SetActive(false);
            return;
        }

        // Detect flipped state
        bool currentlyFlipped = IsFlipped();

        // Flipping just started
        if (currentlyFlipped && !isFlipped)
        {
            isFlipped = true;
            flipStartTime = Time.time;
            canRecover = false;
        }
        // Flipping just ended
        else if (!currentlyFlipped && isFlipped)
        {
            isFlipped = false;
            canRecover = false;
            if (recoveryUI != null) recoveryUI.SetActive(false);
        }

        // If flipped and enough time has passed, show UI and allow recovery
        if (isFlipped && !canRecover && (Time.time - flipStartTime) >= flipDelay)
        {
            canRecover = true;
        }

        // Show/hide UI
        if (recoveryUI != null)
            recoveryUI.SetActive(isFlipped && canRecover);

        // If recover key is pressed and allowed, start recovery
        if (isFlipped && canRecover && recoveryAction != null && recoveryAction.WasPressedThisFrame())
        {
            StartCoroutine(SmoothRecover());
        }
    }

    public bool IsFlipped()
    {
        // Dot < 0 means upside down, threshold allows for leeway
        return Vector3.Dot(transform.up, Vector3.up) < flipDetectionThreshold;
    }

    IEnumerator SmoothRecover()
    {
        isRecovering = true;
        if (recoveryUI != null) recoveryUI.SetActive(false);

        // Store start & end positions/rotations
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;

        // Calculate target
        Vector3 targetPos = startPos + Vector3.up * recoveryRaiseAmount;
        Quaternion targetRot = Quaternion.LookRotation(transform.forward, Vector3.up);

        // Freeze physics during recovery
        rb.isKinematic = true;

        float elapsed = 0f;
        while (elapsed < recoveryDuration)
        {
            float t = elapsed / recoveryDuration;
            transform.position = Vector3.Lerp(startPos, targetPos, t);
            transform.rotation = Quaternion.Slerp(startRot, targetRot, t);

            elapsed += Time.deltaTime;
            yield return null;
        }

        // Snap to final position/rotation
        transform.position = targetPos;
        transform.rotation = targetRot;

        // Reset velocities
        rb.isKinematic = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        // End recovery
        isRecovering = false;
        isFlipped = false;
        canRecover = false;
    }
}