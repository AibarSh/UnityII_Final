using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Tank camera controller with two cameras (third-person orbit + gunner).
/// Supports the new Unity Input System via an optional InputActionAsset.
/// Gunner yaw follows turret's yaw (variant A). Pitch is still controlled by look input.
/// Adds gunner zoom modes: FOV zoom (default) and Dolly zoom (move camera in/out along turret forward).
/// </summary>
[RequireComponent(typeof(Camera))]
public class TankCameraController : MonoBehaviour
{
    [Header("Targets")]
    public Transform target;              // Tank hull for orbit

    [Header("Cameras")]
    public Camera thirdPersonCam;         // Assign in Inspector
    public Camera gunnerCam;              // Assign in Inspector

    [Header("Third Person Settings")]
    public Vector2 sensitivity = new Vector2(100f, 50f);
    public float distance = 6f;
    public float minDistance = 3f;
    public float maxDistance = 20f;
    public float yAxisOffset = 2.5f;
    public float zoomSpeed = 10f;
    public float smoothTime = 0.1f;
    public float minYAngle = -20f;
    public float maxYAngle = 60f;
    public float normalFOV = 60f;

    [Header("Gunner Settings")]
    public float minGunnerFOV = 10f;
    public float maxGunnerFOV = 60f;
    public float gunnerFOVStep = 2f;
    public Vector2 gunnerSensitivity = new Vector2(50f, 25f);       

    [Header("UI")]
    public GameObject gunnerReticleUI;

    [Header("Settings Integration")]
    public bool useGameSettings = true;

    [Header("Input System (optional)")]
    public InputActionAsset cameraInputActions;
    public string cameraActionMapName = "Camera";

    // expected action names inside the action map
    private const string LOOK_ACTION = "Look";
    private const string SCROLL_ACTION = "Scroll";
    private const string GUNNER_TOGGLE_ACTION = "GunnerToggle";
    private const string ZOOM_TOGGLE_ACTION = "ZoomToggle";
    private const string TOGGLE_CURSOR_ACTION = "ToggleCursor";

    // input actions
    private InputActionMap camActionMap;
    private InputAction lookAction;
    private InputAction scrollAction;
    private InputAction gunnerToggleAction;
    private InputAction zoomToggleAction;
    private InputAction toggleCursorAction;

    // runtime
    private float yaw = 0f;
    private float pitch = 20f;
    private Vector3 currentVelocity;

    private bool isZoomedIn = false;
    private bool isGunnerSight = false;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (thirdPersonCam != null) thirdPersonCam.fieldOfView = normalFOV;
        if (gunnerCam != null) { gunnerCam.fieldOfView = maxGunnerFOV; gunnerCam.enabled = false; }
        if (gunnerReticleUI != null) gunnerReticleUI.SetActive(false);

        // initialize input actions if provided
        if (cameraInputActions != null)
        {
            camActionMap = cameraInputActions.FindActionMap(cameraActionMapName, false);
            if (camActionMap != null)
            {
                lookAction = camActionMap.FindAction(LOOK_ACTION, false);
                scrollAction = camActionMap.FindAction(SCROLL_ACTION, false);
                gunnerToggleAction = camActionMap.FindAction(GUNNER_TOGGLE_ACTION, false);
                zoomToggleAction = camActionMap.FindAction(ZOOM_TOGGLE_ACTION, false);
                toggleCursorAction = camActionMap.FindAction(TOGGLE_CURSOR_ACTION, false);

                if (gunnerToggleAction != null) gunnerToggleAction.performed += ctx => ToggleGunnerSight();
                if (zoomToggleAction != null) zoomToggleAction.performed += ctx => ToggleZoom();
                if (toggleCursorAction != null) toggleCursorAction.performed += ctx => ToggleCursorLock();

                camActionMap.Enable();
            }
            else Debug.LogWarning($"Camera action map '{cameraActionMapName}' not found in InputActionAsset.");
        }
    }

    void OnDisable()
    {
        if (camActionMap != null)
        {
            if (gunnerToggleAction != null) gunnerToggleAction.performed -= ctx => ToggleGunnerSight();
            if (zoomToggleAction != null) zoomToggleAction.performed -= ctx => ToggleZoom();
            if (toggleCursorAction != null) toggleCursorAction.performed -= ctx => ToggleCursorLock();
            camActionMap.Disable();
        }
    }

    void Update()
    {
        // read input via Input System if available, fallback otherwise
        Vector2 lookDelta = Vector2.zero;
        Vector2 scrollDelta = Vector2.zero;
        bool gunnerTogglePressed = false;
        bool zoomTogglePressed = false;
        bool toggleCursorPressed = false;

        if (camActionMap != null)
        {
            if (lookAction != null) lookDelta = lookAction.ReadValue<Vector2>();
            if (scrollAction != null)
            {
                var v2 = scrollAction.ReadValue<Vector2>();
                if (Mathf.Abs(v2.y) > 0.0001f) scrollDelta = v2;
                else scrollDelta = new Vector2(0f, scrollAction.ReadValue<float>());
            }
            if (gunnerToggleAction != null) gunnerTogglePressed = gunnerToggleAction.WasPerformedThisFrame();
            if (zoomToggleAction != null) zoomTogglePressed = zoomToggleAction.WasPerformedThisFrame();
            if (toggleCursorAction != null) toggleCursorPressed = toggleCursorAction.WasPerformedThisFrame();
        }

        if (toggleCursorPressed) ToggleCursorLock();

        // settings integration
        float settingsSens = 1f;
        bool invertY = false;
        if (useGameSettings)
        {
            settingsSens = Mathf.Max(0.0001f, GameSettings.Sensitivity);
            invertY = GameSettings.InvertY;
        }

        Vector2 effectiveThirdSens = sensitivity * settingsSens;
        Vector2 effectiveGunnerSens = gunnerSensitivity * settingsSens;
        float invertFactor = invertY ? -1f : 1f;

        // handle toggles
        if (gunnerTogglePressed && camActionMap == null) ToggleGunnerSight();
        if (zoomTogglePressed && camActionMap == null) ToggleZoom();

        // camera input
        if (isGunnerSight)
        {
            float yInput = lookDelta.y * invertFactor;
            float xInput = lookDelta.x;
            float fovFactor = (gunnerCam != null) ? gunnerCam.fieldOfView / 10f : 1f;

            yaw += xInput * effectiveGunnerSens.x * Time.deltaTime * fovFactor;
            pitch -= yInput * effectiveGunnerSens.y * Time.deltaTime * fovFactor;
            pitch = Mathf.Clamp(pitch, minYAngle, maxYAngle);

            // gunner zoom control: scroll adjusts FOV or Dolly distance depending on mode
            float scroll = scrollDelta.y;
            if (Mathf.Abs(scroll) > 0.001f)
            {
                gunnerCam.fieldOfView -= scroll * gunnerFOVStep;
                gunnerCam.fieldOfView = Mathf.Clamp(gunnerCam.fieldOfView, minGunnerFOV, maxGunnerFOV);           
            }
        }
        else
        {
            float yInput = lookDelta.y * invertFactor;
            float xInput = lookDelta.x;

            yaw += xInput * effectiveThirdSens.x * Time.deltaTime;
            pitch -= yInput * effectiveThirdSens.y * Time.deltaTime;
            pitch = Mathf.Clamp(pitch, minYAngle, maxYAngle);

            float thirdPersonScroll = scrollDelta.y;
            distance -= thirdPersonScroll * zoomSpeed * Time.deltaTime;
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
        }
    }

    void LateUpdate()
    {
        if (target == null) return;

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 targetOffset = target.position + Vector3.up * yAxisOffset;
        Vector3 desiredPosition = targetOffset - rotation * Vector3.forward * distance;

        // collision check
        RaycastHit hit;
        Vector3 dir = desiredPosition - targetOffset;
        float desiredDistance = distance;
        if (Physics.Raycast(targetOffset, dir.normalized, out hit, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            desiredDistance = Mathf.Clamp(hit.distance - 0.1f, minDistance, distance);
            desiredPosition = targetOffset - rotation * Vector3.forward * desiredDistance;
        }

        if (thirdPersonCam != null)
        {
            thirdPersonCam.transform.position = Vector3.SmoothDamp(thirdPersonCam.transform.position, desiredPosition, ref currentVelocity, smoothTime);
            thirdPersonCam.transform.rotation = rotation;
        }
    }

    private void ToggleGunnerSight()
    {
        isGunnerSight = !isGunnerSight;
        if (thirdPersonCam != null)
        {
            thirdPersonCam.enabled = !isGunnerSight;
            var al = thirdPersonCam.GetComponent<AudioListener>(); if (al) al.enabled = !isGunnerSight;
        }
        if (gunnerCam != null)
        {
            gunnerCam.enabled = isGunnerSight;
            var al = gunnerCam.GetComponent<AudioListener>(); if (al) al.enabled = isGunnerSight;
        }
        if (gunnerReticleUI != null) gunnerReticleUI.SetActive(isGunnerSight);
    }

    private void ToggleZoom()
    {
        if (isZoomedIn) isZoomedIn = false;
        else isZoomedIn = true;
        
        distance = isZoomedIn ? maxDistance : minDistance;
        gunnerCam.fieldOfView = isZoomedIn ? maxGunnerFOV : minGunnerFOV;              
    }

    private void ToggleCursorLock()
    {
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    public bool IsGunnerSight() => isGunnerSight;
}