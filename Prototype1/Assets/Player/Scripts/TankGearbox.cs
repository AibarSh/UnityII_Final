using UnityEngine;

public class TankGearbox : MonoBehaviour
{
    [Header("Gearbox settings")]
    public float[] gearRatios = new float[] { -3.0f, 0f, 3.0f, 2.5f, 2.0f, 1.6f, 1.3f, 1.0f };
    public float[] maxSpeeds = new float[] { 15f, 0f, 20f, 35f, 50f, 65f, 80f, 100f };

    [Tooltip("0 = R, 1 = N, 2+ = forward gears")]
    public int currentGear = 1;

    // Use arrays to determine valid range instead of a hardcoded constant.
    private int MinGearIndex => 0;
    private int MaxGearIndex => Mathf.Max(0, Mathf.Min((gearRatios?.Length ?? 0), (maxSpeeds?.Length ?? 0)) - 1);

    public float CurrentGearRatio
    {
        get
        {
            if (gearRatios == null || gearRatios.Length == 0)
            {
                Debug.LogWarning($"{name}: gearRatios array is empty - returning 0 for CurrentGearRatio.");
                return 0f;
            }

            if (currentGear < MinGearIndex || currentGear > MaxGearIndex)
            {
                Debug.LogWarning($"{name}: currentGear ({currentGear}) is out of range [0..{MaxGearIndex}]. Clamping.");
                currentGear = Mathf.Clamp(currentGear, MinGearIndex, MaxGearIndex);
            }

            return gearRatios[currentGear];
        }
    }

    [Header("Player Control")]
    public bool isPlayerControlled = true;
    public bool isAutomatic = false;

    private TankInputActions tankControls;

    [Header("Shift Settings")]
    public float shiftDelay = 1.0f;
    public bool isShifting { get; private set; }
    private float shiftTimer = 0f;

    [Header("Automatic Shifting")]
    public Rigidbody tankRigidbody;
    [Tooltip("Fraction of gear max speed to upshift")]
    public float upshiftRPM = 0.8f;   // % of maxSpeed where upshift happens
    [Tooltip("Fraction of gear max speed to downshift")]
    public float downshiftRPM = 0.3f; // % of maxSpeed where downshift happens

    private void Awake()
    {
        // Defensive: ensure arrays are not null
        if (gearRatios == null || maxSpeeds == null)
        {
            Debug.LogError($"{name}: gearRatios or maxSpeeds is null! Please initialize arrays in the inspector.");
            gearRatios = gearRatios ?? new float[] { 0f };
            maxSpeeds = maxSpeeds ?? new float[] { 0f };
        }

        // Clamp currentGear to valid range at startup
        if (currentGear < MinGearIndex || currentGear > MaxGearIndex)
        {
            Debug.LogWarning($"{name}: currentGear ({currentGear}) out of range after Awake. Clamping to [0..{MaxGearIndex}].");
            currentGear = Mathf.Clamp(currentGear, MinGearIndex, MaxGearIndex);
        }

        if (isPlayerControlled)
            tankControls = new TankInputActions();
    }

    private void OnEnable()
    {
        if (isPlayerControlled && tankControls != null)
        {
            tankControls.Tank.GearShifting.performed += OnGearShifting;
            tankControls.Tank.Enable();
        }
    }

    private void OnDisable()
    {
        if (isPlayerControlled && tankControls != null)
        {
            tankControls.Tank.GearShifting.performed -= OnGearShifting;
            tankControls.Tank.Disable();
        }
    }

    private void Update()
    {
        if (isShifting)
        {
            shiftTimer -= Time.deltaTime;
            if (shiftTimer <= 0f)
                isShifting = false;
        }

        if (isAutomatic && !isShifting && tankRigidbody != null)
        {
            HandleAutomaticShifting();
        }
    }

    private void OnGearShifting(UnityEngine.InputSystem.InputAction.CallbackContext ctx)
    {
        
        if (!isPlayerControlled) return;

        var key = ctx.control as UnityEngine.InputSystem.Controls.KeyControl;
        if (key != null)
        {
            // Neutral
            if (key.keyCode == UnityEngine.InputSystem.Key.Z)
            {
                ShiftNeutral();
            }
            // Reverse
            else if (key.keyCode == UnityEngine.InputSystem.Key.LeftCtrl ||
                     key.keyCode == UnityEngine.InputSystem.Key.RightCtrl)
            {
                if (!isAutomatic)
                {
                    ShiftDown();
                }
                else
                {
                    ShiftReverse();
                }
            }
            // Forward gears (manual only if NOT auto)
            else if ((!isAutomatic || (isAutomatic && currentGear < 2)) &&
                     (key.keyCode == UnityEngine.InputSystem.Key.LeftShift ||
                      key.keyCode == UnityEngine.InputSystem.Key.RightShift))
            {
                ShiftUp();
            }
        }
    }

    private void HandleAutomaticShifting()
    {
        // Only auto-shift in forward gears (>= 2)
        if (currentGear < 2) return;

        float gearMaxMS = GetCurrentGearMaxSpeedMS();
        if (gearMaxMS <= 0f)
            return; // cannot compute percent if max speed invalid

        float speedMS = tankRigidbody.linearVelocity.magnitude; // use velocity (linearVelocity not available on Rigidbody)
        float speedPercent = speedMS / gearMaxMS;

        // Upshift if above threshold
        if (speedPercent > upshiftRPM && currentGear < MaxGearIndex)
        {
            ShiftUp();
        }
        // Downshift if below threshold
        else if (speedPercent < downshiftRPM && currentGear > 2)
        {
            ShiftDown();
        }
    }

    public void ShiftNeutral()
    {
        currentGear = 1; // N
        StartShiftDelay();
    }

    public void ShiftReverse()
    {
        currentGear = 0; // R
        StartShiftDelay();
    }

    public void ShiftToGear() // D
    {
        currentGear = 2; 
        StartShiftDelay();
    }

    public void ShiftUp()
    {
        if (currentGear < MaxGearIndex)
        {
            currentGear++;
            StartShiftDelay();
        }
        else
        {
            // Already at max; clamp to be safe
            currentGear = MaxGearIndex;
        }
    }

    public void ShiftDown()
    {
        if (currentGear > MinGearIndex)
        {
            currentGear--;
            StartShiftDelay();
        }
        else
        {
            // Already at min; clamp to be safe
            currentGear = MinGearIndex;
        }
    }

    public float GetCurrentGearMaxSpeedMS()
    {
        if (maxSpeeds == null || maxSpeeds.Length == 0)
        {
            Debug.LogWarning($"{name}: maxSpeeds array empty - returning 0.");
            return 0f;
        }

        if (currentGear < 0 || currentGear >= maxSpeeds.Length)
        {
            Debug.LogWarning($"{name}: currentGear ({currentGear}) out of range for maxSpeeds (len={maxSpeeds.Length}). Clamping.");
            currentGear = Mathf.Clamp(currentGear, MinGearIndex, MaxGearIndex);
        }

        float kmh = maxSpeeds[currentGear];
        return kmh / 3.6f;
    }

    private void StartShiftDelay()
    {
        isShifting = true;
        shiftTimer = shiftDelay;
    }

    public string GetGearName()
    {
        switch (currentGear)
        {
            case 0: return "R";
            case 1: return "N";
            default: return (currentGear - 1).ToString();
        }
    }
}