using UnityEngine;
using UnityEngine.InputSystem;

public class TankTurretAim : MonoBehaviour
{
    public enum RotationAxis { X, Y, Z }

    [Header("References")]
    public Transform turretTransform;
    public Transform hullTransform;
    public Camera playerCamera;

    [Header("Aiming")]
    public float turretTurnSpeed = 90f;
    public float yawOffset = 0f;
    public RotationAxis rotationAxis = RotationAxis.Y;
    [Tooltip("Set to 1 for default, -1 to invert the rotation direction.")]
    public int rotationDirection = 1;

    [Header("Input Actions")]
    [Tooltip("Reference to the FreezeTurret action from your Input Actions asset.")]
    public InputActionReference freezeTurretAction;

    private float currentLocalAngle = 0f;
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

    private void OnFreezeTurretCanceled(InputAction.CallbackContext ctx)
    {
        freezeTurret = false;
    }

    void Start()
    {
        Vector3 euler = turretTransform.localEulerAngles;
        switch (rotationAxis)
        {
            case RotationAxis.X: currentLocalAngle = euler.x; break;
            case RotationAxis.Y: currentLocalAngle = euler.y; break;
            case RotationAxis.Z: currentLocalAngle = euler.z; break;
        }
    }

    void Update()
    {
        if (turretTransform == null || hullTransform == null || playerCamera == null)
            return;

        if (freezeTurret)
            return;

        // Project camera's forward vector onto XZ plane
        Vector3 cameraFwd = playerCamera.transform.forward;
        cameraFwd.y = 0f;
        if (cameraFwd.sqrMagnitude < 0.001f)
            return;
        cameraFwd.Normalize();

        float cameraYaw = Quaternion.LookRotation(cameraFwd, Vector3.up).eulerAngles.y + yawOffset;
        float hullYaw = hullTransform.eulerAngles.y;
        float desiredLocalAngle = Mathf.DeltaAngle(hullYaw, cameraYaw) * rotationDirection;

        currentLocalAngle = Mathf.MoveTowardsAngle(currentLocalAngle, desiredLocalAngle, turretTurnSpeed * Time.deltaTime);

        Vector3 localEuler = Vector3.zero;
        switch (rotationAxis)
        {
            case RotationAxis.X: localEuler.x = currentLocalAngle; break;
            case RotationAxis.Y: localEuler.y = currentLocalAngle; break;
            case RotationAxis.Z: localEuler.z = currentLocalAngle; break;
        }
        turretTransform.localEulerAngles = localEuler;
    }
}