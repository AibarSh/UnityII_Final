using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
/// <summary>
/// A wheeled tank controller that uses raycasts for suspension, steering, and movement.
/// This script directly initializes and manages the Input Actions, so it does NOT need a PlayerInput component.
/// Make sure you have generated the C# class from your .inputactions asset.
/// The tank will not drive, steer, toggle engine, or respond to ANY input if no input action map is assigned,
/// but all other features (sound, VFX, suspension, etc.) remain active.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class WheeledTankController : MonoBehaviour
{
    [Header("Movement")]
    public float motorTorque = 4000f;
    public bool turbo = false;
    public float brakeTorque = 15000f;
    public float topSpeed = 50f;
    public float reverseSpeed = 10f;
    public float idleBrakeForce = 800f;
    [Range(0, 45)] public float maxSteerAngle = 30f;
    public float steerSpeed = 5f;
    public AnimationCurve powerCurve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.8f, 1), new Keyframe(1, 0.2f));
    public TankGearbox gearbox;

    // --- NEW: Public flag to indicate if the tank is "destroyed" (input disabled) ---
    [Header("State")]
    public bool isDestroyed = false;
    public bool isOutOfFuel = false;

    [Header("Suspension")]
    public Transform tankBody;
    public float suspensionRestDistance = 0.5f;
    public float suspensionMaxDrop = 1.0f;
    public float springStrength = 50000f;
    public float maxSuspensionForce = 50000f;
    public float springDamper = 4500f;
    public float wheelRadius = 0.3f;

    [Header("Grip & Stability")]
    public float lateralGripStiffness = 5000f;
    [Range(0f, 1f)] public float tireGripFactor = 1.0f;
    public float tireMass = 20f;
    public float antiRollForce = 20000f;
    [SerializeField] private List<Wheel> allWheels = new List<Wheel>();

    [Header("Wheel Visuals")]
    public float maxUngroundedWheelSpinSpeed = 720f;
    public float ungroundedWheelAccelRate = 360f;
    public float ungroundedWheelDecelRate = 720f;

    [Header("Ignition Delay")]
    public float engineStartupDelay = 2f;
    private float engineStartupTimer = 0f;
    private bool engineJustStarted = false;

    // --- Input System References and State ---
    [Header("Input")]
    [Tooltip("Provide a reference to a custom input actions asset, or leave blank to disable all player input.")]
    public InputActionAsset customInputActions;
    [Tooltip("The name of the action map to use, e.g. 'Tank', 'GamepadTank', etc.")]
    public string inputActionMapName = "Tank";
    private InputActionMap activeActionMap;

    [Header("DO NOT TOUCH")]
    public float verticalInput;
    public float horizontalInput;
    public bool isBrakingInput;
    public bool isEngineOn;

    // --- Sound Integration ---
    [Header("Sound")]
    public TankEngineSound engineSound; // Assign in inspector

    [Header("VFX")]
    public ParticleSystem exhaustSmoke;
    public float idleEmissionRate = 20f;   
    public float maxEmissionRate = 200f;   

    [Header("Performance")]
    [Tooltip("LayerMask used for ground checks. Exclude the vehicle layer so hits don't contain self.")]
    public LayerMask groundLayerMask = ~0; // default all layers

    // Revving smoothing
    private float revLerp = 0f;
    public float revSmoothingSpeed = 4.5f; // How fast the rev/idle pitch responds

    //Cached references for performance
    private Rigidbody _rb;
    private Transform _transform;
    private float _fixedDeltaTime;
    private bool _wKeyPressed; // Cached for engine revving
    private int _wheelCount;

    // Cache Input Actions to avoid FindAction() in OnEnable/Disable
    private InputAction _moveAction;
    private InputAction _brakeAction;
    private InputAction _engineAction;

    private float rad2deg; // cache Mathf.Rad2Deg
    private List<(Wheel left, Wheel right)> axlePairs;
    private Rigidbody tankRigidbody;
    private float currentSteerAngle = 0f;
    public System.Collections.Generic.List<Wheel> AllWheels
    {
        get { return allWheels; }
    }

    /// <summary> A helper class to store data for each individual wheel. </summary>
    [System.Serializable]
    public class Wheel
    {
        public Transform wheelTransform;
        public Transform wheelMesh;
        public bool isLeft;
        public bool isSteerable;
        public bool isMotorized;
        public Collider wheelCollider;       

        [HideInInspector] public bool isGrounded;
        [HideInInspector] public RaycastHit hitInfo;
        [HideInInspector] public float currentSuspensionForce;
        [HideInInspector] public float currentCompression;
        [HideInInspector] public Quaternion initialMeshLocalRotation;
        [HideInInspector] public Vector3 initialMeshLocalPosition;
        [HideInInspector] public float currentAngularVelocity;
        [HideInInspector] public float currentTotalRotationAngle;
        [HideInInspector] public float visualSuspensionExtension;
        [HideInInspector] public float visualSteerAngle;
        //This is for health script
        [HideInInspector] public bool isDestroyed = false;
        [HideInInspector] public float currentWheelHealth;
        //Wheel cache for performance
        [HideInInspector] public Transform cachedTransform;
        [HideInInspector] public Transform cachedMesh;

        public Wheel(Transform t, Transform m, bool isL, bool isS, bool isM)
        {
            wheelTransform = t;
            wheelMesh = m;
            isLeft = isL;
            isSteerable = isS;
            isMotorized = isM;
        }
        public Wheel() { }
    }

    // --- INPUT SYSTEM LIFECYCLE ---
    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _transform = transform;
        gearbox = GetComponent<TankGearbox>();
        _wheelCount = allWheels.Count;

        if (customInputActions != null)
        {
            activeActionMap = customInputActions.FindActionMap(inputActionMapName, false);
            if (activeActionMap != null)
            {
                _moveAction = activeActionMap.FindAction("Movement");
                _brakeAction = activeActionMap.FindAction("Brake");
                _engineAction = activeActionMap.FindAction("Ignition");
            }
        }
    }

    void OnEnable()
    {
        if (activeActionMap == null) return;

        if (_moveAction != null) { _moveAction.performed += OnMovementPerformed; _moveAction.canceled += OnMovementPerformed; }
        if (_brakeAction != null) { _brakeAction.performed += OnBrakePerformed; _brakeAction.canceled += OnBrakePerformed; }
        if (_engineAction != null) { _engineAction.performed += OnEngineTogglePerformed; }

        activeActionMap.Enable();
    }

    void OnDisable()
    {
        if (activeActionMap == null) return;

        if (_moveAction != null) { _moveAction.performed -= OnMovementPerformed; _moveAction.canceled -= OnMovementPerformed; }
        if (_brakeAction != null) { _brakeAction.performed -= OnBrakePerformed; _brakeAction.canceled -= OnBrakePerformed; }
        if (_engineAction != null) { _engineAction.performed -= OnEngineTogglePerformed; }

        activeActionMap.Disable();
    }


    public void SetInputActionMap(string mapName)
    {
        if (customInputActions == null)
        {
            Debug.LogWarning($"{gameObject.name}: Cannot set input action map: No customInputActions asset assigned.");
            activeActionMap = null; // Ensure activeActionMap is null if asset is missing
            return;
        }

        // Unsubscribe old events
        if (activeActionMap != null)
        {
            var moveAction = activeActionMap.FindAction("Movement");
            var brakeAction = activeActionMap.FindAction("Brake");
            var engineToggleAction = activeActionMap.FindAction("Ignition");

            if (moveAction != null)
            {
                moveAction.performed -= OnMovementPerformed;
                moveAction.canceled -= OnMovementPerformed;
            }
            if (brakeAction != null)
            {
                brakeAction.performed -= OnBrakePerformed;
                brakeAction.canceled -= OnBrakePerformed;
            }
            if (engineToggleAction != null)
            {
                engineToggleAction.performed -= OnEngineTogglePerformed;
            }
            activeActionMap.Disable();
        }

        // Switch to new map
        var newMap = customInputActions.FindActionMap(mapName, false); // Use false for optional
        if (newMap != null)
        {
            activeActionMap = newMap;
            activeActionMap.Enable();

            var moveAction = activeActionMap.FindAction("Movement");
            var brakeAction = activeActionMap.FindAction("Brake");
            var engineToggleAction = activeActionMap.FindAction("Ignition");

            if (moveAction != null)
            {
                moveAction.performed += OnMovementPerformed;
                moveAction.canceled += OnMovementPerformed;
            }
            if (brakeAction != null)
            {
                brakeAction.performed += OnBrakePerformed;
                brakeAction.canceled += OnBrakePerformed;
            }
            if (engineToggleAction != null)
            {
                engineToggleAction.performed += OnEngineTogglePerformed;
            }
        }
        else
        {
            Debug.LogWarning($"InputActionMap '{mapName}' not found in customInputActions. Player input for this map will not be active.");
            activeActionMap = null;
        }
    }

    // --- INPUT HANDLER METHODS ---
    private void OnMovementPerformed(InputAction.CallbackContext context)
    {
        if (PauseState.IsPaused) return;
        if (isDestroyed) return;
        Vector2 inputVector = context.ReadValue<Vector2>();
        verticalInput = inputVector.y;
        horizontalInput = inputVector.x;
    }
    private void OnBrakePerformed(InputAction.CallbackContext context)
    {
        if (PauseState.IsPaused) return;
        if (isDestroyed) return;
        isBrakingInput = context.ReadValueAsButton();
    }
    private void OnEngineTogglePerformed(InputAction.CallbackContext context)
    {
        if (PauseState.IsPaused) return;
        ToggleEngine();
    }

    // --- MONOBEHAVIOUR & PHYSICS METHODS ---
    void Start()
    {
        rad2deg = Mathf.Rad2Deg;
        foreach (var wheel in allWheels)
        {
            if (wheel.wheelTransform == null || wheel.wheelMesh == null) continue;

            wheel.cachedTransform = wheel.wheelTransform;
            wheel.cachedMesh = wheel.wheelMesh;

            wheel.initialMeshLocalRotation = wheel.cachedMesh.localRotation;
            wheel.initialMeshLocalPosition = wheel.cachedMesh.localPosition;
            wheel.visualSuspensionExtension = suspensionMaxDrop;
        }
        BuildAxlePairs();

        if (exhaustSmoke != null)
        {
            if (isEngineOn) exhaustSmoke.Play(); else exhaustSmoke.Stop();
        }
    }

    private void BuildAxlePairs()
    {
        axlePairs = new List<(Wheel left, Wheel right)>();

        for (int i = 0; i + 1 < allWheels.Count; i += 2)
        {
            var a = allWheels[i];
            var b = allWheels[i + 1];
            if (!a.isLeft && b.isLeft)
                axlePairs.Add((b, a));
            else if (a.isLeft && !b.isLeft)
                axlePairs.Add((a, b));
            else
            {
                if (a.wheelTransform != null && b.wheelTransform != null)
                {
                    float ax = a.wheelTransform.localPosition.x;
                    float bx = b.wheelTransform.localPosition.x;
                    if (ax < bx) axlePairs.Add((a, b)); else axlePairs.Add((b, a));
                }
                else
                {
                    axlePairs.Add((a, b));
                }
            }
        }
    }
    void Update()
    {
        if (isDestroyed)
        {
            UpdateAllVisuals();
            if (exhaustSmoke.isPlaying) exhaustSmoke.Stop();
            return;
        }
        if (engineJustStarted)
        {
            engineStartupTimer -= Time.deltaTime;
            if (engineStartupTimer <= 0)
            {
                engineJustStarted = false;
            }
        }

        // Optimized revving logic
        float targetRev = (isEngineOn && !engineJustStarted) ? Mathf.Abs(verticalInput) : 0f;
        revLerp = Mathf.MoveTowards(revLerp, targetRev, Time.deltaTime * revSmoothingSpeed);

        if (exhaustSmoke != null)
        {
            if (isEngineOn)
            {
                if (!exhaustSmoke.isPlaying) exhaustSmoke.Play();

                var emission = exhaustSmoke.emission;
                // Linearly interpolate between idle and max based on revLerp (0 to 1)
                float currentRate = Mathf.Lerp(idleEmissionRate, maxEmissionRate, revLerp);
                emission.rateOverTime = currentRate;
            }
            else
            {
                if (exhaustSmoke.isPlaying) exhaustSmoke.Stop();
            }
        }

        if (engineSound != null) engineSound.throttleInput = revLerp;

        float targetSteerAngle = horizontalInput * maxSteerAngle;
        currentSteerAngle = Mathf.Lerp(currentSteerAngle, targetSteerAngle, Time.deltaTime * steerSpeed);

        UpdateAllVisuals();
    }
    private void UpdateAllVisuals()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < _wheelCount; i++)
        {
            UpdateWheelVisuals(allWheels[i], dt);
        }
    }

    public void ToggleEngine()
    {
        if (isDestroyed || isOutOfFuel) return;

        isEngineOn = !isEngineOn;

        if (engineSound != null)
        {
            engineSound.SetEngineOn(isEngineOn);
        }

        if (exhaustSmoke != null)
        {
            if (isEngineOn)
            {
                exhaustSmoke.Play();
                engineStartupTimer = engineStartupDelay;
                engineJustStarted = true;
            }
            else
            {
                exhaustSmoke.Stop();
                engineStartupTimer = 0f;
                engineJustStarted = false;
            }
        }
    }

    void FixedUpdate()
    {
        _fixedDeltaTime = Time.fixedDeltaTime;
        // Cache velocity once per physics frame
        Vector3 currentVelocity = _rb.linearVelocity;

        for (int i = 0; i < _wheelCount; i++)
        {
            var wheel = allWheels[i];
            UpdateWheelPhysics(wheel, currentVelocity);
            CalculateWheelAngularVelocity(wheel, currentVelocity);
        }

        ApplyAntiRoll();
    }

    private void CalculateWheelAngularVelocity(Wheel wheel, Vector3 tankVelocity)
    {
        // Use the passed-in velocity instead of asking the Rigidbody again
        float groundedLinearSpeed = Vector3.Dot(tankVelocity, wheel.cachedTransform.forward);
        float targetGroundedAngularVelocity = (groundedLinearSpeed / wheelRadius) * rad2deg;

        if (wheel.isGrounded)
        {
            wheel.currentAngularVelocity = targetGroundedAngularVelocity;
            return;
        }

        // --- AIRBORNE LOGIC ---
        if (!wheel.isMotorized || wheel.isDestroyed || !isEngineOn || engineJustStarted)
        {
            wheel.currentAngularVelocity = Mathf.MoveTowards(wheel.currentAngularVelocity, 0, ungroundedWheelDecelRate * _fixedDeltaTime);
            return;
        }

        float inputThreshold = 0.01f;
        if (verticalInput > inputThreshold)
        {
            // Reverse rotation if in reverse gear (Gear 0)
            float directionSign = (gearbox.currentGear == 0) ? -0.5f : 1.0f;
            float targetSpin = directionSign * maxUngroundedWheelSpinSpeed;
            wheel.currentAngularVelocity = Mathf.MoveTowards(wheel.currentAngularVelocity, targetSpin, ungroundedWheelAccelRate * _fixedDeltaTime);
        }
        else if (isBrakingInput)
        {
            wheel.currentAngularVelocity = Mathf.MoveTowards(wheel.currentAngularVelocity, 0, ungroundedWheelDecelRate * _fixedDeltaTime);
        }
        else
        {
            // Natural drag
            wheel.currentAngularVelocity = Mathf.MoveTowards(wheel.currentAngularVelocity, 0, ungroundedWheelDecelRate * 0.25f * _fixedDeltaTime);
        }
    }

    private void UpdateWheelPhysics(Wheel wheel, Vector3 tankVelocity)
    {
        if (wheel.cachedTransform == null) return;

        Vector3 rayOrigin = wheel.cachedTransform.position;
        Vector3 rayDirection = -wheel.cachedTransform.up;
        float rayLength = suspensionMaxDrop + wheelRadius;

        if (Physics.Raycast(rayOrigin, rayDirection, out wheel.hitInfo, rayLength, groundLayerMask, QueryTriggerInteraction.Ignore))
        {
            wheel.isGrounded = true;
            Vector3 tireWorldVel = _rb.GetPointVelocity(rayOrigin);
            Vector3 springUpDir = wheel.cachedTransform.up;

            // Suspension Logic
            float offset = suspensionRestDistance - (wheel.hitInfo.distance - wheelRadius);
            float velocity = Vector3.Dot(springUpDir, tireWorldVel);

            // Apply a multiplier if destroyed rather than duplicating the whole block
            float statusMult = wheel.isDestroyed ? 0.5f : 1.0f;
            float force = (offset * (springStrength * statusMult)) - (springDamper * velocity);
            force = Mathf.Clamp(force, 0f, maxSuspensionForce);

            _rb.AddForceAtPosition(springUpDir * force, rayOrigin);

            // Steering Force (Lateral Friction)
            Vector3 steeringDir = wheel.cachedMesh.right;
            float steeringVel = Vector3.Dot(steeringDir, tireWorldVel);
            float desiredVelChange = -steeringVel * tireGripFactor;
            float desiredAccel = desiredVelChange / _fixedDeltaTime;

            // Apply lower friction if destroyed
            if (wheel.isDestroyed) desiredAccel *= 0.33f;

            _rb.AddForceAtPosition(steeringDir * (desiredAccel * tireMass), wheel.cachedMesh.position);

            if (!wheel.isDestroyed) ApplyDrivingForce(wheel, tankVelocity);

            wheel.currentCompression = offset;
            wheel.currentSuspensionForce = force;
        }
        else
        {
            wheel.isGrounded = false;
            wheel.currentSuspensionForce = 0f;
        }
    



}

    private void UpdateWheelVisuals(Wheel wheel, float dt)
    {
        // 1. Use the cached reference to avoid the "transform" property getter
        Transform mesh = wheel.cachedMesh;
        if (mesh == null) return;

        // 2. Optimized Steering Logic
        // We pre-calculate the lerp factor to avoid doing the same math inside the Lerp call
        float steerLerpFactor = dt * steerSpeed * 5f;
        float targetSteer = wheel.isSteerable ? currentSteerAngle : 0f;
        wheel.visualSteerAngle = Mathf.Lerp(wheel.visualSteerAngle, targetSteer, steerLerpFactor);

        // 3. Optimized Suspension Positioning
        float targetSuspensionExtension = suspensionRestDistance - wheel.currentCompression;
        wheel.visualSuspensionExtension = Mathf.Lerp(wheel.visualSuspensionExtension, targetSuspensionExtension, dt * 10f);

        // Update Position - only change Y to avoid creating a new Vector3 from scratch if possible
        Vector3 localPos = wheel.initialMeshLocalPosition;
        localPos.y = -wheel.visualSuspensionExtension;
        mesh.localPosition = localPos;

        // 4. Optimized Rotation Logic
        // If the wheel is destroyed, we slow down the visual spin (status multiplier)
        float spinMultiplier = wheel.isDestroyed ? 0.5f : 1.0f;
        wheel.currentTotalRotationAngle += (wheel.currentAngularVelocity * spinMultiplier) * dt;

        // Combine rotations using Quaternion.Euler. 
        // Optimization: Unity is very fast at multiplying Quaternions.
        Quaternion steerRot = Quaternion.Euler(0f, wheel.visualSteerAngle, 0f);
        Quaternion rollRot = Quaternion.Euler(wheel.currentTotalRotationAngle, 0f, 0f);

        mesh.localRotation = wheel.initialMeshLocalRotation * steerRot * rollRot;
    }

    private void ApplyDrivingForce(Wheel wheel, Vector3 tankVelocity)
    {
        // Early exits are cheaper than long IF/ELSE chains
        if (!wheel.isMotorized || !wheel.isGrounded) return;

        float carSpeed = Vector3.Dot(tankVelocity, wheel.cachedTransform.forward);
        float absCarSpeed = Mathf.Abs(carSpeed);
        float forceMagnitude = 0f;
        Vector3 accelDir = wheel.cachedTransform.forward;

        // 1. Handling Shifting, Off-Engine, or Destroyed States (Braking only)
        if (gearbox.isShifting || !isEngineOn || engineJustStarted || isDestroyed)
        {
            if (isBrakingInput || verticalInput < -0.01f)
            {
                forceMagnitude = (absCarSpeed > 0.1f) ? -Mathf.Sign(carSpeed) * brakeTorque : 0f;
            }

            if (absCarSpeed < 0.2f && verticalInput < 0.01f)
            {
                _rb.linearVelocity = Vector3.Lerp(tankVelocity, Vector3.zero, _fixedDeltaTime * 5f);
                return;
            }

            _rb.AddForceAtPosition(accelDir * forceMagnitude, wheel.hitInfo.point);
            return;
        }

        // 2. Normal Driving Logic
        float gearRatio = gearbox.CurrentGearRatio;

        if (Mathf.Approximately(gearRatio, 0f)) // Neutral
        {
            if (isBrakingInput) forceMagnitude = (absCarSpeed > 0.1f) ? -Mathf.Sign(carSpeed) * brakeTorque : 0f;
        }
        else
        {
            float maxSpeedMS = gearbox.GetCurrentGearMaxSpeedMS();

            if (isBrakingInput || verticalInput < -0.01f)
            {
                forceMagnitude = (absCarSpeed > 0.1f) ? -Mathf.Sign(carSpeed) * brakeTorque : 0f;
            }
            else if (verticalInput > 0.01f)
            {
                // Speed Limiter
                if (absCarSpeed < maxSpeedMS || Mathf.Sign(gearRatio) != Mathf.Sign(carSpeed))
                {
                    float normalizedSpeed = Mathf.Clamp01(absCarSpeed / maxSpeedMS);
                    forceMagnitude = powerCurve.Evaluate(normalizedSpeed) * motorTorque * verticalInput * gearRatio;
                }
            }
            else // Idle rolling resistance
            {
                forceMagnitude = -Mathf.Sign(carSpeed) * idleBrakeForce;
            }
        }

        // Final Stop Logic to prevent "infinite sliding"
        if (verticalInput < 0.01f && absCarSpeed < 0.2f)
        {
            _rb.linearVelocity = Vector3.Lerp(tankVelocity, Vector3.zero, _fixedDeltaTime * 5f);
            forceMagnitude = 0;
        }

        _rb.AddForceAtPosition(accelDir * forceMagnitude, wheel.hitInfo.point);
    }

    private void ApplyAntiRoll()
    {
        if (axlePairs == null) return;

        // Cache the up vector once per frame to avoid calling the transform getter in the loop
        Vector3 bodyUp = tankBody.up;

        int pairCount = axlePairs.Count;
        for (int i = 0; i < pairCount; i++)
        {
            var pair = axlePairs[i];
            var wheelL = pair.left;
            var wheelR = pair.right;

            if (wheelL.isGrounded && wheelR.isGrounded)
            {
                float antiRollAmount = (wheelL.currentCompression - wheelR.currentCompression) * antiRollForce;

                // Use the cached bodyUp
                _rb.AddForceAtPosition(bodyUp * -antiRollAmount, wheelL.hitInfo.point);
                _rb.AddForceAtPosition(bodyUp * antiRollAmount, wheelR.hitInfo.point);
            }
        }
    }
}
