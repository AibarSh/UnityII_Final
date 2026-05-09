using UnityEngine;
using UnityEngine.InputSystem;

public class TankTurretAimAdv : MonoBehaviour
{
    public enum RotationAxis { X, Y, Z }

    [Header("References")]
    public Transform turretTransform;   // The turret to rotate
    public Transform hullTransform;     // The tank hull (used as reference)
    public Transform target;            // ✅ Target object (e.g. a sphere) to aim at

    [Header("Aiming")]
    public float turretTurnSpeed = 90f;
    public float yawOffset = 0f;
    public RotationAxis rotationAxis = RotationAxis.Y;
    [Tooltip("Set to 1 for default, -1 to invert the rotation direction.")]
    public int rotationDirection = 1;

    [Header("Constraints")]
    [Tooltip("When enabled, turret rotation will be clamped between -maxLeftAngle and +maxRightAngle (degrees) relative to the hull forward.")]
    public bool constraints = false;
    [Tooltip("Maximum angle the turret can rotate to the left (positive degrees). The left limit is applied as -maxLeftAngle.")]
    [Range(0f, 180f)] public float maxLeftAngle = 90f;
    [Tooltip("Maximum angle the turret can rotate to the right (positive degrees).")]
    [Range(0f, 180f)] public float maxRightAngle = 90f;

    [Header("Input Actions")]
    [Tooltip("Reference to the FreezeTurret action from your Input Actions asset.")]
    public InputActionReference freezeTurretAction;

    private float currentLocalAngle = 0f; // stored in signed degrees (-180..180)
    private bool freezeTurret = false;

    void OnEnable()
    {
        if (freezeTurretAction != null && freezeTurretAction.action != null)
        {
            freezeTurretAction.action.Enable();
            freezeTurretAction.action.performed += OnFreezeTurretPerformed;
        }
    }

    void OnDisable()
    {
        if (freezeTurretAction != null && freezeTurretAction.action != null)
        {
            freezeTurretAction.action.performed -= OnFreezeTurretPerformed;
            freezeTurretAction.action.Disable();
        }
    }

    private void OnFreezeTurretPerformed(InputAction.CallbackContext ctx)
    {
        freezeTurret = !freezeTurret;
    }

    void Start()
    {
        if (turretTransform != null)
        {
            Vector3 euler = turretTransform.localEulerAngles;
            float raw = 0f;
            switch (rotationAxis)
            {
                case RotationAxis.X: raw = euler.x; break;
                case RotationAxis.Y: raw = euler.y; break;
                case RotationAxis.Z: raw = euler.z; break;
            }
            // Convert 0..360 -> -180..180 to get a signed starting angle
            currentLocalAngle = Mathf.DeltaAngle(0f, raw);

            // If constraints are active, ensure initial angle is within allowed range
            if (constraints)
            {
                float clamped = ClampToLimits(currentLocalAngle);
                currentLocalAngle = clamped;
                // apply the clamped angle immediately to avoid snapping later
                ApplyLocalAngleImmediate(currentLocalAngle);
            }
        }
    }

    void Update()
    {
        if (turretTransform == null || hullTransform == null || target == null)
            return;

        if (freezeTurret)
            return;

        // Direction from hull to target (ignoring height difference)
        Vector3 toTarget = target.position - hullTransform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.001f)
            return;
        toTarget.Normalize();

        // Desired yaw relative to world (0..360)
        float targetYaw = Quaternion.LookRotation(toTarget, Vector3.up).eulerAngles.y + yawOffset;
        float hullYaw = hullTransform.eulerAngles.y;

        // Compute the base desired local angle (signed -180..180) relative to hull forward
        float baseDesiredLocalAngle = Mathf.DeltaAngle(hullYaw, targetYaw);

        // If constraints enabled, clamp the base desired angle to the allowed range
        if (constraints)
        {
            baseDesiredLocalAngle = ClampToLimits(baseDesiredLocalAngle);
        }

        // Apply rotationDirection inversion after clamping the base angle so constraints are hull-relative
        float desiredLocalAngle = baseDesiredLocalAngle * rotationDirection;

        // Smoothly rotate currentLocalAngle toward desiredLocalAngle (both are signed angles)
        currentLocalAngle = Mathf.MoveTowardsAngle(
            currentLocalAngle, desiredLocalAngle, turretTurnSpeed * Time.deltaTime
        );

        // OPTIONAL: if constraints are enabled, keep currentLocalAngle clamped (protect against small overshoot)
        if (constraints)
        {
            // We must clamp using the same coordinate-space used above (desiredLocalAngle is after rotationDirection)
            // Convert currentLocalAngle back to base space (undo rotationDirection), clamp, then re-apply rotationDirection.
            float baseCurrent = currentLocalAngle * rotationDirection;
            baseCurrent = ClampToLimits(baseCurrent);
            currentLocalAngle = baseCurrent * rotationDirection;
        }

        // Apply to turret (convert signed angle to 0..360 for Euler assignment)
        float finalEulerAngle = currentLocalAngle;
        if (finalEulerAngle < 0f) finalEulerAngle += 360f;

        Vector3 localEuler = Vector3.zero;
        switch (rotationAxis)
        {
            case RotationAxis.X: localEuler.x = finalEulerAngle; break;
            case RotationAxis.Y: localEuler.y = finalEulerAngle; break;
            case RotationAxis.Z: localEuler.z = finalEulerAngle; break;
        }
        turretTransform.localEulerAngles = localEuler;
    }

    /// <summary>
    /// Clamps a signed base-local angle (relative to hull forward, -180..180) to [-maxLeftAngle, +maxRightAngle].
    /// </summary>
    private float ClampToLimits(float baseSignedAngle)
    {
        float min = -Mathf.Abs(maxLeftAngle);
        float max = Mathf.Abs(maxRightAngle);
        return Mathf.Clamp(baseSignedAngle, min, max);
    }

    /// <summary>
    /// Immediately applies a signed local angle to the turret transform (bypassing smoothing).
    /// Expects angle in signed degrees (-180..180) after rotationDirection has been applied if needed.
    /// </summary>
    private void ApplyLocalAngleImmediate(float signedLocalAngle)
    {
        float finalEulerAngle = signedLocalAngle;
        if (finalEulerAngle < 0f) finalEulerAngle += 360f;

        Vector3 localEuler = Vector3.zero;
        switch (rotationAxis)
        {
            case RotationAxis.X: localEuler.x = finalEulerAngle; break;
            case RotationAxis.Y: localEuler.y = finalEulerAngle; break;
            case RotationAxis.Z: localEuler.z = finalEulerAngle; break;
        }
        turretTransform.localEulerAngles = localEuler;
    }
}