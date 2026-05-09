using UnityEngine;
using UnityEngine.InputSystem;

public class TankCannonAim : MonoBehaviour
{
    public Transform cannonTransform;
    public Transform aimTargetSphere; // Assign the sphere to aim at (fixated to camera)
    public float cannonElevateSpeed = 60f;
    public float pitchOffset = 0f;
    public float minPitch = -10f;
    public float maxPitch = 25f;
    public int rotationDirection = 1;
    public InputActionReference freezeCannonAction;
    public enum ElevationAxis { X, Y, Z }
    public ElevationAxis elevationAxis = ElevationAxis.X;

    private Quaternion initialLocalRotation;
    public float currentPitch = 0f;
    private bool freezeCannon = false;

    void Awake()
    {
        if (cannonTransform == null)
            Debug.LogWarning($"{nameof(TankCannonAim)}: No cannonTransform assigned.");
        if (aimTargetSphere == null)
            Debug.LogWarning($"{nameof(TankCannonAim)}: No aimTargetSphere assigned.");
    }

    void OnEnable()
    {
        if (freezeCannonAction && freezeCannonAction.action != null)
        {
            freezeCannonAction.action.Enable();
            freezeCannonAction.action.performed += OnFreezeCannonPerformed;
        }
    }

    void OnDisable()
    {
        if (freezeCannonAction && freezeCannonAction.action != null)
        {
            freezeCannonAction.action.performed -= OnFreezeCannonPerformed;
            freezeCannonAction.action.Disable();
        }
    }

    void OnDestroy()
    {
        if (freezeCannonAction && freezeCannonAction.action != null)
            freezeCannonAction.action.performed -= OnFreezeCannonPerformed;
    }

    void Start()
    {
        if (cannonTransform != null)
        {
            // Save the true prefab's local rotation as the base
            initialLocalRotation = cannonTransform.localRotation;
            currentPitch = 0f; // start at default
            ApplyCannonRotation(currentPitch);
        }

    }

    void Update()
    {
        if (cannonTransform == null || aimTargetSphere == null || freezeCannon)
            return;

        // 1️⃣ Get direction from the cannon’s pivot point to the aim target
        Vector3 targetDirWorld = aimTargetSphere.position - cannonTransform.position;

        // 2️⃣ Convert that target direction to the cannon’s parent local space (the turret base)
        Vector3 localTarget = cannonTransform.parent.InverseTransformDirection(targetDirWorld);

        // 3️⃣ Figure out the local pitch angle:
        // Forward = local Z axis
        Vector3 localForward = Vector3.forward;

        // Project onto the pitch plane — perpendicular to your elevation axis (usually X)
        Vector3 projectedTarget = Vector3.ProjectOnPlane(localTarget, Vector3.right);

        float angle = Vector3.SignedAngle(localForward, projectedTarget, Vector3.right);

        float desiredPitch = angle * rotationDirection + pitchOffset;

        desiredPitch = Mathf.Clamp(desiredPitch, minPitch, maxPitch);

        currentPitch = Mathf.MoveTowardsAngle(currentPitch, desiredPitch, cannonElevateSpeed * Time.deltaTime);

        ApplyCannonRotation(currentPitch);
    }



    private void ApplyCannonRotation(float pitch)
    {
        // Always apply elevation as a delta from the prefab's original local rotation
        switch (elevationAxis)
        {
            case ElevationAxis.X:
                cannonTransform.localRotation = initialLocalRotation * Quaternion.Euler(pitch, 0, 0);
                break;
            case ElevationAxis.Y:
                cannonTransform.localRotation = initialLocalRotation * Quaternion.Euler(0, pitch, 0);
                break;
            case ElevationAxis.Z:
                cannonTransform.localRotation = initialLocalRotation * Quaternion.Euler(0, 0, pitch);
                break;
        }
    }

    private void OnFreezeCannonPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.phase == InputActionPhase.Performed && ctx.control.IsPressed())
            freezeCannon = !freezeCannon;
    }
}